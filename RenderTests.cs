using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace WorldApartAI {
 public sealed partial class Workspace {
  void RenderProof(string folder,string name){
   window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));window.UpdateLayout();window.Dispatcher.Invoke(DispatcherPriority.Render,new Action(delegate{}));
   var visual=(FrameworkElement)window.Content;var bitmap=new RenderTargetBitmap((int)visual.ActualWidth,(int)visual.ActualHeight,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using(var stream=File.Create(Path.Combine(folder,name+".png")))encoder.Save(stream);
  }
  static System.Collections.Generic.IEnumerable<T> VisualChildren<T>(DependencyObject parent)where T:DependencyObject {for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){var child=VisualTreeHelper.GetChild(parent,i);if(child is T)yield return (T)child;foreach(var nested in VisualChildren<T>(child))yield return nested;}}
  public void RenderTests(string folder){
   Directory.CreateDirectory(folder);window.Show();
   var studioNav=Get<RadioButton>("NavStudio");if(studioNav.IsChecked!=true||activePage!="Studio"||((StackPanel)studioNav.Parent).Children[0]!=studioNav||pages["Studio"].Visibility!=Visibility.Visible||Get<FrameworkElement>("GameFooter").Visibility!=Visibility.Collapsed)throw new Exception("Request workbench must be the first navigation item and startup page");RenderProof(folder,"00-startup-workbench");
   Get<RadioButton>("NavRequests").IsChecked=true;RenderProof(folder,"00-requests");
   Get<TabControl>("ProviderTabs").SelectedIndex=1;RenderProof(folder,"00-timeout");Get<TabControl>("ProviderTabs").SelectedIndex=0;
   Get<RadioButton>("NavPlugins").IsChecked=true;RenderProof(folder,"00-plugins");
   TestProfileUi(folder);
   Get<RadioButton>("NavNpc").IsChecked=true;RenderProof(folder,"01-gallery");
   Get<TextBox>("GallerySearch").Text="苏倾盏";if(filteredRows.Count<2)throw new Exception("Same-name search missing distinct identities");RenderProof(folder,"02-same-name");
   var npc=rows.First(r=>r.Npc.Id==100000);window.UpdateLayout();var card=VisualChildren<Button>(Get<ItemsControl>("GalleryItems")).First(b=>b.Tag==npc);card.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent,card));if(galleryVisible||current.Id!=100000)throw new Exception("Card selection routing failed: gallery="+galleryVisible+", current="+(current==null?-1:current.Id)+", tag="+card.Tag);RenderProof(folder,"03-npc-editor");
   var example=Tavern.Card(Json.Obj(Json.Write(new{spec="chara_card_v2",spec_version="2.0",data=new{
    name="溪桥客栈掌柜",description="{{char}}守着一间临溪的客栈，每年春天会给归来的旅人留一壶新茶。",
    personality="说话简短，善听客人讲沿途见闻。",mes_example="这一路，雨可停了？",first_mes="请坐。",
    character_book=new{entries=new[]{new{keys=new[]{"新茶"},content="茶叶采自后山。",enabled=true}}}}})));
   PreviewCard(example,folder);
   if(draft.Changes().Count>0)throw new Exception("Preview must not change NPC drafts");
   Get<ComboBox>("NpcField").SelectedItem=Get<ComboBox>("NpcField").Items.Cast<FieldChoice>().First(c=>c.Key=="hiddenPersona");Get<TextBox>("StyleEditor").Text="仅用于界面测试的草稿。";if(!draft.Changes().Any(c=>c.FieldKey==Store.NpcKey(100000,"hiddenPersona","zh-Hans")))throw new Exception("Field editing failed");
   SetGallery(true);if(Get<TextBox>("GallerySearch").Text!="苏倾盏"||!rows.First(r=>r.Npc.Id==100000).Badge.Contains("草稿"))throw new Exception("Return loses search or draft badge");RenderProof(folder,"04-draft-card");
   Get<TextBox>("GallerySearch").Text="no-person-should-match";if(filteredRows.Count!=0)throw new Exception("Empty search failed");RenderProof(folder,"05-empty");
   Get<TextBox>("GallerySearch").Text="";galleryPage=2;RenderGallery();SetGallery(false);SetGallery(true);if(galleryPage!=2)throw new Exception("Return loses page");
   window.Width=980;window.Height=660;galleryPage=0;RenderGallery();RenderProof(folder,"06-gallery-min");if(Text("GalleryPageNumber").Text!="1 / "+((catalog.Npcs.Count+PageSize-1)/PageSize)||Text("GalleryPageNumber").ActualWidth<56)throw new Exception("Page counter truncated");Get<ScrollViewer>("GalleryScroll").ScrollToVerticalOffset(200);window.UpdateLayout();SetGallery(false);SetGallery(true);window.UpdateLayout();if(Get<ScrollViewer>("GalleryScroll").VerticalOffset<190)throw new Exception("Return loses gallery scroll");
   Get<TextBox>("NpcSearch").Text="100000";Get<ListBox>("NpcList").SelectedItem=npc;SetGallery(false);RenderProof(folder,"07-editor-min");Get<Expander>("OriginalExpander").IsExpanded=true;RenderProof(folder,"10-editor-original-min");if(Get<TextBox>("StyleEditor").ActualHeight<90||Get<TextBox>("OriginalStyle").ActualHeight<45)throw new Exception("Original comparison too small");Get<Expander>("OriginalExpander").IsExpanded=false;
   Get<RadioButton>("NavPrompts").IsChecked=true;Get<ComboBox>("PromptSelect").SelectedItem=catalog.Prompts.First(p=>p.Key=="format.chat");RenderProof(folder,"08-prompt-min");Get<Expander>("PromptOriginalExpander").IsExpanded=true;RenderProof(folder,"11-prompt-original-min");if(Get<TextBox>("PromptEditor").ActualHeight<80)throw new Exception("Prompt comparison too small");Get<Expander>("PromptOriginalExpander").IsExpanded=false;
   Get<RadioButton>("NavSettings").IsChecked=true;RenderProof(folder,"09-settings-min");
   Get<RadioButton>("NavRequests").IsChecked=true;RenderProof(folder,"12-requests-min");
   Get<RadioButton>("NavPrompts").IsChecked=true;Get<ComboBox>("PromptSelect").SelectedItem=catalog.Prompts.First(p=>p.Key=="state.chat_relation_actions");RenderProof(folder,"13-relation-prompt-min");
   RenderStudioTests(folder);
   Get<RadioButton>("NavNpc").IsChecked=true;Get<TextBox>("NpcSearch").Text="193401";SetGallery(false);
   if(Field()!="propPlot"||Get<ComboBox>("NpcField").Items.Count!=1||!Text("NpcCoverage").Text.Contains("仅背景"))throw new Exception("Background-only UI field scope");
   RenderProof(folder,"21-background-only-min");
   Get<TextBox>("StyleEditor").Text="只修改背景的测试。";
   if(!draft.Changes().Any(x=>x.FieldKey==Store.NpcKey(193401,"propPlot","zh-Hans")))throw new Exception("Background-only edit routing");
   Get<TextBox>("NpcSearch").Text="191401";Get<ComboBox>("NpcField").SelectedIndex=0;RenderProof(folder,"22-empty-original-min");
   if(!Text("FieldHelp").Text.Contains("原版文本为空"))throw new Exception("Empty original explanation missing");
   Get<TextBox>("NpcSearch").Text="Shen Tongtong";if(!filteredRows.Any(r=>r.Npc.Id==194401))throw new Exception("English alias search missing");SetGallery(true);RenderProof(folder,"23-background-card-min");
   var diagnostics=EffectDialog();diagnostics.Show();RenderDialogProof(diagnostics,folder,"24-diagnostics");diagnostics.Close();
   Get<RadioButton>("NavSettings").IsChecked=true;Get<Expander>("LaunchHelp").IsExpanded=true;RenderProof(folder,"25-launch-help-min");
   // No real game writes or OS input. Studio tests use an isolated HTTP fixture.
   timer.Stop();draft.Accept();window.Close();File.WriteAllText(Path.Combine(folder,"UI-PASSED.txt"),"PASS: rendered real WPF views at standard/minimum size; same-name search; field draft routing; card draft badge; return preserves search/page/scroll; card routed click; complete page counter; original comparisons at minimum size; empty search. No real game writes or external UI automation.");
  }
  void TestProfileUi(string folder){
   VisitProvider();templates.SelectedIndex=1;NewProvider();
   if(upstreamInput.Text!="http://127.0.0.1:11434/v1"||keyMode.SelectedIndex!=0||!proxyDirty)throw new Exception("Local template not selected");
   modelId.Text="local-test";tempInput.Text="0.6";maxInput.Text="512";SaveProxy();
   if(library.Data.Providers.Count!=2||ModelProfile.Active(library.Data).Temperature!=.6||ModelProfile.Active(library.Data).Model!="local-test")throw new Exception("Profile UI did not persist model");
   RenderProof(folder,"27-multi-profile");
   providerList.SelectedIndex=0;SaveProxy();
   if(modelId.Text!=""||library.Data.Upstream!="http://127.0.0.1:1234/v1"||proxyDirty)throw new Exception("Profile selection leaked values");
   Get<RadioButton>("NavPlugins").IsChecked=true;
   var p=EditorPlugin.Read(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"examples","tea.json")),library.Data.Port);
   var settings=CopyLibrary();settings.Plugins.Add(p);library.Save(settings);RefreshPlugins(p.Id);
   if(!pluginSwitch.IsEnabled||!pluginDetails.Text.Contains("茶香")||p.Enabled)throw new Exception("Missing plugin permissions");
   RenderProof(folder,"28-plugin-details");
   Get<RadioButton>("NavLore").IsChecked=true;
   var book=Tavern.Book(Json.Obj("{\"entries\":{\"0\":{\"key\":[\"雨\"],\"content\":\"听雨\",\"comment\":\"窗外\"}}}"));
   AppendBook(book);ruleSecondary.Text="茶";ruleLogic.SelectedIndex=3;SaveLore();
   if(library.Data.Entries.Single().Secondary!="茶"||library.Data.Entries.Single().Logic!=3)throw new Exception("Secondary conditions not saved");
   RenderProof(folder,"29-lore");
  }
  void RenderStudioTests(string folder){
   Get<RadioButton>("NavNpc").IsChecked=true;Get<TextBox>("NpcSearch").Text="100000";current=catalog.Npcs.First(n=>n.Id==100000);library.Data.Plans.Add(CharacterPlan.Capture(store,current.Id,"客栈掌柜 · 原设"));store.SetStyle(current.Id,"zh-Hans","直率健谈，喜欢聊客栈来往的见闻。");planProofFolder=folder;OpenPlans();planProofFolder=null;
   Get<RadioButton>("NavStudio").IsChecked=true;studioTabs.SelectedIndex=0;RenderProof(folder,"14-proxy-stopped-min");
   VisitProvider();upstreamInput.Text="http://192.168.0.235:1234/v1";if(!lanTrustInput.IsEnabled||lanTrustInput.IsChecked==true)throw new Exception("LAN opt-in must default off");lanTrustInput.IsChecked=true;SaveProxy();FillProxy();if(lanTrustInput.IsChecked!=true||lanTrustDraft!="http://192.168.0.235:1234")throw new Exception("Exact LAN grant did not survive reload");RenderProof(folder,"26-lan-trust-min");
   upstreamInput.Text="http://192.168.0.235:1235/v1";upstreamInput.Text="http://192.168.0.235:1234/v1";if(lanTrustInput.IsChecked==true||lanTrustDraft.Length>0)throw new Exception("Address edits must invalidate prior trust even when restored");SaveProxy();if(!String.IsNullOrEmpty(library.Data.TrustedLanHttpOrigin))throw new Exception("Revocation was not saved");upstreamInput.Text="http://127.0.0.1:1234/v1";if(lanTrustInput.IsEnabled)throw new Exception("Loopback needs no LAN trust");SaveProxy();
   loreDraft=new System.Collections.Generic.List<LoreEntry>{new LoreEntry{Name="客栈夜话",Keywords="灯,客栈",SystemMatch="掌柜",Content="客栈窗边放着一盏青瓷灯。谈及它时，可自然提到掌柜夜里点灯等客的习惯。",Priority=10},new LoreEntry{Name="雪山旧闻",Keywords="雪山",Content="山路冬季封雪，商旅会在驿站停留。"}};
   Get<RadioButton>("NavLore").IsChecked=true;RefreshLoreList(loreDraft[0]);RenderProof(folder,"15-lore-min");
   Get<RadioButton>("NavStudio").IsChecked=true;studioTabs.SelectedIndex=1;RenderProof(folder,"16-records-empty-min");
   using(var fixture=new StudioTests.Fixture()){
    var config=CopyLibrary();config.Providers.Clear();config.ActiveProfile="";config.Port=StudioTests.FreePort();config.Upstream="http://127.0.0.1:"+fixture.Port+"/v1";config.CaptureRequests=true;config.Entries=loreDraft;proxy.Start(config);
    StudioTests.Call(config.Port,"/v1/chat/completions",Json.Write(new{model="界面验证模型",messages=new[]{new{role="system",content="你是掌柜。请保持游戏要求的 JSON 回复格式。"},new{role="user",content="客栈今晚点灯了吗？"}}}));RefreshStudio();
    requestView.SelectedIndex=0;RenderProof(folder,"17-record-original-min");requestView.SelectedIndex=1;RenderProof(folder,"18-record-forwarded-min");requestView.SelectedIndex=2;RenderProof(folder,"19-record-rules-min");
    studioTabs.SelectedIndex=0;RenderProof(folder,"20-proxy-running-min");proxy.Stop();RefreshStudio();
   }
   loreDirty=false;proxyDirty=false;
  }
  void RenderDialogProof(Window dialog,string folder,string name){dialog.UpdateLayout();dialog.Dispatcher.Invoke(DispatcherPriority.Render,new Action(delegate{}));var visual=(FrameworkElement)dialog;var bitmap=new RenderTargetBitmap((int)visual.ActualWidth,(int)visual.ActualHeight,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using(var stream=File.Create(Path.Combine(folder,name+".png")))encoder.Save(stream);}
 }
}


