# Ortak Chat

Lumni, TikTok, Kick, YouTube ve Twitch yayınlarındaki sohbeti tek bir Windows penceresinde ve OBS tarayıcı kaynağında gösterir. Şeffaf yayın görünümü için 24 tema şablonu, canlı anket, mesaj vurgulama ve uyarı kutusu sunar.

![Ortak Chat yayın stüdyosu, ayrı profil ve isim boyutları ve animasyonlar](docs/studyo.png)

[Windows ve Android sürümlerini indir](https://github.com/bylordwz/ortak-chat/releases/latest)

## Windows 2.11.2

### Lumni sohbeti ve yetkili simgesi

Windows panelinde Yaz → Gönder, Lumni’nin açık yayın odasındaki
“Kanala yaz” alanını kullanır. Gönder düğmesi metin girildikten sonra
belirirse uygulama en fazla 1,2 saniye bekler. Var olan taslağı değiştirmez.
Özel mesaj ve grup kutularına yazmaz. Düğmeye basılması mesajın platform
tarafından kabul edildiği anlamına gelmez. Teslimi Lumni’de kontrol et.

Admin ve moderatör olarak bildirilen kullanıcıların isimlerinin sağında
altın kalkan görünür. OBS ve Windows paneli için Görünüm → Rozetler
ayarını ayrı ayrı açabilirsin. Lumni’de rol bilgisi gelmezse uygulama
yayın sohbetindeki moderatör işaretini mesaj numarasıyla eşleştirir.

![Hale temasında yetkili simgesi, seviye ve Türkçe karakterler](docs/rozet.png)

### Görsel önizleme ve OBS

Görseli büyütmek için Windows panelinde, Sohbeti yönet ekranında veya
stüdyonun Canlı sekmesinde resme ya da GIF'e tıkla. Fare tekerleği veya
+/− düğmeleriyle yakınlaştır. Sürükleyerek gezin. Yüzde düğmesi görüntüyü
pencereye sığdırır.

OBS’ye ver düğmesi seçtiğin görselin tamamını sohbet alanında gösterir.
Yakınlaştırma sadece önizlemeyi değiştirir. Pencereyi kapatsan bile
görsel yayında kalır. Yayından kaldır düğmesiyle sohbete dön.

Görseli OBS’de ayrı konumlandırmak için iki tarayıcı kaynağı kullan.
- Sohbet için http://localhost:4850/obs?spot=0
- Sadece seçilen görsel için http://localhost:4850/gorsel

Tek kaynak kullanıyorsan mevcut /obs adresi yeterli. GIF ve resimler
seçeneğini açık tut. Platform filtresi seçiliyse /obs sadece o platforma
ait görseli gösterir. /gorsel kaynağı seçilen görseli bağımsız gösterir.

### Görünüm ve medya

OBS ve tema → Görünüm bölümünde profil, isim ve mesaj boyutlarını
ayrı ayarla. Profil ve isim kaydırıcılarını en sola götürünce tema
boyutu kullanılır. OBS yayını ile Okuma paneli ayrı ayarları saklar.
Animasyonlar seçeneğini açıp giriş ve silinme efektlerini ayrı seç.
Sohbeti yönet → Gizle, mesajı Ortak Chat ve yayından kaldırır.
Kaynak platformdaki mesajı silmez. Platformdan silinen bir mesaj için
otomatik kaldırma, desteklenen silme olayı ve eşleşen mesaj kimliği gerektirir.
Twitch, YouTube, Kick ve Lumni olayları işlenir. TikTok için Gizle kullan.

Tenor ve Hızlı Resim HTTPS bağlantıları için mesaj başına bir önizleme
oluşturulur. Mesaj beklemeden görünür, resim veya GIF sonra eklenir.
Desteklenen örnek adres biçimleri
- https://tenor.com/view/…
- https://media.tenor.com/…/ornek.gif
- https://hizliresim.com/…
- https://i.hizliresim.com/…jpg

Gelişmiş bölümünden bağlantı önizlemelerini tüm ekranlar için kapatabilirsin.
GIF ve resimler seçeneği her ekran için ayrıdır. Önizleme açıksa sunucu
görsel barındıran siteye bağlanır ve site IP adresini görebilir.
Uygulama bağlantıyı tarayıcıda açmaz. Adres ve dosya türünü kontrol eder,
6 MiB üzerindeki dosyaları reddeder ve görseli yeniden kodlar. Bu bir
antivirüs ya da içerik denetimi değildir. Tanınmayan veya reddedilen
bağlantılar metin olarak kalır. Otomatik önizlemeyi yalnızca güvendiğin
yayınlarda kullan.

Lumni penceresinde hesabına giriş yapıp yayın odasını aç. Windows
panelindeki Yaz düğmesine bas, mesajını yaz ve Gönder'i seç. Bu özellik
deneyseldir. Açık odanın sohbet alanı ve gönder düğmesi tanınamazsa işlem
durur. Gönderim sonucunu Lumni üzerinden kontrol et.

### Tema örnekleri

![Hale, Balon, Arena, İnci, Bilet, Kadife, Şerit ve Çizgi](docs/temalar.png)

## Yapay zekâ ile yayın ayarları

[AGENTS.md](AGENTS.md) dosyası, aynı bilgisayardaki yapay zekâ araçları için kullanım rehberidir. Windows paketinde uygulama açıkken paket klasöründen şu örneği çalıştırabilirsin.

    .\motor\node.exe .\motor\ayar.cjs preview obs.theme=hale obs.size=20 panel.bold=true

Önizleme ayarları değiştirmez. Değişiklik için preview yerine apply, son araç işlemini geri almak için undo kullan. Araç Ortak Chat'in OBS kaynağını ve okuma panelini ayarlar. Hesap ve mesaj verilerini döndürmez.

## Windows ve OBS

1. **OrtakChat-2.11.2-Windows-x64.zip** dosyasının tamamını bir klasöre çıkar.
2. **OrtakChat.exe** dosyasını çalıştır. Lumni düğmesinden kendi yayın odanı aç. TikTok, Kick, YouTube ve Twitch için **OBS ve tema → Kanallar** bölümünü kullan.
3. OBS’de **Kaynaklar → + → Tarayıcı** üzerinden yeni bir kaynak oluştur. Yerel dosya seçeneği kapalıyken `http://localhost:4850/obs` adresini gir. Başlangıç için 460 × 720 piksel uygundur.

Uygulama açıkken [yayın stüdyosundan](http://localhost:4850/) ayarları değiştirebilirsin. Örnek sekmesi yalnızca stüdyoda görünür. **OBS’ye test gönder** düğmesi yerel kaynağa sekiz saniyelik bir mesaj ekler.

### Sohbet yönetimi

![Örnek sohbet, sabit mesaj ve yayın sırası](docs/yonetim.png)

OBS ve tema → Sohbeti yönet yoluyla veya [yönetim ekranı](http://localhost:4850/yonet)
adresinden aç. Bu adresi OBS'de özel tarayıcı paneli olarak kullan.
Yayın sahnesine sohbet eklemek için /obs adresini kullanmaya devam et.

Son 200 mesajda isim veya metin ara. Sorular filtresi soru işareti olan
mesajları gösterir. Duraklat yalnızca açık yönetim ekranını durdurur.
**+ Sıraya** ile en fazla 20 mesaj seç. Sıradakini göster ilk mesajı sıradan
alıp yayına sabitler. Kaldır ile sabitlemeyi bitir. Açık yönetim ekranları
aynı sırayı paylaşır. Sohbeti temizlemek veya uygulamayı kapatmak sırayı siler.

Gelişmiş bölümünde !komut filtresini açarsan !puan gibi yeni mesajlar
tüm ekranlarda gizlenir. Bu ayar başlangıçta kapalıdır.

### Yayın kaynakları

| Kaynak | OBS adresi |
| --- | --- |
| Ortak sohbet | `http://localhost:4850/obs` |
| Lumni | `http://localhost:4850/obs?source=lumni` |
| TikTok | `http://localhost:4850/obs?source=tiktok` |
| Kick | `http://localhost:4850/obs?source=kick` |
| YouTube | `http://localhost:4850/obs?source=youtube` |
| Twitch | `http://localhost:4850/obs?source=twitch` |
| Hediyesiz sohbet | `http://localhost:4850/obs?gifts=0` |
| Sabit kartı ayrı kaynakta kullananlar için | `http://localhost:4850/obs?pins=0` |
| Yatay alt şerit | `http://localhost:4850/obs?layout=bar` |
| Mesaj vurgulama | `http://localhost:4850/highlight` |
| Uyarı kutusu | `http://localhost:4850/alert` |
| Canlı anket | `http://localhost:4850/poll` |

Windows 10 veya 11 x64, .NET Framework 4.7.2 veya üstü ve Lumni/Kick için Edge WebView2 Runtime gerekir. Node.js hazır pakete dahildir. Canlı mesaj alımı platformların erişilebilirliğine ve yayın odasına bağlıdır. Ayrıntılar [kullanım kılavuzunda](KULLANIM.txt).

## Sabit mesajlar ve hediye serileri

Lumni’nin açık yayın odasından gelen sabit mesaj, sohbet süresi dolsa bile üstte kalır. Yeni sabitleme aynı kartı değiştirir. Uygulamadaki **×** yalnızca Ortak Chat’teki kartı kaldırır. Bir mesajı kendin sabitlemek için panelde veya stüdyonun Canlı sekmesinde mesaja tıkla.

Aynı kanalda aynı kişinin art arda gönderdiği aynı hediye tek kartta sayılır. Her yeni hediye 10 saniyelik süreyi yeniden başlatır. Seri devam ederken uyarı sesi ve sesli okuma bir kez çalışır.

- OBS’de **Görünüm → Hediyeleri göster** seçeneği sohbeti ve hediye uyarısını birlikte yönetir. Yalnız sohbetten gizlemek için `?gifts=0` kullan.
- Masaüstündeki **Hediyeler** düğmesi okuma panelini değiştirir. Telefonda kaynak listesinden **Hediyesiz** seçilebilir.
- Yeni temalar **Hale**, **Balon**, **Arena**, **İnci**, **Bilet**, **Kadife**, **Şerit** ve **Çizgi**. Hale için avatarları açıp yazı boyutunu 20 px, opaklığı %88 seçebilirsin. OBS bağlantısı `http://localhost:4850/obs?theme=hale`. Gelişmiş bölümündeki **Sakin Akış** medya, hediye ve hareketi kapatır. **Dikey Yayın** 360 × 640 boyutunu uygular.

## Pencere ve yayın görünümü

**Boyut** masaüstü penceresini boyutlandırır. **Panel** düğmesi veya stüdyodaki **Okuma paneli** sekmesi, yayıncının kendi okuduğu masaüstü penceresinin temasını, yazı tipini (font), boyutunu, kart/pencere opaklığını, profil fotoğraflarını, GIF/resimleri, kalın yazıyı, saat gösterimini ve kaynak filtresini OBS’den tamamen bağımsız ayarlamanı sağlar. Sohbet içindeki `@etiket` bahsetmeleri, satır içi çoklu emote’lar (Twitch/7TV/BetterTTV, Kick ve YouTube özel emojileri), ilk mesaj/özel kullanıcı etiketleri hem OBS’de hem masaüstü okuma panelinde desteklenir. Masaüstü panelinde herhangi bir mesaja tıklayarak `/highlight` OBS kaynağına sabitleyebilir, alt çubuktaki filtreyle (`Tümü` / `@Etiket` / `Hediye`) mesajları süzebilir ve Stüdyo → **Gelişmiş** bölümünden bot/kelime filtresi, sesli okuma (TTS), hazır profiller ve özel CSS ayarlayabilirsin. **OBS ve tema** içindeki genişlik ve yükseklik alanları OBS sohbet alanını belirler. Aynı değerleri OBS tarayıcı kaynağına da gir. Bir kaynağa özel ölçü veya yazı tipi vermek için `http://localhost:4850/obs?width=380&height=650&font=consolas` kullanabilirsin.

Windows 10 sürüm 2004 ve üzerindeki yakalama koruması ana pencere, uygulama içindeki stüdyo, telefon ayarları ve Lumni odası için otomatik açılır. OBS tarayıcı kaynağında sohbet görünür. Yakalama yöntemleri değişebilir. Yayından önce kısa bir test kaydı al. Harici tarayıcı sekmeleri ve sistem iletişim kutuları kapsam dışındadır.

![Windows uygulamasındaki boyut, telefon ve sürüm düğmeleri](docs/pencere.png)

## Android 8 ve üzeri

1. [OrtakChat-2.8.0-Android.apk](https://github.com/bylordwz/ortak-chat/releases/download/v2.8.0/OrtakChat-2.8.0-Android.apk) dosyasını resmî sürüm sayfasından kur.
2. Bilgisayarla aynı özel ağa bağlan. Windows’ta **Telefon → QR ve kod oluştur** yolunu izle.
3. Android uygulamasında **QR** düğmesine basıp bilgisayardaki QR kodu okut (veya kodu elle girip **Bağlan** düğmesine bas). Temayı ve kanalı telefonda ayrıca seçebilirsin.
4. Windows’taki telefon penceresini küçült veya bağlantıyı sonlandırmak için kapat.

Android uygulaması yalnızca bilgisayardan gelen birleşik sohbeti gösterir. Lumni, TikTok, Kick, YouTube ve Twitch bağlantılarını bilgisayardaki uygulamadan yönet. Telefonda yaptığın tema, filtre ve ekran temizleme işlemleri OBS yayınını değiştirmez.

## Bağlantı ve gizlilik

Telefon aktarımı varsayılan olarak kapalıdır. Yalnızca açıldığında seçtiğin özel ağ adresindeki TCP 4851 üzerinden bir telefona salt okunur, şifreli sohbet akışı sağlar. Kod geçici bağlantı anahtarı ve yerel adres içerir. Kodu gizli tut. Kod yenilendiğinde, panel kapandığında veya 12 saat dolduğunda oturum sonlanır. İnternete port yönlendirme yapma.

## Güncellemeler

Uygulama açılışta ve kullanım sırasında altı saatte bir GitHub Releases üzerinden yeni kararlı sürümü denetler. Sürüm denetiminde sohbet veya hesap adları gönderilmez. GitHub, istek yapan cihazın internet IP’sini görür. Windows uygulamasındaki **Güncellemeyi denetle** düğmesine bastığında yeni sürüm varsa ZIP paketini indirir, doğrular, dosyaları günceller ve uygulamayı otomatik olarak yeniden başlatır (ayarların korunur). Android’de de **Güncelle** düğmesine basıldığında aynı imzalı APK indirilir, doğrulanır ve tek tuşla sistem kurulumu başlatılır.

## Yerel veriler

Sunucu varsayılan olarak yalnızca bu bilgisayarda dinler. Sohbet geçmişi bellekte tutulur. Uygulama ayarları ve yerel tarayıcı profili Windows kullanıcı klasöründeki `%LOCALAPPDATA%\OrtakChatStudio` altında saklanır. Paylaşım için resmî sürüm bağlantısını kullan.

OBS adresindeki `localhost` yayın bilgisayarını gösterir. Lumni, TikTok, Kick, YouTube ve Twitch bağlantıları internet kullanır. TikTok bağlantısı resmî değildir ve üçüncü taraf hizmetlere istek gönderebilir. Profil ve emote görsellerini açtığında görseller internetten yüklenebilir.

## Üçüncü taraf yazılımları

[Bileşenler ve bildirimler](licenses/BILESENLER.txt) dosyasında sürümleri ve ilgili lisans metinlerinin konumlarını bulabilirsin. Hazır pakette `motor/lisanslar` ve `motor/node_modules` klasörlerini birlikte sakla. TikTok bağlantısı için kullanılan kütüphanenin [lisansında](https://github.com/zerodytrash/TikTok-Live-Connector/blob/ts-rewrite/LICENSE) OBS sohbet araçlarıyla ilgili özel hükümler bulunur.

## Kullanım koşulları

Özgün uygulama [kullanım lisansına](LICENSE) tabidir. Başkalarına resmî indirme bağlantısını iletebilirsin. Üçüncü tarafların lisansları korunur.

## Windows derlemesi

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
node tests/desk.cjs
node tests/preview.cjs
node tests/encoding.cjs
node tests/settings.cjs
node tests/tiktok.cjs
powershell.exe -NoProfile -File tests/Lumni.ps1
```

Önizleme testi varsayılan olarak yerel örneklerle çalışır. `ORTAK_NETWORK=1` ile Tenor ve Hızlı Resim üzerinden örnek dosyaları da sınar. Lumni yazma testi sahte bir form kullanır ve yayın sohbetine mesaj göndermez.

Lumni testi için önce Windows uygulamasını Release modunda derle. Testler sentetik mesajlarla sabitlemeyi, hediye serilerini, 24 temayı, turuncu `@etiket` vurgusunu, süre ve platform filtrelerini, yinelenen mesajları, yeniden bağlantıyı ve yoğun mesaj akışını kontrol eder. Gerçek yayın hesabına bağlanmaz.

## Android derlemesi

JDK 17, Android SDK Platform 35 ve Build Tools 35.0.0 gerekir. PowerShell 7'de `JAVA_HOME` ile `ANDROID_HOME` yollarını ayarla. `ORTAK_STORE` kendi PKCS12 anahtar dosyanın yolunu, `ORTAK_PASSWORD` parolasını tutar. Anahtar takma adı `ortakchat` olmalıdır. İmzalama dosyalarını depoya koyma.

```powershell
.\android\build.ps1
node .\tests\phone.cjs
```

Telefon testi özel ağ bağdaştırıcısı ve boş TCP 4851 bağlantı noktası ister.
