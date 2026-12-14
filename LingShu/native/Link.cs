using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Windows.Forms;
using System.Diagnostics;
using System.Collections.Generic;
using System.Reflection;

namespace WorldApartAI {
 using Map=Dictionary<string,object>;
 internal sealed partial class Studio {
  readonly IPrefs prefs;
  string gameRoot="";
  Catalog catalog;
  Store store;
  string GameVersion(){
   if(isolated)return "隔离测试";
   string path=Path.Combine(gameRoot,"WorldApart_Data","il2cpp_data","Metadata","global-metadata.dat");
   if(!File.Exists(path)||!File.Exists(Path.Combine(gameRoot,"WorldApart.exe")))return "";
   return catalog.MatchVersion(Store.FileHash(path))??"";
  }
  void LocateGame(){
   if(isolated){gameRoot=Environment.GetEnvironmentVariable("LINGSHU_TEST_GAME")??"";return;}
   string file=Path.Combine(home,"game.txt");
   if(File.Exists(file))gameRoot=File.ReadAllText(file);
   if(String.IsNullOrWhiteSpace(gameRoot)||!File.Exists(Path.Combine(gameRoot,"WorldApart.exe"))){
    if(File.Exists(Path.Combine(Environment.CurrentDirectory,"WorldApart.exe"))){
     gameRoot=Environment.CurrentDirectory;return;
    }
    for(var dir=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);dir!=null;dir=dir.Parent){
     if(File.Exists(Path.Combine(dir.FullName,"WorldApart.exe"))){gameRoot=dir.FullName;return;}
     if(dir.Name.Equals("steamapps",StringComparison.OrdinalIgnoreCase)){
      var game=Path.Combine(dir.FullName,"common","A1");
      if(File.Exists(Path.Combine(game,"WorldApart.exe"))){gameRoot=game;return;}
     }
    }
    var old=Path.Combine(Old,"settings.json");
    try{if(File.Exists(old))gameRoot=Text(Json.Obj(File.ReadAllText(old)),"gameRoot");}catch{}
   }
  }
  internal WorkshopArt OpenArt(){
   if(Assembly.GetExecutingAssembly().GetManifestResourceInfo("WorkshopIndex")==null)return null;
   LoadCatalog();
   string metadata=Path.Combine(gameRoot,"WorldApart_Data","il2cpp_data","Metadata","global-metadata.dat");
   bool match=!String.IsNullOrWhiteSpace(gameRoot)&&File.Exists(metadata)&&
    File.Exists(Path.Combine(gameRoot,"WorldApart.exe"))&&catalog.MatchVersion(Store.FileHash(metadata))!=null;
   return WorkshopArt.Load(catalog,match?gameRoot:"");
  }
  bool Running(){
   if(isolated)return simulatedRunning;
   var ps=Process.GetProcessesByName("WorldApart");
   foreach(var p in ps)p.Dispose();
   return ps.Length!=0;
  }
  object Status(){
   return new {version=GameVersion(),root=gameRoot,enabled=store.IsEnabled(),running=Running(),
    waitSynced=store.HasWaitPatch&&store.Seconds==ActiveWait,backup=store.LastBackup};
  }
  string ModPath {
   get{return isolated?Path.Combine(home,Store.ModId):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
      "AppData","LocalLow","Nuverse","WorldApart","Mods",Store.ModId);}
  }
  void LoadCatalog(){
   if(catalog==null){
    using(var input=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Catalog")))
     catalog=Json.Read<Catalog>(input.ReadToEnd());
   }
  }
  void ReadStore(){
   LoadCatalog();
   if(store==null)store=new Store(ModPath,catalog,prefs);
   else store.Reload();
  }
  object Game(string type,Map a,IWin32Window owner){
   LoadCatalog();
   if(type=="catalog")return catalog.Npcs.Select(n=>new {n.Id,n.Name,n.Title,n.SearchNames,n.Portrait,n.BackgroundOnly}).ToArray();
   if(store==null||type=="fields"||type=="status"||type=="locate")ReadStore();
   if(type=="locate"){
    using(var dlg=new OpenFileDialog{Filter="不问凡尘|WorldApart.exe",Title="定位游戏主程序"}){
     if(dlg.ShowDialog(owner)==DialogResult.OK){
      gameRoot=Path.GetDirectoryName(dlg.FileName);
      if(GameVersion()!="")File.WriteAllText(Path.Combine(home,"game.txt"),gameRoot);
     }
    }
    return Status();
   }
   if(type=="status")return Status();
   if(type=="fields"){
    var id=Convert.ToInt32(a["id"]);
    var lang=Text(a,"lang");
    var list=store.Fields.Values.Where(f=>f.NpcId==id&&(f.Language==lang||f.Language=="value"))
     .Select(f=>new {key=f.Key,name=f.TemplateKey??f.Field,title=f.Title,value=store.Value(f.Key,false),original=f.Original,hint=store.VariableHint(f.Key)}).ToList();
    if(id>=0&&!catalog.Npcs.First(n=>n.Id==id).BackgroundOnly)
     list.Insert(0,new {key=Store.NpcKey(id,"speakStyle",lang),name="speakStyle",title="说话风格",value=store.Style(id,lang,false),original=store.Style(id,lang,true),hint=""});
    return list;
   }
   if(type=="apply"||type=="disable"){
    if(GameVersion()=="")throw new InvalidDataException("请先在游戏联动中定位支持的游戏版本。");
    if(type=="disable"){store.Disable(Running());ClearDeferred();return Status();}
    if(models.LoadError!=null)throw new InvalidDataException(models.LoadError);
    var values=new List<PresetValue>();
    foreach(var row in Json.List(a["changes"]).Select(Json.Dict)){
     var key=Text(row,"key");
     string current;
     if(store.Fields.ContainsKey(key))current=store.Value(key,false);
     else{
      var parts=key.Split('/');
      if(parts.Length!=4||parts[2]!="speakStyle")throw new InvalidDataException("无此字段。");
      current=store.Style(int.Parse(parts[1]),parts[3],false);
     }
     if(current!=Text(row,"before"))throw new InvalidDataException("游戏补丁已有新改动，请重新预览。");
     values.Add(new PresetValue{Key=key,Value=Text(row,"value")});
    }
    if(values.Count==0&&store.IsEnabled()&&store.HasWaitPatch){
     store.SyncWait(ActiveWait,Running());
     ClearDeferred();
     return Status();
    }
    var preset=new EditorPreset{Format="WorldApart.AI.Editor.Preset",Version=1,MetadataHash=catalog.MetadataHash,
     TimeoutSeconds=ActiveWait,Values=values};
    try{store.ImportPreset(preset);store.Save(Running());}
    catch{store.Reload();throw;}
    ClearDeferred();
    return Status();
   }
   throw new InvalidOperationException("未知操作");
  }

  object ExchangeFile(string type,Map a,IWin32Window owner){
   string kind=Text(a,"kind");
   bool png=kind=="png";
   if(type=="open"){
    using(var dlg=new OpenFileDialog{Filter="人物卡和世界书|*.json;*.png"}){
     if(dlg.ShowDialog(owner)!=DialogResult.OK)return null;
     var root=Tavern.Document(dlg.FileName);
     if(kind=="book")return Tavern.Book(root);
     var card=Tavern.Card(root);
     var data=Text(root,"spec")==""?root:Json.Dict(root["data"]);
     string art="";
     if(Path.GetExtension(dlg.FileName).ToLowerInvariant()==".png"){
      var bytes=File.ReadAllBytes(dlg.FileName);
      if(bytes.Length<=8*1024*1024)art="data:image/png;base64,"+Convert.ToBase64String(bytes);
     }
     var book=new BookDraft();
     if(card.Book!=null&&card.Book.ContainsKey("entries")&&Json.Write(card.Book["entries"])!="[]")
      book=Tavern.Book(card.Book);
     return new {name=card.Name,background=Text(data,"description"),scenario=Text(data,"scenario"),style=card.Style,
      greeting=Text(data,"first_mes"),example=card.Example,art,book,system=Text(data,"system_prompt"),notes=Text(data,"post_history_instructions"),quote=Text(data,"creator_notes"),title=data.ContainsKey("tags")&&data["tags"] is System.Collections.IList?Convert.ToString(Json.List(data["tags"]).FirstOrDefault()):""};
    }
   }
   string filename=String.Concat(Text(a,"name").Where(ch=>!Path.GetInvalidFileNameChars().Contains(ch))).Trim();
   using(var dlg=new SaveFileDialog{Filter=png?"PNG 角色卡|*.png":"JSON|*.json",FileName=filename+(png?".png":".json")}){
    if(dlg.ShowDialog(owner)!=DialogResult.OK)return false;
    var json=kind=="book"?Tavern.ExportBook(Json.Read<List<LoreEntry>>(Json.Write(a["entries"]))):Json.Write(a["data"]);
    byte[] output=png?Tavern.Embed(Convert.FromBase64String(Text(a,"png")),json):new UTF8Encoding(false).GetBytes(json);
    if(output.Length>24*1024*1024||json.Length>6000000)throw new InvalidDataException("角色卡太大，请缩减图片或设定。");
    File.WriteAllBytes(dlg.FileName,output);
    return true;
   }
  }
 }
}
