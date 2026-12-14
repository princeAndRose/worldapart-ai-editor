using System;
using System.Drawing;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace WorldApartAI {
 sealed partial class Desktop : Form {
  const string Origin="https://lingshu.local/";
  readonly WebView2 view=new WebView2();
  readonly Studio studio;
  WorkshopArt art;
  readonly string folder;
  readonly bool verify;
  [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
  [STAThread] static int Main(string[] args){
   bool test=args.Length>0&&args[0]=="--verify";
   SetProcessDPIAware();
   ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
   Application.EnableVisualStyles();
   Application.SetCompatibleTextRenderingDefault(false);
   bool first;
   using(var single=new Mutex(true,test?Guid.NewGuid().ToString():@"Local\LingShu.Studio.v1",out first)){
    if(!first){MessageBox.Show("灵枢已打开，请切回原窗口继续创作。","灵枢");return 0;}
    try{Application.Run(new Desktop(test));return Environment.ExitCode;}
    catch(Exception ex){if(test)File.WriteAllText("verify-error.txt",ex.ToString());else MessageBox.Show(ex.Message,"灵枢");return 1;}
   }
  }
  Desktop(bool test){
   verify=test;
   folder=test?Path.Combine(Environment.CurrentDirectory,"checks",DateTime.UtcNow.Ticks.ToString()):
    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LingShu");
   studio=new Studio(folder,test);
   Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);Text="灵枢   ·   不问凡尘";BackColor=Color.FromArgb(12,13,12);
   StartPosition=FormStartPosition.CenterScreen;MinimumSize=new Size(940,620);
   ClientSize=new Size(1440,850);
   if(test){Opacity=0;ShowInTaskbar=false;}else WindowState=FormWindowState.Maximized;
   view.DefaultBackgroundColor=BackColor;view.Dock=DockStyle.Fill;Controls.Add(view);
   Shown+=Start;
   FormClosed+=delegate{studio.Dispose();view.Dispose();};
  }
  async void Start(object sender,EventArgs e){
   try{
    var preparing=Task.Run(()=>studio.OpenArt());
    var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(folder,"Browser"));
    await view.EnsureCoreWebView2Async(env);
    var web=view.CoreWebView2;
    using(var graphics=CreateGraphics()){
     double ratio=graphics.DpiX/96.0;
     Action fit=delegate{
      if(WindowState!=FormWindowState.Minimized)
       view.ZoomFactor=Math.Min(1,Math.Max(.45,Math.Min(ClientSize.Width/1240.0,ClientSize.Height/720.0)/ratio));
     };
     fit();ClientSizeChanged+=delegate{fit();};
    }
    web.Settings.IsStatusBarEnabled=false;
    web.Settings.AreDefaultContextMenusEnabled=false;
    web.Settings.AreDevToolsEnabled=false;
    web.Settings.AreBrowserAcceleratorKeysEnabled=false;
    web.Settings.IsZoomControlEnabled=false;
    web.Settings.IsPasswordAutosaveEnabled=false;
    web.Settings.IsGeneralAutofillEnabled=false;
    art=await preparing;
    if(art==null)web.SetVirtualHostNameToFolderMapping("lingshu.local",Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"web"),CoreWebView2HostResourceAccessKind.Deny);
    else art.Serve(web,env,Origin);
    web.NavigationStarting+=(s,a)=>{a.Cancel=a.Uri!=Origin+"index.html";};
    web.NewWindowRequested+=(s,a)=>{a.Handled=true;};
    web.WebMessageReceived+=Receive;
    web.Navigate(Origin+"index.html");
    if(verify){await Verify();Close();}
   }catch(Exception ex){
    if(verify){File.WriteAllText("verify-error.txt",ex.ToString());Environment.ExitCode=2;}
    else MessageBox.Show(ex.Message,"灵枢");
    Close();
   }
  }
  async void Receive(object sender,CoreWebView2WebMessageReceivedEventArgs e){
   if(e.Source!=Origin+"index.html")return;
   string id="";
   try{
    var m=Json.Obj(e.WebMessageAsJson);id=Studio.Text(m,"id");
    string type=Studio.Text(m,"type");
    await Task.Yield();
    var result=await studio.Call(type,Json.Dict(m["args"]),id,this);
    if(!view.IsDisposed)view.CoreWebView2.PostWebMessageAsJson(Json.Write(new {id,value=result}));
   }catch(Exception ex){
    if(!view.IsDisposed)view.CoreWebView2.PostWebMessageAsJson(Json.Write(new {id,error=ex.Message}));
   }
  }
 }
}
