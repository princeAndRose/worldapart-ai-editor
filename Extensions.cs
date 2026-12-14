using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace WorldApartAI {
 // Data only. Installing a manifest never executes code or contacts a service.
 public sealed class EditorPlugin {
  public int Api=1;
  public string Id,Name,Description="",Version="1.0",Endpoint="",Keyword="",SystemText="";
  public string[] Hooks;
  public bool Enabled;
  public override string ToString(){return (Enabled?"已启用   ":"已停用   ")+Name;}
  public static EditorPlugin Read(string json,int port){
   if(json.Length>32768)throw new InvalidDataException("插件清单过大。");
   var obj=Json.Obj(json);
   if(obj==null||!obj.ContainsKey("Api")||obj.Keys.Except(new[]{"Api","Id","Name","Description","Version","Endpoint","Hooks","Keyword","SystemText","Enabled"}).Any())
    throw new InvalidDataException("清单应声明 Api 版本 1，且只包含插件接口定义的字段。");
   var plugin=Json.Read<EditorPlugin>(json);
   plugin.Enabled=false;plugin.Check(port);return plugin;
  }
  public void Check(int port){
   if(Api!=1||!Regex.IsMatch(Id??"",@"\A[a-z0-9][a-z0-9._-]{1,63}\z")||String.IsNullOrWhiteSpace(Name)||
      Name.Length>45||Name.Any(Char.IsControl)||Description==null||Description.Length>500||Version==null||Version.Length>30||
      Endpoint==null||Keyword==null||Keyword.Length>128||SystemText==null||SystemText.Length>3000||
      Hooks==null||Hooks.Length<1||Hooks.Length>2||Hooks.Distinct().Count()!=Hooks.Length||
      Hooks.Any(h=>h!="before-send"&&h!="edit-text"))
    throw new InvalidDataException("插件格式无效。请核对接口版本、标识、名称与能力。");
   if(Endpoint==""){
    if(Hooks.Length!=1||Hooks[0]!="before-send"||String.IsNullOrWhiteSpace(SystemText))
     throw new InvalidDataException("规则插件需要 before-send 和非空的 SystemText。");
   }else{
    Uri uri;
    if(!Regex.IsMatch(Endpoint,@"\Ahttp://127\.0\.0\.1:[1-9][0-9]{3,4}/worldapart/v1\z")||
       !Uri.TryCreate(Endpoint,UriKind.Absolute,out uri)||uri.Port<1024||uri.Port==port||
       SystemText!=""||Keyword!="")throw new InvalidDataException("服务插件必须使用独立的本机端口和 /worldapart/v1 路径，不能同时定义静态规则。");
   }
  }
  public static void Validate(StudioSettings cfg){
   var all=cfg.Plugins;
   if(all==null||all.Count>32||all.Any(p=>p==null)||all.Select(p=>p.Id).Distinct().Count()!=all.Count||
       all.Count(p=>p.Enabled&&p.Endpoint!=""&&p.Hooks.Contains("before-send"))>3)
    throw new InvalidDataException("插件 ID 必须唯一，最多安装 32 个插件，同时启用的请求服务最多 3 个。");
   foreach(var p in all)p.Check(cfg.Port);
  }
  public string Permissions(){
   if(Endpoint=="")return "本地规则，不调用外部服务。\n触发条件  "+(Keyword==""?"所有普通对话":"最后一条玩家消息包含 “"+Keyword+"”")+"\n追加的系统消息\n"+SystemText;
   return "服务地址  "+Endpoint+"\n"+
    (Hooks.Contains("before-send")?"每次普通对话将向此进程提供消息角色和正文，包含私人对话与命中的世界书。插件可追加系统消息。\n":"")+
    (Hooks.Contains("edit-text")?"在编辑器中主动调用时，提交当前编辑字段的文字。应用替换前可预览。\n":"")+
    "请仅启用可信服务。编辑器不会启动程序或向插件发送请求头和密钥。";
  }
  string Invoke(string hook,object payload,string resultKey,int max){
   try{
    var req=LocalHttp.Create(new Uri(Endpoint),hook=="edit-text"?8000:1500);
    string json=Json.Write(new{api=1,id=Id,hook=hook,payload=payload});
    if(Encoding.UTF8.GetByteCount(json)>2097152)throw new InvalidDataException();
    var data=LocalHttp.Exchange(req,json,131072);
    object raw;if(data==null||data.Count!=1||!data.TryGetValue(resultKey,out raw)||!(raw is string)||((string)raw).Length>max)
     throw new InvalidDataException();
    return (string)raw;
   }catch(WebException e){if(e.Response!=null)e.Response.Dispose();throw new InvalidDataException("插件服务没有正常响应，请检查进程与端口。");}
   catch(Exception){throw new InvalidDataException("插件返回内容无效或超出长度限制。");}
  }
  public string Edit(string value){
   if(!Enabled||!Hooks.Contains("edit-text")||Endpoint=="")throw new InvalidOperationException("请先启用支持文字编辑的插件。");
   return Invoke("edit-text",new{text=value},"text",24000);
  }
  public static bool Process(StudioSettings cfg,List<object> messages,string user,PromptTrace trace,bool live){
   bool changed=false;int size=0;
   foreach(var plugin in cfg.Plugins.Where(p=>p.Enabled&&p.Hooks.Contains("before-send"))){
    string prefix="插件 · "+plugin.Name+"  ";
    if(plugin.Endpoint!=""&&!live){trace.Decisions.Add(prefix+"本地试匹配不调用服务");continue;}
    try{
     string text=plugin.SystemText;
     if(plugin.Endpoint!=""){
      var input=messages.Select(Json.Dict).Select(m=>new{role=Convert.ToString(m["role"]),content=PromptTrace.ContentText(m)}).ToArray();
      text=plugin.Invoke("before-send",new{messages=input},"system",3000);
     }else if(plugin.Keyword.Length>0&&user.IndexOf(plugin.Keyword,StringComparison.OrdinalIgnoreCase)<0)text="";
     if(String.IsNullOrWhiteSpace(text)){trace.Decisions.Add(prefix+"未追加");continue;}
     if(size+text.Length>6000){trace.Decisions.Add(prefix+"超过插件总预算");continue;}
     size+=text.Length;int pos=messages.Count;
     while(pos>0&&new[]{"user","tool"}.Contains(Convert.ToString(Json.Dict(messages[pos-1])["role"])))pos--;
     messages.Insert(pos,new Dictionary<string,object>{{"role","system"},{"content",text}});
     trace.AddedCharacters+=text.Length;trace.Injected+=(trace.Injected.Length==0?"":"\n\n")+text;
     trace.Decisions.Add(prefix+"已追加 "+text.Length+" 字符");changed=true;
    }catch(Exception){trace.Decisions.Add(prefix+"调用失败，已跳过");}
   }
   return changed;
  }
 }
}
