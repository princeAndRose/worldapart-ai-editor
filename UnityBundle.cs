using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;

namespace WorldApartAI {
 // Resolve logical paths in the installed YooAsset manifest. Bundle names change
 // even when the assets we use are unchanged.
 internal sealed class GameAssets {
  readonly Dictionary<string,string> files=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);

  public static GameAssets Open(string game){
   if(!GameInstall.Found(game))return null;
   var dir=Path.Combine(game,"WorldApart_Data","StreamingAssets","yoo","DefaultPackage");
   try{
    string manifest=Path.Combine(dir,"DefaultPackage_1.0.json");
    if(!File.Exists(manifest))manifest=Directory.GetFiles(dir,"DefaultPackage_*.json").OrderByDescending(File.GetLastWriteTimeUtc).First();
    if(new FileInfo(manifest).Length>64*1024*1024)return null;
    var reader=Json.Serializer();
    reader.MaxJsonLength=64*1024*1024;
    var config=Json.Dict(reader.DeserializeObject(File.ReadAllText(manifest)));
    var bundles=Json.List(config["BundleList"]);
    var assets=new GameAssets();
    foreach(var item in Json.List(config["AssetList"]).Select(Json.Dict)){
     var path=Convert.ToString(item["AssetPath"]);
     if(!path.StartsWith("assets/luban/data/",StringComparison.OrdinalIgnoreCase)&&
        !path.StartsWith("assets/res/gui/atlas/avg/",StringComparison.OrdinalIgnoreCase)&&
        !path.StartsWith("assets/res/gui/atlas/headportrait/",StringComparison.OrdinalIgnoreCase))continue;
     var id=Convert.ToInt32(item["BundleID"]);
     if(id<0||id>=bundles.Count)continue;
     var name=Convert.ToString(Json.Dict(bundles[id])["FileHash"]);
     if(name.Length>0&&name.Length<=128&&name.All(Uri.IsHexDigit))assets.files[path]=Path.Combine(dir,name+".bundle");
    }
    return assets;
   }catch(Exception e){System.Diagnostics.Trace.WriteLine(e);return null;}
  }

