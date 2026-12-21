# Ortak Chat yayın ayarları

Windows'ta Ortak Chat açıkken bu klasörden çalış. Yayın görünümünü düzenlemek için yerel ayar aracını kullan. Kaynak depoda komutun başındaki `.\motor\node.exe` yerine Node.js 24 veya üstünün `node` komutunu kullanabilirsin.

## Ayarları gör ve değiştir

```powershell
.\motor\node.exe .\motor\ayar.cjs show
.\motor\node.exe .\motor\ayar.cjs schema
.\motor\node.exe .\motor\ayar.cjs preview obs.theme=hale obs.size=20 obs.avatarSize=56 panel.size=18
.\motor\node.exe .\motor\ayar.cjs apply obs.theme=hale obs.size=20 obs.avatarSize=56 panel.size=18
.\motor\node.exe .\motor\ayar.cjs show
```

- `show` etkin ayarları, `schema` geçerli alanları ve değerleri JSON olarak verir.
- `preview` yalnızca farkı gösterir. Kullanıcının istediği alanları `apply` ile uygula. Değişiklikler hemen yayına yansır ve kaydedilir. `show` ile sonucu doğrula.
- `obs` yayını, `panel` Windows okuma panelini düzenler. Kullanıcı tek ekran istediyse diğerini değiştirme.
- `avatarSize` ve `nameSize` için 0 tema varsayılanıdır. `duration=0` mesajları süreyle kaldırmaz. `motion=true` efektleri etkinleştirir. `entrance` giriş, `exit` silinme efektidir.
- Araç sadece listelenmiş ayarları işler. Hesaplar, oturumlar, mesajlar, kişisel engel listeleri ve özel CSS aracın dışında kalır. Kullanıcının ayar dosyasını doğrudan düzenlemek gerekmez.
- Komut başarısız olduğunda çıkış kodu 1 olur. Geçersiz bir alan tüm isteği iptal eder.

## Örnekler

Dikey yayın için önce farkı incele.

```powershell
.\motor\node.exe .\motor\ayar.cjs preview obs.width=360 obs.height=640 obs.theme=hale obs.motion=true obs.entrance=drop obs.exit=fade
```

JSON girişini standart girdiden de okuyabilirsin.

```powershell
'{"obs":{"size":21,"opacity":90},"panel":{"bold":true}}' | .\motor\node.exe .\motor\ayar.cjs preview -
```

Aynı oturumdaki son araç değişikliğini geri almak için aşağıdaki komutu kullan. Değiştirilen alanlar daha sonra düzenlendiyse geri alma durur. Uygulama kapanınca geri alma kaydı silinir.

```powershell
.\motor\node.exe .\motor\ayar.cjs undo
```

Araç yalnızca aynı bilgisayardaki çalışan Ortak Chat'e bağlanır. OBS sahnelerini veya yayın anahtarını yönetmez.
