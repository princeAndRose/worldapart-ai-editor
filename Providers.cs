using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace WorldApartAI {
 public sealed class ModelProfile {
  public string Id=Guid.NewGuid().ToString("N"), Name="LM Studio", Address="http://127.0.0.1:1234/v1";
  public string Model="", Cipher="";
  public bool ForwardGameKey;
  public int WaitSeconds=300;
  public double? Temperature, TopP;
  public int? MaxTokens;
  [System.Web.Script.Serialization.ScriptIgnore]public bool InUse{get;set;}
  [System.Web.Script.Serialization.ScriptIgnore]public string Label{get{return (InUse?"●  ":"")+Name;}}
  [System.Web.Script.Serialization.ScriptIgnore]public string ShortAddress{get{
   Uri url;return Uri.TryCreate(Address,UriKind.Absolute,out url)?url.Authority:"";
  }}
  public override string ToString(){return Name;}

  public static ModelProfile Active(StudioSettings data){
   return data.Providers.FirstOrDefault(p=>p.Id==data.ActiveProfile);
  }
  public static ModelProfile Legacy(StudioSettings data){
   return new ModelProfile{Name=data.Upstream=="http://127.0.0.1:1234/v1"?"LM Studio":"原有连接",
    Address=data.Upstream, WaitSeconds=data.TimeoutSeconds, ForwardGameKey=true};
  }
  public static void Validate(StudioSettings data){
   var items=data.Providers;
   if(items==null||items.Count>40||items.Any(p=>p==null||String.IsNullOrEmpty(p.Id)||p.Id.Length>64)||
      items.Select(p=>p.Id).Distinct().Count()!=items.Count||
      items.Select(p=>p.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=items.Count)
    throw new InvalidDataException("请使用不同的供应商方案名称，最多 40 个方案。");
   foreach(var p in items) p.Check(data.Port);
   var active=Active(data);
   if(items.Count==0? !String.IsNullOrEmpty(data.ActiveProfile):
     active==null||active.Address!=data.Upstream||active.WaitSeconds!=data.TimeoutSeconds)
    throw new InvalidDataException("当前方案和代理地址或等待时间不一致，请重新保存方案。");
  }
  public void Check(int port){
   if(String.IsNullOrWhiteSpace(Name)||Name.Length>60||Name.Any(Char.IsControl)||Model==null||Model.Length>256||
     Model.Any(Char.IsControl)||WaitSeconds<30||WaitSeconds>1800||Address==null||Address.Length>1024||
     Cipher==null||Cipher.Length>16000||(Cipher.Length>0&&ForwardGameKey))
    throw new InvalidDataException("请检查名称、地址、模型、密钥来源和等待时间。");
   if(Temperature<0||Temperature>2||TopP<0||TopP>1||MaxTokens<1||MaxTokens>1000000||
      Double.IsNaN(Temperature??0)||Double.IsNaN(TopP??0))
    throw new InvalidDataException("温度范围 0–2，Top P 范围 0–1，输出上限为 1–1000000。留空沿用游戏设置。");
   var endpoint=ProxyServer.ValidateUpstream(Address,port,"",false);
   string path=endpoint.AbsolutePath.TrimEnd('/');
   if(path.EndsWith("/chat/completions",StringComparison.OrdinalIgnoreCase)||path.EndsWith("/models",StringComparison.OrdinalIgnoreCase))
    throw new InvalidDataException("请填写服务根地址，去掉末尾的 /chat/completions 或 /models。");
  }
  public void Select(StudioSettings next,string trust){
   int index=next.Providers.FindIndex(p=>p.Id==Id);
   if(index<0)next.Providers.Add(this);else next.Providers[index]=this;
   next.ActiveProfile=Id; next.Upstream=Address;next.TimeoutSeconds=WaitSeconds;next.TrustedLanHttpOrigin=trust;
   StudioLibrary.Validate(next);
  }
  // A key is bound to one Windows user, profile and complete base URL.
  byte[] Entropy(){return Encoding.UTF8.GetBytes("WorldApart.Profile.1\n"+Id+"\n"+Address);}
  public void SetKey(string key){
   if(String.IsNullOrEmpty(key)){Cipher="";return;}
   if(key.Length>4096||key.Any(c=>c<'!'||c>'~'))throw new InvalidDataException("请只填写密钥本身，不含空格和 Bearer 前缀。");
   byte[] bytes=Encoding.UTF8.GetBytes(key);
   try{Cipher=Convert.ToBase64String(ProtectedData.Protect(bytes,Entropy(),DataProtectionScope.CurrentUser));ForwardGameKey=false;}
   finally{Array.Clear(bytes,0,bytes.Length);}
  }
  public string Authorization(string gameHeader){
   if(String.IsNullOrEmpty(Cipher))return ForwardGameKey?gameHeader:null;
   try{
    byte[] b=ProtectedData.Unprotect(Convert.FromBase64String(Cipher),Entropy(),DataProtectionScope.CurrentUser);
    try{return "Bearer "+Encoding.UTF8.GetString(b);}finally{Array.Clear(b,0,b.Length);}
   }catch(Exception){throw new InvalidDataException("当前用户无法读取这个方案的密钥，请重新填写或清除。");}
  }
  public bool Apply(Dictionary<string,object> request,bool maintenance,List<string> notes){
   var changes=new List<string>();
   if(Model.Length>0){request["model"]=Model;changes.Add("model");}
   if(!maintenance){
    if(Temperature.HasValue){request["temperature"]=Temperature.Value;changes.Add("temperature");}
    if(TopP.HasValue){request["top_p"]=TopP.Value;changes.Add("top_p");}
    if(MaxTokens.HasValue){
     string field=request.ContainsKey("max_completion_tokens")?"max_completion_tokens":"max_tokens";
     if(field=="max_completion_tokens")request.Remove("max_tokens");
     request[field]=MaxTokens.Value;changes.Add(field);
    }
   }
   if(changes.Count>0)notes.Add("供应商 · "+Name+"  已指定 "+String.Join("、",changes));
   return changes.Count>0;
  }
  sealed class EmptyReplyException:Exception{
   public EmptyReplyException(string message):base(message){}
  }
  public List<string> Probe(int port,string trust,bool chat,CancellationToken cancellation=default(CancellationToken)){
   Check(port);
   Uri baseUri=ProxyServer.ValidateUpstream(Address,port,trust);
   if(chat&&Model.Length==0)throw new InvalidDataException("发送测试消息前请先指定模型。");
   var url=new Uri(baseUri.AbsoluteUri.TrimEnd('/')+(chat?"/chat/completions":"/models"));
   var req=LocalHttp.Create(url,chat?WaitSeconds*1000:10000);
   var auth=Authorization(null);if(auth!=null)req.Headers["Authorization"]=auth;
   string body=null;
   if(chat){
    var sample=Json.Obj(Json.Write(new{messages=new[]{new{role="user",content="Reply with OK."}},stream=false}));
    Apply(sample,false,new List<string>());body=Json.Write(sample);
   }
   try{
    Dictionary<string,object> obj;
    using(cancellation.Register(req.Abort)){
     cancellation.ThrowIfCancellationRequested();obj=LocalHttp.Exchange(req,body,1024*1024);
    }
    object value;
    if(chat){
     if(!obj.TryGetValue("choices",out value)||value is string||value==null)throw new InvalidDataException();
     var choice=Json.Dict(Json.List(value).First());
     if(!choice.ContainsKey("message")||!(choice["message"] is Dictionary<string,object>))throw new InvalidDataException();
     if(String.IsNullOrWhiteSpace(PromptTrace.ContentText(Json.Dict(choice["message"])))){
      object finish;choice.TryGetValue("finish_reason",out finish);
      throw new EmptyReplyException((finish as string)=="length"?
       "输出上限已用尽，未收到正文。请提高输出上限，或检查模型的思考设置。":"服务已响应，但没有返回可显示的正文。");
     }
     return new List<string>{Model};
    }
    if(!obj.TryGetValue("data",out value)||value==null||value is string)throw new InvalidDataException();
    return Json.List(value).Select(Json.Dict).Where(m=>m.ContainsKey("id")&&m["id"] is string)
      .Select(m=>(string)m["id"]).Where(id=>id.Length>0&&id.Length<=256&&!id.Any(Char.IsControl)).Distinct().Take(2000).ToList();
   }catch(EmptyReplyException e){throw new InvalidDataException(e.Message);}
   catch(WebException e){
    using(var resp=e.Response as HttpWebResponse){
     if(resp!=null)throw new InvalidDataException("服务返回 HTTP "+(int)resp.StatusCode+"，请核对地址、密钥及模型。");
     throw new InvalidDataException("连接失败或超时，请确认服务已启动并检查地址。");
    }
   }catch(Exception){throw new InvalidDataException("服务返回了不兼容的 "+(chat?"对话":"模型列表")+" 数据，请检查接口路径。");}
  }
 }
 internal static class LocalHttp {
  public static HttpWebRequest Create(Uri target,int timeout){
   var req=(HttpWebRequest)WebRequest.Create(target);
   req.AllowAutoRedirect=false;req.Proxy=null;req.KeepAlive=false;req.Timeout=timeout;req.ReadWriteTimeout=timeout;
   req.Accept="application/json";req.ContentType="application/json";return req;
  }
  public static Dictionary<string,object> Exchange(HttpWebRequest req,string body,int limit){
   using(var timer=new Timer(delegate{try{req.Abort();}catch{}},null,req.Timeout,Timeout.Infinite)){
    if(body!=null){
     byte[] bytes=Encoding.UTF8.GetBytes(body);req.Method="POST";req.ContentLength=bytes.Length;
     using(var stream=req.GetRequestStream())stream.Write(bytes,0,bytes.Length);
    }
    using(var res=(HttpWebResponse)req.GetResponse()){
     if((int)res.StatusCode<200||(int)res.StatusCode>=300||res.ContentLength>limit)throw new InvalidDataException();
     using(var source=res.GetResponseStream())using(var ms=new MemoryStream()){
      var buffer=new byte[8192];int n;
      while((n=source.Read(buffer,0,buffer.Length))>0){if(ms.Length+n>limit)throw new InvalidDataException();ms.Write(buffer,0,n);}
      return Json.Obj(new UTF8Encoding(false,true).GetString(ms.ToArray()));
     }
    }
   }
  }
 }
}
