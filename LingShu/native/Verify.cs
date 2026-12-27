using System;
using System.IO;
using System.Threading.Tasks;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Speech.Synthesis;
using System.Text;
using Microsoft.Web.WebView2.Core;
namespace WorldApartAI {
 internal sealed partial class Studio {
  internal string TestWaitSync(){
   if(!isolated||!store.IsEnabled())throw new InvalidOperationException();
   Action<int,bool> expect=(seconds,enabled)=>{
    store.Reload();
    if(store.Seconds!=seconds||store.IsEnabled()!=enabled)
     throw new Exception("Unexpected game timeout "+store.Seconds+" / "+store.IsEnabled());
    if(ActiveWait!=models.Data.TimeoutSeconds)throw new Exception("Proxy timeout mismatch");
   };
   var profile=ModelProfile.Active(models.Data);
   var files=Directory.GetFiles(store.PathFor("tables")).Where(f=>!f.Contains("tbconstants")).ToArray();
   var unchanged=files.Select(Store.FileHash).ToArray();
   var registry=prefs.Read();
   expect(profile.WaitSeconds,true);
   var alternate=new ModelProfile{Name="隔离方案",WaitSeconds=432};
   Func<int,object> save=seconds=>{
    alternate.WaitSeconds=seconds;
    return UpdateModel("save",Json.Obj(Json.Write(new {profile=alternate,port=18181})));
   };
   Action<string> select=id=>UpdateModel("select",Json.Obj(Json.Write(new {id})));
   save(432);expect(432,true);
   string backup=store.LastBackup;
   save(432);
   if(store.LastBackup!=backup)throw new Exception("Unnecessary write");
   select(profile.Id);expect(profile.WaitSeconds,true);
   select(alternate.Id);expect(432,true);
   simulatedRunning=true;
   save(520);save(621);expect(432,true);
   if(!Deferred||SyncActiveWait(true)!=null)throw new Exception("Did not defer");
   simulatedRunning=false;
   SyncActiveWait(true);expect(621,true);
   if(Deferred||!unchanged.SequenceEqual(files.Select(Store.FileHash))||!registry.SequenceEqual(prefs.Read()))
    throw new Exception("Unrelated files or enable state changed");
   simulatedRunning=true;
   save(415);
   simulatedRunning=false;
   File.AppendAllText(store.PathFor("tables/tbconstants.patch.json")," ");
   var conflict=Json.Write(SyncActiveWait(true));
   if(!conflict.Contains("未同步")||Deferred)throw new Exception("Conflict not reported");
   expect(621,true);
   Game("apply",Json.Obj("{\"changes\":[],\"seconds\":42}"),null);
   expect(415,true);
   var installed=gameRoot;
   gameRoot=Path.Combine(home,"empty-directory");
   if(Located)throw new Exception("Invalid directory recognized");
   Game("disable",Json.Obj("{}"),null);
   bool rejected=false;
   try{Game("apply",Json.Obj("{\"changes\":[]}"),null);}catch(InvalidDataException){rejected=true;}
   if(!rejected||store.IsEnabled())throw new Exception("Wrote without a game directory");
   // A metadata-less install must support the same flows as the real game.
   gameRoot=Path.Combine(home,"unlisted-build");
   Directory.CreateDirectory(Path.Combine(gameRoot,"WorldApart_Data"));
   File.WriteAllBytes(Path.Combine(gameRoot,"WorldApart.exe"),new byte[0]);
   select(profile.Id);expect(415,false);
   if(Deferred)throw new Exception("Disabled patch queued");
   Game("apply",Json.Obj("{\"changes\":[]}"),null);
   expect(profile.WaitSeconds,true);
   select(alternate.Id);expect(415,true);
   select(profile.Id);expect(profile.WaitSeconds,true);
   gameRoot=installed;
   return "wait sync OK · active, switch, no-op, deferred, conflict, disabled, re-enable, no metadata";
  }
  internal async Task<string> TestTools(){
   if(!isolated)throw new InvalidOperationException();
   int count=Voices().Length;
   if(count>0){
    using(var audio=new MemoryStream()){
     speaker.SetOutputToWaveStream(audio);
     speaker.SelectVoice(Voices()[0]);
     speaker.Speak("客官请进");
     speaker.SetOutputToNull();
     if(audio.Length<200)throw new Exception("voice");
    }
   }
   var server=new TcpListener(IPAddress.Loopback,0);
   server.Start();
   try{
    int port=((IPEndPoint)server.LocalEndpoint).Port;
    var receiver=Task.Run<string>(()=>{
     using(var client=server.AcceptTcpClient())
     using(var stream=client.GetStream()){
      client.ReceiveTimeout=5000;
      string header="";
      while(!header.EndsWith("\r\n\r\n")&&header.Length<16384){
       int b=stream.ReadByte();if(b<0)throw new EndOfStreamException();
       header+=(char)b;
      }
      if(!header.StartsWith("POST /lingshu/v1/reply "))throw new InvalidDataException();
      int n=Int32.Parse(header.Split('\n').First(l=>l.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase)).Split(':')[1]);
      var bytes=new BinaryReader(stream).ReadBytes(n);
      byte[] response=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 11\r\nConnection: close\r\n\r\n{\"ok\":true}");
      stream.Write(response,0,response.Length);
      return Encoding.UTF8.GetString(bytes);
     }
    });
    await Speak(new System.Collections.Generic.Dictionary<string,object>{
     {"voice","external"},{"name","甲"},{"text","一杯茶。"},{"port",port},{"memory","不应发送"}
    });
    var message=Json.Obj(await receiver);
    var payload=Json.Dict(message["payload"]);
    if(message.Count!=3||payload.Count!=2||Text(payload,"name")!="甲"||Text(payload,"text")!="一杯茶。")throw new Exception("voice event");
   }finally{server.Stop();}
   var rule=EditorPlugin.Read(Json.Write(new {Api=1,Id="check.tea",Name="茶",Keyword="茶",SystemText="茶香",Hooks=new[]{"before-send"}}),18181);
   rule.Enabled=true;
   var settings=new StudioSettings();settings.Plugins.Add(rule);
   var preview=PromptTrace.Build(Json.Write(new {messages=new[]{new{role="user",content="喝茶"}}}),settings,true);
   if(!preview.After.Contains("茶香"))throw new Exception("plugin");
   return "voices="+count+", external reply and rule OK";
  }
 }
 sealed partial class Desktop {
  async Task WaitFor(string expr,int tries=160){
   for(int i=0;i<tries;i++){
    if(await view.ExecuteScriptAsync("!!("+expr+")")=="true")return;
    await Task.Delay(100);
   }
   throw new Exception(expr+" / "+await view.ExecuteScriptAsync("document.body.innerText.slice(0,400)"));
  }
  async Task Verify(){
   await WaitFor("document.querySelector('.hero')");
   await WaitFor("document.querySelector('.intro h1').textContent==='苏倾盏' && document.querySelector('.heroArt').naturalHeight>500 && document.querySelectorAll('.thumbs img').length===4");
   await WaitFor("!document.querySelector('.navbar').innerText.includes('LM Studio')");
   await WaitFor("Array.from(document.querySelectorAll('.thumbs button.selected, .thumbs button[title]')).filter(b=>b.querySelector('img')?.naturalWidth>0).map(b=>b.title).join(',')==='苏倾盏,陆浩元,李清月,谢长风'");
   await view.ExecuteScriptAsync("Array.from(document.querySelectorAll('nav button')).find(b=>b.textContent==='游戏联动').click()");
   await WaitFor("document.querySelector('.game pre')?.innerText.includes('127.0.0.1:') && !document.querySelector('.game').innerText.includes('LM Studio') && !document.querySelector('.game input')");
   await view.ExecuteScriptAsync("document.querySelector('nav button').click()");
   await WaitFor("document.querySelector('.heroArt')?.naturalHeight>500");
   var log=new System.Text.StringBuilder();
   log.AppendLine("Game artwork / header / proxy panel OK");
   if(art!=null){
    var lib=Json.Obj(Encoding.UTF8.GetString(art.Read("library.json")));
    var figures=Json.Dict(lib["figures"]).Count;
    var openings=Json.Dict(lib["intros"]).Count;
    if(!art.hasArt||figures<4||openings==0)throw new Exception("Installed artwork or openings missing");
    log.AppendLine("Installed assets OK · "+figures+" figures, "+openings+" openings");
   }
   Func<string,string,Task<object>> run=(op,data)=>studio.Call(op,Json.Obj(data),Guid.NewGuid().ToString(),this);
   var npcs=Json.List(Json.Obj(Json.Write(new{items=await run("catalog","{}")}))["items"]);
   log.AppendLine("NPC "+npcs.Count);
   var templates=Json.List(Json.Obj(Json.Write(new{items=await run("fields","{\"id\":-2,\"lang\":\"zh-Hans\"}")}))["items"]);
   if(templates.Count==0)throw new Exception("Game templates missing");
   log.AppendLine("Templates "+templates.Count);
   string npc=Studio.Text(Json.Dict(npcs.First()),"Id");
   var values=Json.List(Json.Obj(Json.Write(new{items=await run("fields","{\"id\":"+npc+",\"lang\":\"zh-Hans\"}")}))["items"]);
   var row=values.Select(Json.Dict).First(f=>Studio.Text(f,"name")=="propPlot");
   string key=Studio.Text(row,"key");
   var change=new {key,before=Studio.Text(row,"value"),value="隔离验证"};
   log.AppendLine(Json.Write(await run("apply",Json.Write(new {changes=new[]{change},seconds=302}))));
   log.AppendLine(studio.TestWaitSync());
   if(!Json.Write(await run("fields","{\"id\":"+npc+",\"lang\":\"zh-Hans\"}")).Contains("隔离验证"))throw new Exception("patch");
   log.AppendLine(Json.Write(await run("disable","{}")));
   await Task.Delay(900);
   using(var stream=File.Create("verify-home.png"))await view.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,stream);
   await view.ExecuteScriptAsync("document.querySelector('.hero .primary').click()");
   await WaitFor("document.querySelector('.editor')");
   await Task.Delay(700);
   using(var stream=File.Create("verify-editor.png"))await view.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,stream);
   var cover=art!=null?art.Read("figures/100000_idle.png"):File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"web","figures","100000_idle.png"));
   string dataV2=Json.Write(new {spec="chara_card_v2",data=new {name="试作",description="旅人",personality="安静",first_mes="你好"}});
   if(Tavern.Card(Tavern.Parse(Tavern.Embed(cover,dataV2))).Name!="试作")throw new Exception("card");
   var entries=new[]{new LoreEntry{Name="河望镇",Keywords="客栈",Content="客栈老板娘"}};
   if(Tavern.Book(Json.Obj(Tavern.ExportBook(entries))).Entries.Single().Content!="客栈老板娘")throw new Exception("lore");
   log.AppendLine("PNG / lore OK");
   log.AppendLine(await studio.TestTools());
   string testModel=Environment.GetEnvironmentVariable("LINGSHU_TEST_MODEL");
   if(!String.IsNullOrEmpty(testModel)){
    var p=new ModelProfile{Name="本地试聊验证",Model=testModel,WaitSeconds=120,MaxTokens=1536};
    string testPort=Environment.GetEnvironmentVariable("LINGSHU_TEST_PORT");
    if(!String.IsNullOrEmpty(testPort)){
     int port;
     if(!Int32.TryParse(testPort,out port)||port<1024||port>65535)throw new ArgumentException("LINGSHU_TEST_PORT");
     p.Address="http://127.0.0.1:"+port+"/v1";
    }
    string args=Json.Write(new {profile=p,port=18181});
    await run("save",args);
    log.AppendLine(Json.Write(await run("probe",args)));
    view.Reload();await WaitFor("document.querySelector('.hero')");
    await view.ExecuteScriptAsync("document.querySelector('.hero .primary').click()");
    await WaitFor("document.querySelector('.compose textarea')");
    await view.ExecuteScriptAsync("(()=>{const t=document.querySelector('.compose textarea');Object.getOwnPropertyDescriptor(HTMLTextAreaElement.prototype,'value').set.call(t,'老板娘，河望镇上最近有什么新鲜事？');t.dispatchEvent(new Event('input',{bubbles:true}))})()");
    await WaitFor("document.querySelector('.compose button:enabled')");
    await view.ExecuteScriptAsync("document.querySelector('.compose button').click()");
    await WaitFor("document.querySelector('.message:not(.me) .msgActions, .log .error')",1260);
    if(await view.ExecuteScriptAsync("!!document.querySelector('.log .error')")=="true")throw new Exception(await view.ExecuteScriptAsync("document.querySelector('.log .error').innerText"));
    log.AppendLine(await view.ExecuteScriptAsync("document.querySelector('.message:last-child .bubble').innerText"));
    await Task.Delay(500);
    using(var stream=File.Create("verify-chat.png"))await view.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,stream);
    await view.ExecuteScriptAsync("document.querySelector('.editor .back').click()");
    await WaitFor("document.querySelector('.newRole')");
    await view.ExecuteScriptAsync("document.querySelector('.newRole').click()");
    await WaitFor("document.querySelector('dialog form .outline')");
    await view.ExecuteScriptAsync("document.querySelector('dialog form .outline').click()");
    await WaitFor("document.querySelector('dialog textarea')");
    await view.ExecuteScriptAsync("(()=>{const t=document.querySelector('dialog textarea');Object.getOwnPropertyDescriptor(HTMLTextAreaElement.prototype,'value').set.call(t,'擅长酿酒的山中女隐士，曾经做过御医。请取名并写出每项设定，每项不超过40字。');t.dispatchEvent(new Event('input',{bubbles:true}))})()");
    await WaitFor("document.querySelector('dialog .outline:enabled')");
    await view.ExecuteScriptAsync("document.querySelector('dialog .outline').click()");
    await WaitFor("document.querySelector('dialog .diff, dialog .error')",1260);
    if(await view.ExecuteScriptAsync("!!document.querySelector('dialog .error')")=="true")throw new Exception(await view.ExecuteScriptAsync("document.querySelector('dialog').innerText.slice(0,400)"));
    log.AppendLine("AI "+await view.ExecuteScriptAsync("document.querySelectorAll('dialog .diff').length"));
    using(var stream=File.Create("verify-proposal.png"))await view.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,stream);
    await view.ExecuteScriptAsync("document.querySelector('dialog .sticky button').click()");
    await WaitFor("document.querySelector('.writing textarea')?.value");
    log.AppendLine(await view.ExecuteScriptAsync("document.querySelector('.paintingName h1').innerText"));
   }
   File.WriteAllText("verify-ok.txt",log.ToString());
  }
 }
}
