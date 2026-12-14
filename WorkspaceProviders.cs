using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WorldApartAI {
 public sealed partial class Workspace {
  bool listenerDirty,choosingProvider,probing;
  int probeEpoch;
  CancellationTokenSource probeCancel;
  TextBox providerName,tempInput,topInput,maxInput,ruleSecondary;
  CheckBox ruleCase;ComboBox ruleLogic;
  PasswordBox password;
  ComboBox modelId,keyMode,templates;
  ListBox providerList;
  Button removeProvider,listModels,probeChat;
  TextBlock providerNotice,keyNotice,activeName,activeDetail,overviewText;
  ModelProfile editingProvider;
  ScrollViewer profileScroll;

  Brush Paint(string key){return (Brush)window.FindResource(key);}
  Button MainAction(string name,Action action){var b=ActionButton(name,action);b.Style=(Style)window.FindResource("Primary");return b;}
  Button TextLink(string name,Action action){var b=ActionButton(name,action);b.Style=(Style)window.FindResource("Link");return b;}
  TextBlock Note(string text){return new TextBlock{Text=text,Style=(Style)window.FindResource("Subtle"),Margin=new Thickness(0,5,0,5),LineHeight=19};}
  TextBlock Heading(string title){return new TextBlock{Text=title,Style=(Style)window.FindResource("SectionTitle")};}
  Border PanelBox(UIElement content){return new Border{Background=Paint("Paper"),BorderBrush=Paint("Line"),BorderThickness=new Thickness(1),Padding=new Thickness(20,17,20,16),CornerRadius=new CornerRadius(3),Child=content};}
  Grid Columns(params double[] widths){var g=new Grid();foreach(double w in widths)g.ColumnDefinitions.Add(new ColumnDefinition{Width=w<0?new GridLength(-w,GridUnitType.Star):w==0?Auto:new GridLength(w)});return g;}
  static void Col(Grid grid,UIElement child,int index){Grid.SetColumn(child,index);grid.Children.Add(child);}
  StackPanel FieldGroup(string name,FrameworkElement control){var p=new StackPanel();p.Children.Add(Label(name));p.Children.Add(control);return p;}
  static ImageBrush Art(string key){
   using(var source=Assembly.GetExecutingAssembly().GetManifestResourceStream("AIEditor."+key)){
    var image=new BitmapImage();image.BeginInit();image.StreamSource=source;image.CacheOption=BitmapCacheOption.OnLoad;image.EndInit();image.Freeze();
    return new ImageBrush(image){Stretch=Stretch.UniformToFill,AlignmentX=AlignmentX.Center,AlignmentY=AlignmentY.Center};
   }
  }
  void ApplyArtwork(){
   var header=Art("Mountains");
   header.Viewbox=new Rect(0,.115,1,.48);
   Get<Border>("Painting").Background=header;
   var wash=header.Clone();wash.Viewbox=new Rect(0,.38,1,.62);Get<Border>("PaperWash").Background=wash;
   var gallery=Get<ItemsControl>("GalleryItems");
   gallery.SizeChanged+=delegate{
    double available=gallery.ActualWidth;
    if(available>0)gallery.Tag=Math.Max(145,Math.Floor(available/Math.Max(1,Math.Floor(available/170)))-13);
   };
   Get<Border>("JadePanel").Background=Art("Jade");
   var icon=new DrawingGroup();
   using(var dc=icon.Open()){
    dc.DrawRoundedRectangle(Paint("Ink"),null,new Rect(0,0,48,48),8,8);
    dc.DrawEllipse(null,new Pen(Brushes.Wheat,1.4),new Point(24,24),20,20);
    dc.DrawGeometry(null,new Pen(Brushes.Wheat,2),Geometry.Parse("M10 32 L19 14 25 26 30 19 38 32 M13 34 H35"));
    dc.DrawEllipse(Brushes.Coral,null,new Point(28,13),3.5,3.5);
   }
   window.Icon=new DrawingImage(icon);
   Action resize=delegate{
    bool compact=window.ActualHeight<760;
    ((Grid)window.Content).RowDefinitions[0].Height=new GridLength(compact?80:Math.Min(166,window.ActualHeight*.171));
    Get<StackPanel>("Mast").Margin=compact?new Thickness(0,16,0,10):new Thickness(0,32,0,23);
    Text("PageHeading").FontSize=compact?27:36;
    Text("PageNote").Margin=new Thickness(2,compact?4:10,0,0);
   };
   window.SizeChanged+=delegate{resize();};
  }
  void BuildStudioShell(){
   window.Closed+=delegate{if(probeCancel!=null)probeCancel.Cancel();};
   studioTabs=new TabControl();
   Get<Grid>("StudioPage").Children.Add(studioTabs);
   studioTabs.Items.Add(new TabItem{Header="本地代理",Content=Dashboard()});
   studioTabs.Items.Add(new TabItem{Header="请求记录",Content=BuildRecordsPage()});
   Get<Grid>("LorePage").Children.Add(BuildLorePage());
   Get<Grid>("PluginsPage").Children.Add(BuildPlugins());
   Get<TabItem>("ProviderSlot").Content=BuildProviders();
   var tabs=Get<TabControl>("ProviderTabs");
   tabs.SelectionChanged+=delegate(object sender,SelectionChangedEventArgs e){if(e.OriginalSource==tabs&&activePage=="Requests")Show("Requests");};
  }
  void VisitProvider(){
   Get<TabControl>("ProviderTabs").SelectedIndex=0;
   Get<RadioButton>("NavRequests").IsChecked=true;
  }
  static void TextElementDefaults(FrameworkElement element){
   System.Windows.Documents.TextElement.SetFontWeight(element,FontWeights.Normal);
   System.Windows.Documents.TextElement.SetForeground(element,new SolidColorBrush(Color.FromRgb(39,60,56)));
  }
  UIElement Dashboard(){
   var body=new StackPanel{Margin=new Thickness(0,20,4,0)};TextElementDefaults(body);
   var row=Columns(64,-1,0);
   var icon=new Grid{Height=51,Width=51,HorizontalAlignment=HorizontalAlignment.Left};
   icon.Children.Add(new System.Windows.Shapes.Ellipse{Fill=Paint("Ink"),Stroke=Paint("Gold"),StrokeThickness=1.5});
   icon.Children.Add(new System.Windows.Shapes.Ellipse{Margin=new Thickness(4),Stroke=Paint("Gold"),StrokeThickness=.7});
   icon.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse("M0 22 L9 6 15 17 20 10 27 22 M3 23 H25 M6 17 L10 14 12 16 M17 3 A2.8 2.8 0 1 1 16.99 3"),Stroke=Brushes.Wheat,StrokeThickness=1.45,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center});
   Col(row,icon,0);
   var profile=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
   activeName=Heading("");activeName.TextWrapping=TextWrapping.NoWrap;activeName.TextTrimming=TextTrimming.CharacterEllipsis;activeName.Margin=new Thickness(0,0,0,1);profile.Children.Add(activeName);
   activeDetail=Note("");activeDetail.TextWrapping=TextWrapping.NoWrap;activeDetail.TextTrimming=TextTrimming.CharacterEllipsis;profile.Children.Add(activeDetail);Col(row,profile,1);
   proxyState=Label("");proxyState.Margin=new Thickness(0,0,18,0);proxyState.FontWeight=FontWeights.SemiBold;
   startProxy=MainAction("启动代理",delegate{
    if(proxyDirty)throw new InvalidOperationException("供应商有未保存的修改，请先保存并使用方案，或在供应商页撤销修改。");
    if(listenerDirty)SaveListener();
    if(library.LoadError!=null)throw new InvalidDataException(library.LoadError);
    proxy.Start(library.Data);studioNotice.Text="代理已启动。保持编辑器开启，在游戏中使用下方连接地址。";RefreshStudio();
   });
   stopProxy=ActionButton("停止代理",delegate{proxy.Stop();studioNotice.Text="代理已停止。要直接连接模型，请在游戏中改回模型服务地址。";RefreshStudio();});
   var right=Actions(proxyState,TextLink("切换方案",VisitProvider),startProxy,stopProxy);right.VerticalAlignment=VerticalAlignment.Center;Col(row,right,2);
   var summary=PanelBox(row);summary.Padding=new Thickness(20,13,13,13);body.Children.Add(summary);
   var columns=Columns(-1.55,18,-1);columns.Margin=new Thickness(0,18,0,0);body.Children.Add(columns);
   var settings=new StackPanel();Col(columns,PanelBox(settings),0);
   settings.Children.Add(Heading("游戏连接"));
   settings.Children.Add(Label("游戏中的自定义模型地址"));
   var line=Columns(-1,10,0);
   var address=Input("游戏连接地址",false);address.IsReadOnly=true;address.FontFamily=new FontFamily("Consolas");address.FontSize=14;
   window.RegisterName("ProxyAddress",address);Col(line,address,0);
   var copy=ActionButton("复制地址",delegate{Clipboard.SetText(address.Text);studioNotice.Text="已复制当前保存的游戏连接地址。";});copy.Margin=new Thickness(0);Col(line,copy,2);settings.Children.Add(line);
   var portGroup=Actions(Label("监听端口"));portGroup.Margin=new Thickness(0,14,0,6);
   portInput=Input("监听端口",false);portInput.MaxLength=5;portInput.Width=92;portInput.Margin=new Thickness(14,0,12,0);
   portGroup.Children.Add(portInput);portGroup.Children.Add(Note("仅限本机 127.0.0.1"));settings.Children.Add(portGroup);
   captureInput=new CheckBox{Content="记录请求正文",Margin=new Thickness(0,14,0,0)};settings.Children.Add(captureInput);
   settings.Children.Add(Note("正文留在内存中，最多 20 条。保存关闭记录或退出时清空。"));
   settings.Children.Add(Actions(ActionButton("保存代理设置",SaveListener),TextLink("查看请求记录",delegate{studioTabs.SelectedIndex=1;})));
   studioNotice=Note("修改端口会停止代理。使用代理时，请保持编辑器开启。");studioNotice.Foreground=Paint("Emerald");settings.Children.Add(studioNotice);
   var guide=new StackPanel();var guideFrame=PanelBox(guide);guideFrame.Background=new SolidColorBrush(Color.FromRgb(243,238,220));Col(columns,guideFrame,2);
   guide.Children.Add(Heading("初次接入"));
   string[] descriptions={"在「模型供应商」填写服务地址，选择模型并检查连接。","启动代理，把左侧地址复制到游戏的自定义模型设置。","在游戏内交谈。开启记录并保存后，可对照原始与转发内容。"};
   for(int i=0;i<descriptions.Length;i++){
    var stage=Columns(35,-1);stage.Margin=new Thickness(0,9,0,8);
    var number=Heading("壹贰叁"[i].ToString());number.Foreground=Paint("Gold");number.VerticalAlignment=VerticalAlignment.Top;number.FontSize=19;
    Col(stage,number,0);Col(stage,new TextBlock{Text=descriptions[i],TextWrapping=TextWrapping.Wrap,LineHeight=21},1);guide.Children.Add(stage);
   }
   guide.Children.Add(new Border{Height=1,Background=Paint("Line"),Margin=new Thickness(0,10,0,10)});
   overviewText=Note("");guide.Children.Add(overviewText);guide.Children.Add(TextLink("管理世界书  ›",delegate{Get<RadioButton>("NavLore").IsChecked=true;}));
   var bottom=new DockPanel{Margin=new Thickness(0,12,0,6)};
   var restore=TextLink("恢复资料库…",RecoverStudio);DockPanel.SetDock(restore,Dock.Right);bottom.Children.Add(restore);
   bottom.Children.Add(Note("只编辑人物、全局提示词或游戏回复时间时，可以保持代理关闭。"));body.Children.Add(bottom);
   Action dirty=delegate{if(studioLoading)return;listenerDirty=true;studioNotice.Text="尚未保存。复制地址使用已保存端口，停止记录并保存会清空正文。";};
   portInput.TextChanged+=delegate{dirty();};captureInput.Checked+=delegate{dirty();};captureInput.Unchecked+=delegate{dirty();};
   return new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=body};
  }
  void UpdateConnectionState(){
   var profile=ModelProfile.Active(library.Data)??ModelProfile.Legacy(library.Data);
   activeName.Text=profile.Name;activeName.ToolTip=profile.Name;
   activeDetail.Text=(profile.Model==""?"沿用游戏模型 ID":profile.Model)+"   ·   "+profile.Address;
   activeDetail.ToolTip=activeDetail.Text;
   proxyState.Text=proxy.Running?"●  正在监听":"○  未启动";
   proxyState.Foreground=proxy.Running?Paint("Emerald"):Paint("Secondary");
   overviewText.Text="已启用  "+library.Data.Entries.Count(e=>e.Enabled)+" 条世界书    ·    "+library.Data.Plugins.Count(p=>p.Enabled)+" 个插件";
   startProxy.Visibility=proxy.Running?Visibility.Collapsed:Visibility.Visible;
   stopProxy.Visibility=proxy.Running?Visibility.Visible:Visibility.Collapsed;
  }
  void SaveListener(){
   var next=CopyLibrary();int port;
   if(!Int32.TryParse(portInput.Text,out port))throw new InvalidDataException("监听端口需要整数。");
   next.Port=port;next.CaptureRequests=captureInput.IsChecked==true;
   bool running=proxy.Running;library.Save(next);proxy.Configure(next);listenerDirty=false;
   Get<TextBox>("ProxyAddress").Text="http://127.0.0.1:"+next.Port+"/v1";
   studioNotice.Text=running&&!proxy.Running?"端口已保存，代理已停止。请重新启动并更新游戏地址。":"代理设置已保存。";RefreshStudio();
  }
  UIElement BuildProviders(){
   var grid=Columns(203,22,-1);TextElementDefaults(grid);grid.Margin=new Thickness(0,17,0,0);
   var side=Rows(Auto,Star,Auto,Auto,Auto);Col(grid,side,0);
   Put(side,Heading("连接方案"),0);providerList=new ListBox{ItemTemplate=(DataTemplate)window.FindResource("ProviderRow")};Put(side,providerList,1);
   Put(side,Note("从下方选择模板，再新建方案。"),2);
   templates=new ComboBox{ItemsSource=new[]{"LM Studio","Ollama","DeepSeek","OpenAI","自定义兼容接口"},SelectedIndex=0};Put(side,templates,3);
   removeProvider=ActionButton("删除",DeleteProvider);
   Put(side,Actions(ActionButton("新建方案",NewProvider),removeProvider),4);
   var pane=Rows(Star,Auto,Auto);Col(grid,pane,2);
   var form=new StackPanel{Margin=new Thickness(1,0,16,8)};
   profileScroll=new ScrollViewer{Content=form,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};Put(pane,profileScroll,0);
   var first=Columns(-1,14,-2);
   providerName=Input("方案名称",false);providerName.MaxLength=60;upstreamInput=Input("模型服务地址",false);
   Col(first,FieldGroup("方案名称",providerName),0);Col(first,FieldGroup("模型服务地址  ·  OpenAI 兼容接口根地址",upstreamInput),2);form.Children.Add(first);
   lanTrustInput=new CheckBox{Margin=new Thickness(0,9,0,3)};form.Children.Add(lanTrustInput);
   var credentials=Columns(-1,14,-2);
   keyMode=new ComboBox{ItemsSource=new[]{"不发送密钥","使用方案密钥","转发游戏密钥"}};
   password=new PasswordBox{Padding=new Thickness(8,6,8,6),MaxLength=4096,Background=Paint("Paper"),BorderBrush=Paint("Line"),MinHeight=34};
   Col(credentials,FieldGroup("密钥来源",keyMode),0);Col(credentials,FieldGroup("API 密钥",password),2);form.Children.Add(credentials);
   keyNotice=Note("");form.Children.Add(keyNotice);
   modelId=new ComboBox{IsEditable=true,IsTextSearchEnabled=false,StaysOpenOnEdit=true};
   var models=Columns(-1,10,0);Col(models,modelId,0);
   listModels=ActionButton("获取模型",delegate{Probe(false);});listModels.Margin=new Thickness(0);Col(models,listModels,2);
   form.Children.Add(Label("模型 ID  ·  可直接填写，留空使用游戏传来的模型"));form.Children.Add(models);
   waitInput=Input("代理最长等待秒数",false);tempInput=Input("温度",false);topInput=Input("Top P",false);maxInput=Input("最大输出 token",false);
   var parameters=Columns(-1,10,-1,10,-1,10,-1);
   Col(parameters,FieldGroup("代理等待（秒）",waitInput),0);Col(parameters,FieldGroup("温度  0–2",tempInput),2);
   Col(parameters,FieldGroup("Top P  0–1",topInput),4);Col(parameters,FieldGroup("最大输出量",maxInput),6);
   form.Children.Add(parameters);
   form.Children.Add(Note("采样和输出上限（token）留空沿用游戏请求，仅覆盖普通对话。代理与游戏分别计时，先到期的一方结束等待。"));
   form.Children.Add(Note("切换方案或地址会停止代理。保存后在工作台启动，游戏只需连接工作台的本机地址。"));
   providerNotice=Note("");providerNotice.Foreground=Paint("Emerald");Put(pane,providerNotice,1);
   probeChat=ActionButton("测试对话",delegate{Probe(true);});
   Put(pane,Actions(MainAction("保存并使用",SaveProxy),probeChat,TextLink("撤销修改",delegate{RefreshProfiles();}),TextLink("返回工作台",delegate{Get<RadioButton>("NavStudio").IsChecked=true;})),2);
   providerList.SelectionChanged+=delegate{
    if(choosingProvider||providerList.SelectedItem==null)return;
    if(!DropProviderDraft()){choosingProvider=true;providerList.SelectedItem=editingProvider;choosingProvider=false;return;}
    FillProfile((ModelProfile)providerList.SelectedItem);
   };
   upstreamInput.TextChanged+=delegate{
    if(studioLoading)return;
    lanTrustDraft="";lanTrustInput.IsChecked=false;UpdateTrust();
    password.Clear();keyMode.SelectedIndex=0;modelId.ItemsSource=null;modelId.Text="";UpdateKeyHint();DirtyProvider();
    providerNotice.Text="地址已改动，密钥、模型及局域网授权已重置。";
   };
   lanTrustInput.Checked+=delegate{if(!studioLoading){lanTrustDraft=ProxyServer.LanHttpOrigin(upstreamInput.Text.Trim())??"";DirtyProvider();}};
   lanTrustInput.Unchecked+=delegate{if(!studioLoading){lanTrustDraft="";DirtyProvider();}};
   foreach(var t in new[]{providerName,waitInput,tempInput,topInput,maxInput})t.TextChanged+=delegate{DirtyProvider();};
   password.PasswordChanged+=delegate{DirtyProvider();};
   modelId.AddHandler(TextBox.TextChangedEvent,new TextChangedEventHandler(delegate{DirtyProvider();}));
   keyMode.SelectionChanged+=delegate{if(!studioLoading){password.Clear();UpdateKeyHint();DirtyProvider();}};
   return grid;
  }
  void DirtyProvider(){if(studioLoading)return;probeEpoch++;proxyDirty=true;providerNotice.Text="方案尚未保存。切换连接后请在工作台重新启动代理。";}
  void UpdateKeyHint(){
   password.IsEnabled=keyMode.SelectedIndex==1;
   keyNotice.Text=keyMode.SelectedIndex==2?"收到的游戏密钥会转发给上方服务。获取模型和测试对话时不读取游戏密钥。":
    keyMode.SelectedIndex==0?"不向上游发送密钥。保存此选项会清除此方案已存密钥。":
    editingProvider.Cipher!=""&&editingProvider.Address==upstreamInput.Text.Trim().TrimEnd('/')?"已有加密密钥。留空保留，输入新密钥可替换。":"仅填密钥本身。保存时绑定当前 Windows 用户和服务地址。";
  }
  void UpdateTrust(){
   UpdateLanTrust();lanTrustInput.Visibility=lanTrustInput.IsEnabled?Visibility.Visible:Visibility.Collapsed;
   if(lanTrustInput.IsEnabled)((TextBlock)lanTrustInput.Content).Text+="  ·  对话和密钥将明文发送";
  }
  void FillProxy(){
   studioLoading=true;
   portInput.Text=library.Data.Port.ToString();captureInput.IsChecked=library.Data.CaptureRequests;
   Get<TextBox>("ProxyAddress").Text="http://127.0.0.1:"+library.Data.Port+"/v1";
   studioLoading=false;listenerDirty=false;RefreshProfiles();
  }
  void RefreshProfiles(){
   var data=library.Data;var active=ModelProfile.Active(data)??ModelProfile.Legacy(data);
   choosingProvider=true;
   foreach(var p in data.Providers)p.InUse=p.Id==active.Id;
   active.InUse=true;
   providerList.ItemsSource=data.Providers.Count>0?data.Providers:new List<ModelProfile>{active};providerList.SelectedItem=active;
   choosingProvider=false;FillProfile(active);
  }
  void FillProfile(ModelProfile p){
   probeEpoch++;editingProvider=p;studioLoading=true;
   try{
    providerName.Text=p.Name;upstreamInput.Text=p.Address;waitInput.Text=p.WaitSeconds.ToString();
    modelId.ItemsSource=null;modelId.Text=p.Model;password.Clear();
    keyMode.SelectedIndex=p.ForwardGameKey?2:p.Cipher.Length!=0?1:0;UpdateKeyHint();
    tempInput.Text=Convert.ToString(p.Temperature,CultureInfo.InvariantCulture);topInput.Text=Convert.ToString(p.TopP,CultureInfo.InvariantCulture);maxInput.Text=p.MaxTokens.ToString();
    bool currentRoute=p.Id==library.Data.ActiveProfile||library.Data.Providers.Count==0&&providerList.SelectedItem==p;
    lanTrustDraft=currentRoute?library.Data.TrustedLanHttpOrigin??"":"";UpdateTrust();lanTrustInput.IsChecked=lanTrustDraft!="";
    removeProvider.IsEnabled=!currentRoute&&library.Data.Providers.Any(x=>x.Id==p.Id);
    providerNotice.Text=currentRoute?"正在使用此方案。测试对话会向所选服务发送一条简短消息。":"当前仅预览，保存后将使用此方案。";
    profileScroll.ScrollToTop();proxyDirty=false;
   }finally{studioLoading=false;}
  }
  bool DropProviderDraft(){return !proxyDirty||MessageBox.Show(window,"放弃尚未保存的方案修改？","切换方案",MessageBoxButton.YesNo)==MessageBoxResult.Yes;}
  void NewProvider(){
   if(!DropProviderDraft())return;
   int i=templates.SelectedIndex;var name=templates.SelectedItem.ToString();
   var p=new ModelProfile{Name=name,Address=new[]{"http://127.0.0.1:1234/v1","http://127.0.0.1:11434/v1","https://api.deepseek.com","https://api.openai.com/v1",""}[i]};
   int n=1;while(providerList.Items.Cast<ModelProfile>().Any(x=>x.Name==p.Name))p.Name=name+" "+(++n);
   providerList.SelectedIndex=-1;FillProfile(p);if(i==2||i==3)keyMode.SelectedIndex=1;DirtyProvider();providerName.Focus();
  }
  void DeleteProvider(){
   var next=CopyLibrary();
   if(next.ActiveProfile==editingProvider.Id||next.Providers.Count<2)throw new InvalidOperationException("请先切换到其他方案。");
   if(MessageBox.Show(window,"移除 “"+editingProvider.Name+"” 和该方案的密钥？上一版资料库备份仍会保留。","删除方案",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   next.Providers.RemoveAll(p=>p.Id==editingProvider.Id);library.Save(next);RefreshProfiles();
  }
  static double? Number(TextBox input){
   double n;if(String.IsNullOrWhiteSpace(input.Text))return null;
   if(!Double.TryParse(input.Text.Trim(),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out n))throw new InvalidDataException("温度与 Top P 请填写小数，使用英文小数点。");
   return n;
  }
  ModelProfile ReadProfile(){
   var p=Json.Read<ModelProfile>(Json.Write(editingProvider));int n;
   p.Name=providerName.Text.Trim();p.Address=upstreamInput.Text.Trim().TrimEnd('/');p.Model=modelId.Text.Trim();
   if(!Int32.TryParse(waitInput.Text,out p.WaitSeconds))throw new InvalidDataException("代理等待时间需要填写 30–1800 秒。");
   p.Temperature=Number(tempInput);p.TopP=Number(topInput);p.MaxTokens=null;
   if(!String.IsNullOrWhiteSpace(maxInput.Text)){if(!Int32.TryParse(maxInput.Text,out n))throw new InvalidDataException("输出上限需要整数。");p.MaxTokens=n;}
   p.ForwardGameKey=keyMode.SelectedIndex==2;
   if(keyMode.SelectedIndex!=1||p.Address!=editingProvider.Address)p.Cipher="";
   if(keyMode.SelectedIndex==1){
    if(password.Password.Length>0)p.SetKey(password.Password);
    if(p.Cipher.Length==0)throw new InvalidDataException("请输入此地址的方案密钥，或切换密钥来源。");
   }
   p.Check(library.Data.Port);return p;
  }
  void SaveProxy(){
   var next=CopyLibrary();var p=ReadProfile();
   if(next.Providers.Count==0&&providerList.Items.Count==1){
    var previous=(ModelProfile)providerList.Items[0];if(previous.Id!=p.Id)next.Providers.Add(previous);
   }
   p.Select(next,lanTrustInput.IsChecked==true?lanTrustDraft:"");
   bool wasRunning=proxy.Running;library.Save(next);proxy.Configure(next);RefreshProfiles();RefreshStudio();
   providerNotice.Text=wasRunning&&!proxy.Running?"方案已保存，代理已停止，请在工作台重新启动。":"已保存并使用 “"+p.Name+"”。";
   studioNotice.Text=providerNotice.Text;
  }
  void Probe(bool chat){
   if(probing){if(probeCancel!=null)probeCancel.Cancel();providerNotice.Text="正在取消检查…";return;}
   var p=ReadProfile();string trust=lanTrustDraft;int port=library.Data.Port;
   ProxyServer.ValidateUpstream(p.Address,port,trust);
   if(chat&&p.Model.Length==0)throw new InvalidDataException("请先选择或填写测试用的模型 ID。");
   if(chat&&MessageBox.Show(window,"向 "+p.Address+" 的模型 "+p.Model+" 发送 “Reply with OK.”？可能产生少量费用，不包含游戏对话。","测试对话",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   probing=true;int epoch=++probeEpoch;
   var cancel=probeCancel=new CancellationTokenSource();
   listModels.IsEnabled=false;probeChat.Content="取消检查";providerNotice.Text=chat?"正在等待测试回复，最长 "+p.WaitSeconds+" 秒…":"正在获取模型…";
   ThreadPool.QueueUserWorkItem(delegate{
    var clock=Stopwatch.StartNew();List<string> models=null;string error=null;
    try{models=p.Probe(port,trust,chat,cancel.Token);}catch(Exception ex){error=ex.Message;}
    clock.Stop();
    window.Dispatcher.BeginInvoke(new Action(delegate{
     probing=false;listModels.IsEnabled=true;probeChat.Content="测试对话";probeCancel=null;
     bool cancelled=cancel.IsCancellationRequested;cancel.Dispose();
     if(cancelled){providerNotice.Text="已取消检查。";return;}if(epoch!=probeEpoch)return;
     if(error!=null){providerNotice.Text=error;return;}
     if(!chat){
      studioLoading=true;try{modelId.ItemsSource=models;modelId.Text=p.Model;}finally{studioLoading=false;}
      if(models.Count>0&&activePage=="Requests"&&Get<TabControl>("ProviderTabs").SelectedIndex==0)modelId.IsDropDownOpen=true;
     }
     providerNotice.Text=(chat?"对话接口已返回正文":"服务可达，共 "+models.Count+" 个模型")+"  ·  "+clock.ElapsedMilliseconds+" ms";
    }));
   });
  }
 }
}