  public string Resolve(string asset){
   string path;
   return files.TryGetValue(asset,out path)?path:null;
  }
 }

 // A read-only subset of UnityFS and Unity's serialized object directory.
 // Read only the index and requested objects. A texture stream can exceed 2 GB.
 internal sealed class UnityBundle {
  const int MB=1024*1024;
  const int TextAsset=49, AssetBundle=142;
  internal sealed class Entry { public int type,size; public long start; }
  sealed class Block { public int packed,size,codec; public long start; }
  sealed class Node { public long start,length; }
  readonly string path;
  readonly Block[] blocks;
  readonly long[] offsets;
  readonly Dictionary<string,Node> nodes=new Dictionary<string,Node>();
  readonly Dictionary<long,Entry> objects=new Dictionary<long,Entry>();
  readonly Dictionary<string,List<long>> paths=new Dictionary<string,List<long>>(StringComparer.OrdinalIgnoreCase);
  Node main;
  byte[] cached;

  static void Require(bool valid){
   if(!valid)throw new InvalidDataException("无法读取游戏资源结构。");
  }
  static int Big32(BinaryReader r){return IPAddress.NetworkToHostOrder(r.ReadInt32());}
  static long Big64(BinaryReader r){return IPAddress.NetworkToHostOrder(r.ReadInt64());}
  static string CString(BinaryReader r){
   var bytes=new List<byte>();
   byte b;
   while((b=r.ReadByte())!=0){Require(bytes.Count<1024);bytes.Add(b);}
   return Encoding.UTF8.GetString(bytes.ToArray());
  }
  static byte[] Bytes(BinaryReader r,int n){
   Require(n>=0&&n<=64*MB&&n<=r.BaseStream.Length-r.BaseStream.Position);
   var data=r.ReadBytes(n);
   Require(data.Length==n);
   return data;
  }
  static long Aligned(long n,int size){return (n+size-1)&~(size-1L);}
  internal static void Skip(BinaryReader r,int bytes){
   Require(bytes>=0&&bytes<=r.BaseStream.Length-r.BaseStream.Position);
   r.BaseStream.Position+=bytes;
  }
  internal static void SkipArray(BinaryReader r,int width){
   int count=r.ReadInt32();
   Skip(r,checked(count*width));
   r.BaseStream.Position=Aligned(r.BaseStream.Position,4);
  }
  internal static string Name(BinaryReader r){
   int n=r.ReadInt32();
   Require(n>=0&&n<=2048);
   var text=Encoding.UTF8.GetString(Bytes(r,n));
   r.BaseStream.Position=Aligned(r.BaseStream.Position,4);
   return text;
  }

  public UnityBundle(string file,bool cacheObjects){
   path=file;
   using(var r=new BinaryReader(File.OpenRead(path))){
    var stream=r.BaseStream;
    int origin=Encoding.ASCII.GetString(Bytes(r,8))=="A1BNDLHP"?24:0;
    stream.Position=origin;
    Require(CString(r)=="UnityFS"&&Big32(r)==8);
    CString(r);CString(r);
    Require(Big64(r)==stream.Length-origin);
    int packed=Big32(r),plain=Big32(r),flags=Big32(r);
    Require(plain>0&&plain<=16*MB&&(flags&0x80)==0);
    stream.Position=origin+Aligned(stream.Position-origin,16);
    var index=Decode(Bytes(r,packed),plain,flags&63);
    long cursor=stream.Position;
    if((flags&0x200)!=0)cursor=origin+Aligned(cursor-origin,16);
    using(var info=new BinaryReader(new MemoryStream(index))){
     Skip(info,16);
     int count=Big32(info);
     Require(count>0&&count<=Math.Min(200000,plain/10));
     blocks=new Block[count];
     offsets=new long[count+1];
     for(int i=0;i<count;i++){
      var block=new Block{start=cursor,size=Big32(info),packed=Big32(info),codec=IPAddress.NetworkToHostOrder(info.ReadInt16())&63};
      Require(block.size>0&&block.size<=16*MB&&block.packed>0&&block.packed<=16*MB);
      blocks[i]=block;
      cursor+=block.packed;
      offsets[i+1]=offsets[i]+block.size;
     }
     Require(cursor<=stream.Length);
     int entries=Big32(info);
     Require(entries>0&&entries<=4096);
     for(int i=0;i<entries;i++){
      var node=new Node{start=Big64(info),length=Big64(info)};
      var nodeFlags=Big32(info);
      var name=CString(info);
      Require(node.start>=0&&node.length>0&&node.length<=offsets[count]-node.start);
      nodes.Add(name,node);
      if((nodeFlags&4)!=0||i==0)main=node;
     }
    }
   }
   if(cacheObjects&&main.length<=48*MB)cached=Read(main.start,(int)main.length);
   ReadDirectory();
  }

  public byte[] Read(long start,int count){
   Require(start>=0&&count>0&&count<=64*MB&&start<=offsets[blocks.Length]-count);
   var output=new byte[count];
   int i=Array.BinarySearch(offsets,start);
   if(i<0)i=~i-1;
   using(var r=new BinaryReader(File.OpenRead(path))){
    r.BaseStream.Position=blocks[i].start;
    for(int cursor=0;cursor<count;i++){
     var b=blocks[i];
     var decoded=Decode(Bytes(r,b.packed),b.size,b.codec);
     int skip=(int)(start+cursor-offsets[i]);
     int take=Math.Min(count-cursor,b.size-skip);
     Buffer.BlockCopy(decoded,skip,output,cursor,take);
     cursor+=take;
    }
   }
   return output;
  }

  public long StreamOffset(string resource,long offset,int size){
   var node=nodes[Path.GetFileName(resource)];
   Require(offset>=0&&size>0&&offset<=node.length-size);
   return node.start+offset;
  }
  BinaryReader Slice(long start,int size){
   Require(start>=0&&size>0&&size<=main.length-start);
   return new BinaryReader(cached==null?new MemoryStream(Read(main.start+start,size)):
    new MemoryStream(cached,(int)start,size,false));
  }
  public void ReleaseCache(){cached=null;}

  void ReadDirectory(){
   long data;
   using(var header=Slice(0,48)){
    Skip(header,8);
    Require(Big32(header)==22);
    Skip(header,4);
    Require(header.ReadByte()==0);
    Skip(header,15);
    data=Big64(header);
    Require(data>=48&&data<=16*MB&&data<=main.length);
   }
   using(var r=Slice(0,(int)data)){
    Skip(r,48);
    CString(r); // Unity version is descriptive. Follow the file layout instead.
    Skip(r,4);
    bool hasTree=r.ReadBoolean();
    int types=r.ReadInt32();
    Require(types>0&&types<4096);
    var ids=new int[types];
    for(int i=0;i<types;i++){
     ids[i]=r.ReadInt32();
     Skip(r,3+(ids[i]==114?16:0)+16);
     if(!hasTree)continue;
     int nodes=r.ReadInt32(),strings=r.ReadInt32();
     Skip(r,checked(nodes*32));
     Skip(r,strings);
     Skip(r,checked(r.ReadInt32()*4));
    }
    int count=r.ReadInt32();
    Require(count>0&&count<=data/24);
    for(int i=0;i<count;i++){
     r.BaseStream.Position=Aligned(r.BaseStream.Position,4);
     long id=r.ReadInt64();
     var entry=new Entry{start=checked(data+r.ReadInt64()),size=r.ReadInt32(),type=ids[r.ReadInt32()]};
     Require(entry.start>=data&&entry.size>=0&&entry.size<=main.length-entry.start);
     objects.Add(id,entry);
    }
   }
   // Multiple TextAssets can share a short name (.bytes and .json).
   // Resolve the actual container path, never the first matching name.
   using(var r=Open(objects.Values.First(x=>x.type==AssetBundle))){
    Name(r);
    SkipArray(r,12);
    int count=r.ReadInt32();
    Require(count>0&&count<=r.BaseStream.Length/24);
    for(int i=0;i<count;i++){
     var name=Name(r);
     Skip(r,8);
     int file=r.ReadInt32();
     long id=r.ReadInt64();
     if(file!=0||!objects.ContainsKey(id))continue;
     List<long> values;
     if(!paths.TryGetValue(name,out values))paths[name]=values=new List<long>();
     values.Add(id);
    }
   }
  }
  BinaryReader Open(Entry entry){return Slice(entry.start,entry.size);}
  public BinaryReader Open(string asset,int type){
   return Open(paths[asset].Select(id=>objects[id]).First(x=>x.type==type));
  }
  public BinaryReader Open(long id,int type){
   var entry=objects[id];
   Require(entry.type==type);
   return Open(entry);
  }
  public string Text(string asset){
   using(var r=Open(asset,TextAsset)){
    Name(r);
    return Encoding.UTF8.GetString(Bytes(r,r.ReadInt32())).TrimStart('\ufeff');
   }
  }

  static int Len(byte[] input,ref int pos,int count){
   if(count==15){
    int extra;
    do{Require(pos<input.Length);extra=input[pos++];count=checked(count+extra);}while(extra==255);
   }
   return count;
  }
  static byte[] Decode(byte[] data,int size,int codec){
   if(codec==0){Require(data.Length==size);return data;}
   Require(codec==2||codec==3);
   var dest=new byte[size];
   int src=0,outPos=0;
   while(src<data.Length){
    int tag=data[src++];
    int plain=Len(data,ref src,tag>>4);
    if(plain>size-outPos||plain>data.Length-src)throw new InvalidDataException();
    Buffer.BlockCopy(data,src,dest,outPos,plain);
    src+=plain;outPos+=plain;
    if(src==data.Length)break;
    Require(src+2<=data.Length);
    int distance=data[src]|(data[src+1]<<8);src+=2;
    int length=checked(Len(data,ref src,tag&15)+4);
    if(distance<1||distance>outPos||length>size-outPos)throw new InvalidDataException();
    // A match can overlap its destination, so copy only bytes that already exist.
    while(length>0){
     int take=Math.Min(distance,length);
     Buffer.BlockCopy(dest,outPos-distance,dest,outPos,take);
     outPos+=take;length-=take;distance+=take;
    }
   }
   Require(outPos==size);
   return dest;
  }
 }
}
