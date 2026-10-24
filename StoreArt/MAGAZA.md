# Mağaza sayfası metinleri

## Ad ve alt başlık
- **Uygulama adı** (en fazla 30 karakter): `Reklamdaki Oyun`
- **Alt başlık** (App Store, en fazla 30 karakter): `Reklamdaki oyunlar, gerçekten`
- **Kısa açıklama** (Google Play, en fazla 80 karakter): `Reklamdaki o oyunlar gerçekten burada! Tek başına ya da 2–4 kişi aynı telefonda.`

## Uzun açıklama
Reklamlarda gördüğün ama indirince hiç karşına çıkmayan o oyunları biliyorsun. Pimi çekip altını kurtarmak, kapılardan geçip orduyu büyütmek, renkli suları tüplere ayırmak…

**Reklamdaki Oyun'da hepsi gerçekten var. Üstelik arkadaşlarınla aynı telefonda da oynayabilirsin.**

🎯 **5 oyun, 150 bölüm**
• **Pim Çek:** Pimleri doğru sırayla çek, altın kahramana, lav uzağa.
• **Ordu Koşusu:** Matematik kapılarından geç, ordunu büyüt, sondaki devi yen.
• **Silahşör:** Koş, ateş et, kapılarla güçlen, yeni silahlar kap.
• **Renkli Su:** Suları dök, her tüpte tek renk kalsın.
• **Arı Kalkanı:** Tek bir çizgi çiz, kahramanı arılardan koru.

🏡 **Kasabanı kur:** Kazandığın altınlarla blok blok kendi kasabanı inşa et. Görevleri bitir, yeni sakinler gelsin.

🎉 **Parti Modu:** 2–4 kişi aynı telefonda: Hızlı Parmak, Tıklama Yarışı, Renk Tuzağı.

✅ Reklam yok
✅ İnternet gerekmez
✅ İlerlemen iCloud ile cihazların arasında eşitlenir
✅ Her 10 bölümde yeni dünya: çayır, çöl, mantar diyarı

## Anahtar kelimeler (App Store, en fazla 100 karakter, virgülle)
`pim çek,ordu,koşu,su ayırma,arı,bulmaca,parti,iki kişilik,kasaba,reklam,zeka,eğlence,mini oyun`

## Kategori ve yaş
- **Kategori:** Oyunlar → Bulmaca (ikincil: Gündelik / Casual)
- **Yaş sınırı:** App Store'da büyük olasılıkla **9+** (Silahşör'de "seyrek, hafif çizgi film şiddeti" var). Google Play IARC anketinde de aynı soruya "çizgi film şiddeti: hafif" denmeli.

## Gizlilik
- **Toplanan veri:** Yok. Oyun reklam, analiz ya da hesap kullanmıyor.
- iCloud kaydı kullanıcının kendi Apple hesabında tutuluyor; geliştiriciye hiçbir veri gelmiyor. App Store'daki "Uygulama Gizliliği" bölümünde **"Veri Toplanmıyor"** seçilebilir.
- Her iki mağaza da bir **gizlilik politikası bağlantısı** istiyor. Bu metni içeren basit bir sayfa yeterli: "Reklamdaki Oyun hiçbir kişisel veri toplamaz. İlerleme yalnızca cihazınızda ve (iPhone'da) kendi iCloud hesabınızda saklanır."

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
- [ ] Unity'de derleme ve tüm Doğrula testleri temiz (Pin, Run, Shoot, Sort, Bee, Party, Town, Cloud, Ayarlar)
- [ ] Satış modeli kararı: 9,99 TL ücretli mi, yoksa ücretsiz + kilit açma mı? (Kod buna göre değişir.)
- [ ] Gerçek ekran görüntüleri (F12) + `python Tools/store_art.py`
- [ ] Gizlilik politikası sayfası (bağlantı)
- [ ] iOS: Apple Developer hesabı (yıllık 99 $), Mac + Xcode, iCloud yetkisi, TestFlight denemesi
- [ ] Android: Google Play Console hesabı (bir kerelik 25 $), imzalı AAB, dahili test
- [ ] Gerçek telefonda deneme: ses, titreşim, çentikli ekran, performans
