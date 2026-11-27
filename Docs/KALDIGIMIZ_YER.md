# Kaldığımız yer (27 Ekim 2026)

Dal: `att`. Bütün testler (11 Verify takımı) geçiyor.

## 27 Kasım eklenenler
- Reklam yüklenemezse 30 sn, 60 sn, 120 sn… en çok 5 dk arayla yeniden deneniyor (G5).
- Mağaza fiyatı gelmezse Destek ol düğmesi yerine "Mağazaya şu an ulaşılamıyor" yazıyor (G15).
- 12 Verify takımı geçiyor; Windows derlemesi `Builds/ReklamdakiOyun-Windows.zip` (git dışında).
- Android/iOS modülü kurulu değil: mağaza derlemesi kullanıcı modülleri kurunca `ProjectSetup.BuildAndroid` ile alınacak.

## 3 Kasım eklenenler
- Çağlar Boyu Savaş yatay oynanıyor (çıkınca dikeye döner; telefonda denenmedi). Askerler gövde genişliğine göre sıralanıyor, üssün içinden çıkıyor, üst üste binmiyor. Vuruş animasyonu ve silahlar eklendi, renk türe göre.
- Arı Kalkanı: süre/arı/mürekkep eğrisi ve 4. bölümden kalkan aşınması.

## 30 Ekim eklenenler
- Telefon arka plana alınınca oyun duruyor, dönünce "DURAKLATILDI" penceresi çıkıyor (reklam ve paylaşımda çıkmıyor, parti oyunlarında çıkmıyor).
- Geri tuşu geçiş sırasında ve sonuç beklerken bir şey yapmıyor; en üstteki pencereyi kapatıyor.
- Boss ilk kez yenilince sonuç paneli mor-altın ve "BOSS ×3" damgalı (cihazda/ilk zaferde görülmedi: QA kaydında boss zaten yenilmişti).
- Ordu Koşusu'nda 30 birimden uzak kapı ve kalabalıklar gizli.
- Art.Hex renk önbelleği; logo satırları ayrıldı; Arı Kalkanı'nda mürekkep azalınca çizgi kızarıyor.

Önceki son commit 569e516. Bütün testler (11 Verify takımı) geçiyor.

## Bu oturumda bitenler
- **20 ajanlık inceleme:** Plan `Docs/PLAN_20AJAN.md` dosyasında (G1–G18).
- **Hata düzeltmeleri:**
  - Silahşör silah gücü çarpımsal oldu; boss uyarısı devamda temizleniyor.
  - Arı Kalkanı'nda mürekkep bitince oyun Başla'yı bekliyor.
  - Altınla devam en çok 400 altın ve bölüm başına en çok 3 kez.
  - Ses havuzu kuruldu.
  - Saat geri alınınca kilitlenme ve sonuç ekranı kilidi giderildi.
- **Mağaza hazırlığı:**
  - Android: IL2CPP + ARM64, hedef API 35, `ProjectSetup.BuildAndroid` (imzalı AAB).
  - iOS: yalnızca iPhone, `PrivacyInfo.xcprivacy`, plist anahtarları.
  - Ayarlar'da gizlilik bağlantısı; politika taslağı `Docs/GIZLILIK.md`.
- **Yeni parti oyunları:** Anahtar Kapma, Kasa Düellosu, Halat Çek (toplam 16).
- **Menü:**
  - Devam kartının başlığı sığıyor.
  - Aynı anda tek nabız atıyor.
  - Alt başlık okunur hale geldi.
- **Sonuç ekranı:** Altın sayarak artıyor, ikiye katlamada konfeti çıkıyor.
- **Oyunlar:**
  - Pim Çek: kaybetme anında ağır çekim, mağara teması.
  - Ordu Koşusu: takviye düğmesi alta indi.
  - Silahşör: silah gücü düğmesi yenilendi.
  - Renkli Su: gizli katmanlar tek tek çiziliyor.
  - Çağlar Boyu Savaş: sayaç ve asker düğmeleri düzeldi, mod seçimi giriş kartından sonra geliyor.

## Sıradaki işler (PLAN_20AJAN.md içinden)
- **G2 kalanlar:**
  - Paylaş düğmesi ikon olsun.
  - Mini boss ödül tutarlılığı.
- **G3 kalanlar:**
  - Kilit bandına ilerleme çubuğu.
- **G4:** Ekonomi ve kayıt.
- **G5:** Reklam sağlamlığı (yükleme hatasında geri çekilme).
- **G6 kalanlar:** düşük cihaz modu, müzik varyantı.
- **G7–G14 kalan oyun maddeleri:**
  - Pim Çek: sürüklenen pim, dikey pim, sıvı görünümü.
  - Ordu Koşusu: boss kamerası.
  - Arı Kalkanı: çizgi uçları birleşsin.
  - Çağlar Boyu Savaş: öğretici; düşman görselleri.
  - Parti Odası: mevcut oyunların iyileştirmeleri.
  - Tabu: yeni kartlar.
- **G15:** Paylaşımda FileProvider (StrictMode hilesi yerine); fiyat boşken IAP düğmesini gizle.
- **G17:** QA, mağaza görselleri 1080x1920.

## Kullanıcının yapması gerekenler
- Gizlilik politikasını yayınlayıp URL'yi `ConsentPanel.PrivacyUrl` alanına yazmak.
- LevelPlay anahtarlarını almak.
- Keystore oluşturmak: `RO_KS_PATH`, `RO_KS_PASS`, `RO_KS_ALIAS`.
- Play Console ve App Store Connect formlarını doldurmak, IAP ürününü tanımlamak.
- Android ve iOS modüllerini kurmak; ilk derlemeyi telefonda denemek (paylaşım menüsü cihazda denenmedi).
