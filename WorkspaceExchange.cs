using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace WorldApartAI {
 public sealed partial class Workspace {
  ListBox pluginList;
  TextBox pluginDetails;
  TextBlock pluginStatus;
  Button pluginSwitch,pluginDelete;
  Window Sheet(string title){
   return new Window{Title=title,Owner=window,FontFamily=window.FontFamily,FontSize=13,Resources=window.Resources,
    Width=Math.Min(850,SystemParameters.WorkArea.Width-30),Height=Math.Min(660,SystemParameters.WorkArea.Height-30),
    MinWidth=630,MinHeight=410,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Paint("Paper")};
  }
  static string ChooseFile(Window owner,string title,string filter){
   var picker=new OpenFileDialog{Title=title,Filter=filter,CheckFileExists=true};
   return picker.ShowDialog(owner)==true?picker.FileName:null;
  }
  const string CardFilter="角色卡或世界书|*.json;*.png|JSON|*.json|PNG|*.png";
  static string BookSummary(BookDraft book){
   var report=new StringBuilder();
   report.AppendLine("新增 "+book.Entries.Count+" 条，启用 "+book.Entries.Count(e=>e.Enabled)+" 条。相同名称也会追加。");
   report.AppendLine("沿用本工具的消息范围、字符预算和插入位置，不执行脚本、宏和递归。请复核命中条件。");
   foreach(string note in book.Notices)report.AppendLine("• "+note);
   foreach(var e in book.Entries)report.AppendLine("\n"+e+"   ·   "+e.Priority+"\n"+(e.Always?"常驻":e.Keywords)+
    (e.Secondary!=""?"\n次要关键词  "+e.Secondary:"")+(e.SystemMatch!=""?"\n系统文本  "+e.SystemMatch:"")+"\n"+e.Content);
   return report.ToString();
  }
  void CheckAppend(BookDraft book){
   var next=CopyLibrary();next.Entries=loreDraft.Concat(book.Entries).ToList();StudioLibrary.Validate(next);
  }
  void AppendBook(BookDraft book){
   loreDraft.AddRange(book.Entries);RefreshLoreList(book.Entries[0]);MarkLoreDirty();
   loreNotice.Text="已追加 "+book.Entries.Count+" 条草稿，请检查后保存世界书。";
  }
  bool ReviewImport(string title,string hint,string details,string action){
   var dialog=Sheet(title);var grid=Rows(Auto,Star,Auto);grid.Margin=new Thickness(24);dialog.Content=grid;
   Put(grid,Label(hint),0);var preview=Input("内容预览",true);preview.Text=details;preview.IsReadOnly=true;Put(grid,preview,1);
   Put(grid,Actions(MainAction(action,delegate{dialog.DialogResult=true;}),new Button{Content="取消",IsCancel=true}),2);
   return dialog.ShowDialog()==true;
  }
  void ImportLore(){
   string path=ChooseFile(window,"导入 SillyTavern 世界书或角色卡内嵌世界书",CardFilter);if(path==null)return;
   var book=Tavern.Book(Tavern.Document(path));CheckAppend(book);
   if(ReviewImport("导入世界书","请检查条目和停用提示。保存世界书后才会影响代理请求。",BookSummary(book),"追加到草稿"))AppendBook(book);
  }
  void ExportLore(){
   var entries=LoreConfig().Entries;
   var json=Tavern.ExportBook(entries);
   if(entries.Any(e=>e.MatchAll||e.SystemMatch.Length>0||e.Scope!="last-user")&&
    MessageBox.Show(window,"含系统文本、全关键词或近四条条件的条目在导出文件中会停用，避免跨环境误触发。继续？","导出世界书",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   var dialog=new SaveFileDialog{Title="导出 SillyTavern 世界书",Filter="JSON|*.json",FileName="不问凡尘-世界书.json"};
   if(dialog.ShowDialog(window)!=true)return;
   File.WriteAllText(dialog.FileName,json,new UTF8Encoding(false));loreNotice.Text="已导出 "+entries.Count+" 个条目，包含当前草稿。";
  }
  void ImportCard(){
   if(current==null)throw new InvalidDataException("请先选择导入目标人物。");
   string path=ChooseFile(window,"导入 SillyTavern 角色卡",CardFilter);if(path==null)return;
   PreviewCard(Tavern.Card(Tavern.Document(path)),null);
  }
  void PreviewCard(CardDraft card,string renderFolder){
   var npc=current;string lang=Lang();
   var dialog=Sheet("导入角色卡 · 选择要替换的字段");var grid=Rows(Auto,Auto,Auto,Star,Auto);grid.Margin=new Thickness(22);dialog.Content=grid;
   Put(grid,Heading(card.Name+"  →  "+npc.Name+"   ·   "+npc.Id+"   "+lang),0);
   Put(grid,Note("描述和场景合并为背景，性格和示例对白写入说话风格。{{char}} 替换为目标名，其他宏保留为文字。不会替换姓名、头像或游戏事件。"+
    (npc.BackgroundOnly?"该配置仅开放背景。":"")+(card.Ignored.Count>0?" 未映射字段  "+String.Join("、",card.Ignored.Take(12)):"")),1);
   var bg=new CheckBox{Content="背景",IsChecked=card.Background.Length>0,IsEnabled=card.Background.Length>0};
   var style=new CheckBox{Content="性格",IsChecked=!npc.BackgroundOnly&&card.Style.Length>0,IsEnabled=!npc.BackgroundOnly&&card.Style.Length>0};
   var examples=new CheckBox{Content="示例对白",IsEnabled=!npc.BackgroundOnly&&card.Example.Length>0};
   var include=new CheckBox{Content="内嵌世界书（全局草稿）",IsEnabled=card.Book!=null};
   var checks=new WrapPanel();
   foreach(var c in new[]{bg,style,examples,include}){c.Margin=new Thickness(0,9,22,12);checks.Children.Add(c);}Put(grid,checks,2);
   var preview=Input("导入前后对比",true);preview.IsReadOnly=true;Put(grid,preview,3);
   EditorPreset patch=null;BookDraft book=null;
   var apply=MainAction("应用到草稿",delegate{dialog.DialogResult=true;});
   Put(grid,Actions(apply,new Button{Content="取消",IsCancel=true}),4);
   Action refresh=delegate{
    apply.IsEnabled=false;
    try{
     patch=card.Map(store,npc,lang,bg.IsChecked==true,style.IsChecked==true,examples.IsChecked==true);
     book=include.IsChecked==true?Tavern.Book(card.Book):null;
     var sb=new StringBuilder();
     foreach(var field in patch.Values){
      bool isStyle=field.Key.Contains("/speakStyle/");
      if(field.Value.Length>(isStyle?8000:24000))throw new InvalidDataException("所选字段过长，请取消对应选项。");
      sb.AppendLine((isStyle?"说话风格":"人物背景")+"\n当前草稿\n"+(isStyle?store.Style(npc.Id,lang,false):store.Value(field.Key,false))+"\n\n替换为\n"+field.Value+"\n");
     }
     if(book!=null){CheckAppend(book);sb.AppendLine("内嵌世界书将追加到全局列表，不限定为此人物。\n"+BookSummary(book));}
     apply.IsEnabled=patch.Values.Count>0||book!=null;
     preview.Text=apply.IsEnabled?sb.ToString():"没有选中可导入的字段。";
    }catch(Exception e){preview.Text=e.Message;}
   };
   foreach(var c in new[]{bg,style,examples,include}){c.Checked+=delegate{refresh();};c.Unchecked+=delegate{refresh();};}
   refresh();
   if(renderFolder!=null){
    dialog.Show();RenderDialogProof(dialog,renderFolder,"30-import-card");
    if(!apply.IsEnabled||patch.Values.Count!=2||book!=null)throw new Exception("Card preview default mapping");
    include.IsChecked=true;
    if(!apply.IsEnabled||book==null||book.Entries.Count!=1)throw new Exception("Embedded book opt-in");
    dialog.Close();return;
   }
   if(dialog.ShowDialog()!=true)return;
   store.ImportPreset(patch);if(book!=null)AppendBook(book);
   Filter();FillNpc();message="已导入角色草稿。"+(book==null?"退出游戏后保存补丁。":"请另到世界书页保存追加条目。");Refresh();
  }
  void ExportCard(){
   if(current==null)throw new InvalidDataException("请先选择人物。");
   var json=Tavern.ExportCard(store,current,Lang());
   var portrait=Portraits.Get(current.Portrait) as BitmapSource;
   var dialog=new SaveFileDialog{Title="导出 V2 角色卡 · 当前语言的背景与说话风格",Filter="角色卡 JSON|*.json"+(portrait==null?"":"|带人物封面的 PNG|*.png"),FileName="NPC-"+current.Id+"-"+Lang()};
   if(dialog.ShowDialog(window)!=true)return;
   if(Path.GetExtension(dialog.FileName).ToLowerInvariant()==".png"){
    if(portrait==null)throw new InvalidDataException("此人物无可用肖像，请导出 JSON。");
    var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(portrait));
    using(var image=new MemoryStream()){encoder.Save(image);File.WriteAllBytes(dialog.FileName,Tavern.Embed(image.ToArray(),json));}
   }else File.WriteAllText(dialog.FileName,json,new UTF8Encoding(false));
   message="已导出当前语言的 V2 角色卡。";Refresh();
  }
  UIElement BuildPlugins(){
   var grid=Rows(Auto,Star,Auto);
   var bar=new DockPanel();var install=MainAction("导入插件清单",InstallPlugin);DockPanel.SetDock(install,Dock.Right);bar.Children.Add(install);
   bar.Children.Add(Heading("已安装的插件"));Put(grid,bar,0);
   var split=Columns(225,18,-1);split.Margin=new Thickness(0,15,0,6);Put(grid,split,1);
   pluginList=new ListBox();Col(split,pluginList,0);var detail=Rows(Star,Auto);Col(split,detail,2);
   pluginDetails=Input("插件权限",true);pluginDetails.IsReadOnly=true;pluginDetails.Padding=new Thickness(16);Put(detail,pluginDetails,0);
   pluginSwitch=ActionButton("启用插件",delegate{ChangePlugin(false);});
   pluginDelete=ActionButton("移除插件",delegate{ChangePlugin(true);});
   Put(detail,Actions(pluginSwitch,pluginDelete,TextLink("打开示例目录",delegate{OpenFolder(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"examples"));})),1);
   pluginStatus=Note("导入后默认停用。每次启用前请核对服务地址及读取范围。");Put(grid,pluginStatus,2);
   pluginList.SelectionChanged+=delegate{ShowPlugin();};return grid;
  }
  void ShowPlugin(){
   var p=pluginList.SelectedItem as EditorPlugin;pluginSwitch.IsEnabled=pluginDelete.IsEnabled=p!=null;
   pluginSwitch.Content=p!=null&&p.Enabled?"停用插件":"启用插件";
   pluginDetails.Text=p==null?"还没有已安装的插件。\n\n可以导入本地规则或接入在本机单独运行的服务。\n\n试用方法\n\n1. 打开示例目录并导入 tea.json。\n2. 阅读权限并启用，在世界书的「试匹配」中输入含“茶”的消息。\n3. 接入自己的服务时，参考随附的 docs/plugins.md 和 plugin.py。":
    p.Name+"   ·   "+p.Version+"\n"+p.Id+"\n\n"+p.Description+"\n\n权限与作用范围\n\n"+p.Permissions();
  }
  void RefreshPlugins(string id){
   pluginList.ItemsSource=library.Data.Plugins;pluginList.SelectedItem=library.Data.Plugins.FirstOrDefault(p=>p.Id==id)??library.Data.Plugins.FirstOrDefault();ShowPlugin();
  }
  void InstallPlugin(){
   var picker=new OpenFileDialog{Title="选择编辑器插件清单",Filter="插件 JSON|*.json",InitialDirectory=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"examples")};
   if(picker.ShowDialog(window)!=true)return;
   if(new FileInfo(picker.FileName).Length>131072)throw new InvalidDataException("清单超过大小限制。");
   var next=CopyLibrary();var plugin=EditorPlugin.Read(File.ReadAllText(picker.FileName,Encoding.UTF8),next.Port);
   bool exists=next.Plugins.Any(p=>p.Id==plugin.Id);
   if(!ReviewImport("核对插件清单",plugin.Name+"   ·   "+plugin.Id+"   ·   "+plugin.Version,
     plugin.Description+"\n\n"+plugin.Permissions()+(exists?"\n\n同名 ID 的旧版本将被替换，新版默认为停用。":""),exists?"替换并停用":"导入并保持停用"))return;
   next.Plugins.RemoveAll(p=>p.Id==plugin.Id);next.Plugins.Add(plugin);library.Save(next);proxy.Configure(next);
   RefreshPlugins(plugin.Id);pluginStatus.Text="清单已安装，当前处于停用状态。";
  }
  void ChangePlugin(bool remove){
   var p=pluginList.SelectedItem as EditorPlugin;if(p==null)return;
   if(remove&&MessageBox.Show(window,"从资料库移除 “"+p.Name+"”？不会删除源文件。","移除插件",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   if(!remove&&!p.Enabled&&!ReviewImport("确认插件权限",p.Name+"  ·  "+p.Id,p.Permissions(),"同意并启用"))return;
   var next=CopyLibrary();var item=next.Plugins.First(x=>x.Id==p.Id);
   if(remove)next.Plugins.Remove(item);else item.Enabled=!item.Enabled;
   library.Save(next);proxy.Configure(next);RefreshPlugins(p.Id);RefreshStudio();
   pluginStatus.Text="已"+(remove?"移除":item.Enabled?"启用":"停用")+" “"+p.Name+"”。对后续请求生效。";
  }
  void EditWithPlugin(bool prompt){
   var available=library.Data.Plugins.Where(p=>p.Enabled&&p.Hooks.Contains("edit-text")).ToList();
   if(available.Count==0)throw new InvalidOperationException("请先在插件管理中启用提供 edit-text 能力的服务插件。");
   var field=Get<TextBox>(prompt?"PromptEditor":"StyleEditor");
   if(!field.IsEnabled||field.Visibility!=Visibility.Visible)throw new InvalidOperationException("请先选择可编辑的文本字段。");
   var dialog=Sheet("插件处理 · 仅提交当前字段");var grid=Rows(Auto,Auto,Star,Auto);grid.Margin=new Thickness(22);dialog.Content=grid;
   var choose=new ComboBox{ItemsSource=available,SelectedIndex=0};
   Put(grid,choose,0);
   var info=Label("");Put(grid,info,1);
   var split=Columns(-1,12,-1);Put(grid,split,2);
   var before=Input("当前文本",true);before.Text=field.Text;before.IsReadOnly=true;Col(split,before,0);
   var after=Input("插件返回文本",true);after.IsReadOnly=true;Col(split,after,2);
   var apply=MainAction("应用到草稿",delegate{dialog.DialogResult=true;});apply.IsEnabled=false;
   Action reset=delegate{var plugin=(EditorPlugin)choose.SelectedItem;info.Text="仅向 "+plugin.Endpoint+" 发送左侧文字，结果在右侧预览。";apply.IsEnabled=false;after.Clear();};
   reset();choose.SelectionChanged+=delegate{reset();};
   Button run=null;
   run=ActionButton("发送并预览",delegate{
    var p=(EditorPlugin)choose.SelectedItem;string value=before.Text;
    run.IsEnabled=choose.IsEnabled=apply.IsEnabled=false;info.Text="正在等待插件…";after.Clear();
    ThreadPool.QueueUserWorkItem(delegate{
     string output=null,error=null;try{output=p.Edit(value);}catch(Exception ex){error=ex.Message;}
     window.Dispatcher.BeginInvoke(new Action(delegate{
      if(!dialog.IsVisible)return;
      run.IsEnabled=choose.IsEnabled=true;
      if(error!=null){info.Text=error;return;}
      after.Text=output;
      if(output.Length>field.MaxLength){info.Text="结果超出字段上限。";return;}
      if(prompt&&!Store.Variables(value).SequenceEqual(Store.Variables(output))){info.Text="模板变量发生变化，已阻止应用。";return;}
      info.Text="请对照原文与处理结果，确认后再应用。";apply.IsEnabled=true;
     }));
    });
   });
   Put(grid,Actions(run,apply,new Button{Content="取消",IsCancel=true}),3);
   if(dialog.ShowDialog()==true)field.Text=after.Text;
  }
 }
}
