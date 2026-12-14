using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WorldApartAI {
 using Map=Dictionary<string,object>;
 internal sealed partial class Studio : IDisposable {
  readonly string home;
  readonly bool isolated;
  readonly StudioLibrary models;
  readonly ProxyServer proxy = new ProxyServer();
  readonly Dictionary<string,CancellationTokenSource> pending=new Dictionary<string,CancellationTokenSource>();
  static readonly string Local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  static readonly string Old=Path.Combine(Local,"WorldApart.AI.Editor");
  public static string Text(Map obj,string key){
   object v;
   return obj!=null&&obj.TryGetValue(key,out v)&&v!=null?Convert.ToString(v):"";
  }
  public Studio(string folder,bool test){
   home=folder;isolated=test;
   Directory.CreateDirectory(home);
   models=new StudioLibrary(Path.Combine(home,"models.json"));
   string source=Path.Combine(Old,"studio-v2.json");
   if(!test&&!File.Exists(models.PathName)&&File.Exists(source)){
    var original=new StudioLibrary(source);
    if(original.LoadError==null){
     var data=original.Data;
     data.Plans.Clear();data.Entries.Clear();data.Plugins.Clear();data.CaptureRequests=false;
     models.Data=data;
    }
   }
   if(models.Data.Providers.Count==0){
    var first=ModelProfile.Legacy(models.Data);
    first.ForwardGameKey=false;
    first.Select(models.Data,models.Data.TrustedLanHttpOrigin);
   }
   prefs=test?(IPrefs)new MemoryPrefs():new RealPrefs();
   LocateGame();
  }
  object Profiles(string waitNote=null){
   var d=models.Data;
   return new {active=d.ActiveProfile,port=d.Port,running=proxy.Running,error=models.LoadError,
    waitNote,waitDeferred=Deferred,
    plugins=d.Plugins.Select(p=>new {p.Id,p.Name,p.Enabled,p.Hooks,info=p.Permissions()}).ToArray(),
    profiles=d.Providers.Select(p=>new {p.Id,p.Name,p.Address,p.Model,p.WaitSeconds,p.Temperature,p.TopP,p.MaxTokens,
     hasKey=p.Cipher.Length!=0,trust=p.Id==d.ActiveProfile&&!String.IsNullOrEmpty(d.TrustedLanHttpOrigin)}).ToArray()};
  }
  ModelProfile ReadProfile(Map arg){
   var p=Json.Read<ModelProfile>(Json.Write(arg["profile"]));
   p.Cipher="";p.ForwardGameKey=false;
   var existing=models.Data.Providers.Find(x=>x.Id==p.Id);
   if(Text(arg,"key")!="")p.SetKey(Text(arg,"key"));
   else if(existing!=null&&existing.Address==p.Address&&Text(arg,"clear")!="True")p.Cipher=existing.Cipher;
   p.Check(models.Data.Port);
   return p;
  }
  string Trust(Map arg,ModelProfile p){
   return Text(arg,"trust")=="True"?ProxyServer.LanHttpOrigin(p.Address)??"":"";
  }
  object UpdateModel(string type, Map arg){
   if(models.LoadError!=null)throw new InvalidDataException(models.LoadError);
   var next=Json.Read<StudioSettings>(Json.Write(models.Data));
   if(type=="remove"){
    if(next.ActiveProfile==Text(arg,"id"))throw new InvalidDataException("请先切换到其他方案。");
    next.Providers.RemoveAll(p=>p.Id==Text(arg,"id"));
   }else if(type=="select"){
    var p=next.Providers.First(x=>x.Id==Text(arg,"id"));
    p.Select(next,p.Id==next.ActiveProfile?next.TrustedLanHttpOrigin:"");
   }else{
    var p=ReadProfile(arg);
    next.Port=Convert.ToInt32(arg["port"]);
    if(proxy.Running&&next.Port!=models.Data.Port)throw new InvalidOperationException("请先关闭代理再换端口。");
    p.Select(next,Trust(arg,p));
   }
   if(proxy.Running)ProxyServer.ValidateUpstream(next.Upstream,next.Port,next.TrustedLanHttpOrigin);
   models.Save(next);
   if(proxy.Running)proxy.Configure(next);
   return type=="remove"?Profiles():SyncActiveWait(false);
  }
  public async Task<object> Call(string type,Map arg,string token,IWin32Window owner){
   if(type=="profiles")return Profiles();
   if(type=="retryWait")return SyncActiveWait(true);
   if(type=="voices")return Voices();
   if(type=="speak")return await Speak(arg);
   if(type.StartsWith("plugin",StringComparison.Ordinal))return await Plugin(type,arg,owner);
   if(type=="save"||type=="select"||type=="remove")return UpdateModel(type,arg);
   if(type=="proxy"){
    if(proxy.Running)proxy.Stop();else proxy.Start(models.Data);
    return Profiles();
   }
   if(type=="logs")return proxy.Snapshot().Take(30).Select(r=>r.ToString()).ToArray();
   if(type=="cancel"){
    CancellationTokenSource job;
    if(pending.TryGetValue(Text(arg,"token"),out job))job.Cancel();
    return null;
   }
   if(type=="chat"||type=="probe"||type=="test"){
    var settings=models.Data;
    var p=type=="chat"?ModelProfile.Active(settings):ReadProfile(arg);
    var trust=type=="chat"?models.Data.TrustedLanHttpOrigin:Trust(arg,p);
    int port=models.Data.Port;
    var cancel=new CancellationTokenSource();pending.Add(token,cancel);
    try{
     return await Task.Run<object>(()=>{
      if(type!="chat")return p.Probe(port,trust,type=="test",cancel.Token);
      if(Text(arg,"trial")=="True"&&settings.Plugins.Any(plugin=>plugin.Enabled)){
       var turns=Json.List(arg["messages"]);
       var user=turns.Select(Json.Dict).Where(m=>Text(m,"role")=="user").Select(PromptTrace.ContentText).LastOrDefault()??"";
       EditorPlugin.Process(settings,turns,user,new PromptTrace(),true);
       arg["messages"]=turns;
      }
      return Complete(p,port,trust,arg,cancel.Token);
     });
    }catch(Exception ex){
     if(cancel.IsCancellationRequested)throw new OperationCanceledException("已停止生成");
     var failure=ex as WebException;
     if(failure!=null){
      var res=failure.Response as HttpWebResponse;
      if(res!=null){
       int status=(int)res.StatusCode;res.Dispose();
       throw new InvalidOperationException("模型服务返回 HTTP "+status+"。"+(status==401||status==403?"请检查密钥和访问权限。":status==429?"请求达到限额，请稍后再试。":"请核对服务地址、模型标识与上下文长度。"));
      }
      throw new InvalidOperationException("模型连接失败，请检查地址、模型和等待时间。");
     }
     throw;
    }finally{pending.Remove(token);cancel.Dispose();}
   }
   if(type=="open"||type=="export")return ExchangeFile(type,arg,owner);
   return Game(type,arg,owner);
  }
  static string Complete(ModelProfile p,int port,string trust,Map data,CancellationToken cancellation){
   var endpoint=ProxyServer.ValidateUpstream(p.Address,port,trust);
   var body=new Map{{"model",p.Model.Length==0?"local-model":p.Model},{"stream",false},{"messages",data["messages"]}};
   p.Apply(body,false,new List<string>());
   var req=LocalHttp.Create(new Uri(endpoint.AbsoluteUri.TrimEnd('/')+"/chat/completions"),p.WaitSeconds*1000);
   string auth=p.Authorization(null);if(auth!=null)req.Headers["Authorization"]=auth;
   using(cancellation.Register(req.Abort)){
    cancellation.ThrowIfCancellationRequested();
    var reply=LocalHttp.Exchange(req,Json.Write(body),4*1024*1024);
    if(!reply.ContainsKey("choices"))throw new InvalidDataException("供应商没有返回对话内容。");
    var choice=Json.List(reply["choices"]).Select(Json.Dict).FirstOrDefault();
    if(choice==null||!choice.ContainsKey("message"))throw new InvalidDataException("没有收到正文。");
    string text=PromptTrace.ContentText(Json.Dict(choice["message"])).Trim();
    if(text.Length==0)throw new InvalidDataException("模型没有输出正文，请提高输出上限或检查思考设置。");
    return text;
   }
  }
  public void Dispose(){foreach(var cancel in pending.Values.ToArray())cancel.Cancel();proxy.Dispose();if(speaker!=null)speaker.Dispose();}
 }
}
