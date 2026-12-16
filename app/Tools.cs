using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Diagnostics;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Wpf;

namespace OrtakChat {
 internal static class ScreenGuard {
  [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint mode);
  [DllImport("user32.dll")] static extern bool GetWindowDisplayAffinity(IntPtr h, out uint mode);
  internal static bool Protect(Window w) {
   try {
    var h=new WindowInteropHelper(w).Handle;
    return SetWindowDisplayAffinity(h,0x11)&&GetWindowDisplayAffinity(h,out var mode)&&mode==0x11;
   }catch{return false;}
  }
 }
 internal class StudioWindow : Window {
  readonly WebView2 web=new WebView2();
  readonly string baseSite;
  string pendingUrl;
  bool gone;
  internal StudioWindow(MainWindow owner,string site,string initialUrl=null) {
   baseSite=site;pendingUrl=initialUrl??site;
   Title="Ortak Chat  ·  Yayın stüdyosu";Width=1210;Height=865;
   MaxWidth=SystemParameters.WorkArea.Width;MaxHeight=SystemParameters.WorkArea.Height;
   WindowStartupLocation=WindowStartupLocation.CenterScreen;
   Background=Brushes.Black;Content=web;
   SourceInitialized+=(s,e)=>{if(!ScreenGuard.Protect(this)){owner.ShowPrivacy(false);Title+="  ·  Yakalama koruması yok";}};
   Closed+=(s,e)=>{gone=true;web.Dispose();};
   Loaded+=async (s,e)=>{
    try{
     var env=await Microsoft.Web.WebView2.Core.CoreWebView2Environment.CreateAsync(null,Path.Combine(MainWindow.Folder,"Studio"));
     if(gone)return;
     await web.EnsureCoreWebView2Async(env);
     if(gone)return;
     var core=web.CoreWebView2;
     core.Settings.IsWebMessageEnabled=false;
     core.Settings.AreDevToolsEnabled=false;
     core.Settings.IsPasswordAutosaveEnabled=false;
     core.Settings.AreDefaultContextMenusEnabled=false;
     core.NewWindowRequested+=(a,b)=>b.Handled=true;
     core.NavigationStarting+=(a,b)=>{b.Cancel=!b.Uri.StartsWith(baseSite,StringComparison.OrdinalIgnoreCase);};
     core.Navigate(pendingUrl);
    }catch{if(!gone){Content=new TextBlock{Text="Stüdyo açılamadı. WebView2 Runtime kurulumunu kontrol et.",Foreground=Brushes.White,Margin=new Thickness(22)};}}
   };
  }
  internal void OpenUrl(string url){
   if(gone||string.IsNullOrEmpty(url)||!url.StartsWith(baseSite,StringComparison.OrdinalIgnoreCase))return;
   pendingUrl=url;
   if(web.CoreWebView2!=null)web.CoreWebView2.Navigate(url);
  }
 }
 internal class SmallWindow : Window {
  protected StackPanel panel=new StackPanel{Margin=new Thickness(22)};
  internal SmallWindow(MainWindow owner,string title){
   Owner=owner;Title="Ortak Chat  ·  "+title;Width=416;SizeToContent=SizeToContent.Height;
   WindowStartupLocation=WindowStartupLocation.CenterScreen;ResizeMode=ResizeMode.NoResize;Topmost=true;
   Background=new SolidColorBrush(Color.FromRgb(18,24,34));Foreground=Brushes.White;Content=panel;
   SourceInitialized+=(s,e)=>{if(!ScreenGuard.Protect(this)){owner.ShowPrivacy(false);Title+="  ·  Yakalama koruması yok";}};
   Label(title,19);
  }
  public TextBlock Label(string text,int size=14){
   var el=new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,FontSize=size,Margin=new Thickness(0,0,0,12),Foreground=Brushes.White};
   panel.Children.Add(el);return el;
  }
  public Button ActionButton(string text,Action act) {
   var el=new Button{Content=text,Margin=new Thickness(0,8,0,0),Padding=new Thickness(10,9,10,9)};
   el.Click+=(s,e)=>act();panel.Children.Add(el);return el;
  }
  public TextBox Field(int value){
   var box=new TextBox{Text=value.ToString(),MaxLength=4,Padding=new Thickness(8,5,8,5),FontSize=16,Margin=new Thickness(0,0,0,10)};
   panel.Children.Add(box);return box;
  }
 }
 internal class PairWindow : SmallWindow {
  readonly ComboBox adapters=new ComboBox{Margin=new Thickness(0,0,0,14),Padding=new Thickness(7)};
  readonly TextBlock state,code;
  readonly Image qrImage;
  readonly Border qrBox;
  readonly Button start,copyCode;
  internal PairWindow(MainWindow owner):base(owner,"Telefona bağlan"){
   Label("İki cihazda aynı özel ağı kullan. Aşağıdaki ağı seçip QR veya kod oluştur. Yalnız kendi telefonunda kullan.");
   panel.Children.Add(adapters);
   state=Label("Ağlar aranıyor…");
   qrImage=new Image{Width=174,Height=174,Stretch=Stretch.Uniform};
   RenderOptions.SetBitmapScalingMode(qrImage,BitmapScalingMode.NearestNeighbor);
   qrBox=new Border{
    Background=Brushes.White,CornerRadius=new CornerRadius(10),Padding=new Thickness(10),
    HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,0,0,10),
    Visibility=Visibility.Collapsed,Child=qrImage
   };
   panel.Children.Add(qrBox);
   code=new TextBlock{Text="",FontSize=16,FontFamily=new FontFamily("Consolas"),Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center,Margin=new Thickness(0,0,0,8)};
   panel.Children.Add(code);
   copyCode=ActionButton("Kodu kopyala",()=>{
    if(!string.IsNullOrEmpty(code.Text)){try{Clipboard.SetText(code.Text);state.Text="Bağlantı kodu panoya kopyalandı.";}catch{}}
   });
   copyCode.Visibility=Visibility.Collapsed;
   Label("Yalnız sohbet aktarılır. Kodu veya QR’ı paylaşma. Pencereyi kapatırsan bağlantı kesilir.",12);
   start=ActionButton("QR ve kod oluştur",()=>{if(adapters.SelectedIndex>=0)owner.Send(new{type="pair",index=adapters.SelectedIndex});});
   start.IsEnabled=false;
   ActionButton("Küçült",()=>WindowState=WindowState.Minimized);
   ActionButton("Bağlantıyı kapat",Close);
   Closed+=(s,e)=>owner.Send(new{type="unpair"});
   Loaded+=(s,e)=>owner.Send(new{type="phones"});
  }
  internal void Event(Dictionary<string,object> e){
   if((string)e["type"]=="adapters"){
    adapters.Items.Clear();
    foreach(var name in (IEnumerable)e["items"])adapters.Items.Add(name);
    start.IsEnabled=adapters.Items.Count>0;
    if(start.IsEnabled)adapters.SelectedIndex=0;
    state.Text=start.IsEnabled?"Telefonunla aynı ağı seç.":"Özel bir yerel ağa bağlanıp tekrar aç.";
    return;
   }
   switch((string)e["status"]){
    case "ready":
     var pairCode=(string)e["code"];
     code.Text=pairCode;
     try{qrImage.Source=QrCode.RenderBitmap(pairCode,6);qrBox.Visibility=Visibility.Visible;}
     catch{qrBox.Visibility=Visibility.Collapsed;}
     copyCode.Visibility=Visibility.Visible;
     state.Text="Android uygulamasında QR butonuna basıp okut veya kodu gir. 12 saat geçerli.";
     start.Content="Kodu ve QR’ı yenile";
     break;
    case "connected":
     qrBox.Visibility=Visibility.Collapsed;
     state.Text="Telefon bağlandı. Kod yenilenirse bağlantı kesilir.";
     break;
    case "waiting":
     if(!string.IsNullOrEmpty(code.Text)&&qrImage.Source!=null)qrBox.Visibility=Visibility.Visible;
     state.Text="Telefon bağlantısı bekleniyor…";break;
    case "expired":
     qrBox.Visibility=Visibility.Collapsed;copyCode.Visibility=Visibility.Collapsed;
     state.Text="Oturum süresi doldu. Yeni kod oluştur.";code.Text="";break;
    default:
     qrBox.Visibility=Visibility.Collapsed;copyCode.Visibility=Visibility.Collapsed;
     state.Text="Ağ açılamadı. Bağlantını ve 4851 numaralı bağlantı noktasını kontrol et.";code.Text="";break;
   }
  }
 }
 internal static class ReleaseUpdater {
  static readonly Regex ShaLineRx = new Regex(@"([0-9a-fA-F]{64})\s+\S*OrtakChat-[^\s]+-Windows-x64\.zip", RegexOptions.Compiled);

  internal static bool IsNewerVersion(Version current, string tag, out Version parsedRemote) {
   parsedRemote = null;
   if (string.IsNullOrWhiteSpace(tag)) return false;
   if (!Version.TryParse(tag.Trim().TrimStart('v', 'V'), out var raw)) return false;
   var installed = new Version(current.Major, current.Minor, Math.Max(0, current.Build));
   parsedRemote = new Version(raw.Major, raw.Minor, Math.Max(0, raw.Build));
   return parsedRemote > installed;
  }

  internal static bool TryFindWindowsAsset(Dictionary<string, object> release, out string url, out long size) {
   url = "";
   size = 0;
   if (release == null || !release.TryGetValue("assets", out var aObj) || !(aObj is IList assets)) return false;
   foreach (var item in assets) {
    if (!(item is Dictionary<string, object> asset)) continue;
    var name = asset.TryGetValue("name", out var nObj) ? nObj as string ?? "" : "";
    var dl = asset.TryGetValue("browser_download_url", out var uObj) ? uObj as string ?? "" : "";
    if (!name.StartsWith("OrtakChat-", StringComparison.OrdinalIgnoreCase) ||
        !name.EndsWith("-Windows-x64.zip", StringComparison.OrdinalIgnoreCase)) continue;
    if (!Uri.TryCreate(dl, UriKind.Absolute, out var uri) ||
        !string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase)) continue;
    if (!string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase) &&
        !uri.Host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase)) continue;
    url = dl;
    if (asset.TryGetValue("size", out var sObj) && sObj != null) {
     try { size = Convert.ToInt64(sObj); } catch { size = 0; }
    }
    return true;
   }
   return false;
  }

  internal static string TryExtractExpectedSha256(Dictionary<string, object> release) {
   if (release == null || !release.TryGetValue("body", out var bObj) || !(bObj is string body)) return "";
   var m = ShaLineRx.Match(body);
   return m.Success ? m.Groups[1].Value.ToLowerInvariant() : "";
  }

  internal static string LocatePayloadRoot(string extractedDir) {
   if (string.IsNullOrEmpty(extractedDir) || !Directory.Exists(extractedDir)) return "";
   bool IsValid(string dir) =>
     File.Exists(Path.Combine(dir, "OrtakChat.exe")) &&
     File.Exists(Path.Combine(dir, "motor", "service.cjs")) &&
     File.Exists(Path.Combine(dir, "motor", "node.exe"));
   if (IsValid(extractedDir)) return extractedDir;
   foreach (var sub in Directory.GetDirectories(extractedDir)) {
    if (IsValid(sub)) return sub;
   }
   return "";
  }

  internal static string Sha256File(string path) {
   using (var sha = SHA256.Create())
   using (var fs = File.OpenRead(path)) {
    var hash = sha.ComputeHash(fs);
    var sb = new StringBuilder(hash.Length * 2);
    foreach (var b in hash) sb.Append(b.ToString("x2"));
    return sb.ToString();
   }
  }
 }

 internal sealed class UpdateProgressWindow : SmallWindow {
  internal readonly ProgressBar Bar;
  internal readonly TextBlock Detail;
  internal readonly Button CancelBtn;
  internal UpdateProgressWindow(MainWindow owner, string titleText, Action onCancel) : base(owner, "Otomatik güncelleme") {
   Label(titleText, 14);
   Bar = new ProgressBar {
    Minimum = 0, Maximum = 100, Height = 13, Margin = new Thickness(0, 2, 0, 8),
    Background = new SolidColorBrush(Color.FromRgb(16, 22, 34)),
    Foreground = new SolidColorBrush(Color.FromRgb(134, 245, 205)),
    BorderThickness = new Thickness(0)
   };
   panel.Children.Add(Bar);
   Detail = Label("Bağlanıyor…", 12);
   CancelBtn = ActionButton("İptal", onCancel);
  }
 }

 public partial class MainWindow {
  StudioWindow studio;
  PairWindow pairWindow;
  bool checking, updating;
  string latest;
  const string ReleaseApi="https://api.github.com/repos/bylordwz/ortak-chat/releases/latest";
  const string ReleaseSite="https://github.com/bylordwz/ortak-chat/releases/latest";
  readonly DispatcherTimer updateTimer=new DispatcherTimer{Interval=TimeSpan.FromHours(6)};
  internal void ShowPrivacy(bool ok) {
   PrivacyLabel.Text=ok?"Koruma açık":"Korumayı denetle";
   PrivacyLabel.Foreground=ok?Brushes.Aquamarine:Brushes.Orange;
   PrivacyLabel.ToolTip=ok?"Windows yakalama koruması etkin. OBS önizlemesini kontrol et.":"Bir pencere korunamadı. Ekran yakalamak yerine oyun veya pencere kaynağını seç.";
  }
  void Phone(object s,RoutedEventArgs e){
   if(!ready){Notify("Önce sunucunun başlamasını bekle.");return;}
   if(pairWindow==null){pairWindow=new PairWindow(this);pairWindow.Closed+=(a,b)=>pairWindow=null;}
   pairWindow.Show();pairWindow.WindowState=WindowState.Normal;pairWindow.Activate();
  }
  void ResizePanel(object s,RoutedEventArgs e){
   var win=new SmallWindow(this,"Pencere boyutu");
   win.Label("OBS kaynağının boyutunu OBS ve tema bölümünde ayarlayabilirsin.",13);
   win.Label("Genişlik");var w=win.Field((int)ActualWidth);
   win.Label("Yükseklik");var h=win.Field((int)ActualHeight);
   var result=win.Label("En az "+MinWidth+" × "+MinHeight);
   win.ActionButton("Uygula",()=>{
    var area=SystemParameters.WorkArea;
    if(!int.TryParse(w.Text,out var x)||!int.TryParse(h.Text,out var y)||x<MinWidth||y<MinHeight||x>area.Width||y>area.Height){
      result.Text="Aralık "+MinWidth+" × "+MinHeight+" ile "+(int)area.Width+" × "+(int)area.Height;return;
    }
    WindowState=WindowState.Normal; Width=x;Height=y;
    Left=Math.Max(area.Left,Math.Min(Left,area.Right-x));Top=Math.Max(area.Top,Math.Min(Top,area.Bottom-y));win.Close();
   });
   win.ShowDialog();
  }
  void Updates(object s,RoutedEventArgs e){
   CheckRelease(true);
  }
  static bool IsDirectoryWritable(string dir){
   try{
    var probe=Path.Combine(dir,".write-probe-"+Guid.NewGuid().ToString("N")+".tmp");
    File.WriteAllText(probe,"ok");
    File.Delete(probe);
    return true;
   }catch{return false;}
  }
  void OfferFallbackRelease(string status){
   var win=new SmallWindow(this,"Sürüm denetimi");
   win.Label(status);
   win.Label("Yüklü sürüm  "+typeof(MainWindow).Assembly.GetName().Version.ToString(3)+"\nİstersen resmî GitHub sayfasından indirip manuel de güncelleyebilirsin.");
   win.ActionButton("GitHub sürümlerini aç",()=>{try{Process.Start(new ProcessStartInfo(ReleaseSite){UseShellExecute=true});win.Close();}catch{Notify("GitHub sayfası açılamadı.");}});
   win.ActionButton("Kapat",win.Close);win.ShowDialog();
  }
  async void CheckRelease(bool manual){
   if(updating){if(manual)Notify("Güncelleme indiriliyor…");return;}
   if(checking){if(manual)Notify("Denetim sürüyor…");return;}
   checking=true;
   if(manual){
    UpdateBtn.IsEnabled=false;
    UpdateBtn.Content="Denetleniyor…";
   }
   try{
    ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
    var req=(HttpWebRequest)WebRequest.Create(ReleaseApi);
    req.UserAgent="OrtakChat-Desktop";req.Accept="application/vnd.github+json";req.AllowAutoRedirect=false;
    Dictionary<string,object> obj;
    using(var timeout=new CancellationTokenSource(9000))
    using(timeout.Token.Register(req.Abort))
    using(var res=await req.GetResponseAsync())
    using(var reader=new StreamReader(res.GetResponseStream())){
     obj=new JavaScriptSerializer{MaxJsonLength=524288}.Deserialize<Dictionary<string,object>>(await reader.ReadToEndAsync());
    }
    if(exiting)return;
    var tag=obj!=null&&obj.TryGetValue("tag_name",out var tObj)?tObj as string ?? "":"";
    var cur=typeof(MainWindow).Assembly.GetName().Version;
    if(ReleaseUpdater.IsNewerVersion(cur,tag,out var remote)){
     latest=remote.ToString(3);
     UpdateBtn.Content="Güncelle · "+latest;
     UpdateBtn.Foreground=Brushes.Aquamarine;
     if(!manual){
      Notify("Yeni sürüm hazır · "+latest+" — otomatik güncellemek için bas");
     }else if(ReleaseUpdater.TryFindWindowsAsset(obj,out var assetUrl,out var expectedSize)){
      var expectedHash=ReleaseUpdater.TryExtractExpectedSha256(obj);
      await AutoUpdateAsync(latest,assetUrl,expectedSize,expectedHash);
     }else{
      OfferFallbackRelease("Yeni sürüm bulundu ("+latest+"), fakat Windows paketi henüz hazır değil.");
     }
    }else{
     latest=null;
     UpdateBtn.Content="Güncellemeyi denetle";
     UpdateBtn.Foreground=new SolidColorBrush(Color.FromRgb(246,248,250));
     if(manual)Notify("Sürümünüz güncel ("+new Version(cur.Major,cur.Minor,Math.Max(0,cur.Build)).ToString(3)+")");
    }
   }catch{
    if(manual&&!exiting){
     UpdateBtn.Content=latest!=null?"Güncelle · "+latest:"Güncellemeyi denetle";
     OfferFallbackRelease("Sürüm kontrol edilemedi. İnternet bağlantını kontrol et.");
    }
   }finally{
    checking=false;
    if(!updating&&!exiting)UpdateBtn.IsEnabled=true;
   }
  }
  async Task AutoUpdateAsync(string versionStr,string assetUrl,long expectedSize,string expectedHash){
   if(updating||exiting)return;
   updating=true;
   UpdateBtn.IsEnabled=false;
   UpdateBtn.Content="Güncelleniyor…";
   var cts=new CancellationTokenSource();
   var dlg=new UpdateProgressWindow(this,"Yeni sürüm v"+versionStr+" indiriliyor…",()=>{try{cts.Cancel();}catch{}});
   dlg.Closing+=(a,b)=>{if(updating)try{cts.Cancel();}catch{}};
   dlg.Show();

   var stageDir=Path.Combine(Path.GetTempPath(),"OrtakChatUpdate-"+Guid.NewGuid().ToString("N"));
   var zipPath=Path.Combine(stageDir,"update.zip");
   var extractDir=Path.Combine(stageDir,"extracted");
   bool handoffStarted=false;
   try{
    Directory.CreateDirectory(stageDir);
    ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
    await Task.Run(async()=>{
     var req=(HttpWebRequest)WebRequest.Create(assetUrl);
     req.UserAgent="OrtakChat-Desktop";
     req.AllowAutoRedirect=true;
     using(cts.Token.Register(req.Abort))
     using(var resp=await req.GetResponseAsync().ConfigureAwait(false))
     using(var src=resp.GetResponseStream())
     using(var dst=new FileStream(zipPath,FileMode.Create,FileAccess.Write,FileShare.None,81920,true)){
      long total=resp.ContentLength>0?resp.ContentLength:expectedSize;
      var buf=new byte[65536];
      long received=0;
      int read;
      long lastUi=0;
      while((read=await src.ReadAsync(buf,0,buf.Length,cts.Token).ConfigureAwait(false))>0){
       await dst.WriteAsync(buf,0,read,cts.Token).ConfigureAwait(false);
       received+=read;
       long nowTick=Environment.TickCount;
       if(nowTick-lastUi>=90||received==total){
        lastUi=nowTick;
        int pct=total>0?(int)Math.Min(100,received*100/total):0;
        string mb=string.Format(System.Globalization.CultureInfo.GetCultureInfo("tr-TR"),"{0:0.0} MB",received/1048576.0);
        string totMb=total>0?string.Format(System.Globalization.CultureInfo.GetCultureInfo("tr-TR")," / {0:0.0} MB",total/1048576.0):"";
        _=Dispatcher.BeginInvoke(new Action(()=>{
         if(total>0)dlg.Bar.Value=pct; else dlg.Bar.IsIndeterminate=true;
         dlg.Detail.Text=(total>0?("%"+pct+"  ·  "):"")+mb+totMb;
        }));
       }
      }
     }
     cts.Token.ThrowIfCancellationRequested();
     _=Dispatcher.BeginInvoke(new Action(()=>{
      dlg.Bar.IsIndeterminate=true;
      dlg.Detail.Text="Paket doğrulanıyor ve açılıyor…";
     }));
     if(!string.IsNullOrEmpty(expectedHash)){
      var actualHash=ReleaseUpdater.Sha256File(zipPath);
      if(!string.Equals(actualHash,expectedHash,StringComparison.OrdinalIgnoreCase))
       throw new InvalidOperationException("İndirilen paket doğrulaması başarısız.");
     }
     ZipFile.ExtractToDirectory(zipPath,extractDir);
    },cts.Token);

    var payloadRoot=ReleaseUpdater.LocatePayloadRoot(extractDir);
    if(string.IsNullOrEmpty(payloadRoot))
     throw new InvalidOperationException("Güncelleme paketi eksik görünüyor.");

    dlg.Detail.Text="Kurulum hazırlanıyor, uygulama yeniden başlatılacak…";
    dlg.CancelBtn.IsEnabled=false;
    var installDir=AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\','/');
    var cmdPath=Path.Combine(stageDir,"apply.cmd");
    var script=string.Join("\r\n",new[]{
     "@echo off",
     "setlocal",
     "set \"PID=%~1\"",
     "set \"SRC=%~2\"",
     "set \"DST=%~3\"",
     "set \"STAGE=%~4\"",
     "set /a TRIES=0",
     ":waitpid",
     "tasklist /FI \"PID eq %PID%\" 2>nul | find \"%PID%\" >nul",
     "if not errorlevel 1 (",
     "  set /a TRIES+=1",
     "  if %TRIES% GEQ 30 goto copyfiles",
     "  ping 127.0.0.1 -n 2 >nul",
     "  goto waitpid",
     ")",
     ":copyfiles",
     "ping 127.0.0.1 -n 2 >nul",
     "if exist \"%SRC%\\motor\\node_modules\" if exist \"%DST%\\motor\\node_modules\" rmdir /s /q \"%DST%\\motor\\node_modules\" >nul 2>nul",
     "robocopy \"%SRC%\" \"%DST%\" /E /R:10 /W:1 /NFL /NDL /NJH /NJS /NC /NS >nul",
     "if errorlevel 8 exit /b 1",
     "start \"\" \"%DST%\\OrtakChat.exe\"",
     "start \"\" /b cmd /c \"ping 127.0.0.1 -n 3 >nul & rmdir /s /q \"%STAGE%\" >nul 2>nul\"",
     "exit /b 0"
    });
    File.WriteAllText(cmdPath,script,new UTF8Encoding(false));

    var pid=Process.GetCurrentProcess().Id;
    var args="/c \"\""+cmdPath+"\" "+pid+" \""+payloadRoot+"\" \""+installDir+"\" \""+stageDir+"\"\"";
    bool canWrite=IsDirectoryWritable(installDir);
    var psi=new ProcessStartInfo("cmd.exe",args){
     CreateNoWindow=true,
     WindowStyle=ProcessWindowStyle.Hidden,
     UseShellExecute=!canWrite,
     Verb=canWrite?"":"runas"
    };
    Process.Start(psi);
    handoffStarted=true;
    updating=false;
    dlg.Close();
    Application.Current.Shutdown();
   }catch(OperationCanceledException){
    Notify("Güncelleme iptal edildi.");
   }catch(Exception ex){
    if(!exiting)OfferFallbackRelease("Otomatik güncelleme tamamlanamadı:\n"+ex.Message);
   }finally{
    updating=false;
    cts.Dispose();
    if(!handoffStarted){
     try{if(Directory.Exists(stageDir))Directory.Delete(stageDir,true);}catch{}
     if(!exiting){
      try{dlg.Close();}catch{}
      UpdateBtn.IsEnabled=true;
      UpdateBtn.Content=latest!=null?"Güncelle · "+latest:"Güncellemeyi denetle";
     }
    }
   }
  }
 }
}
