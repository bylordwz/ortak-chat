using System;
using System.IO;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Media;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Speech.Synthesis;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Linq;

namespace OrtakChat {
 public class Look {
  public int width {get;set;}=460;
  public int height {get;set;}=720;
  public string theme {get;set;}="gece";
  public string font {get;set;}="default";
  public int size {get;set;}=19;
  public int opacity {get;set;}=88;
  public bool avatar {get;set;}=true;
  public bool badges {get;set;}=true;
  public bool gifts {get;set;}=true;
  public bool media {get;set;}=true;
  public string source {get;set;}="all";
  public string ttsMode {get;set;}="off";
 }
 public class InlineEmote {
  public string code {get;set;}
  public string url {get;set;}
 }
 public class PanelLook {
  public int avatarSize {get;set;}
  public int nameSize {get;set;}
  public bool motion {get;set;}=true;
  public string entrance {get;set;}="rise";
  public string exit {get;set;}="fade";
  public string theme {get;set;}="gece";
  public string font {get;set;}="default";
  public int size {get;set;}=16;
  public int opacity {get;set;}=88;
  public int bgOpacity {get;set;}=62;
  public int limit {get;set;}=24;
  public int duration {get;set;}=0;
  public bool avatar {get;set;}=true;
  public bool badges {get;set;}=true;
  public bool gifts {get;set;}=true;
  public bool media {get;set;}=true;
  public bool bold {get;set;}=false;
  public bool timestamps {get;set;}=false;
  public string source {get;set;}="all";
 }
 public class ChatRow {
  public string id {get;set;}
  public string platform {get;set;}
  public string kind {get;set;}
  public string user {get;set;}
  public string text {get;set;}
  public string avatar {get;set;}
  public string media {get;set;}
  public string mediaKind {get;set;}
  public bool mediaPending {get;set;}
  public int level {get;set;}
  public bool mod {get;set;}
  public string[] tags {get;set;}
  public InlineEmote[] emotes {get;set;}
  public long ts {get;set;}
 }
 public class Live {
  public string room {get;set;}="off";
  public int outputs {get;set;}
  public Dictionary<string,string> tiktok {get;set;}=new Dictionary<string,string>();
  public Dictionary<string,string> kick {get;set;}=new Dictionary<string,string>();
  public Dictionary<string,string> youtube {get;set;}=new Dictionary<string,string>();
  public Dictionary<string,string> twitch {get;set;}=new Dictionary<string,string>();
 }
 public class Placement {public double x,y,w,h;}
 public partial class MainWindow : Window {
  internal static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OrtakChatStudio");
  const string Site="http://localhost:4850";
  internal string MediaToken {get;private set;}
  readonly JavaScriptSerializer json=new JavaScriptSerializer();
  readonly List<ChatRow> rows=new List<ChatRow>();
  Look look=new Look();
  PanelLook panel=new PanelLook();
  Live state=new Live();
  Process motor;
  StreamWriter input;
  RoomWindow room;
  KickBridge kickBridge;
  System.Windows.Forms.NotifyIcon trayIcon;
  SpeechSynthesizer tts;
  int ttsQueued;
  ChatRow pinnedRow;
  string localFilter="all";
  IntPtr hwnd;
  sealed class CardTag {
   public ChatRow Row;
   public Border MediaHolder;
   public Border AvatarBox;
  }
  static readonly System.Globalization.CultureInfo TrCulture=System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
  bool locked,registered,exiting,ready,failed,dirtyWhileMinimized;
  readonly DispatcherTimer toast=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
  readonly DispatcherTimer expireTimer=new DispatcherTimer();
  [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
  [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int index,int value);
  [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint modifiers,uint key);
  [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
  public MainWindow(){
    InitializeComponent();
    kickBridge=new KickBridge(this);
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
    RoomBtn.IsEnabled=StyleBtn.IsEnabled=PanelBtn.IsEnabled=false;
    toast.Tick+=(s,e)=>{toast.Stop();ShowState();};
    expireTimer.Tick+=(s,e)=>{expireTimer.Stop();PruneExpiredCards();};
    SourceInitialized+=(s,e)=>{
      hwnd=new WindowInteropHelper(this).Handle;
      ShowPrivacy(ScreenGuard.Protect(this));
      HwndSource.FromHwnd(hwnd).AddHook(Hook);
      registered=RegisterHotKey(hwnd,4850,0x4000,0x77);
      if(!registered){LockBtn.IsEnabled=false;LockBtn.ToolTip="F8 başka bir uygulama tarafından kullanılıyor.";}
    };
    Loaded+=(s,e)=>{InitTray();Start();CheckRelease(false);updateTimer.Tick+=(a,b)=>CheckRelease(false);updateTimer.Start();};
    StateChanged+=(s,e)=>{if(WindowState!=WindowState.Minimized&&dirtyWhileMinimized){dirtyWhileMinimized=false;Redraw();}};
    Closing+=Finish;
  }
  void InitTray(){
    try{
      var icon=System.Drawing.Icon.ExtractAssociatedIcon(Process.GetCurrentProcess().MainModule.FileName);
      var menu=new System.Windows.Forms.ContextMenuStrip();
      menu.Items.Add("Göster / Gizle",null,(s,e)=>ToggleTrayVisibility());
      menu.Items.Add("OBS ve tema",null,(s,e)=>Dispatcher.BeginInvoke(new Action(()=>Studio(null,null))));
      menu.Items.Add("Vurguyu kaldır",null,(s,e)=>Dispatcher.BeginInvoke(new Action(()=>Send(new{type="highlight"}))));
      menu.Items.Add("Sohbeti temizle",null,(s,e)=>Dispatcher.BeginInvoke(new Action(()=>Clear(null,null))));
      menu.Items.Add("Çıkış",null,(s,e)=>Dispatcher.BeginInvoke(new Action(()=>Close())));
      trayIcon=new System.Windows.Forms.NotifyIcon{
        Icon=icon,
        Text="Ortak Chat",
        ContextMenuStrip=menu,
        Visible=true
      };
      trayIcon.DoubleClick+=(s,e)=>ToggleTrayVisibility();
    }catch{}
  }
  void ToggleTrayVisibility(){
    Dispatcher.BeginInvoke(new Action(()=>{
      if(Visibility==Visibility.Visible&&WindowState!=WindowState.Minimized){
        Hide();
      }else{
        Show();
        WindowState=WindowState.Normal;
        Activate();
      }
    }));
  }
  void EnsureTts(){
    if(tts!=null)return;
    try{
      tts=new SpeechSynthesizer{Rate=1,Volume=90};
      tts.SetOutputToDefaultAudioDevice();
      var tr=tts.GetInstalledVoices().FirstOrDefault(v=>v.Enabled&&v.VoiceInfo.Culture.Name.StartsWith("tr",StringComparison.OrdinalIgnoreCase));
      if(tr!=null)tts.SelectVoice(tr.VoiceInfo.Name);
      tts.SpeakCompleted+=(s,e)=>{if(ttsQueued>0)ttsQueued--;};
    }catch{tts=null;}
  }
  void MaybeSpeak(ChatRow[] incoming){
    var mode=look?.ttsMode??"off";
    if(mode=="off"||incoming==null||exiting)return;
    foreach(var r in incoming){
      if(r.kind=="test"||(!panel.gifts&&r.kind=="gift"))continue;
      bool want=mode=="all"||(mode=="gifts"&&r.kind=="gift")||(mode=="mentions"&&!string.IsNullOrEmpty(r.text)&&MentionRx.IsMatch(r.text));
      if(!want||string.IsNullOrWhiteSpace(r.text))continue;
      EnsureTts();
      if(tts==null||ttsQueued>=4)continue;
      try{
        ttsQueued++;
        tts.SpeakAsync((r.user??"İzleyici")+" dedi ki: "+r.text);
      }catch{if(ttsQueued>0)ttsQueued--;}
    }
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
          ready=RoomBtn.IsEnabled=StyleBtn.IsEnabled=PanelBtn.IsEnabled=true;
          if(m.ContainsKey("mediaToken")&&m["mediaToken"] is string mt)MediaToken=mt;
          look=json.ConvertToType<Look>(m["style"]);
          if(m.ContainsKey("panel")&&m["panel"]!=null)panel=json.ConvertToType<PanelLook>(m["panel"]);
          state=json.ConvertToType<Live>(m["state"]);
          if(m.ContainsKey("kick")&&m["kick"]!=null)kickBridge.Sync(json.ConvertToType<string[]>(m["kick"]));
          ApplyShell();ShowState();Redraw();break;
        case "kick-sync":
          if(m.ContainsKey("accounts")&&m["accounts"]!=null)kickBridge.Sync(json.ConvertToType<string[]>(m["accounts"]));
          break;
        case "adapters":case "mobile":pairWindow?.Event(m);break;
        case "error":Fail();break;
        case "status":state=json.ConvertToType<Live>(m["value"]);ShowState();break;
        case "style":look=json.ConvertToType<Look>(m["value"]);break;
        case "panel":panel=json.ConvertToType<PanelLook>(m["value"]);ApplyShell();Redraw();break;
        case "moderators":
          var modIds=new HashSet<string>(json.ConvertToType<string[]>(m["ids"]));
          bool changed=false;
          foreach(var r in rows)if(r.platform=="lumni"&&modIds.Contains(r.id)&&!r.mod){r.mod=true;changed=true;}
          if(pinnedRow?.platform=="lumni"&&modIds.Contains(pinnedRow.id)){pinnedRow.mod=true;changed=true;}
          if(changed)Redraw();
          break;
        case "projection":
          projected=m["value"] is Dictionary<string,object> currentMedia?currentMedia["media"] as string:"";
          StopProjection.Visibility=string.IsNullOrEmpty(projected)?Visibility.Collapsed:Visibility.Visible;
          viewer?.UpdateStatus(projected);
          break;
        case "projection-error":viewer?.UpdateStatus(projected,true);break;
        case "delete":
          var deletedId=m["id"] as string;
          var deletedPlatform=m["platform"] as string;
          if(viewer?.Message.id==deletedId&&viewer?.Message.platform==deletedPlatform)viewer?.Close();
          rows.RemoveAll(r=>r.id==deletedId&&r.platform==deletedPlatform);
          foreach(var card in Chat.Children.OfType<Border>().ToList()){
            if(card.Tag is CardTag entry&&entry.Row.id==deletedId&&entry.Row.platform==deletedPlatform)
              AnimateCard(card,true);
          }
          break;
        case "clear":viewer?.Close();rows.Clear();pinnedRow=null;try{tts?.SpeakAsyncCancelAll();ttsQueued=0;}catch{}Redraw();break;
        case "highlight":
          var hObj=m.ContainsKey("value")?m["value"] as Dictionary<string,object>:null;
          pinnedRow=hObj==null?null:json.ConvertToType<ChatRow>(hObj);
          Redraw();
          break;
        case "gift-update":
          var gift=json.ConvertToType<ChatRow>(m["value"]);
          rows.RemoveAll(r=>r.platform==gift.platform&&r.id==gift.id);
          rows.Add(gift);
          if(rows.Count>50)rows.RemoveAt(0);
          if(WindowState==WindowState.Minimized){dirtyWhileMinimized=true;break;}
          for(int i=Chat.Children.Count-1;i>=0;i--){
            if(Chat.Children[i] is Border c && c.Tag is CardTag tag && tag.Row.platform==gift.platform && tag.Row.id==gift.id)
              Chat.Children.RemoveAt(i);
          }
          Append(new[]{gift});
          break;
        case "media":
          var mid=m.ContainsKey("id")?m["id"] as string:"";
          var murl=m.ContainsKey("media")?m["media"] as string:"";
          var mkind=m.ContainsKey("mediaKind")?m["mediaKind"] as string:"image";
          if(!string.IsNullOrEmpty(mid)){
            bool hit=false;
            foreach(var r in rows){
              if(r.id==mid&&(!m.ContainsKey("platform")||r.platform==(string)m["platform"])){r.media=murl??"";r.mediaKind=mkind;r.mediaPending=false;hit=true;}
            }
            if(hit){
              if(WindowState==WindowState.Minimized)dirtyWhileMinimized=true;
              else PatchCardMedia(mid,murl??"",m.ContainsKey("platform")?(string)m["platform"]:null);
            }
          }
          break;
        case "avatar":
          var aid=m.ContainsKey("id")?m["id"] as string:"";
          var aurl=m.ContainsKey("avatar")?m["avatar"] as string:"";
          if(!string.IsNullOrEmpty(aid)&&!string.IsNullOrEmpty(aurl)){
            bool hit=false;
            foreach(var r in rows){
              if(r.id==aid){r.avatar=aurl;hit=true;}
            }
            if(hit){
              if(WindowState==WindowState.Minimized)dirtyWhileMinimized=true;
              else PatchCardAvatar(aid,aurl);
            }
          }
          break;
        case "reset":
        case "rows":
          bool reset=(string)m["type"]=="reset";
          var incoming=json.ConvertToType<ChatRow[]>(m["value"]);
          if(reset){viewer?.Close();rows.Clear();}
          else MaybeSpeak(incoming);
          rows.AddRange(incoming);
          if(rows.Count>50)rows.RemoveRange(0,rows.Count-50);
          if(WindowState==WindowState.Minimized){dirtyWhileMinimized=true;break;}
          if(reset)Redraw();
          else Append(incoming);
          break;
      }
    }catch(InvalidOperationException){}catch(ArgumentException){}
  }
  static readonly Dictionary<string,SolidColorBrush> palette=new Dictionary<string,SolidColorBrush>();
  static readonly Dictionary<string,FontFamily> fontCache=new Dictionary<string,FontFamily>(StringComparer.OrdinalIgnoreCase);
  static SolidColorBrush ColorBrush(string hex,int opacity=100) {
    opacity=Math.Max(0,Math.Min(100,opacity));
    var key=hex+opacity;
    if(palette.TryGetValue(key,out var brush))return brush;
    var c=(Color)ColorConverter.ConvertFromString(hex);
    c.A=(byte)(255*opacity/100);var b=new SolidColorBrush(c);b.Freeze();palette[key]=b;return b;
  }
  static FontFamily ResolveFont(string font,string theme) {
    string family;
    switch(font??"default"){
      case "segoe":family="Segoe UI";break;
      case "arial":family="Arial";break;
      case "verdana":family="Verdana";break;
      case "trebuchet":family="Trebuchet MS";break;
      case "tahoma":family="Tahoma";break;
      case "georgia":family="Georgia";break;
      case "consolas":family="Consolas";break;
      default:family=theme=="terminal"||theme=="bilet"?"Consolas":theme=="kagit"?"Georgia":"Segoe UI";break;
    }
    if(!fontCache.TryGetValue(family,out var ff)){ff=new FontFamily(family);fontCache[family]=ff;}
    return ff;
  }
  static string ResolveMediaUrl(string url){
    if(string.IsNullOrEmpty(url))return "";
    if(url.StartsWith("/media/",StringComparison.Ordinal))return Site+url;
    return url;
  }
  static readonly Dictionary<string,string[]> colors=new Dictionary<string,string[]>{
    ["gece"]=new[]{"#101622","#CBB0FF","#69E9D6","#FFFFFF","#53FC18","#FF6B6B","#B983FF"},
    ["neon"]=new[]{"#150924","#FF95E8","#5EFFFF","#FFFFFF","#6DFF3B","#FF5C77","#B888FF"},
    ["kagit"]=new[]{"#FFF2CF","#993C24","#11594E","#19241F","#1D6B15","#A82020","#5B21B6"},
    ["terminal"]=new[]{"#05201A","#83FF9A","#5DD7FF","#EBFFF6","#A6FF4D","#FF7A7A","#C084FC"},
    ["seker"]=new[]{"#FFE1F0","#9C285C","#354D98","#281C39","#1F6E24","#A62639","#6B21A8"},
    ["sade"]=new[]{"#121921","#E2C6FF","#8AFFE6","#FFFFFF","#74FF42","#FF8080","#C490FF"},
    ["kor"]=new[]{"#1A100D","#FFB085","#72EFDD","#FFF6F0","#7CFF50","#FF6B6B","#C084FC"},
    ["buz"]=new[]{"#0E1B2B","#A5B4FC","#67E8F9","#F0F9FF","#6EE7B7","#FDA4AF","#C4B5FD"},
    ["retro"]=new[]{"#140F2D","#F472B6","#38BDF8","#FEFCE8","#4ADE80","#FB7185","#C084FC"},
    ["altin"]=new[]{"#121110","#F3D078","#8BE9FD","#FAF5E8","#80ED99","#FF758F","#C792EA"},
    ["orman"]=new[]{"#0D1F18","#D8B4FE","#5EEAD4","#ECFDF5","#86EFAC","#FCA5A5","#C4B5FD"},
    ["aurora"]=new[]{"#102039","#8CF5D3","#71EBFA","#F4FAFF","#8DF7A7","#FF9299","#DFABFF"},
    ["lavanta"]=new[]{"#F2EBFF","#6836AE","#085F6A","#2B2046","#12652B","#AD2537","#723CAB"},
    ["okyanus"]=new[]{"#062D46","#79DCFF","#69FFDB","#ECFAFF","#A2FF9C","#FF9898","#D4B3FF"},
    ["piksel"]=new[]{"#201938","#FBD466","#81F5EA","#FFF8DE","#AEFA86","#FF8C8F","#D79AFF"},
    ["hale"]=new[]{"#101016","#FFDFD9","#71ECE5","#FFFFFF","#A3F99C","#FF9299","#D7ACFF"},
    ["balon"]=new[]{"#113C3B","#93FFDA","#71ECE5","#F1FFFA","#A3F99C","#FF9299","#D7ACFF"},
    ["arena"]=new[]{"#14181E","#D9FF48","#71ECE5","#FFFFFF","#A3F99C","#FF9299","#D7ACFF"},
    ["inci"]=new[]{"#FFF6F4","#932758","#096464","#391B33","#165C31","#AD2537","#64389D"},
    ["bilet"]=new[]{"#FFF1C9","#873610","#096464","#35220C","#165C31","#AD2537","#64389D"},
    ["kadife"]=new[]{"#320F25","#FFB3C6","#71ECE5","#FFF0DF","#A3F99C","#FF9299","#D7ACFF"},
    ["serit"]=new[]{"#102439","#80DAFF","#71ECE5","#F4FAFF","#A3F99C","#FF9299","#D7ACFF"},
    ["cizgi"]=new[]{"#F4FAFF","#0D488D","#096464","#0E192F","#165C31","#AD2537","#64389D"},
    ["gunduz"]=new[]{"#FFFFFF","#6D28D9","#0F766E","#0F172A","#15803D","#DC2626","#7C3AED"}
  };
  void ApplyShell(){
    Shell.Background=ColorBrush("#0B1019",locked?1:Math.Max(0,Math.Min(100,panel.bgOpacity)));
  }
  async void LoadCardAvatar(Border avatarBox,string url){
    var bmp=await MediaLoader.LoadAvatarAsync(url);
    if(bmp==null||exiting)return;
    avatarBox.Child=null;
    avatarBox.Background=new ImageBrush(bmp){Stretch=Stretch.UniformToFill};
  }
  MediaViewer viewer;
  string projected="";
  void RemoveProjection(object sender,RoutedEventArgs e)=>Send(new{type="projection",action="stop"});
  void OpenMedia(ChatRow row,DecodedMedia media,string url){
    viewer?.Close();
    var window=new MediaViewer(this,row,media,url);
    viewer=window;
    window.Closed+=(s,e)=>{if(viewer==window)viewer=null;};
    window.UpdateStatus(projected);
    window.Show();
  }
  async void LoadCardMedia(Border holder,string rawUrl,ChatRow row){
    var fullUrl=ResolveMediaUrl(rawUrl);
    if(string.IsNullOrEmpty(fullUrl))return;
    var decoded=await MediaLoader.LoadMediaAsync(fullUrl);
    if(decoded==null||exiting){holder.Visibility=Visibility.Collapsed;return;}
    var img=new Image{MaxWidth=250,MaxHeight=164,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Left};
    RenderOptions.SetBitmapScalingMode(img,BitmapScalingMode.HighQuality);
    MediaLoader.Attach(img,decoded,this);
    img.Cursor=Cursors.Hand;
    img.ToolTip="Büyüt ve OBS’ye ver";
    img.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;OpenMedia(row,decoded,fullUrl);};
    holder.Child=img;
    holder.Visibility=Visibility.Visible;
    Scroll.ScrollToEnd();
  }
  void PatchCardMedia(string msgId,string rawUrl,string platform){
    if(!panel.media)return;
    foreach(UIElement child in Chat.Children){
      if(child is Border card && card.Tag is CardTag info && info.Row.id==msgId&&(platform==null||info.Row.platform==platform)){
        if(string.IsNullOrEmpty(rawUrl)){info.MediaHolder.Child=null;info.MediaHolder.Visibility=Visibility.Collapsed;}
        else LoadCardMedia(info.MediaHolder,rawUrl,info.Row);
      }
    }
  }
  void PatchCardAvatar(string msgId,string avatarUrl){
    if(!panel.avatar||string.IsNullOrEmpty(avatarUrl))return;
    foreach(UIElement child in Chat.Children){
      if(child is Border card && card.Tag is CardTag info && info.Row.id==msgId && info.AvatarBox!=null){
        LoadCardAvatar(info.AvatarBox,avatarUrl);
      }
    }
  }
  static readonly Regex MentionRx=new Regex(@"(^|[\s(\[""',:;])(@[A-Za-z0-9_.\u00C0-\u024F\u0400-\u04FF-]*[A-Za-z0-9_\u00C0-\u024F\u0400-\u04FF])",RegexOptions.Compiled);
  async void LoadInlineEmote(Image img,string rawUrl){
    var fullUrl=ResolveMediaUrl(rawUrl);
    if(string.IsNullOrEmpty(fullUrl))return;
    var decoded=await MediaLoader.LoadMediaAsync(fullUrl);
    if(decoded==null||exiting)return;
    MediaLoader.Attach(img,decoded,this);
  }
  void AppendPlainTaggedRuns(TextBlock tb,string msg,bool bold,bool light){
    var mentionFg=ColorBrush(light?"#C94A00":"#FFA94D");
    var mentionBg=ColorBrush(light?"#FF8C00":"#FF922B",light?20:22);
    var weight=bold?FontWeights.SemiBold:FontWeights.Normal;
    int last=0;
    foreach(Match m in MentionRx.Matches(msg)){
      int mStart=m.Index;
      string pre=msg.Substring(last,mStart-last)+m.Groups[1].Value;
      if(pre.Length>0)tb.Inlines.Add(new Run(pre){FontWeight=weight});
      tb.Inlines.Add(new Run(m.Groups[2].Value){FontWeight=FontWeights.Bold,Foreground=mentionFg,Background=mentionBg});
      last=mStart+m.Length;
    }
    if(last<msg.Length)tb.Inlines.Add(new Run(msg.Substring(last)){FontWeight=weight});
  }
  void AppendRichRuns(TextBlock tb,string msg,InlineEmote[] emotes,int fontSize,bool bold,bool light,bool allowMedia){
    if(!allowMedia||emotes==null||emotes.Length==0){
      AppendPlainTaggedRuns(tb,msg,bold,light);
      return;
    }
    var map=new Dictionary<string,string>(StringComparer.Ordinal);
    foreach(var em in emotes){
      if(em!=null&&!string.IsNullOrEmpty(em.code)&&!string.IsNullOrEmpty(em.url)&&!map.ContainsKey(em.code)){
        map[em.code]=em.url;
      }
    }
    if(map.Count==0){AppendPlainTaggedRuns(tb,msg,bold,light);return;}
    var pattern="("+string.Join("|",map.Keys.OrderByDescending(k=>k.Length).Select(Regex.Escape))+")";
    var rx=new Regex(pattern);
    int last=0;
    foreach(Match m in rx.Matches(msg)){
      if(m.Index>last)AppendPlainTaggedRuns(tb,msg.Substring(last,m.Index-last),bold,light);
      var code=m.Groups[1].Value;
      var img=new Image{Height=Math.Round(fontSize*1.32),MaxWidth=fontSize*3.5,Stretch=Stretch.Uniform,Margin=new Thickness(2,0,2,-3)};
      RenderOptions.SetBitmapScalingMode(img,BitmapScalingMode.HighQuality);
      LoadInlineEmote(img,map[code]);
      tb.Inlines.Add(new InlineUIContainer(img){BaselineAlignment=BaselineAlignment.Center});
      last=m.Index+code.Length;
    }
    if(last<msg.Length)AppendPlainTaggedRuns(tb,msg.Substring(last),bold,light);
  }
  static FrameworkElement AdminMark(double size){
    var art=new Canvas{Width=24,Height=24};
    art.Children.Add(new System.Windows.Shapes.Path{
      Data=Geometry.Parse("M12 1 L22 5 L22 12 Q21 19 12 23 Q3 19 2 12 L2 5 Z"),
      Fill=ColorBrush("#FFD270"),Stroke=ColorBrush("#83510A"),StrokeThickness=1});
    art.Children.Add(new System.Windows.Shapes.Path{
      Data=Geometry.Parse("M7 12 L10.5 15.5 L17 8.5"),Stroke=ColorBrush("#382500"),StrokeThickness=2.6});
    return new Viewbox{Child=art,Width=size,Height=size,Margin=new Thickness(4,0,3,0),
      ToolTip="Admin / Moderatör",VerticalAlignment=VerticalAlignment.Center};
  }
  Border Card(ChatRow r) {
    var theme=panel.theme??"gece";
    if(!colors.TryGetValue(theme,out var pal))pal=colors["gece"];
    string plat=r.platform??"lumni";
    bool hale=theme=="hale";
    bool light=theme=="inci"||theme=="bilet"||theme=="cizgi"||theme=="kagit"||theme=="seker"||theme=="gunduz"||theme=="lavanta";
    int accentIdx=plat=="tiktok"?2:plat=="kick"?4:plat=="youtube"?5:plat=="twitch"?6:1;
    var accent=ColorBrush(r.kind=="gift"?(light?"#803900":"#FFC756"):pal[accentIdx]);
    int cardOpacity=Math.Max(0,Math.Min(100,panel.opacity));
    int fontSize=Math.Max(11,Math.Min(36,panel.size));
    var ff=ResolveFont(panel.font,theme);

    string bgHex=pal[0];
    if(theme=="seker"){
      if(plat=="tiktok")bgHex="#E0ECFF";
      else if(plat=="kick")bgHex="#DEFCE2";
      else if(plat=="youtube")bgHex="#FFE3E3";
      else if(plat=="twitch")bgHex="#EDE4FF";
    }
    var baseThickness=theme=="neon"||theme=="retro"||theme=="piksel"?new Thickness(theme=="neon"?1:2):new Thickness(theme=="sade"?0:3,0,0,0);
    var box=new Border {Margin=new Thickness(1,0,1,4),Padding=new Thickness(9,6,9,6),
      CornerRadius=new CornerRadius(theme=="terminal"||theme=="piksel"?0:theme=="retro"?2:theme=="seker"||theme=="lavanta"?15:7),
      BorderBrush=accent,
      BorderThickness=baseThickness,
      Background=ColorBrush(bgHex,theme=="sade"?0:Math.Max(light?70:0,cardOpacity))};

    switch(theme){
      case "hale":
        box.CornerRadius=new CornerRadius(fontSize);
        box.BorderThickness=new Thickness(1);
        box.BorderBrush=ColorBrush("#E7E4FF",22);
        box.Padding=new Thickness(fontSize*.8);
        box.Margin=new Thickness(1,0,1,fontSize*.8);
        break;
      case "balon":
        box.CornerRadius=new CornerRadius(22,22,22,3);
        box.BorderThickness=new Thickness(1);
        box.BorderBrush=ColorBrush("#87FFDA",28);
        box.HorizontalAlignment=HorizontalAlignment.Left;
        break;
      case "arena":
        box.CornerRadius=new CornerRadius(0,10,0,0);
        box.BorderThickness=new Thickness(5,0,0,0);
        box.BorderBrush=ColorBrush("#D9FF48");
        break;
      case "inci":
        box.CornerRadius=new CornerRadius(24);
        box.Padding=new Thickness(14,9,14,9);
        box.BorderThickness=new Thickness(1);
        box.BorderBrush=ColorBrush("#EFBFD0");
        break;
      case "bilet":
        box.CornerRadius=new CornerRadius(3);
        box.BorderThickness=new Thickness(0,2,0,0);
        box.BorderBrush=ColorBrush("#AE6A33");
        break;
      case "kadife":
        box.CornerRadius=new CornerRadius(18,3,18,3);
        box.BorderThickness=new Thickness(1);
        box.BorderBrush=ColorBrush("#D59D76");
        break;
      case "serit":
        box.CornerRadius=new CornerRadius(2);
        box.BorderThickness=new Thickness(0,0,0,1);
        box.Margin=new Thickness(1,0,1,2);
        box.Padding=new Thickness(6,3,6,3);
        break;
      case "cizgi":
        box.CornerRadius=new CornerRadius(20);
        box.BorderThickness=new Thickness(2);
        box.BorderBrush=ColorBrush("#0E192F");
        box.Effect=new System.Windows.Media.Effects.DropShadowEffect{ShadowDepth=3,BlurRadius=0,Color=Color.FromRgb(14,25,47)};
        break;
    }
    var contentStack=new StackPanel{Orientation=Orientation.Vertical};
    var text=new TextBlock{TextWrapping=TextWrapping.Wrap,FontSize=fontSize,FontFamily=ff,Foreground=ColorBrush(pal[3])};
    if(panel.timestamps && r.ts>0){
      var stamp=DateTimeOffset.FromUnixTimeMilliseconds(r.ts).ToLocalTime().ToString("HH:mm");
      text.Inlines.Add(new Run(stamp+"  "){FontSize=Math.Max(10,fontSize*0.78),Foreground=ColorBrush(light?"#4E5968":"#9AA8BC")});
    }
    string prefix=plat=="tiktok"?"♪  ":plat=="kick"?"K  ":plat=="youtube"?"▶  ":plat=="twitch"?"T  ":"✦  ";
    string badges=panel.badges&&r.level>0?"★"+r.level+"  ":"";
    bool showAdmin=panel.badges&&r.mod;
    double markSize=Math.Max(15,Math.Min(28,panel.nameSize>0?panel.nameSize:fontSize));
    var username=r.user??"İzleyici";
    if(hale){
      var header=new WrapPanel{Margin=new Thickness(0,0,0,fontSize*.42)};
      header.Children.Add(new Border{
        Background=ColorBrush("#D4D2ED",17),BorderBrush=ColorBrush("#FFFBFF",21),BorderThickness=new Thickness(1),
        CornerRadius=new CornerRadius(fontSize*.54),Padding=new Thickness(fontSize*.5,fontSize*.18,fontSize*.5,fontSize*.18),
        Child=new TextBlock{Text=username,FontSize=panel.nameSize>0?panel.nameSize:fontSize*1.05,FontFamily=ff,FontWeight=FontWeights.Bold,
          Foreground=ColorBrush("#FFE3DD"),TextTrimming=TextTrimming.CharacterEllipsis,
          MaxWidth=Math.Max(52,ActualWidth-fontSize*(panel.avatar?6.5:3.5)-55)}
      });
      if(showAdmin)header.Children.Add(AdminMark(markSize));
      header.Children.Add(new TextBlock{Text=prefix+badges,FontWeight=FontWeights.Bold,FontSize=fontSize*.8,
        Foreground=accent,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(7,0,0,0)});
      contentStack.Children.Add(header);
    }else{
      if(theme=="arena"||theme=="cizgi")username=username.ToUpper(TrCulture);
      if(theme=="inci")username+=" ♡";
      var nameRun=new Run(prefix+badges+username+(showAdmin?"":"  ")){FontWeight=FontWeights.Bold,Foreground=accent};
      if(panel.nameSize>0)nameRun.FontSize=panel.nameSize;
      if(theme=="arena"||theme=="kadife"||theme=="cizgi")nameRun.FontStyle=FontStyles.Italic;
      if(theme=="kadife"&&panel.font=="default")nameRun.FontFamily=new FontFamily("Georgia");
      text.Inlines.Add(nameRun);
      if(showAdmin)text.Inlines.Add(new InlineUIContainer(AdminMark(markSize)){BaselineAlignment=BaselineAlignment.Center});
    }
    if(panel.badges&&r.tags!=null&&r.tags.Length>0){
      var tagFg=ColorBrush(light?"#C94A00":"#FFA94D");
      var tagBg=ColorBrush(light?"#FF8C00":"#FF922B",22);
      foreach(var tg in r.tags){
        if(!string.IsNullOrEmpty(tg)){
          text.Inlines.Add(new Run(" "+tg+" "){FontSize=Math.Max(10,fontSize*0.76),FontWeight=FontWeights.Bold,Foreground=tagFg,Background=tagBg});
          text.Inlines.Add(new Run(" "));
        }
      }
    }
    if(!string.IsNullOrEmpty(r.text)){
      if(!hale&&text.Inlines.Count>0&&(theme=="arena"||theme=="inci"||theme=="bilet"||theme=="kadife"||theme=="balon"||theme=="cizgi"))text.Inlines.Add(new LineBreak());
      int index=r.kind=="gift"?r.text.LastIndexOf(" ×",StringComparison.Ordinal):-1;
      AppendRichRuns(text,index>0?r.text.Substring(0,index):r.text,r.emotes,fontSize,panel.bold||hale||theme=="cizgi",light,panel.media);
      if(index>0)text.Inlines.Add(new Run("  "+r.text.Substring(index+1)+" "){FontWeight=FontWeights.Bold,Foreground=accent});
    }
    contentStack.Children.Add(text);

    var mediaHolder=new Border{
      Margin=new Thickness(0,5,0,0),CornerRadius=new CornerRadius(7),ClipToBounds=true,
      HorizontalAlignment=HorizontalAlignment.Left,Visibility=Visibility.Collapsed
    };
    if(panel.media){
      if(!string.IsNullOrEmpty(r.media)){
        LoadCardMedia(mediaHolder,r.media,r);
      }else if(r.mediaPending){
        mediaHolder.Child=new TextBlock{
          Text=r.mediaKind=="gif"?"GIF yükleniyor…":"Resim yükleniyor…",
          FontSize=Math.Max(11,fontSize*0.8),FontStyle=FontStyles.Italic,
          Foreground=ColorBrush(light?"#4E5968":"#9AA8BC")
        };
        mediaHolder.Visibility=Visibility.Visible;
      }
      contentStack.Children.Add(mediaHolder);
    }

    Border avBox=null;
    if(panel.avatar){
      double avSize=panel.avatarSize>0?panel.avatarSize:hale?fontSize*2.65:theme=="serit"?fontSize*1.45:Math.Max(24,Math.Min(42,Math.Round(fontSize*1.75)));
      string initial=!string.IsNullOrWhiteSpace(r.user)?r.user.Trim().Substring(0,1).ToUpper(TrCulture):"?";
      avBox=new Border{
        Width=avSize,Height=avSize,Margin=new Thickness(0,1,8,0),
        CornerRadius=new CornerRadius(theme=="terminal"?0:theme=="retro"?2:avSize/2),
        BorderBrush=accent,BorderThickness=new Thickness(1),
        Background=ColorBrush(light?"#FFFFFF":"#292943",light?75:100),
        VerticalAlignment=VerticalAlignment.Top,ClipToBounds=true,
        Child=new TextBlock{Text=initial,FontSize=Math.Max(11,avSize*0.48),FontWeight=FontWeights.Bold,
          Foreground=accent,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}
      };
      if(hale){
        var ring=r.kind=="gift"?"#FFDC87":"#80EAE7";
        avBox.BorderBrush=ColorBrush(ring);
        avBox.BorderThickness=new Thickness(1.6);
        avBox.Margin=new Thickness(0,0,fontSize*.75,0);
        avBox.Effect=new System.Windows.Media.Effects.DropShadowEffect{ShadowDepth=0,Opacity=.68,BlurRadius=fontSize*.74,Color=ColorBrush(ring).Color};
      }
      if(theme=="arena"||theme=="bilet")avBox.CornerRadius=new CornerRadius(3);
      if(theme=="cizgi")avBox.Background=ColorBrush("#FFE461");
      if(!string.IsNullOrEmpty(r.avatar))LoadCardAvatar(avBox,r.avatar);
      var dock=new DockPanel{LastChildFill=true};
      DockPanel.SetDock(avBox,Dock.Left);
      dock.Children.Add(avBox);
      dock.Children.Add(contentStack);
      box.Child=dock;
    }else{
      box.Child=contentStack;
    }
    box.Tag=new CardTag{Row=r,MediaHolder=mediaHolder,AvatarBox=avBox};
    if(!string.IsNullOrEmpty(r.id)&&r.kind!="test"){
      box.Cursor=Cursors.Hand;
      box.ToolTip="OBS /highlight kaynağına sabitlemek için tıkla";
      box.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;Send(new{type="highlight",row=r});};
    }
    return box;
  }
  void PruneExpiredCards(){
    long now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    for(int i=Chat.Children.Count-1;i>=0;i--){
      if(Chat.Children[i] is Border card && card.Tag is CardTag info && Expiry(info.Row)<=now){
        Chat.Children.RemoveAt(i);
      }
    }
    Welcome.Visibility=Chat.Children.Count==0&&PinBar.Visibility!=Visibility.Visible?Visibility.Visible:Visibility.Collapsed;
    ScheduleExpiry(now);
  }
  long Expiry(ChatRow m){
    if(m.kind=="test")return m.ts+8000;
    if(panel.duration>0)return m.ts+panel.duration*1000L;
    return long.MaxValue;
  }
  void ScheduleExpiry(long now){
    expireTimer.Stop();
    long next=long.MaxValue;
    foreach(var m in rows){
      if(!(panel.source=="all"||panel.source==m.platform))continue;
      if(!panel.gifts&&m.kind=="gift")continue;
      if(!panel.media&&string.IsNullOrEmpty(m.text))continue;
      long exp=Expiry(m);
      if(exp>now&&exp<next)next=exp;
    }
    if(next<long.MaxValue){
      expireTimer.Interval=TimeSpan.FromMilliseconds(Math.Max(50,Math.Min(600000,next-now+25)));
      expireTimer.Start();
    }
  }
  void AnimateCard(Border card,bool leaving){
    string mode=leaving?panel.exit:panel.entrance;
    void Remove(){
      Chat.Children.Remove(card);
      if(Chat.Children.Count==0&&PinBar.Visibility!=Visibility.Visible)Welcome.Visibility=Visibility.Visible;
    }
    if(!panel.motion||mode=="none"||!SystemParameters.ClientAreaAnimation){
      if(leaving)Remove();
      return;
    }
    var duration=TimeSpan.FromMilliseconds(leaving?190:215);
    var opacity=new DoubleAnimation(leaving?1:0,leaving?0:1,duration);
    if(leaving){card.IsHitTestVisible=false;opacity.Completed+=(s,e)=>Remove();}
    card.BeginAnimation(OpacityProperty,opacity);
    var easing=new QuadraticEase{EasingMode=leaving?EasingMode.EaseIn:EasingMode.EaseOut};
    if(mode=="pop"){
      var scale=new ScaleTransform();
      card.RenderTransformOrigin=new Point(.5,.5);
      card.RenderTransform=scale;
      var a=new DoubleAnimation(leaving?1:.78,leaving?.78:1,duration){EasingFunction=easing};
      scale.BeginAnimation(ScaleTransform.ScaleXProperty,a);
      scale.BeginAnimation(ScaleTransform.ScaleYProperty,a);
    }else if(mode!="fade"){
      var move=new TranslateTransform();
      card.RenderTransform=move;
      double d=mode=="drop"?22:mode=="slide"?36:-22;
      move.BeginAnimation(mode=="slide"?TranslateTransform.XProperty:TranslateTransform.YProperty,
        new DoubleAnimation(leaving?0:-d,leaving?d:0,duration){EasingFunction=easing});
    }
  }
  void Append(IEnumerable<ChatRow> inputRows) {
    long now=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    int limit=Math.Max(4,Math.Min(50,panel.limit));
    var show=inputRows.Where(m=>!IsPinned(m)&&(panel.source=="all"||panel.source==m.platform)&&(panel.gifts||m.kind!="gift")&&(panel.media||!string.IsNullOrEmpty(m.text))&&(localFilter=="all"||(localFilter=="gifts"&&m.kind=="gift")||(localFilter=="mentions"&&!string.IsNullOrEmpty(m.text)&&MentionRx.IsMatch(m.text)))&&Expiry(m)>now).ToArray();
    for(int i=Math.Max(0,show.Length-limit);i<show.Length;i++){
      var card=Card(show[i]);
      Chat.Children.Add(card);
      if(!ReferenceEquals(inputRows,rows))AnimateCard(card,false);
    }
    if(Chat.Children.Count>limit)Chat.Children.RemoveRange(0,Chat.Children.Count-limit);
    Welcome.Visibility=Chat.Children.Count==0&&PinBar.Visibility!=Visibility.Visible?Visibility.Visible:Visibility.Collapsed;
    Scroll.ScrollToEnd();
    ScheduleExpiry(now);
  }
  bool IsPinned(ChatRow m)=>pinnedRow!=null&&pinnedRow.platform==m.platform&&m.id==pinnedRow.id;
  void DismissPin(object s,RoutedEventArgs e)=>Send(new{type="highlight"});
  void ToggleGifts(object s,RoutedEventArgs e)=>Send(new{type="panel-gifts",value=!panel.gifts});
  void CycleFilter(object s,RoutedEventArgs e){
    localFilter=localFilter=="all"?"mentions":localFilter=="mentions"&&panel.gifts?"gifts":"all";
    FilterBtn.Content=localFilter=="all"?"Tümü":localFilter=="mentions"?"@Etiket":"Hediye";
    FilterBtn.Foreground=localFilter=="all"?Brushes.White:ColorBrush("#FFA94D");
    Redraw();
  }
  void Redraw(){
    if(!panel.gifts&&localFilter=="gifts"){localFilter="all";FilterBtn.Content="Tümü";FilterBtn.Foreground=Brushes.White;}
    GiftBtn.Content=panel.gifts?"Hediyeler ✓":"Hediyeler ×";
    var pin=pinnedRow;
    bool show=pin!=null&&(panel.source=="all"||panel.source==pin.platform)&&(panel.gifts||pin.kind!="gift");
    PinBar.Visibility=show?Visibility.Visible:Visibility.Collapsed;
    PinTitle.FontSize=panel.nameSize>0?panel.nameSize:12;
    PinTitle.Inlines.Clear();
    if(show){
      PinTitle.Inlines.Add(new Run("📌 SABİTLENDİ   ·   "+pin.user));
      if(pin.mod&&panel.badges)PinTitle.Inlines.Add(new InlineUIContainer(AdminMark(PinTitle.FontSize+2)){BaselineAlignment=BaselineAlignment.Center});
    }
    PinText.Text=show?(string.IsNullOrEmpty(pin.text)?"[Medya]":pin.text):"";
    PinText.FontSize=Math.Min(22,panel.size);
    Chat.Children.Clear();
    if(WindowState!=WindowState.Minimized)Append(rows);else dirtyWhileMinimized=true;
  }
  void ShowState(){
    if(toast.IsEnabled)return;
    var lm=state.room=="off"?"Kapalı":state.room=="live"?"Canlı":state.room=="room"?"Odada":"Bekliyor";
    var parts=new List<string>{"Lumni "+lm};
    var tt=state.tiktok==null||state.tiktok.Count==0?"Kapalı":state.tiktok.Values.Contains("live")?"Canlı":"Bekliyor";
    parts.Add("TT "+tt);
    if(state.kick!=null&&state.kick.Count>0)
      parts.Add("Kick "+(state.kick.Values.Contains("live")?"Canlı":"Bekliyor"));
    if(state.youtube!=null&&state.youtube.Count>0)
      parts.Add("YT "+(state.youtube.Values.Contains("live")?"Canlı":"Bekliyor"));
    if(state.twitch!=null&&state.twitch.Count>0)
      parts.Add("TW "+(state.twitch.Values.Contains("live")?"Canlı":"Bekliyor"));
    parts.Add("OBS "+state.outputs);
    Info.Text=locked?"Kilit açık  •  Geri dönmek için F8":string.Join("  ·  ",parts);
    Detach.Visibility=room==null?Visibility.Collapsed:Visibility.Visible;
  }
  void Notify(string t){toast.Stop();Info.Text=t;toast.Start();}
  void ToggleComposer(object s,RoutedEventArgs e){
    Composer.Visibility=Composer.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
    if(Composer.Visibility==Visibility.Visible){
      PostStatus.Text=room==null?"Önce Lumni’den yayın odanı aç.":"";
      Draft.Focus();
    }
  }
  async void PostChat(object s,RoutedEventArgs e){
    string message=Draft.Text.Trim();
    if(message.Length==0||!PostBtn.IsEnabled)return;
    PostBtn.IsEnabled=false;Draft.IsReadOnly=true;
    PostStatus.Text="Sohbet alanı kontrol ediliyor…";
    try{
      string result=room==null?"room":await room.SendChatAsync(message);
      if(result=="clicked"){
        Draft.Clear();
        PostStatus.Text="Gönder düğmesine basıldı. Teslimi yayın sohbetinden kontrol et.";
      }else if(result=="room")PostStatus.Text="Lumni’de yayın odana gir ve sohbetin bağlanmasını bekle.";
      else if(result=="draft")PostStatus.Text="Lumni’de yazılı bir taslak var. Önce onu kontrol et.";
      else if(result=="length")PostStatus.Text="Mesaj Lumni sınırını aşıyor. Kısaltıp tekrar dene.";
      else if(result=="field")PostStatus.Text="Kanala yaz alanı bulunamadı. Lumni’de yayın sohbetini aç.";
      else if(result=="disabled")PostStatus.Text="Lumni yazmaya izin vermiyor. Oturumunu ve oda izinlerini kontrol et.";
      else if(result=="dialog"||result=="ambiguous")PostStatus.Text="Lumni’de açık pencereyi kapatıp tek yayın sohbeti seç.";
      else if(result=="waiting")PostStatus.Text="Gönder düğmesi açılmadı. Mesajı Lumni’deki taslaktan kontrol et.";
      else if(result=="changed")PostStatus.Text="Lumni’deki metin değişti. Taslağı kontrol et.";
      else PostStatus.Text="Gönderim doğrulanamadı. Tekrar denemeden önce odayı kontrol et.";
    }catch{PostStatus.Text="Gönderim doğrulanamadı. Tekrar denemeden önce odayı kontrol et.";}
    finally{PostBtn.IsEnabled=true;Draft.IsReadOnly=false;}
  }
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
  void OpenStudio(string targetUrl){
    if(studio==null){
      studio=new StudioWindow(this,Site+"/",targetUrl);
      studio.Closed+=(a,b)=>studio=null;
    }else{
      studio.OpenUrl(targetUrl);
    }
    studio.Show();studio.WindowState=WindowState.Normal;studio.Activate();
  }
  void Studio(object s,RoutedEventArgs e)=>OpenStudio(Site+"/");
  void PanelStyle(object s,RoutedEventArgs e)=>OpenStudio(Site+"/?tab=panel");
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
    Header.Opacity=Footer.Opacity=locked?.28:1;ApplyShell();
    toast.Stop();ShowState();
  }
  void Finish(object s,CancelEventArgs e){
    exiting=true;updateTimer.Stop();expireTimer.Stop();studio?.Close();pairWindow?.Close();
    if(registered)UnregisterHotKey(hwnd,4850);
    room?.Release();
    kickBridge?.ReleaseAll();
    try{trayIcon?.Dispose();}catch{}
    try{tts?.Dispose();}catch{}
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
