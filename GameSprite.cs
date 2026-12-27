using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace WorldApartAI {
 internal sealed class GameSprite {
  UnityBundle source;
  long start;
  int width,height,size;
  int[] rect;

  public static Dictionary<string,GameSprite> Load(GameAssets assets,IEnumerable<string> paths){
   var result=new Dictionary<string,GameSprite>(StringComparer.OrdinalIgnoreCase);
   if(assets==null)return result;
   foreach(var group in paths.Where(p=>!String.IsNullOrEmpty(p)).Distinct().GroupBy(assets.Resolve)){
    if(group.Key==null)continue;
    UnityBundle bundle;
    try{bundle=new UnityBundle(group.Key,true);}
    catch(Exception e){System.Diagnostics.Trace.WriteLine(e);continue;}
    foreach(var asset in group){
     try{
      var image=Read(bundle,asset);
      if(image!=null)result[asset]=image;
     }catch(Exception e){System.Diagnostics.Trace.WriteLine(e);}
    }
    bundle.ReleaseCache();
   }
   return result;
  }
  // Unity 2022 SpriteRenderData. Follow the texture pointer and variable
  // geometry arrays. There is no cross-build byte offset or cropping table.
  static GameSprite Read(UnityBundle bundle,string asset){
   using(var s=bundle.Open(asset,213)){
    var name=UnityBundle.Name(s);
    UnityBundle.Skip(s,84); // rect through renderDataKey
    if(s.ReadInt32()!=0)return null; // atlas tags
    UnityBundle.Skip(s,12);
    if(s.ReadInt32()!=0)return null;
    long texture=s.ReadInt64();
    UnityBundle.Skip(s,12);
    if(s.ReadInt32()!=0)return null; // secondary textures
    UnityBundle.SkipArray(s,48); // submeshes
    UnityBundle.SkipArray(s,1); // index buffer
    UnityBundle.Skip(s,4); // vertex count
    UnityBundle.SkipArray(s,4); // vertex channels
    UnityBundle.SkipArray(s,1); // vertex data
    UnityBundle.SkipArray(s,64); // bind poses
    double x=s.ReadSingle(),y=s.ReadSingle(),w=s.ReadSingle(),h=s.ReadSingle();
    UnityBundle.Skip(s,16);
    if((s.ReadInt32()&1)!=0||!(x>=0&&y>=0&&w>0&&h>0&&x+w<=4096.5&&y+h<=4096.5))return null;
    using(var t=bundle.Open(texture,28)){
     if(UnityBundle.Name(t)!=name)return null;
     UnityBundle.Skip(t,8);
     int width=t.ReadInt32(),height=t.ReadInt32();
     if(width<=0||height<=0||width>4096||height>4096||width%4!=0||height%4!=0)return null;
     UnityBundle.Skip(t,8);
     if(t.ReadInt32()!=12)return null; // DXT5 / BC3
     UnityBundle.Skip(t,68);
     long offset=t.ReadInt64();
     int size=t.ReadInt32();
     if(size!=width*height)return null;
     long start=bundle.StreamOffset(UnityBundle.Name(t),offset,size);
     var rect=new[]{(int)Math.Round(x),(int)Math.Round(y),(int)Math.Round(x+w),(int)Math.Round(y+h)};
     if(rect[2]>width||rect[3]>height||rect[2]<=rect[0]||rect[3]<=rect[1])return null;
     return new GameSprite{source=bundle,start=start,rect=rect,width=width,height=height,size=size};
    }
   }
  }

  // Decode just the requested BC3 rectangle. Unity stores rows from the bottom up.
  public byte[] Png(){
   var data=source.Read(start,size);
   int x0=rect[0],y0=rect[1],x1=rect[2],y1=rect[3],w=x1-x0,h=y1-y0;
   if(w<=0||h<=0||x0<0||y0<0||x1>width||y1>height)throw new InvalidDataException();
   var pixels=new byte[w*h*4];
   var alpha=new byte[8];var colors=new byte[12];
   for(int y=y0&~3;y<y1;y+=4)for(int x=x0&~3;x<x1;x+=4){
    int p=(y/4*(width/4)+x/4)*16;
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

 }
}
