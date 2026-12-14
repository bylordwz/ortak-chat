# Ortak Chat

Lumni ve TikTok yayınlarındaki sohbeti bir Windows penceresinde ve OBS tarayıcı kaynağında gösterir. Şeffaf yayın görünümü için altı tema sunar.

![Ortak Chat yayın stüdyosu ve tema seçenekleri](docs/onizleme.png)

## Kurulum

1. GitHub Releases bölümündeki **OrtakChat-2.1-Windows-x64.zip** dosyasını indir ve tamamını bir klasöre çıkar.
2. **OrtakChat.exe** dosyasını çalıştır. Lumni düğmesinden kendi yayın odanı aç. TikTok için **OBS ve tema → Kanallar** bölümünü kullan.
3. OBS’de **Kaynaklar → + → Tarayıcı** üzerinden yeni bir kaynak oluştur. Yerel dosya seçeneği kapalıyken `http://localhost:4850/obs` adresini gir. Başlangıç için 460 × 720 piksel uygundur.

Uygulama açıkken [yayın stüdyosundan](http://localhost:4850/) ayarları değiştirebilirsin. Örnek sekmesi yalnızca stüdyoda görünür. **OBS’ye test gönder** düğmesi yerel kaynağa sekiz saniyelik bir mesaj ekler.

| Kaynak | OBS adresi |
| --- | --- |
| Ortak sohbet | `http://localhost:4850/obs` |
| Lumni | `http://localhost:4850/obs?source=lumni` |
| TikTok | `http://localhost:4850/obs?source=tiktok` |

Windows 10 veya 11 x64, .NET Framework 4.7.2 veya üstü ve Lumni için Edge WebView2 Runtime gerekir. Node.js hazır pakete dahildir. Canlı mesaj alımı platformların erişilebilirliğine ve yayın odasına bağlıdır. Ayrıntılar [kullanım kılavuzunda](KULLANIM.txt).

## Yerel veriler

Sunucu yalnızca bu bilgisayarda dinler. Sohbet geçmişi bellekte tutulur. Uygulama ayarları ve yerel tarayıcı profili Windows kullanıcı klasöründeki `%LOCALAPPDATA%\OrtakChatStudio` altında saklanır. Paylaşım için temiz ZIP dosyasını kullan.

OBS adresindeki `localhost` yayın bilgisayarını gösterir. Lumni ve TikTok bağlantıları internet kullanır. TikTok bağlantısı resmî değildir ve üçüncü taraf hizmetlere istek gönderebilir. Profil görsellerini açtığında görseller internetten yüklenebilir.

## Üçüncü taraf yazılımları

[Bileşenler ve bildirimler](licenses/BILESENLER.txt) dosyasında sürümleri ve ilgili lisans metinlerinin konumlarını bulabilirsin. Hazır pakette `motor/lisanslar` ve `motor/node_modules` klasörlerini birlikte sakla. TikTok bağlantısı için kullanılan kütüphanenin [lisansında](https://github.com/zerodytrash/TikTok-Live-Connector/blob/ts-rewrite/LICENSE) OBS sohbet araçlarıyla ilgili özel hükümler bulunur.

## Kaynaktan derleme

Windows x64 üzerinde PowerShell 7, .NET 10 SDK ve Node.js 24 x64 ile çalıştır.

```powershell
.\build.ps1
```

Betik her derleme için `build` altında yeni bir klasör açar. WebView2 ve Node.js bağımlılıklarını hazırladıktan sonra ZIP yolunu yazdırır.

## Tarayıcı testleri

Microsoft Edge kurulu olmalı ve 4850 numaralı bağlantı noktası boş olmalı.

```powershell
npm.cmd ci --prefix motor --ignore-scripts
npm.cmd test --prefix motor
```

Testler sentetik mesajlarla altı temayı, süre ve platform filtrelerini, yinelenen mesajları, yeniden bağlantıyı ve yoğun mesaj akışını kontrol eder. Gerçek yayın hesabına bağlanmaz.
