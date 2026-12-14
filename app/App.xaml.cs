using System;
using System.Windows;
namespace OrtakChat {
 public partial class App : Application {
  protected override void OnStartup(StartupEventArgs e) {
   base.OnStartup(e);
   DispatcherUnhandledException += (s,args) => {
    args.Handled=true;
    MessageBox.Show("Bir uygulama hatası oluştu. Ortak Chat’i yeniden başlatın.","Ortak Chat",MessageBoxButton.OK,MessageBoxImage.Error);
    Shutdown(1);
   };
  }
 }
}
