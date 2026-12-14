using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Media.Imaging;
namespace WorldApartAI {
 static class FeatureTests {
  static void Check(bool ok,string detail){if(!ok)throw new Exception("0.5 regression: "+detail);}
  static void Reject(Action action,string detail){try{action();}catch{return;}throw new Exception("Should reject "+detail);}
  static string Example(string name){return File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"examples",name));}
  public static void Run(string folder,Catalog catalog){
   var data=Json.Read<StudioSettings>("{\"Version\":1,\"Port\":18000,\"Entries\":[],\"Plans\":[]}");
   StudioLibrary.Validate(data);Check(ModelProfile.Active(data)==null,"legacy passthrough");
   string body=Json.Write(new{model="original",temperature=0.9,stream=false,max_completion_tokens=100,messages=new[]{new{role="user",content="茶馆下雨"}}});
   Check(PromptTrace.Build(body,data).After==body,"old profiles preserve bytes");
   string legacy=Path.Combine(folder,"legacy-"+Guid.NewGuid().ToString("N")+".json");
   string migrated=legacy+".v2";var old="{\"Version\":1,\"Entries\":[{\"Name\":\"茶\",\"Keywords\":\"茶\",\"Content\":\"茶香\"}],\"TimeoutSeconds\":420}";
   File.WriteAllText(legacy,old);
   var upgrade=new StudioLibrary(migrated,legacy);
   Check(!File.Exists(migrated)&&upgrade.Data.TimeoutSeconds==420&&upgrade.Data.Entries.Count==1,"0.4 read-only import");
   File.AppendAllText(legacy," ");Reject(delegate{upgrade.Save(upgrade.Data);},"concurrent old client");
   upgrade.Reload();upgrade.Save(upgrade.Data);
   Check(File.ReadAllText(legacy)==old+" "&&new StudioLibrary(migrated).Data.Version==2,"v2 isolates original file");
   var provider=new ModelProfile{Name="test",Model="modelB",Temperature=0.4,TopP=0.8,MaxTokens=701};
   provider.SetKey("not-a-real-api-key");provider.Select(data,"");
   Check(!Json.Write(data).Contains("not-a-real-api-key"),"encrypted at rest");
   var copy=Json.Read<ModelProfile>(Json.Write(provider));copy.Address="https://example.org/v1";
   Reject(delegate{copy.Authorization(null);},"key binding");
   copy.Temperature=3;Reject(delegate{copy.Check(data.Port);},"temperature");
   copy.Temperature=null;copy.TopP=1.1;Reject(delegate{copy.Check(data.Port);},"top p");
   var rule=EditorPlugin.Read(Example("tea.json"),data.Port);data.Plugins.Add(rule);
   var service=EditorPlugin.Read(Example("service.json"),data.Port);service.Enabled=true;data.Plugins.Add(service);
   Check(!rule.Enabled&&!PromptTrace.Build(body,data).After.Contains("茶香"),"default off");
   rule.Enabled=true;
   var trace=PromptTrace.Build(body,data);
   Check(trace.After.Contains("茶香")&&trace.Decisions.Any(x=>x.Contains("不调用")),"local simulation and static rule");
   var outgoing=Json.Obj(trace.After);
   Check((string)outgoing["model"]=="modelB"&&Convert.ToDouble(outgoing["temperature"])==0.4&&Convert.ToDouble(outgoing["top_p"])==0.8&&
    Convert.ToInt32(outgoing["max_completion_tokens"])==701&&!outgoing.ContainsKey("max_tokens"),"parameter mapping");
   var request=Json.Obj(body);request["response_format"]=new{type="json_schema",json_schema=new{name="memory_maintenance_v2",strict=true}};
   var maintenance=Json.Obj(PromptTrace.Build(Json.Write(request),data,true).After);
   Check(Json.List(maintenance["messages"]).Count==1&&Convert.ToDouble(maintenance["temperature"])==0.9&&(string)maintenance["model"]=="modelB","memory route only");
   Reject(delegate{EditorPlugin.Read(Example("service.json").Replace("127.0.0.1","10.0.0.1"),data.Port);},"remote plugin");
   Reject(delegate{EditorPlugin.Read(Example("tea.json").Replace("before-send","execute"),data.Port);},"unknown plugin API");
   var library=new StudioLibrary(Path.Combine(folder,"profiles-"+Guid.NewGuid().ToString("N"),"studio.json"));
   library.Save(data);library.Save(data);library.Recover(true);
   Check(library.Data.Plugins.All(p=>!p.Enabled),"backup recovery disables extensions");
   using(var extension=new StudioTests.Fixture()){
    service.Endpoint="http://127.0.0.1:"+extension.Port+"/worldapart/v1";service.Check(data.Port);
    Check(service.Edit("untrimmed ")=="已处理","edit-text hook");
    Check(PromptTrace.Build(body,data,true).After.Contains("测试插件文字"),"live plugin");
    Check(extension.LastAuthorization==null&&!extension.LastBody.Contains("modelB")&&!extension.LastBody.Contains("not-a-real-api-key"),"plugin privacy");
   }
   Check(PromptTrace.Build(body,data,true).After.Contains("茶香"),"unavailable plugin skips");
   service.Enabled=false;
   using(var target=new StudioTests.Fixture())using(var proxy=new ProxyServer()){
    data.Port=StudioTests.FreePort();provider.Address="http://127.0.0.1:"+target.Port+"/v1";provider.SetKey("profile-test-secret");provider.Select(data,"");
    Check(provider.Probe(data.Port,"",false).Single()=="fixture","model list");provider.Probe(data.Port,"",true);
    var empty=Json.Read<ModelProfile>(Json.Write(provider));empty.Model="no-content";
    bool warned=false;try{empty.Probe(data.Port,"",true);}catch(InvalidDataException ex){warned=ex.Message.Contains("输出上限");}
    Check(warned,"HTTP success without text needs a visible warning");
    proxy.Start(data);Check(StudioTests.Call(data.Port,"/v1/chat/completions",body).Contains("fixture-ok"),"routed");
    Check(target.LastBody.Contains("茶香")&&target.LastBody.Contains("modelB")&&target.LastAuthorization=="Bearer profile-test-secret","profile auth, model and plugin");
    var other=new ModelProfile{Name="other",Address=provider.Address};other.Select(data,"");
    proxy.Configure(data);Check(!proxy.Running,"switch stops listener");proxy.Start(data);
    StudioTests.Call(data.Port,"/v1/chat/completions",body);
    Check(String.IsNullOrEmpty(target.LastAuthorization)&&target.LastBody.Contains("original"),"no auth or model leakage");
   }
   var store=new Store(Path.Combine(folder,"exchange-"+Guid.NewGuid().ToString("N")),catalog,new MemoryPrefs());
   var npc=catalog.Npcs.First(n=>n.Id==100000);var bg=catalog.Npcs.First(n=>n.BackgroundOnly);
   var original=Json.Obj(Json.Write(new{spec="chara_card_v3",spec_version="3.0",data=new{name="小月",description="{{char}}在客栈",scenario="夜雨",personality="轻声",mes_example="好久不见",first_mes="hi",character_book=new{entries=new[]{new{keys=new[]{"茶"},secondary_keys=new[]{"雨"},selective=true,content="青茶",comment="茶室",insertion_order=5,enabled=true}}}}}));
   var card=Tavern.Card(original);var preset=card.Map(store,npc,"zh-Hans",true,true,true);
   Check(preset.Values.Count==2&&preset.Values.First().Value.Contains(npc.Name)&&preset.Values.Last().Value.Contains("好久不见")&&card.Ignored.Contains("first_mes"),"card mapping");
   Check(card.Map(store,bg,"zh-Hans",true,true,true).Values.Count==1,"background only");
   store.ImportPreset(preset);
   var json=Tavern.ExportCard(store,npc,"zh-Hans");
   Check(Tavern.Card(Json.Obj(json)).Style.Contains("轻声"),"v2 export");
   Check(Tavern.Card(Json.Obj("{\"name\":\"A\",\"description\":\"B\"}")).Background=="B","v1 input");
   var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create((BitmapSource)Portraits.Get(npc.Portrait)));
   using(var ms=new MemoryStream()){
    png.Save(ms);var file=Tavern.Embed(ms.ToArray(),json);Check(Tavern.Card(Tavern.Parse(file)).Background.Contains("夜雨"),"PNG roundtrip");
    file[file.Length-18]^=1;Reject(delegate{Tavern.Parse(file);},"invalid CRC");
   }
   var filters=Tavern.Book(Json.Obj("{\"entries\":{\"0\":{\"key\":[\"x\"],\"content\":\"y\",\"characterFilter\":{\"names\":[],\"tags\":[]}}}}"));
   Check(filters.Entries.Single().Enabled,"empty filters accepted");
   var book=Tavern.Book(original);
   var roundtrip=Tavern.Book(Json.Obj(Tavern.ExportBook(book.Entries)));
   var lore=new StudioSettings{Entries=roundtrip.Entries};
   Check(PromptTrace.Build(body,lore).After.Contains("青茶")&&PromptTrace.Build(body.Replace("雨","雪"),lore).After==body.Replace("雨","雪"),"secondary keys");
   foreach(int logic in new[]{0,1,2,3}){
    lore.Entries[0].Logic=logic;lore.Entries[0].Secondary="雪,雨";
    Check(PromptTrace.Build(body,lore).After.Contains("青茶")==(logic==0||logic==1),"logic "+logic);
   }
   Check(!Tavern.Book(Json.Obj("{\"entries\":{\"0\":{\"key\":[\"abc\"],\"content\":\"hi\",\"probability\":20}}}")).Entries.Single().Enabled,"probability disabled");
   File.WriteAllText(Path.Combine(folder,"FEATURE-PASSED.txt"),"PASS: legacy settings, key protection, probes, provider switching, plugin permissions/memory isolation, card mapping, PNG CRC and lore roundtrip.");
  }
 }
}
