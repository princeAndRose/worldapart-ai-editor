using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace WorldApartAI {
 using Map=Dictionary<string,object>;
 using Localized=Dictionary<string,string>;

 // The bundled catalog is an offline snapshot. Refresh independent sections
 // from installed tables at startup, without touching works or saved overrides.
 internal sealed class GameTables {
  readonly GameAssets assets;
  public readonly Dictionary<string,Localized> Openings=new Dictionary<string,Localized>();
  public GameTables(GameAssets source){assets=source;}

  List<Map> Rows(string name){
   var key="assets/luban/data/"+name+".json";
   var path=assets.Resolve(key);
   var json=new UnityBundle(path,false).Text(key);
   var reader=Json.Serializer();
   reader.MaxJsonLength=64*1024*1024;
   var rows=Json.List(reader.DeserializeObject(json)).Select(Json.Dict).ToList();
   if(rows.Count==0)throw new InvalidDataException(name);
   return rows;
  }
  static Localized Texts(object value){
   var fields=Json.Dict(value);
   return fields.Where(p=>p.Value is string).ToDictionary(p=>p.Key,p=>(string)p.Value);
  }
  internal static string Chinese(Localized texts){
   string value;
   return texts.TryGetValue("zh-Hans",out value)?value:"";
  }
  static void ReadPersona(Npc n,Map row){
   n.Style=Texts(row["speakStyle"]);
   n.BackgroundOnly=false;
   foreach(var key in new[]{"hiddenPersona","hiddenTrigger","overDrive"}){
    if(row.ContainsKey(key)&&row[key] is Map)n.Fields[key]=Texts(row[key]);
   }
   object enabled;
   if(row.TryGetValue("usePersonalIntimacyAttitude",out enabled)&&enabled is bool)
    n.Fields["usePersonalIntimacyAttitude"]=new Localized{{"value",(bool)enabled?"true":"false"}};
   foreach(var key in new[]{"attitudeByIntimacy","daoCompanionAttitudeByIntimacy"}){
    if(!row.ContainsKey(key))continue;
    foreach(var pair in Json.List(row[key]).Select(Json.List))
     if(pair.Count==2&&pair[0] is int&&pair[1] is Map)n.Fields.Add(key+":"+pair[0],Texts(pair[1]));
   }
  }
  List<Npc> Characters(List<Map> rows,Dictionary<int,Map> personas){
   var people=new List<Npc>();
   var seen=new HashSet<int>();
   foreach(var row in rows){
    int id=Convert.ToInt32(row["id"]);
    if(id<=0)continue;
    if(!seen.Add(id))throw new InvalidDataException("重复人物编号");
    var names=Texts(row["npcName"]);
    var n=new Npc{Id=id,Name=Chinese(names),SearchNames=String.Join(" / ",names.Values.Distinct()),
     Title=Chinese(Texts(row["npcTitle"])),Portrait=Convert.ToString(row["portraitIcon"]).ToLowerInvariant(),
     Style=new Localized(),BackgroundOnly=true,Fields=new Dictionary<string,Localized>{{"propPlot",Texts(row["propPlot"])}}};
    Map persona;
    if(personas.TryGetValue(id,out persona))ReadPersona(n,persona);
    people.Add(n);
   }
   if(people.Count==0)throw new InvalidDataException("未找到人物");
   return people;
  }
  public Catalog Load(Catalog snapshot){
   if(assets==null)return snapshot;
   var catalog=new Catalog{Version=snapshot.Version,MetadataHash=snapshot.MetadataHash,Npcs=snapshot.Npcs,Prompts=snapshot.Prompts};
   try{
    var rows=Rows("tbnpcbasecfg");
    foreach(var row in rows){
     object value;
     if(row.TryGetValue("greetings",out value)&&value is object[]){
      var first=((object[])value).FirstOrDefault() as Map;
      if(first!=null&&Convert.ToInt32(row["id"])>0)Openings[row["id"].ToString()]=Texts(first);
     }
    }
    var personas=Rows("tbnpcaipersona").ToDictionary(p=>Convert.ToInt32(p["npcId"]));
    catalog.Npcs=Characters(rows,personas);
   }catch(Exception e){System.Diagnostics.Trace.WriteLine(e);}
   try{
    var keys=new HashSet<string>();
    var prompts=new List<PromptTemplate>();
    foreach(var row in Rows("tbaiprompttemplate")){
     var key=(string)row["templateKey"];
     if(String.IsNullOrWhiteSpace(key)||!keys.Add(key))throw new InvalidDataException("提示词标识无效");
     prompts.Add(new PromptTemplate{Key=key,Text=Texts(row["templateText"])});
    }
    catalog.Prompts=prompts;
   }catch(Exception e){System.Diagnostics.Trace.WriteLine(e);}
   if(catalog.Npcs!=snapshot.Npcs||catalog.Prompts!=snapshot.Prompts){
    catalog.Version="本机游戏";
    catalog.MetadataHash=null;
   }
   return catalog;
  }
 }
}
