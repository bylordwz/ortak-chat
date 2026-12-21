using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace OrtakChat {
 internal sealed class MediaViewer:Window {
  internal readonly ChatRow Message;
  readonly Image image=new Image{Stretch=Stretch.Uniform,Cursor=Cursors.Hand};
  readonly ScrollViewer viewport=new ScrollViewer{
   HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
   Background=Brushes.Black
  };
  readonly Button fit=new Button(), stop=new Button(), send=new Button();
  readonly TextBlock status=new TextBlock{Foreground=Brushes.White,Margin=new Thickness(8),TextWrapping=TextWrapping.Wrap};
  double zoom=1;
  Point? drag;
  internal MediaViewer(MainWindow owner,ChatRow row,DecodedMedia small,string url){
   Owner=owner;Topmost=true;Message=row;
   Title="Görsel · "+row.user;
   Width=Math.Min(820,SystemParameters.WorkArea.Width*.86);
   Height=Math.Min(660,SystemParameters.WorkArea.Height*.85);
   MinWidth=345;MinHeight=260;
   WindowStartupLocation=WindowStartupLocation.CenterScreen;
   Background=new SolidColorBrush(Color.FromRgb(16,21,30));
   var dock=new DockPanel{Margin=new Thickness(8)};
   var bar=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center};
   void Add(Button b,string title,Action onClick){
    b.Content=title;b.Margin=new Thickness(3);b.Padding=new Thickness(10,5,10,5);
    b.Click+=(s,e)=>onClick();
    bar.Children.Add(b);
   }
   Add(new Button(),"−",()=>Zoom(zoom-.25));
   Add(fit,"100%",()=>Zoom(1));
   fit.ToolTip="Ekrana sığdır";
   Add(new Button(),"+",()=>Zoom(zoom+.25));
   Add(send,"OBS’ye ver",()=>owner.Send(new{type="projection",action="project",id=row.id,platform=row.platform,media=row.media}));
   Add(stop,"Yayından kaldır",()=>owner.Send(new{type="projection",action="stop"}));
   Add(new Button(),"Kapat",Close);
   DockPanel.SetDock(bar,Dock.Top);dock.Children.Add(bar);
   DockPanel.SetDock(status,Dock.Bottom);dock.Children.Add(status);
   viewport.Content=image;
   dock.Children.Add(viewport);Content=dock;
   SourceInitialized+=(s,e)=>{if(!ScreenGuard.Protect(this))owner.ShowPrivacy(false);};
   KeyDown+=(s,e)=>{if(e.Key==Key.Escape)Close();};
   viewport.SizeChanged+=(s,e)=>Zoom(zoom);
   viewport.PreviewMouseWheel+=(s,e)=>{e.Handled=true;Zoom(zoom+(e.Delta>0?.25:-.25),e.GetPosition(viewport));};
   image.MouseLeftButtonDown+=(s,e)=>{
    var pos=e.GetPosition(viewport);
    drag=new Point(viewport.HorizontalOffset+pos.X,viewport.VerticalOffset+pos.Y);
    image.CaptureMouse();
   };
   image.MouseMove+=(s,e)=>{
    if(!drag.HasValue)return;
    var pos=e.GetPosition(viewport);
    viewport.ScrollToHorizontalOffset(drag.Value.X-pos.X);
    viewport.ScrollToVerticalOffset(drag.Value.Y-pos.Y);
   };
   image.MouseLeftButtonUp+=(s,e)=>image.ReleaseMouseCapture();
   image.LostMouseCapture+=(s,e)=>drag=null;
   Loaded+=async(s,e)=>{
    Zoom(1);
    var full=small;
    if(small.Frames.Length==1&&row.media.StartsWith("/media/",StringComparison.Ordinal)){
      image.Source=small.Frames[0];
      full=await MediaLoader.LoadLargeAsync(url)??small;
    }
    if(IsVisible)MediaLoader.Attach(image,full,this);
   };
  }
  internal void UpdateStatus(string active,bool error=false){
   stop.IsEnabled=!string.IsNullOrEmpty(active);
   status.Text=error?"Görsel artık mevcut değil. Başka bir mesaj seç.":
    active==Message.media?"Görsel OBS’ye gönderildi. Kapatmak yayından kaldırmaz.":
    stop.IsEnabled?"OBS’de başka bir görsel seçili.":"Önizleme · Tekerlekle yakınlaştır, sürükleyerek gezin. OBS’ye tam görsel gider.";
  }
  void Zoom(double value,Point? cursor=null){
   double next=Math.Max(1,Math.Min(6,value)),ratio=next/zoom;
   double x=cursor?.X??viewport.ActualWidth/2,y=cursor?.Y??viewport.ActualHeight/2;
   double left=(viewport.HorizontalOffset+x)*ratio-x,top=(viewport.VerticalOffset+y)*ratio-y;
   zoom=next;fit.Content=(zoom*100).ToString("0")+"%";
   image.Width=Math.Max(1,viewport.ActualWidth-2)*zoom;
   image.Height=Math.Max(1,viewport.ActualHeight-2)*zoom;
   viewport.ScrollToHorizontalOffset(left);viewport.ScrollToVerticalOffset(top);
  }
 }
}
