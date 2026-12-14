using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Dict=System.Collections.Generic.Dictionary<string,object>;

namespace WorldApartAI {
 public sealed class CardDraft {
  public string Name,Background,Style,Example;
  public Dict Book;
  public List<string> Ignored=new List<string>();
  public EditorPreset Map(Store store,Npc npc,string lang,bool background,bool personality,bool examples){
   var fields=new List<PresetValue>();
   Func<string,string> resolve=value=>Regex.Replace(value,@"\{\{char\}\}",m=>npc.Name,RegexOptions.IgnoreCase);
   if(background&&Background.Length>0)
    fields.Add(new PresetValue{Key=Store.NpcKey(npc.Id,"propPlot",lang),Value=resolve(Background)});
   string style=String.Join("\n\n",new[]{personality?Style:"",examples?Example:""}.Where(s=>s.Length>0));
   if(!npc.BackgroundOnly&&style.Length>0)
    fields.Add(new PresetValue{Key=Store.NpcKey(npc.Id,"speakStyle",lang),Value=resolve(style)});
   return new EditorPreset{Format="WorldApart.AI.Editor.Preset",Version=1,MetadataHash=store.Catalog.MetadataHash,TimeoutSeconds=store.Seconds,Values=fields};
  }
 }
 public sealed class BookDraft {
  public List<LoreEntry> Entries=new List<LoreEntry>();
  public List<string> Notices=new List<string>();
 }
 public static class Tavern {
  const int JsonLimit=6*1024*1024;
  static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
  static object Get(Dict d,string k){object v;return d!=null&&d.TryGetValue(k,out v)?v:null;}
  static string Str(Dict d,string k){object v=Get(d,k);if(v==null)return "";if(!(v is string))throw new InvalidDataException("字段 "+k+" 应为文字。");return (string)v;}
  static bool Flag(Dict d,string k,bool fallback=false){object v=Get(d,k);if(v==null)return fallback;if(!(v is bool))throw new InvalidDataException("字段 "+k+" 应为布尔值。");return (bool)v;}
  static int Num(Dict d,string k,int fallback){var v=Get(d,k);int n;if(v==null)return fallback;if(!Int32.TryParse(Convert.ToString(v),out n))throw new InvalidDataException("字段 "+k+" 应为整数。");return n;}
  static List<object> ArrayOf(object v){
   if(v==null)return new List<object>();
   if(v is string||!(v is System.Collections.IList))throw new InvalidDataException("条目或关键词列表格式不正确。");
   return Json.List(v);
  }
  public static Dict Document(string path){
   if(new FileInfo(path).Length>24*1024*1024)throw new InvalidDataException("文件超过 24 MiB。");
   return Parse(File.ReadAllBytes(path));
  }
  public static Dict Parse(byte[] data){
   string text=data.Length>8&&data[0]==137?FromPng(data):Utf8.GetString(data);
   if(text.Length>JsonLimit)throw new InvalidDataException("JSON 超过 6 M 字符。");
   try{var root=Json.Obj(text.TrimStart('\uFEFF'));if(root==null)throw new InvalidDataException();return root;}
   catch(Exception){throw new InvalidDataException("请使用有效的 UTF-8 JSON 或带角色数据的 PNG。");}
  }
  public static CardDraft Card(Dict root){
   string spec=Str(root,"spec");
   if(spec!=""&&spec!="chara_card_v2"&&spec!="chara_card_v3")throw new InvalidDataException("仅支持 V1、V2 和 V3 角色卡。");
   Dict d=spec==""?root:Get(root,"data") as Dict;
   if(d==null||String.IsNullOrWhiteSpace(Str(d,"name"))||!new[]{"description","personality","scenario","mes_example"}.Any(d.ContainsKey))
    throw new InvalidDataException("缺少角色名或角色卡正文。");
   var result=new CardDraft{Name=Str(d,"name"),Style=Str(d,"personality"),Example=Str(d,"mes_example"),
    Background=String.Join("\n\n",new[]{Str(d,"description"),Str(d,"scenario")}.Where(s=>!String.IsNullOrWhiteSpace(s))),
    Book=Get(d,"character_book") as Dict};
   foreach(var pair in d){
    if(new[]{"name","description","scenario","personality","mes_example","character_book"}.Contains(pair.Key)||pair.Value==null)continue;
    string value=Json.Write(pair.Value);if(value!="\"\""&&value!="[]"&&value!="{}")result.Ignored.Add(pair.Key);
   }
   return result;
  }
  public static string ExportCard(Store store,Npc npc,string lang){
   return Json.Write(new{spec="chara_card_v2",spec_version="2.0",data=new{
    name=npc.Name,description=store.Value(Store.NpcKey(npc.Id,"propPlot",lang),false),
    personality=npc.BackgroundOnly?"":store.Style(npc.Id,lang,false),scenario="",first_mes="",mes_example="",
    creator_notes="",system_prompt="",post_history_instructions="",alternate_greetings=new string[0],
    tags=new string[0],creator="",character_version="1.0",extensions=new Dict()}});
  }
  static string Keys(object value,ref bool unsupported){
   List<string> keys=new List<string>();
   foreach(object raw in ArrayOf(value)){
    string key=raw as string;if(key==null)throw new InvalidDataException("关键词必须是字符串。");
    if(Regex.IsMatch(key,@"^/.+/[a-z]*$")||key.IndexOfAny(new[]{',','，','\r','\n'})>=0)unsupported=true;
    keys.Add(key);
   }
   return String.Join("\n",keys);
  }
  static bool CharacterRestriction(object filter){
   if(filter==null)return false;
   var obj=filter as Dict;
   return obj==null||ArrayOf(Get(obj,"names")).Count>0||ArrayOf(Get(obj,"tags")).Count>0;
  }
  static bool Delayed(object delay){
   if(delay==null)return false;
   if(delay is bool)return (bool)delay;
   return Convert.ToString(delay)!="0";
  }
  public static BookDraft Book(Dict root){
   if(!root.ContainsKey("entries")){
    var data=Get(root,"data") as Dict;
    root=(Get(root,"character_book")??Get(data,"character_book")) as Dict;
   }
   if(root==null||Get(root,"entries")==null)throw new InvalidDataException("没有找到世界书条目。");
   var result=new BookDraft();object raw=root["entries"];var map=raw as Dict;
   var rows=map==null?ArrayOf(raw):map.Values.ToList();
   if(rows.Count==0||rows.Count>300)throw new InvalidDataException("请选择含有 1–300 个条目的世界书。");
   int i=0;
   foreach(object obj in rows){
    i++;var d=obj as Dict;
    if(d==null||!d.ContainsKey("content"))throw new InvalidDataException("第 "+i+" 条缺少正文。");
    bool embedded=d.ContainsKey("keys")&&!d.ContainsKey("key");
    var ext=embedded?(Get(d,"extensions") as Dict??new Dict()):d;
    var own=Get(d,"worldApart") as Dict;
    var e=new LoreEntry();bool unsupported=Flag(d,"use_regex")||Flag(d,"useRegex");
    e.Name=Str(d,"comment");if(String.IsNullOrWhiteSpace(e.Name))e.Name=Str(d,"name");
    if(String.IsNullOrWhiteSpace(e.Name))e.Name="世界书条目 "+i;
    if(e.Name.Length>80){result.Notices.Add("第 "+i+" 条标题截为 80 字符。");e.Name=e.Name.Substring(0,80);}
    e.Content=Str(d,"content");e.Always=Flag(d,"constant");e.Enabled=embedded?Flag(d,"enabled",true):!Flag(d,"disable");
    e.Keywords=Keys(Get(d,embedded?"keys":"key"),ref unsupported);
    if(Flag(d,"selective",true))e.Secondary=Keys(Get(d,embedded?"secondary_keys":"keysecondary"),ref unsupported);
    e.Logic=Num(ext,"selectiveLogic",0);e.Priority=Num(d,embedded?"insertion_order":"order",100);
    e.CaseSensitive=Flag(ext,embedded?"case_sensitive":"caseSensitive")||Flag(d,"case_sensitive");
    e.Scope=Str(own,"scope")=="recent-users"?"recent-users":"last-user";
    e.MatchAll=Flag(own,"matchAll");e.SystemMatch=Str(own,"systemMatch");
    if(Flag(own,"suspended"))e.Enabled=false;
    if((Flag(ext,"useProbability",true)&&Num(ext,"probability",100)!=100)||Str(ext,"group")!=""||
       Num(ext,"delay",0)>0||Num(ext,"cooldown",0)>0||Num(ext,"sticky",0)>0||Flag(ext,"vectorized")||
       CharacterRestriction(Get(d,"characterFilter"))||Delayed(Get(ext,embedded?"delay_until_recursion":"delayUntilRecursion"))||Num(ext,"position",0)>1||Num(ext,"role",0)!=0||
       (Get(d,"triggers")!=null&&ArrayOf(d["triggers"]).Count>0)||
       Flag(ext,embedded?"match_whole_words":"matchWholeWords")||e.Content.Contains("{{")||e.Content.StartsWith("@@")||e.Keywords.Contains("{{")||e.Secondary.Contains("{{")||
       (!e.Always&&StudioLibrary.Tokens(e.Keywords).Length==0)||String.IsNullOrWhiteSpace(e.Content))unsupported=true;
    if(unsupported){
     e.Enabled=false;result.Notices.Add(e.Name+"  含特殊条件、宏或缺失内容，已停用，请手动核对。");
    }
    result.Entries.Add(e);
   }
   StudioLibrary.Validate(new StudioSettings{Entries=result.Entries});
   return result;
  }
  public static string ExportBook(IEnumerable<LoreEntry> list){
   var map=new Dict();int i=0;
   foreach(var e in list){
    bool suspended=e.SystemMatch.Length!=0||e.MatchAll||e.Scope!="last-user";
    map[i.ToString()]=new{uid=i,key=StudioLibrary.Tokens(e.Keywords),keysecondary=StudioLibrary.Tokens(e.Secondary),
     comment=e.Name,content=e.Content,constant=e.Always,selective=e.Secondary.Length>0,selectiveLogic=e.Logic,
     order=e.Priority,position=0,disable=!e.Enabled||suspended,caseSensitive=e.CaseSensitive,matchWholeWords=false,
     probability=100,useProbability=true,displayIndex=i,excludeRecursion=true,preventRecursion=true,
     worldApart=new{systemMatch=e.SystemMatch,matchAll=e.MatchAll,scope=e.Scope,suspended=suspended}};
    i++;
   }
   if(i==0)throw new InvalidDataException("请先添加世界书条目。");
   return Json.Write(new{entries=map});
  }
  // Read text chunks directly. Never decompress image data supplied by a card.
  static readonly byte[] Signature={137,80,78,71,13,10,26,10};
  static uint U32(byte[] b,int pos){return ((uint)b[pos]<<24)|((uint)b[pos+1]<<16)|((uint)b[pos+2]<<8)|b[pos+3];}
  static void Write32(Stream s,uint v){for(int n=24;n>=0;n-=8)s.WriteByte((byte)(v>>n));}
  static uint Crc(byte[] data,int start,int count){
   uint c=0xffffffff;for(int i=start;i<start+count;i++){c^=data[i];for(int j=0;j<8;j++)c=(c&1)!=0?0xedb88320^(c>>1):c>>1;}return ~c;
  }
  static string FromPng(byte[] data){
   if(!data.Take(8).SequenceEqual(Signature))throw new InvalidDataException("PNG 签名无效。");
   int offset=8;string v2=null,v3=null;bool end=false;
   while(offset<=data.Length-12){
    uint size=U32(data,offset);if(size>data.Length-offset-12)throw new InvalidDataException("PNG 数据块不完整。");
    int n=(int)size;string tag=Encoding.ASCII.GetString(data,offset+4,4);
    if(offset==8&&(tag!="IHDR"||n!=13))throw new InvalidDataException("无效的 PNG 文件头。");
    if(tag=="IEND"){end=n==0;break;}
    if(tag=="tEXt"&&n>5){
     int pos=offset+8;int zero=Array.IndexOf(data,(byte)0,pos,Math.Min(n,7));
     if(zero>pos){
      string name=Encoding.ASCII.GetString(data,pos,zero-pos).ToLowerInvariant();
      if(name=="chara"||name=="ccv3"){
       if(n>9*1024*1024||Crc(data,offset+4,n+4)!=U32(data,pos+n))throw new InvalidDataException("PNG 角色数据过大或校验失败。");
       string value=Encoding.ASCII.GetString(data,zero+1,pos+n-zero-1);
       if(name=="ccv3")v3=value;else v2=value;
      }
     }
    }
    offset+=12+n;
   }
   if(!end||v2==null&&v3==null)throw new InvalidDataException("PNG 不完整或缺少 chara / ccv3 角色数据。");
   return Utf8.GetString(Convert.FromBase64String(v3??v2));
  }
  public static byte[] Embed(byte[] png,string json){
   if(png.Length<45||!png.Take(8).SequenceEqual(Signature)||Encoding.ASCII.GetString(png,png.Length-8,4)!="IEND")
    throw new InvalidDataException("角色封面无效。");
   byte[] chunk=Encoding.ASCII.GetBytes("tEXtchara\0"+Convert.ToBase64String(Utf8.GetBytes(json)));
   using(var output=new MemoryStream()){
    output.Write(png,0,png.Length-12);Write32(output,(uint)chunk.Length-4);output.Write(chunk,0,chunk.Length);
    Write32(output,Crc(chunk,0,chunk.Length));output.Write(png,png.Length-12,12);return output.ToArray();
   }
  }
 }
}
