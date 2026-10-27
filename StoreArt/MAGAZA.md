# Mağaza sayfası metinleri

## Ad ve alt başlık
- **Uygulama adı** (en fazla 30 karakter): `Reklamdaki Oyun`
- **Alt başlık** (App Store, en fazla 30 karakter): `Reklamdaki oyunlar, gerçekten`
- **Kısa açıklama** (Google Play, en fazla 80 karakter): `Reklamdaki oyunlar gerçekten burada! Tek telefonda 4 kişi parti ve Tabu oyna.`

## Uzun açıklama
Reklamlarda gördüğün ama indirince hiç karşına çıkmayan o oyunları biliyorsun. Pimi çekip altını kurtarmak, kapılardan geçip orduyu büyütmek, renkli suları tüplere ayırmak…

**Reklamdaki Oyun'da hepsi gerçekten var. Üstelik arkadaşlarınla aynı telefonda da oynayabilirsin.**

🎯 **6 reklam oyunu, 170 bölüm**
⚔️ **Çağlar Boyu Savaş:** Asker gönder, kule kur, düşman dalgalarına dayan; Taş Devri’nden Geleceğe çağ atla ve düşman üssünü yık. İster birkaç dakikalık **kısa savaş**, ister 4 çağın hepsini gezen **uzun savaş** (daha büyük ödül). 20 savaş, 2 dev boss.
• **Pim Çek:** Pimleri doğru sırayla çek, altın kahramana, lav uzağa.
• **Ordu Koşusu:** Matematik kapılarından geç, ordunu büyüt, sondaki devi yen.
• **Silahşör:** Koş, ateş et, kapılarla güçlen, yeni silahlar kap.
• **Renkli Su:** Suları dök, her tüpte tek renk kalsın.
• **Arı Kalkanı:** Tek bir çizgi çiz, kahramanı arılardan koru.

👑 **15 boss:** Her dünyanın sonunda bir boss seni bekler. Yen, 3 kat altın kazan, boss koleksiyonunu tamamla.


🏡 **Kasabam:** Kazandığın altınla fırın, çiftlik, değirmen, maden kur ve geliştir. Binalar sen yokken de altın biriktirir ve oyunlarda güç verir: daha çok altın, bedava ipucu, fazladan can, güçlü boss ödülü. Kasaban büyüdükçe kahramanın için yeni kostümler açılır.

🎉 **Parti Odası: 16 oyun, tek telefon, 2–4 kişi, sıfır kurulum.** Anahtar Kapma, Kasa Düellosu, Halat Çek, Bomba Pası, Balon Şişir, Son Kalan, Köstebek Avı, Tam Zamanında, Hızlı Hesap, Kaç Tane?, Hızlı Parmak, Renk Tuzağı, Tıklama Yarışı ve arabalı yarışlar: Drag Yarışı, Park Et, Şerit Kaç.

🗣️ **Tabu (beta):** Kırmızı ve Mavi takım, 200 kart, her kartta 5 yasaklı kelime.

✅ Tamamen ücretsiz: 170 bölümün hepsi, Kasaba ve Parti Modu baştan açık
✅ Zorla reklam yok: reklam yalnızca sen istersen oynar (ekstra altın, kaldığın yerden devam)
✅ İnternet olmadan da oynanır
✅ İstersen tek seferlik "Reklamsız + Destek" ile ödülleri reklam izlemeden al
✅ İlerlemen iCloud ile cihazların arasında eşitlenir
✅ Her 10 bölümde yeni dünya: çayır, çöl, mantar diyarı
✅ Her gün yeni ödüller: 7 günlük giriş serisi, 3 günlük görev, yıldız sandıkları

## Anahtar kelimeler (App Store, en fazla 100 karakter, virgülle)
`reklam oyunları,reklamdaki oyun,pim çek,parti,iki kişilik,4 kişilik,tabu,su ayırma,ordu koşusu,bomba,mini oyun`

## Kategori ve yaş
- **Kategori:** Oyunlar → Bulmaca (ikincil: Gündelik / Casual)
- **Yaş sınırı:** App Store'da büyük olasılıkla **9+** (Silahşör'de "seyrek, hafif çizgi film şiddeti" var). Google Play IARC anketinde de aynı soruya "çizgi film şiddeti: hafif" denmeli.

## Para kazanma modeli
- **Oyun tamamen ücretsiz.** Hiçbir bölüm, mod ya da kasaba parçası kilitli değil.
- **Ödüllü reklam (isteğe bağlı):** yalnızca oyuncu düğmeye basınca oynar. Üç yerde çıkar:
  - Bölüm kazanınca: kazanılan altını ikiye katla (kazanç başına bir kez).
  - Kaybedince: kaldığın yerden devam (deneme başına bir kez; Ordu Koşusu, Silahşör, Arı Kalkanı). Devam edilen bölüm en çok 2 yıldız verir.
  - Menüde günlük bonus: +50 altın, günde en çok 5 kez.
