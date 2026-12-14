using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace WorldApartAI {
 // The Workshop archive contains an offset index, never loose game pictures or a copied dialogue table.
 // Only files matching the supported build are read. No player-supplied file is loaded as code.
 internal sealed class WorkshopArt {
  internal sealed class Package {
   public string file {get;set;}
   public string digest {get;set;}
   public int offset {get;set;}
   public int length {get;set;}
   public int[] sizes {get;set;}
   public int lastSize {get;set;}
   const int Block=131072;
   string path;
   int[] starts;

   public bool Open(string root){
    path=Path.Combine(root,file);
    if(!File.Exists(path)||new FileInfo(path).Length!=length||Store.FileHash(path)!=digest)return false;
    starts=new int[sizes.Length];
    int pos=offset;
    for(int i=0;i<sizes.Length;i++){starts[i]=pos;pos+=sizes[i];}
    return pos==length;
   }
   // UnityFS in this build uses independent raw LZ4 blocks.
   static int Len(byte[] input,ref int pos,int count){
    if(count==15){
     int extra;
     do{extra=input[pos++];count+=extra;}while(extra==255);
    }
    return count;
   }
   static void Unpack(byte[] data,byte[] dest,int size){
    int src=0,outPos=0;
    while(src<data.Length){
     int tag=data[src++];
     int plain=Len(data,ref src,tag>>4);
     if(plain>size-outPos||plain>data.Length-src)throw new InvalidDataException();
     Buffer.BlockCopy(data,src,dest,outPos,plain);
     src+=plain;outPos+=plain;
     if(src==data.Length)break;
     int distance=data[src]|(data[src+1]<<8);src+=2;
     int length=Len(data,ref src,tag&15)+4;
     if(distance<1||distance>outPos||length>size-outPos)throw new InvalidDataException();
     // A match can overlap its destination, so copy only bytes that already exist.
     while(length>0){
      int take=Math.Min(distance,length);
      Buffer.BlockCopy(dest,outPos-distance,dest,outPos,take);
      outPos+=take;length-=take;distance+=take;
     }
    }
    if(outPos!=size)throw new InvalidDataException();
   }
   public byte[] Read(int start,int count){
    var output=new byte[count];
    var block=new byte[Block];
    using(var r=new BinaryReader(File.OpenRead(path))){
     int i=start/Block,skip=start%Block,cursor=0;
     r.BaseStream.Position=starts[i];
     while(cursor<count){
      int size=i==sizes.Length-1?lastSize:Block;
      Unpack(r.ReadBytes(sizes[i]),block,size);
      int take=Math.Min(count-cursor,size-skip);
      if(take<=0)throw new InvalidDataException();
      Buffer.BlockCopy(block,skip,output,cursor,take);
      cursor+=take;skip=0;i++;
     }
    }
    return output;
   }
  }

  internal sealed class Index {
   public string classicHash {get;set;}
   public int portraitOffset {get;set;}
   public int portraitLength {get;set;}
   public Package images {get;set;}
   public Package table {get;set;}
   public int scriptOffset {get;set;}
   public int scriptLength {get;set;}
   public Dictionary<string,int[]> rects {get;set;}
   public Dictionary<string,string> figures {get;set;}
  }
  internal sealed class Row {
   public int id {get;set;}
   public List<Dictionary<string,string>> greetings {get;set;}
  }
  readonly Index index;
  readonly byte[] library;
  readonly Dictionary<string,byte[]> heads=new Dictionary<string,byte[]>();
  public readonly bool hasArt;

  public static WorkshopArt Load(Catalog catalog,string game){
   using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("WorkshopIndex")){
    if(input==null)return null; // Developer build with a locally generated web library.
    using(var reader=new StreamReader(input))
     return new WorkshopArt(Json.Read<Index>(reader.ReadToEnd()),catalog,game);
   }
  }

  WorkshopArt(Index meta,Catalog catalog,string game){
   index=meta;
   string classic=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"WorldApart.AI.Editor.exe");
   if(!File.Exists(classic)||Store.FileHash(classic)!=meta.classicHash)
    throw new InvalidDataException("缺少配套的经典版文件。请完整解压，或在 Steam 中重新下载工坊项目。");
   // Read only the original thumbnail archive from the already distributed classic companion.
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
   string dir=Path.Combine(game,"WorldApart_Data","StreamingAssets","yoo","DefaultPackage");
   var intros=new Dictionary<string,Dictionary<string,string>>();
   hasArt=game.Length!=0&&meta.images.Open(dir)&&meta.table.Open(dir);
   if(hasArt){
    var ids=new HashSet<int>(catalog.Npcs.Select(n=>n.Id));
    var json=Encoding.UTF8.GetString(meta.table.Read(meta.scriptOffset,meta.scriptLength)).TrimStart('\ufeff');
    foreach(var row in Json.Read<Row[]>(json)){
     if(ids.Contains(row.id)&&row.greetings!=null&&row.greetings.Count!=0)
      intros[row.id.ToString()]=row.greetings[0];
    }
   }
   var people=new[]{100000,190012,190102,110031}.Select(id=>{
    var n=catalog.Npcs.First(v=>v.Id==id);
    Dictionary<string,string> lines;
    string greeting;
    if(!intros.TryGetValue(id.ToString(),out lines)||!lines.TryGetValue("zh-Hans",out greeting))greeting="";
    return new {npc=id,name=n.Name,title=n.Title,portrait="./portraits/"+avatars[n.Portrait],
     background=n.Fields["propPlot"]["zh-Hans"],style=n.Style["zh-Hans"],greeting};
   }).ToArray();
   library=Encoding.UTF8.GetBytes(Json.Write(new {people,avatars,intros,
      figures=hasArt?meta.figures:new Dictionary<string,string>(), localArt=hasArt}));
  }

  // Decode just the requested BC3 rectangle. Unity stores rows from the bottom up.
  static byte[] Png(byte[] data,int[] rect){
   int x0=rect[1],y0=rect[2],x1=rect[3],y1=rect[4],w=x1-x0,h=y1-y0;
   if(w<=0||h<=0||x0<0||y0<0||x1>1920||y1>1080)throw new InvalidDataException();
   var pixels=new byte[w*h*4];
   var alpha=new byte[8];var colors=new byte[12];
   for(int y=y0&~3;y<y1;y+=4)for(int x=x0&~3;x<x1;x+=4){
    int p=(y/4*480+x/4)*16;
    alpha[0]=data[p];alpha[1]=data[p+1];
    int div=alpha[0]>alpha[1]?7:5;
    alpha[6]=0;alpha[7]=255;
    for(int t=1;t<div;t++)alpha[t+1]=(byte)(((div-t)*alpha[0]+t*alpha[1])/div);
    ulong a=BitConverter.ToUInt64(data,p)>>16;
    uint c=BitConverter.ToUInt32(data,p+12);
    for(int t=0;t<2;t++){
     int rgb=BitConverter.ToUInt16(data,p+8+t*2);
     int b=rgb&31,g=(rgb>>5)&63,r=rgb>>11;
     colors[t*3]=(byte)((b<<3)|(b>>2));
     colors[t*3+1]=(byte)((g<<2)|(g>>4));
     colors[t*3+2]=(byte)((r<<3)|(r>>2));
    }
    for(int j=0;j<3;j++){
     colors[6+j]=(byte)((colors[j]*2+colors[3+j])/3);
     colors[9+j]=(byte)((colors[j]+colors[3+j]*2)/3);
    }
    for(int dy=0;dy<4;dy++)for(int dx=0;dx<4;dx++,a>>=3,c>>=2){
     if(x+dx<x0||x+dx>=x1||y+dy<y0||y+dy>=y1)continue;
     int target=((y1-y-dy-1)*w+x+dx-x0)*4;
     int color=(int)(c&3)*3;
     pixels[target]=colors[color];pixels[target+1]=colors[color+1];
     pixels[target+2]=colors[color+2];pixels[target+3]=alpha[a&7];
    }
   }
   using(var bmp=new Bitmap(w,h,PixelFormat.Format32bppArgb))
   using(var stream=new MemoryStream()){
    var buf=bmp.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);
    try{Marshal.Copy(pixels,0,buf.Scan0,pixels.Length);}finally{bmp.UnlockBits(buf);}
    bmp.Save(stream,ImageFormat.Png);
    return stream.ToArray();
   }
  }

  internal byte[] Read(string path){
   if(path=="library.json")return library;
   byte[] png;
   if(path.StartsWith("portraits/")&&heads.TryGetValue(path.Substring(10),out png))return png;
   int[] rect;
   if(hasArt&&path.StartsWith("figures/")&&index.rects.TryGetValue(path.Substring(8),out rect))
    return Png(index.images.Read(rect[0],2073600),rect);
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
