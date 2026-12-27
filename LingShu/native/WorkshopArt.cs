using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace WorldApartAI {
 // The companion holds thumbnails only. Read figures and dialogue from the current installation.
 internal sealed class WorkshopArt {
  readonly Dictionary<string,GameSprite> sprites=new Dictionary<string,GameSprite>();
  Dictionary<string,string> LoadFigures(GameAssets assets,Catalog catalog,Dictionary<string,string> avatars){
   // Keep the old numeric URLs for saved works. New icons have stable names,
   // independent of the order of the game's NPC table.
   var missing=catalog.Npcs.Select(n=>n.Portrait).Where(p=>!String.IsNullOrEmpty(p)&&!avatars.ContainsKey(p));
   foreach(var pair in GameSprite.Load(assets,missing)){
    var filename="game-"+Path.GetFileName(pair.Key);
    avatars[pair.Key]=filename;
    sprites["portraits/"+filename]=pair.Value;
   }
   var wanted=avatars.Select(a=>new {thumb=a.Value,asset="assets/res/gui/atlas/avg/"+Path.GetFileNameWithoutExtension(a.Key)+"_idle.png"}).ToArray();
   var figures=GameSprite.Load(assets,wanted.Select(a=>a.asset));
   var result=new Dictionary<string,string>();
   foreach(var item in wanted){
    GameSprite figure;
    if(!figures.TryGetValue(item.asset,out figure))continue;
    string file=Path.GetFileName(item.asset);
    result[item.thumb]=file;
    sprites["figures/"+file]=figure;
   }
   return result;
  }
  internal sealed class Index {
   public string classicHash {get;set;}
   public int portraitOffset {get;set;}
   public int portraitLength {get;set;}
  }
  readonly byte[] library;
  readonly Dictionary<string,byte[]> heads=new Dictionary<string,byte[]>();
  public readonly bool hasArt;

  public static WorkshopArt Load(Catalog catalog,GameAssets assets,Dictionary<string,Dictionary<string,string>> intros){
   using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("WorkshopIndex")){
    if(input==null)return null; // Developer build with a locally generated web library.
    using(var reader=new StreamReader(input))
     return new WorkshopArt(Json.Read<Index>(reader.ReadToEnd()),catalog,assets,intros);
   }
  }

  WorkshopArt(Index meta,Catalog catalog,GameAssets assets,Dictionary<string,Dictionary<string,string>> intros){
   string classic=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"WorldApart.AI.Editor.exe");
   if(!File.Exists(classic)||Store.FileHash(classic)!=meta.classicHash)
    throw new InvalidDataException("缺少配套的经典版文件。请完整解压，或在 Steam 中重新下载工坊项目。");
   // Read only the embedded thumbnail archive. Never execute the companion.
   byte[] archive;
   using(var r=new BinaryReader(File.OpenRead(classic))){
    r.BaseStream.Position=meta.portraitOffset;
    archive=r.ReadBytes(meta.portraitLength);
   }
   Dictionary<string,string> avatars;
   using(var zip=new ZipArchive(new MemoryStream(archive),ZipArchiveMode.Read)){
    using(var r=new StreamReader(zip.GetEntry("index.json").Open()))
     avatars=Json.Read<Dictionary<string,string>>(r.ReadToEnd());
    foreach(var file in avatars.Values.Distinct()){
     var entry=zip.GetEntry(file);
     using(var r=new BinaryReader(entry.Open()))heads[file]=r.ReadBytes((int)entry.Length);
    }
   }
   var available=LoadFigures(assets,catalog,avatars);
   hasArt=available.Count>0;
   var featured=new[]{100000,190012,190102,110031};
   var people=catalog.Npcs.Where(n=>!n.BackgroundOnly&&avatars.ContainsKey(n.Portrait))
    .OrderBy(n=>{int i=Array.IndexOf(featured,n.Id);return i<0?featured.Length:i;}).Take(4).Select(n=>{
    Dictionary<string,string> lines;
    string greeting;
    if(!intros.TryGetValue(n.Id.ToString(),out lines)||!lines.TryGetValue("zh-Hans",out greeting))greeting="";
    return new {npc=n.Id,name=n.Name,title=n.Title,portrait="./portraits/"+avatars[n.Portrait],
     background=GameTables.Chinese(n.Fields["propPlot"]),style=GameTables.Chinese(n.Style),greeting};
   }).ToArray();
   library=Encoding.UTF8.GetBytes(Json.Write(new {people,avatars,intros,
      figures=available,localArt=hasArt,localOpenings=intros.Count>0}));
  }

  internal byte[] Read(string path){
   if(path=="library.json")return library;
   byte[] png;
   if(path.StartsWith("portraits/")&&heads.TryGetValue(path.Substring(10),out png))return png;
   GameSprite image;
   if(sprites.TryGetValue(path,out image))return image.Png();
   throw new FileNotFoundException();
  }

  internal void Serve(CoreWebView2 web,CoreWebView2Environment env,string origin){
   // Virtual-host folder mappings bypass WebResourceRequested. Serve the app from
   // the same HTTPS origin as local previews so existing IndexedDB works survive.
   var dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"web");
   var files=new Dictionary<string,string>{
    {"index.html","text/html; charset=utf-8"},{"landscape.png","image/png"}
   };
   var types=new Dictionary<string,string>{{".js","text/javascript"},{".css","text/css"},{".woff2","font/woff2"}};
   foreach(string name in Directory.GetFiles(Path.Combine(dir,"assets"))){
    string type;
    if(types.TryGetValue(Path.GetExtension(name),out type))files.Add("assets/"+Path.GetFileName(name),type);
   }
   web.AddWebResourceRequestedFilter(origin+"*",CoreWebView2WebResourceContext.All);
   web.WebResourceRequested+=async (sender,e)=>{
    var deferral=e.GetDeferral();
    try{
     var uri=e.Request.Uri;
     if(!uri.StartsWith(origin,StringComparison.Ordinal))throw new FileNotFoundException();
     string path=uri.Substring(origin.Length);
     string type;
     bool bundled=files.TryGetValue(path,out type);
     if(!bundled)type=path=="library.json"?"application/json; charset=utf-8":"image/png";
     var bytes=await Task.Run(()=>bundled?File.ReadAllBytes(Path.Combine(dir,path)):Read(path));
     e.Response=env.CreateWebResourceResponse(new MemoryStream(bytes),200,"OK","Content-Type: "+type+"\r\nCache-Control: no-store");
    }catch(Exception){
     e.Response=env.CreateWebResourceResponse(null,404,"Not Found","Cache-Control: no-store");
    }finally{deferral.Complete();}
   };
  }
 }
}
