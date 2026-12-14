using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Speech.Synthesis;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Collections.Generic;

namespace WorldApartAI {
 using Map=Dictionary<string,object>;
 internal sealed partial class Studio {
  SpeechSynthesizer speaker;
  string[] Voices(){
   try{
    if(speaker==null)speaker=new SpeechSynthesizer();
    return speaker.GetInstalledVoices().Where(v=>v.Enabled)
     .OrderByDescending(v=>v.VoiceInfo.Culture.TwoLetterISOLanguageName=="zh")
     .Select(v=>v.VoiceInfo.Name).ToArray();
   }catch{return new string[0];}
  }
  async Task<object> Speak(Map a){
   if(speaker!=null)speaker.SpeakAsyncCancelAll();
   string text=Text(a,"text");
   if(String.IsNullOrWhiteSpace(text))return null;
   if(Text(a,"voice")=="external"){
    int port=Convert.ToInt32(a["port"]);
    if(port<1024||port>65535||port==models.Data.Port)throw new InvalidDataException("请填写独立的本机服务端口。");
    string json=Json.Write(new {api=1,hook="after-reply",payload=new {name=Text(a,"name"),text}});
    return await Task.Run<object>(()=>{
     try{
      var req=LocalHttp.Create(new Uri("http://127.0.0.1:"+port+"/lingshu/v1/reply"),4500);
      var result=LocalHttp.Exchange(req,json,16384);
      if(Text(result,"ok")!="True")throw new InvalidDataException();
      return true;
     }catch(WebException ex){
      if(ex.Response!=null)ex.Response.Close();
      throw new InvalidOperationException("本机联动服务未响应，请检查端口。");
     }catch{throw new InvalidDataException("联动服务需要返回 JSON 确认。");}
    });
   }
   if(!Voices().Contains(Text(a,"voice")))throw new InvalidDataException("请重新选择朗读声音。");
   speaker.SelectVoice(Text(a,"voice"));
   speaker.SpeakAsync(text);
   return true;
  }
  async Task<object> Plugin(string op,Map a,IWin32Window owner){
   var next=Json.Read<StudioSettings>(Json.Write(models.Data));
   if(op=="pluginImport"){
    using(var dlg=new OpenFileDialog{Filter="灵枢插件清单|*.json"}){
     if(dlg.ShowDialog(owner)!=DialogResult.OK)return Profiles();
     if(new FileInfo(dlg.FileName).Length>131072)throw new InvalidDataException("清单文件过大。");
     var plugin=EditorPlugin.Read(File.ReadAllText(dlg.FileName),next.Port);
     next.Plugins.RemoveAll(v=>v.Id==plugin.Id);
     next.Plugins.Add(plugin);
    }
   }else{
    var plugin=next.Plugins.Single(v=>v.Id==Text(a,"id"));
    if(op=="pluginEdit")return await Task.Run<object>(()=>plugin.Edit(Text(a,"text")));
    if(op=="pluginToggle")plugin.Enabled=!plugin.Enabled;
    else if(op=="pluginRemove")next.Plugins.Remove(plugin);
    else throw new InvalidOperationException();
   }
   models.Save(next);
   if(proxy.Running)proxy.Configure(next);
   return Profiles();
  }
 }
}