- **Tek seferlik satın alma "Reklamsız + Destek"** (tüketilmeyen ürün, abonelik değil):
  - Ürün kimliği: `com.reklamdakioyun.app.destek` (App Store Connect ve Play Console'da aynı kimlikle açılmalı).
  - Fiyat: **29,99 TL** (App Store Connect ve Play Console'da bu fiyat seçilmeli). Oyunda fiyat mağazadan okunur, kodda sabit değil.
  - Destekçi: ödüller reklam izlemeden gelir, reklam SDK'sı hiç başlatılmaz, menüde sarı kalp rozeti, bir kereye mahsus 300 altın.
  - Ayarlar → "Reklamsız + Destek" ekranında **"Satın alımları geri yükle"** düğmesi var (Apple bunu zorunlu tutuyor).
  - Destekçilik iCloud kaydına da yazılır, diğer cihazda da açılır.
- **Reklam ağı:** Unity LevelPlay (Unity Ads'in Unity 6'daki güncel yolu; eski `com.unity.ads` paketi 2026'dan beri doğrudan desteklenmiyor).

## Gizlilik
### Oyunun kendisi
- İlerleme yalnızca cihazda ve (iPhone'da) oyuncunun kendi iCloud hesabında tutulur; geliştiriciye gelmez.
- Hesap, analiz ya da konum kullanılmaz.

### Reklam (Unity LevelPlay)
- **İzin ekranı (KVKK/GDPR):** ilk ödül düğmesine basılınca açılır, oyunun açılışında değil. "Evet, kişiselleştirilmiş" ve "Hayır, yalnızca genel reklam" düğmeleri aynı büyüklükte; "Vazgeç" de var. **İzin verilmeden reklam SDK'sı hiç başlatılmaz.** Tercih Ayarlar → "Reklam tercihleri"nden değiştirilebilir.
- **iOS ATT:** sistem sorusu yalnızca oyuncu kişiselleştirilmiş reklamı seçerse sorulur. Reddedilirse kişiselleştirilmemiş reklam gösterilir. Açıklama metni: "İzin verirsen sana ilgi alanlarına uygun reklamlar gösterilir. Reklamlar her zaman isteğe bağlıdır; izin vermesen de bütün oyun açık."
- LevelPlay'e giden işaretler: `SetConsent(evet/hayır)`, `do_not_sell` (hayır seçilince `true`), `is_child_directed = false`.
- LevelPlay ve bağlı reklam ağlarının işlediği veriler: reklam kimliği (IDFA yalnızca ATT izniyle / Android reklam kimliği), IP adresi (yaklaşık konum), cihaz modeli ve işletim sistemi, reklamla etkileşim (gösterim, tıklama).

### App Store "Uygulama Gizliliği" (artık "Veri Toplanmıyor" seçilemez)
| Veri türü | Kullanım | Kimliğe bağlı mı | İzleme için mi |
|---|---|---|---|
| Tanımlayıcılar → Cihaz kimliği | Üçüncü taraf reklamcılığı | Hayır | Evet (yalnızca ATT izniyle) |
| Kullanım verileri → Reklam verileri | Üçüncü taraf reklamcılığı | Hayır | Evet |
| Konum → Yaklaşık konum (IP) | Üçüncü taraf reklamcılığı | Hayır | Hayır |
| Teşhis → Çökme verileri | Uygulama işlevi (reklam SDK'sı) | Hayır | Hayır |

Satın alımı Apple yürütür; geliştiriciye kişisel veri gelmez. Yayından önce LevelPlay'in güncel "Apple privacy" belgesiyle karşılaştır, eklenen her reklam ağı için tabloyu güncelle.

### Google Play "Veri güvenliği"
- Toplanan ve paylaşılan: **Cihaz veya diğer kimlikler** (reklam kimliği), **Uygulama etkinliği** (reklam etkileşimi), **Yaklaşık konum**. Amaç: Reklam veya pazarlama. Zorunlu değil, kullanıcı reddedebilir.
- Veriler aktarım sırasında şifrelenir: Evet. Veri silme isteği: LevelPlay'in gizlilik sayfasına yönlendir.
- Play Console → Uygulama içeriği → **Reklamlar: "Evet, reklam içeriyor"**.
- **Hedef kitle:** 13 yaş ve üstü seç. Çocuklar seçilirse Aile Politikası gereği yalnızca sertifikalı reklam ağları ve çocuğa uygun ayarlar gerekir (kodda `is_child_directed = false`).

### Gizlilik politikası sayfası (iki mağaza da istiyor)
Bir sayfa açıp bağlantıyı `ConsentPanel.PrivacyUrl` içine de yaz (oyundaki izin ekranında düğme olarak çıkar). Örnek metin:

> **Reklamdaki Oyun Gizlilik Politikası**
> Reklamdaki Oyun ücretsizdir ve hesap istemez. İlerlemen yalnızca cihazında ve (iPhone'da) kendi iCloud hesabında saklanır; bize gelmez.
> Oyunda yalnızca senin isteğinle oynayan ödüllü reklamlar vardır. Bu reklamları Unity LevelPlay (Unity Technologies / ironSource) ve bağlı reklam ağları gösterir. Bunun için reklam kimliği, IP adresi, cihaz bilgisi ve reklam etkileşimi işlenebilir; bu veriler yurt dışındaki sunuculara aktarılabilir. İlk reklamdan önce izin istenir; kişiselleştirilmiş reklamı reddedebilir ve bu tercihi oyunun Ayarlar → Reklam tercihleri bölümünden istediğin zaman değiştirebilirsin. iPhone'da takip izni ayrıca sistem tarafından sorulur.
> Tek seferlik "Reklamsız + Destek" satın alımını Apple ya da Google yürütür; ödeme bilgilerin bize gelmez.
> KVKK md. 11 ve GDPR kapsamındaki hakların (bilgi isteme, düzeltme, silme, itiraz) için: [e-posta adresi]. Reklam ortağının politikası: [LevelPlay gizlilik bağlantısı].
> Veri sorumlusu: [ad / unvan, adres]. Son güncelleme: [tarih].

## Görseller
| Dosya | Nerede kullanılır |
|---|---|
| `Assets/Icon/icon.png` | Uygulama ikonu (Unity'ye "Projeyi Kur" ile tanıtılır) |
| `StoreArt/logo.png` | Saydam logo (web, sosyal medya, basın) |
| `StoreArt/promo_kare_1080.png` | Instagram gönderisi |
| `StoreArt/promo_hikaye_1080x1920.png` | Instagram/TikTok hikâyesi |
| `StoreArt/play_icon_512.png` | Google Play mağaza ikonu |
| `StoreArt/play_feature_1024x500.png` | Google Play öne çıkan görsel |
| `StoreArt/ios/*.png` | App Store ekran görüntüleri (6.9", 1320×2868) |
| `StoreArt/android/*.png` | Google Play ekran görüntüleri (1080×1920) |

### Ekran görüntüsü nasıl alınır
1. Unity'de **Game** penceresinin çözünürlüğünü **1320×2868** yap (yeni çözünürlük ekle).
2. Oyunu oynat. Güzel bir anda **F12**'ye bas. Görüntü `StoreArt/raw/` klasörüne kaydedilir.
3. 5–7 tane al. Sırası `StoreArt/captions.txt` dosyasındaki başlıklarla aynı olsun (dosya adları zaman damgalı, alfabetik sıra = çekim sırası).
4. Proje klasöründe `python Tools/store_art.py` çalıştır. Çerçeveli ve başlıklı görseller `StoreArt/ios` ve `StoreArt/android` içine yazılır.

Python için bir kez `pip install pillow` gerekir.

## Yayın öncesi kontrol listesi
- [ ] Unity'de derleme ve tüm Doğrula testleri temiz (Pin, Run, Shoot, Sort, Bee, Party, Town, Cloud, Ayarlar, Destek)
- [x] Satış modeli: ücretsiz + isteğe bağlı ödüllü reklam + tek seferlik "Reklamsız + Destek"
- [ ] İki mağazada 29,99 TL fiyatla `com.reklamdakioyun.app.destek` ürünü (tüketilmeyen)
- [ ] LevelPlay hesabı: Android ve iOS uygulamasını ekle, app key ve ödüllü reklam birim kimliklerini `Assets/Scripts/Core/Ads.cs` → `AdsConfig` içine yaz (boş kalırsa o platformda reklam kapalı, ödüller yalnızca destekçiye görünür)
- [ ] Unity'de **Ads Mediation → Network Manager** ile LevelPlay'in yerel SDK'sını ve istenen ağları kur (Mobile Dependency Resolver da kurulur), Android'de "Force Resolve"
- [ ] Telefonda LevelPlay **Test Suite** ile deneme reklamı; ödülün reklam sonunda geldiğini kontrol et
- [ ] iOS: `Assets/Editor/IosAdsPostProcess.cs` içindeki SKAdNetwork listesini LevelPlay belgesindeki tam listeyle doldur
- [ ] Unity Dashboard'da proje bağla (IAP 5 için), Google Play lisans anahtarı
- [ ] Gizlilik politikası sayfası + `ConsentPanel.PrivacyUrl` + App Store / Play veri formları (yukarıda)
- [ ] Gerçek ekran görüntüleri (F12) + `python Tools/store_art.py`
- [ ] iOS: Apple Developer hesabı (yıllık 99 $), Mac + Xcode, iCloud yetkisi, TestFlight denemesi
- [ ] Android: Google Play Console hesabı (bir kerelik 25 $), imzalı AAB, dahili test
- [ ] Gerçek telefonda deneme: ses, titreşim, çentikli ekran, performans
