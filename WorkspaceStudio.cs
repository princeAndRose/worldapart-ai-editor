using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
namespace WorldApartAI {
 public sealed partial class Workspace {
  string planProofFolder;StudioLibrary library;ProxyServer proxy=new ProxyServer();bool studioLoading,proxyDirty,loreDirty;int seenRevision=-1;
  ScrollViewer loreScroll;TabControl studioTabs;TextBox upstreamInput,portInput,waitInput,budgetInput,ruleName,ruleKeys,ruleSystem,ruleText,rulePriority,requestText;
  CheckBox captureInput,lanTrustInput,ruleEnabled,ruleAlways,ruleAll;ComboBox ruleScope,requestView;ListBox loreList,requestList;
  string lanTrustDraft="";
  TextBlock proxyState,studioNotice,requestSummary,loreNotice;Button startProxy,stopProxy;List<LoreEntry> loreDraft;LoreEntry editingRule;RequestRecord selectedRequest;
  static TextBlock Label(string text){return new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,5)};}
  static TextBox Input(string name,bool multiline){var text=new TextBox{AcceptsReturn=multiline,TextWrapping=multiline?TextWrapping.Wrap:TextWrapping.NoWrap,VerticalScrollBarVisibility=multiline?ScrollBarVisibility.Auto:ScrollBarVisibility.Hidden,VerticalContentAlignment=multiline?VerticalAlignment.Top:VerticalAlignment.Center};System.Windows.Automation.AutomationProperties.SetName(text,name);return text;}
  Button ActionButton(string text,Action action){var button=new Button{Content=text,Margin=new Thickness(0,0,8,0)};button.Click+=delegate{Guard(action);};return button;}
  static StackPanel Actions(params UIElement[] items){var panel=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,10,0,10)};foreach(var item in items)panel.Children.Add(item);return panel;}
  static Grid Rows(params GridLength[] sizes){var grid=new Grid();foreach(var size in sizes)grid.RowDefinitions.Add(new RowDefinition{Height=size});return grid;}
  static void Put(Grid grid,UIElement child,int row){Grid.SetRow(child,row);grid.Children.Add(child);}
  static readonly GridLength Auto=GridLength.Auto,Star=new GridLength(1,GridUnitType.Star);
  StudioSettings CopyLibrary(){return Json.Read<StudioSettings>(Json.Write(library.Data));}
  void InitializeStudio(bool testMode){
   string root=testMode?Path.Combine(testHome,"studio"):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WorldApart.AI.Editor");
   library=new StudioLibrary(Path.Combine(root,"studio-v2.json"),Path.Combine(root,"studio.json"));loreDraft=Json.Read<List<LoreEntry>>(Json.Write(library.Data.Entries));
   BuildStudioShell();
   var tools=(StackPanel)Button("BackGallery").Parent;
   tools.Children.Insert(1,Actions(ActionButton("人物方案…",OpenPlans),ActionButton("设定预览",LocalNpcPreview)));
   tools.Children.Insert(2,Actions(ActionButton("导入角色卡",ImportCard),ActionButton("导出角色卡",ExportCard)));
   tools.Children.Insert(3,TextLink("插件处理当前字段…",delegate{EditWithPlugin(false);}));
   var extensionAction=TextLink("插件处理…",delegate{EditWithPlugin(true);});extensionAction.Margin=new Thickness(12,0,0,0);
   ((StackPanel)Button("UndoPrompt").Parent).Children.Add(extensionAction);
   foreach(var item in tools.Children.OfType<StackPanel>())item.Margin=new Thickness(0,2,0,4);
   var nav=Get<RadioButton>("NavStudio");
   window.Closing+=delegate(object sender,CancelEventArgs e){if(e.Cancel)return;if((proxy.Running||proxyDirty||listenerDirty||loreDirty)&&MessageBox.Show(window,(proxy.Running?"关闭会停止代理并中断进行中的请求。游戏若仍连接代理，将无法收到回复。\n":"")+(proxyDirty||listenerDirty||loreDirty?"未保存的工作台设置将丢失。\n":"")+"确定关闭？","关闭编辑器",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)e.Cancel=true;};
   window.Closed+=delegate{proxy.Dispose();};FillProxy();RefreshLoreList(null);RefreshPlugins(null);if(library.LoadError!=null){message=library.LoadError;studioNotice.Text=library.LoadError;}RefreshStudio();nav.IsChecked=true;
  }
  void RecoverStudio(){if(proxy.Running)throw new InvalidOperationException("请先停止代理。");bool backup=File.Exists(library.PathName+".bak");var choice=MessageBox.Show(window,(backup?"选择“是”：从上一版备份恢复。\n选择“否”：重建空资料库（备份也损坏时使用）。\n选择“取消”：保留现状。\n":"没有上一版备份，重建空资料库？\n")+"当前文件另存保留，未保存工作台设置会丢弃。游戏补丁不变。","恢复资料库",backup?MessageBoxButton.YesNoCancel:MessageBoxButton.YesNo,MessageBoxImage.Question);if(choice==MessageBoxResult.Cancel||(!backup&&choice!=MessageBoxResult.Yes))return;library.Recover(backup&&choice==MessageBoxResult.Yes);loreDraft=Json.Read<List<LoreEntry>>(Json.Write(library.Data.Entries));RefreshLoreList(null);FillProxy();RefreshPlugins(null);RefreshStudio();budgetInput.Text=library.Data.Budget.ToString();proxyDirty=false;loreDirty=false;studioNotice.Text="资料库已恢复，插件已停用。局域网 HTTP 需重新授权。";loreNotice.Text="已读取恢复后的世界书。";message="资料库已恢复。";Refresh();}
  void UpdateLanTrust(){string origin=ProxyServer.LanHttpOrigin(upstreamInput.Text.Trim());lanTrustInput.IsEnabled=origin!=null;lanTrustInput.Content=new TextBlock{Text=origin==null?"局域网 HTTP 授权（填写私有 IPv4 地址后可选）":"我信任此局域网 HTTP 服务："+origin,TextWrapping=TextWrapping.Wrap};}
  UIElement BuildRecordsPage(){var grid=Rows(Auto,Star);grid.Margin=new Thickness(0,5,0,0);Put(grid,Actions(ActionButton("清空请求记录",delegate{proxy.Clear();selectedRequest=null;requestText.Text="";RefreshStudio();}),ActionButton("本地试匹配…",TryLore)),0);
   var split=new Grid();split.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(210)});split.ColumnDefinitions.Add(new ColumnDefinition());Put(grid,split,1);
   requestList=new ListBox{Margin=new Thickness(0,0,12,0)};split.Children.Add(requestList);var detail=Rows(Auto,Auto,Star,Auto);Grid.SetColumn(detail,1);split.Children.Add(detail);
   requestSummary=Label("还没有经过代理的请求。启用“记录请求正文”，启动代理并连接游戏后发起交谈。");Put(detail,requestSummary,0);
   requestView=new ComboBox{ItemsSource=new[]{"游戏原始请求 · 按消息阅读","实际转发内容 · 按消息阅读","世界书、插件与模型参数","游戏原始 JSON","实际转发 JSON"},SelectedIndex=0,Margin=new Thickness(0,6,0,10)};Put(detail,requestView,1);
   requestText=Input("请求内容",true);requestText.IsReadOnly=true;Put(detail,requestText,2);
   Put(detail,Actions(ActionButton("复制当前内容",delegate{if(requestText.Text.Length>0)Clipboard.SetText(requestText.Text);}),ActionButton("查找…",delegate{string q=AskText("查找请求内容","输入要查找的文字","");if(String.IsNullOrEmpty(q))return;int start=requestText.SelectionStart+requestText.SelectionLength;int index=requestText.Text.IndexOf(q,start,StringComparison.OrdinalIgnoreCase);if(index<0)index=requestText.Text.IndexOf(q,StringComparison.OrdinalIgnoreCase);if(index<0){requestSummary.Text="当前内容未找到："+q;return;}requestText.Focus();requestText.Select(index,q.Length);requestText.ScrollToLine(requestText.GetLineIndexFromCharacterIndex(index));})),3);
   requestList.SelectionChanged+=delegate{selectedRequest=requestList.SelectedItem as RequestRecord;ShowRecord();};requestView.SelectionChanged+=delegate{ShowRecord();};return grid;
  }
  void ShowRecord(){if(requestText==null)return;if(selectedRequest==null){requestText.Text="";return;}var r=selectedRequest;bool maintenance=r.Rules.StartsWith(PromptTrace.MemoryMaintenanceNote,StringComparison.Ordinal);requestSummary.Text=r.Time.ToString("HH:mm:ss")+" · "+r.Id+" · "+r.Status+" · "+(r.Milliseconds/1000.0).ToString("0.0")+" 秒\n"+(maintenance?r.Rules.Split('\n')[0]:(r.Before==r.After?"原样转发":r.Characters==0?"已应用模型设置":"加入 "+r.Characters+" 字符")+"。上游服务可能继续套用模型模板；此处不推断游戏当前人物。");
   switch(requestView.SelectedIndex){case 1:requestText.Text=PromptTrace.Readable(r.After);break;case 2:requestText.Text=(maintenance?"":"命中的世界书与插件文字在末尾用户消息之前加入。\n\n")+r.Rules;break;case 3:requestText.Text=r.Before;break;case 4:requestText.Text=r.After;break;default:requestText.Text=PromptTrace.Readable(r.Before);break;}
  }
  void RefreshStudio(){if(library==null||proxyState==null)return;UpdateConnectionState();
   if(seenRevision!=proxy.Revision){seenRevision=proxy.Revision;string id=selectedRequest==null?null:selectedRequest.Id;var items=proxy.Snapshot();requestList.ItemsSource=items;requestList.SelectedItem=items.FirstOrDefault(r=>r.Id==id)??items.FirstOrDefault();if(items.Count==0){selectedRequest=null;requestText.Text="";requestSummary.Text="还没有请求记录。启用记录并让游戏通过代理发起交谈；清空记录不会删除游戏聊天。";}}
  }
  UIElement BuildLorePage(){var grid=Rows(Auto,Star,Auto);loreNotice=Label("按请求文本匹配，不读取地点或好感度。");
   var bar=new DockPanel{Margin=new Thickness(0,0,0,8)};var files=Actions(ActionButton("导入世界书",ImportLore),ActionButton("导出 JSON",ExportLore));DockPanel.SetDock(files,Dock.Right);bar.Children.Add(files);bar.Children.Add(loreNotice);Put(grid,bar,0);
   var split=new Grid();split.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(180)});split.ColumnDefinitions.Add(new ColumnDefinition());Put(grid,split,1);loreList=new ListBox{Margin=new Thickness(0,0,12,0)};split.Children.Add(loreList);
   var form=new StackPanel{Margin=new Thickness(8,0,16,0)};loreScroll=new ScrollViewer{Content=form,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};Grid.SetColumn(loreScroll,1);split.Children.Add(loreScroll);
   var title=Columns(-1,14,95,16,0);
   ruleName=Input("世界书名称",false);ruleName.MaxLength=80;
   rulePriority=Input("世界书优先级",false);rulePriority.ToolTip="数字越大越先加入，同级按条目 ID 排序";
   ruleEnabled=new CheckBox{Content="启用此条目",Margin=new Thickness(0,24,2,0),VerticalAlignment=VerticalAlignment.Center};
   Col(title,FieldGroup("条目名称",ruleName),0);Col(title,FieldGroup("优先级",rulePriority),2);Col(title,ruleEnabled,4);form.Children.Add(title);
   ruleText=Input("世界书正文",true);ruleText.Height=125;ruleText.MaxLength=12000;
   form.Children.Add(FieldGroup("加入的提示词正文  ·  最多 12000 字符",ruleText));
   ruleKeys=Input("触发关键词",true);ruleKeys.Height=55;
   ruleAlways=new CheckBox{Content="不要求关键词",Margin=new Thickness(0,0,16,0)};
   ruleAll=new CheckBox{Content="全部命中",Margin=new Thickness(0,0,16,0)};
   ruleCase=new CheckBox{Content="区分大小写"};
   form.Children.Add(FieldGroup("关键词  ·  用逗号或换行分隔，默认任意命中",ruleKeys));
   form.Children.Add(Actions(ruleAlways,ruleAll,ruleCase));
   ruleSystem=Input("系统文本条件",false);ruleSystem.MaxLength=200;
   form.Children.Add(FieldGroup("系统文本须包含  ·  可选，始终检查 system 和 developer 消息",ruleSystem));
   ruleSecondary=Input("次要关键词",true);ruleSecondary.Height=48;
   form.Children.Add(FieldGroup("次要关键词  ·  留空不限制，常驻条目忽略此项",ruleSecondary));
   var conditions=Columns(-1,12,-1);
   ruleLogic=new ComboBox{ItemsSource=new[]{"至少命中一个","至少一个未命中","全部未命中","必须全部命中"}};
   ruleScope=new ComboBox{ItemsSource=new[]{"最后一条玩家消息","最近四条玩家消息"},SelectedIndex=0};
   Col(conditions,FieldGroup("次要关键词条件",ruleLogic),0);Col(conditions,FieldGroup("检查的消息范围",ruleScope),2);form.Children.Add(conditions);
   foreach(var t in new[]{ruleName,ruleSystem,ruleKeys,rulePriority,ruleText,ruleSecondary})t.TextChanged+=delegate{UpdateLoreDraft();};foreach(var c in new[]{ruleEnabled,ruleAlways,ruleAll,ruleCase}){c.Checked+=delegate{UpdateLoreDraft();};c.Unchecked+=delegate{UpdateLoreDraft();};}ruleLogic.SelectionChanged+=delegate{UpdateLoreDraft();};ruleScope.SelectionChanged+=delegate{UpdateLoreDraft();};
   loreList.SelectionChanged+=delegate{editingRule=loreList.SelectedItem as LoreEntry;FillRule();};loreList.ItemsSource=loreDraft;
   var bottom=new StackPanel();var controls=Actions(ActionButton("新建条目",delegate{var e=new LoreEntry{Enabled=false};loreDraft.Add(e);RefreshLoreList(e);MarkLoreDirty();}),ActionButton("删除条目",delegate{if(editingRule==null)return;if(MessageBox.Show(window,"从世界书草稿中移除此条目？保存后生效。","删除条目",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;loreDraft.Remove(editingRule);RefreshLoreList(null);MarkLoreDirty();}),MainAction("保存世界书",SaveLore),ActionButton("试匹配…",TryLore));bottom.Children.Add(controls);
   var budgetRow=Actions(Label("世界书总预算（字符，0 表示不插入）  "));budgetInput=Input("世界书字符预算",false);budgetInput.Width=86;budgetInput.Text=library.Data.Budget.ToString();budgetInput.TextChanged+=delegate{MarkLoreDirty();};budgetRow.Children.Add(budgetInput);form.Children.Add(budgetRow);form.Children.Add(Label("优先级高的条目先加入。预算包含标题和分隔符，超出时整条跳过。插件有独立预算。"));Put(grid,bottom,2);FillRule();return grid;
  }
  void MarkLoreDirty(){loreDirty=true;if(loreNotice!=null)loreNotice.Text="世界书有未保存修改；正在执行的请求继续使用原规则。";}
  void RefreshLoreList(LoreEntry select){loreList.ItemsSource=null;loreList.ItemsSource=loreDraft;loreList.SelectedItem=select??loreDraft.FirstOrDefault();}
  void FillRule(){studioLoading=true;try{var e=editingRule;ruleCase.IsChecked=e!=null&&e.CaseSensitive;ruleSecondary.Text=e==null?"":e.Secondary;ruleLogic.SelectedIndex=e==null?0:e.Logic;ruleName.Text=e==null?"":e.Name;ruleSystem.Text=e==null?"":e.SystemMatch;ruleKeys.Text=e==null?"":e.Keywords;ruleText.Text=e==null?"":e.Content;rulePriority.Text=e==null?"0":e.Priority.ToString();ruleEnabled.IsChecked=e!=null&&e.Enabled;ruleAlways.IsChecked=e!=null&&e.Always;ruleAll.IsChecked=e!=null&&e.MatchAll;ruleScope.SelectedIndex=e!=null&&e.Scope=="recent-users"?1:0;foreach(var control in new Control[]{ruleSecondary,ruleLogic,ruleCase,ruleName,ruleSystem,ruleKeys,ruleText,rulePriority,ruleEnabled,ruleAlways,ruleAll,ruleScope})control.IsEnabled=e!=null;}finally{studioLoading=false;}if(loreScroll!=null)loreScroll.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(delegate{loreScroll.ScrollToTop();}));}
  void UpdateLoreDraft(){if(studioLoading||editingRule==null)return;var e=editingRule;e.CaseSensitive=ruleCase.IsChecked==true;e.Secondary=ruleSecondary.Text;e.Logic=ruleLogic.SelectedIndex;e.Name=ruleName.Text;e.SystemMatch=ruleSystem.Text;e.Keywords=ruleKeys.Text;e.Content=ruleText.Text;e.Enabled=ruleEnabled.IsChecked==true;e.Always=ruleAlways.IsChecked==true;e.MatchAll=ruleAll.IsChecked==true;e.Scope=ruleScope.SelectedIndex==1?"recent-users":"last-user";int priority;e.Priority=Int32.TryParse(rulePriority.Text,out priority)?priority:10001;MarkLoreDirty();loreNotice.Text="世界书有未保存修改；正在执行的请求继续使用原规则。";loreList.Items.Refresh();}
  StudioSettings LoreConfig(){var next=CopyLibrary();int budget;if(!Int32.TryParse(budgetInput.Text,out budget))throw new InvalidDataException("字符预算需要整数。");next.Budget=budget;next.Entries=Json.Read<List<LoreEntry>>(Json.Write(loreDraft));StudioLibrary.Validate(next);return next;}
  void SaveLore(){var next=LoreConfig();library.Save(next);proxy.Configure(next);loreDirty=false;loreNotice.Text="已保存。新条目和修改从下一条代理请求开始生效。";}
  string AskText(string title,string hint,string initial){var dialog=new Window{Background=(Brush)window.FindResource("Paper"),Title=title,Owner=window,Width=490,Height=240,WindowStartupLocation=WindowStartupLocation.CenterOwner,Resources=window.Resources,FontFamily=window.FontFamily};var panel=new StackPanel{Margin=new Thickness(20)};dialog.Content=panel;panel.Children.Add(Label(hint));var text=Input(title,false);text.Text=initial;panel.Children.Add(text);var ok=new Button{Content="确定",IsDefault=true};var cancel=new Button{Content="取消",IsCancel=true};ok.Click+=delegate{dialog.DialogResult=true;};panel.Children.Add(Actions(ok,cancel));return dialog.ShowDialog()==true?text.Text:null;}
  void LocalNpcPreview(){if(current==null)return;var plan=CharacterPlan.Capture(store,current.Id,"预览");ShowText("本地人物设定 · "+current.Name,"来自当前草稿，不含游戏运行时的关系状态、任务或聊天历史，不是实际发送请求。",String.Join("\n\n",plan.Values.Select(v=>v.Key+"\n"+v.Value)));}
  void ShowText(string title,string hint,string value){var dialog=new Window{Owner=window,Title=title,Width=850,Height=620,MinWidth=600,MinHeight=400,WindowStartupLocation=WindowStartupLocation.CenterOwner,Resources=window.Resources,FontFamily=window.FontFamily};var grid=Rows(Auto,Star,Auto);grid.Background=(Brush)window.FindResource("Paper");grid.Margin=new Thickness(20);dialog.Background=(Brush)window.FindResource("Paper");dialog.Content=grid;Put(grid,Label(hint),0);var text=Input(title,true);text.IsReadOnly=true;text.Text=value;Put(grid,text,1);var close=new Button{Content="关闭",IsCancel=true};Put(grid,Actions(close),2);dialog.ShowDialog();}
  void TryLore(){var config=LoreConfig();var dialog=new Window{Background=(Brush)window.FindResource("Paper"),Owner=window,Title="本地试匹配 · 不发送请求",Width=900,Height=680,MinWidth=700,MinHeight=500,WindowStartupLocation=WindowStartupLocation.CenterOwner,Resources=window.Resources,FontFamily=window.FontFamily};var grid=Rows(Auto,Star,Auto,Star);grid.Margin=new Thickness(20);dialog.Content=grid;Put(grid,Label("粘贴 Chat Completions JSON。试用世界书草稿、已保存的模型设置和本地规则，不连接模型或插件服务。"),0);var input=Input("试匹配 JSON",true);input.Text=selectedRequest==null?"{\"messages\":[{\"role\":\"system\",\"content\":\"你是客栈掌柜\"},{\"role\":\"user\",\"content\":\"聊聊客栈\"}]}" :selectedRequest.Before;Put(grid,input,1);var output=Input("匹配结果",true);output.IsReadOnly=true;Put(grid,output,3);Put(grid,Actions(ActionButton("试匹配",delegate{var trace=PromptTrace.Build(input.Text,config);output.Text=String.Join("\n",trace.Decisions)+"\n\n加入 "+trace.AddedCharacters+" 字符\n\n"+PromptTrace.Readable(trace.After);})),2);dialog.ShowDialog();}
  void OpenPlans(){if(current==null)return;int id=current.Id;var npc=current;var dialog=new Window{Owner=window,Title=npc.Name+" · 人物方案",Width=900,Height=650,MinWidth=760,MinHeight=500,WindowStartupLocation=WindowStartupLocation.CenterOwner,Resources=window.Resources,FontFamily=window.FontFamily};var grid=Rows(Auto,Star,Auto);grid.Background=(Brush)window.FindResource("Paper");grid.Margin=new Thickness(20);dialog.Background=(Brush)window.FindResource("Paper");dialog.Content=grid;
   Put(grid,Label(npc.Name+" / "+npc.Title+" / 配置 ID "+id+"\n方案包含此人物全部可编辑字段与语言；保存方案包含当前草稿。应用会替换此人物草稿，游戏生效仍需保存补丁并重启。"),0);
   var split=new Grid();split.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(200)});split.ColumnDefinitions.Add(new ColumnDefinition());Put(grid,split,1);var list=new ListBox{Margin=new Thickness(0,0,12,0)};split.Children.Add(list);var detail=Input("人物方案差异",true);detail.IsReadOnly=true;Grid.SetColumn(detail,1);split.Children.Add(detail);CharacterPlan selected=null;List<EditChange> changes=null;
   Action refresh=delegate{list.ItemsSource=library.Data.Plans.Where(p=>p.NpcId==id).ToList();list.SelectedIndex=0;if(list.Items.Count==0)detail.Text="还没有此人物的方案。可将当前人物草稿保存为第一份方案。";};
   list.SelectionChanged+=delegate{selected=list.SelectedItem as CharacterPlan;changes=null;if(selected==null)return;try{var preview=new Store(store.Root,catalog,new MemoryPrefs());store.CopyDraftTo(preview);var baseline=new DraftState(preview);selected.Apply(preview,id);changes=baseline.Changes();detail.Text=changes.Count==0?"与当前人物草稿一致。":String.Join("\n\n",changes.Select(c=>c.Title+"\n当前草稿："+c.Before+"\n方案："+c.After));}catch(Exception ex){detail.Text=ex.Message;}};
   Put(grid,Actions(ActionButton("保存为新方案…",delegate{string name=AskText("保存人物方案","名称（包含当前人物未保存修改）",npc.Name+" · "+DateTime.Now.ToString("MM-dd HH:mm"));if(name==null)return;var next=CopyLibrary();if(next.Plans.Any(p=>p.NpcId==id&&p.Name==name.Trim()))throw new InvalidDataException("此人物已有同名方案，请使用不同名称。");next.Plans.Add(CharacterPlan.Capture(store,id,name));library.Save(next);refresh();}),ActionButton("删除方案",delegate{if(selected==null)return;if(MessageBox.Show(dialog,"删除方案“"+selected.Name+"”？原游戏配置不变，资料库上一版保留在 studio-v2.json.bak。","删除方案",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;var next=CopyLibrary();next.Plans.RemoveAll(p=>p.Id==selected.Id);library.Save(next);refresh();}),ActionButton("应用到此人物草稿",delegate{if(selected==null||changes==null)throw new InvalidOperationException("请选择兼容的方案并检查差异。");selected.Apply(store,id);Filter();FillNpc();Refresh();message="已应用人物方案；退出游戏后保存补丁，再重新启动游戏。";Refresh();dialog.Close();})),2);refresh();if(planProofFolder!=null){dialog.Show();RenderDialogProof(dialog,planProofFolder,"21-character-plans");dialog.Close();}else dialog.ShowDialog();
  }
 }
}
