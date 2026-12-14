using System;
using System.IO;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Linq;

namespace OrtakChat {
 public class Look {
  public int width {get;set;}=460;
  public int height {get;set;}=720;
  public string theme {get;set;}="gece";
  public int size {get;set;}=19;
  public int opacity {get;set;}=88;
  public bool badges {get;set;}=true;
  public bool gifts {get;set;}=true;
  public string source {get;set;}="all";
 }
 public class ChatRow {
  public string platform {get;set;}
  public string kind {get;set;}
  public string user {get;set;}
  public string text {get;set;}
  public int level {get;set;}
  public bool mod {get;set;}
  public long ts {get;set;}
 }
 public class Live {
  public string room {get;set;}="off";
  public int outputs {get;set;}
  public Dictionary<string,string> tiktok {get;set;}=new Dictionary<string,string>();
 }
 public class Placement {public double x,y,w,h;}
 public partial class MainWindow : Window {
  internal static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OrtakChatStudio");
  const string Site="http://localhost:4850";
  readonly JavaScriptSerializer json=new JavaScriptSerializer();
  readonly List<ChatRow> rows=new List<ChatRow>();
  Look look=new Look();
  Live state=new Live();
  Process motor;
  StreamWriter input;
  RoomWindow room;
  IntPtr hwnd;
  bool locked,registered,exiting,ready,failed;
  readonly DispatcherTimer toast=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
  readonly DispatcherTimer testTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(8)};
  [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
  [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int index,int value);
  [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint modifiers,uint key);
  [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
  public MainWindow(){
    InitializeComponent();
    var area=SystemParameters.WorkArea;
    Top=area.Top+Math.Max(0,(area.Height-Height)/2);Left=Math.Max(area.Left,area.Right-Width-26);
    try{
      var p=json.Deserialize<Placement>(File.ReadAllText(Path.Combine(Folder,"pencere.json")));
      if(p.w>=MinWidth && p.w<=SystemParameters.VirtualScreenWidth && p.h>=MinHeight && p.h<=SystemParameters.VirtualScreenHeight &&
        p.x+80>=SystemParameters.VirtualScreenLeft && p.x+100<=SystemParameters.VirtualScreenLeft+SystemParameters.VirtualScreenWidth &&
        p.y>=SystemParameters.VirtualScreenTop && p.y+50<SystemParameters.VirtualScreenTop+SystemParameters.VirtualScreenHeight){
         Left=p.x;Top=p.y;Width=p.w;Height=p.h;
      }
    }catch{}
    RoomBtn.IsEnabled=StyleBtn.IsEnabled=false;
    toast.Tick+=(s,e)=>{toast.Stop();ShowState();};
    testTimer.Tick+=(s,e)=>{testTimer.Stop();Redraw();};
    SourceInitialized+=(s,e)=>{
      hwnd=new WindowInteropHelper(this).Handle;
      ShowPrivacy(ScreenGuard.Protect(this));
      HwndSource.FromHwnd(hwnd).AddHook(Hook);
      registered=RegisterHotKey(hwnd,4850,0x4000,0x77);
      if(!registered){LockBtn.IsEnabled=false;LockBtn.ToolTip="F8 başka bir uygulama tarafından kullanılıyor.";}
    };
    Loaded+=(s,e)=>{Start();CheckRelease(false);updateTimer.Tick+=(a,b)=>CheckRelease(false);updateTimer.Start();};
    StateChanged+=(s,e)=>{if(WindowState!=WindowState.Minimized)Redraw();};
    Closing+=Finish;
  }
  void Start(){
    try{
      var dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"motor");
      var info=new ProcessStartInfo{
        FileName=Path.Combine(dir,"node.exe"),Arguments="service.cjs",WorkingDirectory=dir,
        CreateNoWindow=true,UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,
        StandardOutputEncoding=Encoding.UTF8,RedirectStandardError=true,StandardErrorEncoding=Encoding.UTF8
      };
      info.EnvironmentVariables.Remove("NODE_OPTIONS");
      info.EnvironmentVariables.Remove("NODE_PATH");
      motor=new Process{StartInfo=info,EnableRaisingEvents=true};
      motor.OutputDataReceived+=(s,e)=>{
        if(e.Data!=null && e.Data.StartsWith("{") && !exiting)Dispatcher.BeginInvoke(new Action(()=>Read(e.Data)));
      };
      motor.ErrorDataReceived+=(s,e)=>{};
      motor.Exited+=(s,e)=>{if(!exiting)Dispatcher.BeginInvoke(new Action(()=>Fail()));};
      motor.Start();
      input=new StreamWriter(motor.StandardInput.BaseStream,new UTF8Encoding(false)){AutoFlush=true};
      motor.BeginOutputReadLine();motor.BeginErrorReadLine();
    }catch{Fail();}
  }
  void Fail() {
    if(exiting||failed)return;
    failed=true;ready=false;
    MessageBox.Show(this,"Sohbet sunucusu açılamadı. ZIP’in tamamını çıkardığından, başka bir Ortak Chat kopyasının açık olmadığından ve 4850 bağlantı noktasının boş olduğundan emin ol.","Ortak Chat",MessageBoxButton.OK,MessageBoxImage.Warning);
    Close();
  }
  internal void Send(object cmd){
    if(!ready || exiting)return;
    try {input.WriteLine(json.Serialize(cmd));}catch{Fail();}
  }
  void Read(string line){
    if(exiting)return;
    try{
      var m=json.Deserialize<Dictionary<string,object>>(line);
      switch((string)m["type"]){
        case "init":
          ready=RoomBtn.IsEnabled=StyleBtn.IsEnabled=true;
          look=json.ConvertToType<Look>(m["style"]);state=json.ConvertToType<Live>(m["state"]);ShowState();Redraw();break;
        case "adapters":case "mobile":pairWindow?.Event(m);break;
        case "error":Fail();break;
        case "status":state=json.ConvertToType<Live>(m["value"]);ShowState();break;
        case "style":look=json.ConvertToType<Look>(m["value"]);Redraw();break;
        case "clear":rows.Clear();Redraw();break;
        case "reset":
        case "rows":
          bool reset=(string)m["type"]=="reset";
          var incoming=json.ConvertToType<ChatRow[]>(m["value"]);
          if(reset)rows.Clear();
          rows.AddRange(incoming);
          if(rows.Count>50)rows.RemoveRange(0,rows.Count-50);
          if(incoming.Any(r=>r.kind=="test")) {testTimer.Stop();testTimer.Start();}
          if(WindowState==WindowState.Minimized)break;
          if(reset)Redraw();
          else Append(incoming);
          break;
      }
    }catch(InvalidOperationException){}catch(ArgumentException){}
  }
  static readonly Dictionary<string,SolidColorBrush> palette=new Dictionary<string,SolidColorBrush>();
  static SolidColorBrush ColorBrush(string hex,int opacity=100) {
    var key=hex+opacity;
    if(palette.TryGetValue(key,out var brush))return brush;
    var c=(Color)ColorConverter.ConvertFromString(hex);
    c.A=(byte)(255*opacity/100);var b=new SolidColorBrush(c);b.Freeze();palette[key]=b;return b;
  }
  static readonly Dictionary<string,string[]> colors=new Dictionary<string,string[]>{
    ["gece"]=new[]{"#101622","#CBB0FF","#69E9D6","#FFFFFF"},
    ["neon"]=new[]{"#150924","#FF95E8","#5EFFFF","#FFFFFF"},
    ["kagit"]=new[]{"#FFF2CF","#993C24","#11594E","#19241F"},
    ["terminal"]=new[]{"#05201A","#83FF9A","#5DD7FF","#EBFFF6"},
    ["seker"]=new[]{"#FFE1F0","#9C285C","#354D98","#281C39"},
    ["sade"]=new[]{"#121921","#E2C6FF","#8AFFE6","#FFFFFF"}
  };
  Border Card(ChatRow r) {
    if(!colors.TryGetValue(look.theme??"",out var pal))pal=colors["gece"];
    bool lumni=r.platform=="lumni",light=look.theme=="kagit"||look.theme=="seker";
    var accent=ColorBrush(r.kind=="gift"?(light?"#803900":"#FFC756"):pal[lumni?1:2]);
    var box=new Border {Margin=new Thickness(1,0,1,4),Padding=new Thickness(9,6,9,6),
      CornerRadius=new CornerRadius(look.theme=="terminal"?0:look.theme=="seker"?15:7),
      BorderBrush=accent,BorderThickness=look.theme=="neon"?new Thickness(1):new Thickness(look.theme=="sade"?0:3,0,0,0),
      Background=ColorBrush(look.theme=="seker"&&!lumni?"#E0ECFF":pal[0],look.theme=="sade"?0:Math.Max(light?70:0,look.opacity))};
    var text=new TextBlock{TextWrapping=TextWrapping.Wrap,FontSize=Math.Max(12,look.size*.85),
      FontFamily=new FontFamily(look.theme=="terminal"?"Consolas":"Segoe UI"),Foreground=ColorBrush(pal[3])};
    string badges=look.badges?((r.mod?"MOD  ":"")+(r.level>0?"★"+r.level+"  ":"")):"";
    text.Inlines.Add(new Run((lumni?"✦  ":"♪  ")+badges+r.user+"  "){FontWeight=FontWeights.Bold,Foreground=accent});
    text.Inlines.Add(new Run(r.text));box.Child=text;return box;
  }
  void Append(IEnumerable<ChatRow> inputRows) {
    long now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    var show=inputRows.Where(m=>(look.source=="all"||look.source==m.platform)&&(look.gifts||m.kind!="gift")&&(m.kind!="test"||m.ts+7900>now)).ToArray();
    for(int i=Math.Max(0,show.Length-24);i<show.Length;i++) Chat.Children.Add(Card(show[i]));
    if(Chat.Children.Count>24)Chat.Children.RemoveRange(0,Chat.Children.Count-24);
    Welcome.Visibility=Chat.Children.Count==0?Visibility.Visible:Visibility.Collapsed;
    Scroll.ScrollToEnd();
  }
  void Redraw(){Chat.Children.Clear();if(WindowState!=WindowState.Minimized)Append(rows);}
  void ShowState(){
    if(toast.IsEnabled)return;
    var lm=state.room=="off"?"Kapalı":state.room=="live"?"Canlı":state.room=="room"?"Odada":"Oda bekleniyor";
    var tt=state.tiktok.Count==0?"Kapalı":state.tiktok.Values.Contains("live")?"Canlı":"Bekliyor";
    Info.Text=locked?"Kilit açık  •  Geri dönmek için F8":"Lumni "+lm+"   ·   TT "+tt+"   ·   OBS "+state.outputs;
    Detach.Visibility=room==null?Visibility.Collapsed:Visibility.Visible;
  }
  void Notify(string t){toast.Stop();Info.Text=t;toast.Start();}
  void OpenRoom(object s,RoutedEventArgs e){
    if(room==null){
      room=new RoomWindow(this);room.Show();Send(new{type="room",value="open"});room.Begin();
    }else{room.Show();room.WindowState=WindowState.Normal;room.Activate();}
    ShowState();
  }
  internal void RoomFailed(){
    var r=room;room=null;r?.Release();Send(new{type="room",value="off"});ShowState();
  }
  void Disconnect(object s,RoutedEventArgs e){
    var r=room;room=null;r?.Release();Send(new {type="room",value="off"});ShowState();
  }
  void Clear(object s,RoutedEventArgs e)=>Send(new{type="clear"});
  void Studio(object s,RoutedEventArgs e){
    if(studio==null){
      studio=new StudioWindow(this,Site+"/");
      studio.Closed+=(a,b)=>studio=null;
    }
    studio.Show();studio.WindowState=WindowState.Normal;studio.Activate();
  }
  void CopyUrl(object s,RoutedEventArgs e){
    try{Clipboard.SetText(Site+"/obs");Notify("OBS adresi kopyalandı   •   "+look.width+" × "+look.height+" px");}
    catch{Notify(Site+"/obs");}
  }
  void Drag(object s,MouseButtonEventArgs e){if(e.LeftButton==MouseButtonState.Pressed&&!locked)DragMove();}
  void Minimize(object s,RoutedEventArgs e)=>WindowState=WindowState.Minimized;
  void Exit(object s,RoutedEventArgs e)=>Close();
  IntPtr Hook(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool done){
    if(msg==0x0312&&w.ToInt32()==4850){ToggleLock(null,null);done=true;}return IntPtr.Zero;
  }
  void ToggleLock(object s,RoutedEventArgs e){
    if(!registered)return;
    locked=!locked;
    int flags=GetWindowLong(hwnd,-20);
    SetWindowLong(hwnd,-20,locked?flags|0x20:flags&~0x20);
    Header.Opacity=Footer.Opacity=locked?.28:1;Shell.Background=ColorBrush("#0B1019",locked?1:62);
    toast.Stop();ShowState();
  }
  void Finish(object s,CancelEventArgs e){
    exiting=true;updateTimer.Stop();studio?.Close();pairWindow?.Close();
    if(registered)UnregisterHotKey(hwnd,4850);
    room?.Release();
    try{input?.Close();}catch{}
    try{
      if(motor!=null&&!motor.HasExited&&!motor.WaitForExit(900))motor.Kill();
      motor?.Dispose();
    }catch{}
    if(!ready)return;
    try{
      var b=RestoreBounds;
      if(!b.IsEmpty) {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(Path.Combine(Folder,"pencere.json"),json.Serialize(new Placement{x=b.X,y=b.Y,w=b.Width,h=b.Height}));
      }
    }catch{}
  }
 }
}
