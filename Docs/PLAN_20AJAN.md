# Reklamdaki Oyun: Uygulama Planı (20 incelemenin birleşimi)

Bu plan yalnızca okuyarak hazırlandı: hiçbir dosya değişmedi, Unity çalıştırılmadı, git komutu kullanılmadı. Ajanların bazı iddialarını Grep ile kontrol ettim; bulguların listesi aşağıda.

**Kontrol edilen iddialar ve sonuçları**
- **Doğru çıkanlar:**
  - `ProjectSettings.asset:604` içinde `scriptingBackend: {}` var, yani backend IL2CPP değil.
  - `Ads.cs:24` içinde `AndroidAppKey = ""` boş.
  - `ConsentPanel.cs:11` içinde `PrivacyUrl = ""` boş.
  - `ShareCard.cs:129` StrictMode'u gevşetiyor.
  - `App.cs:824` altınla devam fiyatını `100 << Min(n,4)` ile hesaplıyor, yani fiyat 1600'e kadar çıkabiliyor.
- **Yanlış çıkan:** "Tabu katalogda yok, erişilemiyor" iddiası. Tabu kasıtlı olarak `App.cs:757 TabuCard` üzerinden açılıyor, `PartyCatalog.cs:12` yorumunda da 6 numaralı slot olarak geçiyor. Bu madde plandan çıkarıldı. Yalnızca Party Hub'da Tabu'ya bir "kısayol kartı" isteğe bağlı olarak düşünülebilir.
- **Doğrulanamayanlar, uygulamadan önce kontrol edin:**
  - "QA c_mid kareleri başlangıçla aynı" iddiası.
  - "Splash ve Guide ekranları menüden farksız" iddiası.
  - "MenuUnlock eşikleri uygulanmıyor" iddiası. `App.cs:374` yorumu kademeli açılımın var olduğunu söylüyor; görüntü büyük olasılıkla tam açık bir QA kaydıyla çekildi. Önce QA kaydını kontrol edin.
  - Tabu'da "ŞİMŞEK ve SÜRPRİZ PARTİ kartlarında yasaklı eksik" iddiası. Bunu G11'deki test zaten yakalar.

---

## İlk 10: en yüksek etki

| # | İş | Dosya | Efor |
|---|---|---|---|
| 1 | Giriş kartının üstüne dünya sprite'ları ve etiketleri biniyor (Pim Çek, Ordu Koşusu, Renkli Su, Çağlar Boyu Savaş). Ortak çözüm G1'de. | Core/App.cs (LevelIntro) ve 4 oyun | küçük |
| 2 | Android derlemesi: IL2CPP + ARM64, imzalama için keystore, AAB üreten `BuildAndroid` betiği, targetSdk 35. | Editor/ProjectSetup.cs | orta |
| 3 | Kalıcı silah gücü toplamalı çalışıyor; hasar 6 katına çıkıyor ve bossları önemsiz kılıyor. Çarpımsal olmalı (en çok +%50). | GunRun/ShootGame.cs:37, ShootSim.cs:85 | küçük |
| 4 | Gizlilik politikası URL'si boş ve Ayarlar'da bağlantı yok. Bu durum iki mağazada da yayını engeller. | ConsentPanel.cs:11, SettingsPanel.cs:69 | küçük |
| 5 | Saati ileri alan oyuncu günlük ödül ve görevleri sömürebiliyor. Saati geri alan oyuncu ise ödüllere günlerce kilitleniyor. | DailySim.cs:69, QuestSim.cs:126 | küçük |
| 6 | Oyun açıkken öne gelişte buluttan çekme (Pull) yapılıyor ve oyunun durumu eziliyor. Odak kaybında oyunlar duraklamıyor. | CloudSave.cs:231, App.cs:162 | orta |
| 7 | Sfx tek AudioSource kullanıyor; pitch değişince çalan bütün sesler bozuluyor. 8 kaynaklık havuz ve tekrar sınırı gerekiyor. | Core/Sfx.cs:22 | küçük |
| 8 | Sonuç ekranında oyun rozetleri panelin üstüne çıkıyor, başlık iç kutuyu kesiyor ve kazanılan altın animasyonsuz gösteriliyor. | App.cs:1038-1060, ShootGame.cs:175 | orta |
| 9 | Arı Kalkanı'nda mürekkep bitince savunma kendiliğinden başlıyor; Sil düğmesi işe yaramaz hale geliyor. | BeeShield/BeeSim.cs:64-72 | küçük |
| 10 | Silahşör'de "KAÇ!" uyarısı reklamla devamdan sonra ekranda takılı kalıyor. | ShootGame.cs:70 | küçük |

---

## Commit grupları

Her grup tek commit olacak. Gruplar içinde maddeler etki/efor oranına göre sıralı.

### G1: Ortak giriş kartı ve katman sırası (Core/App.cs ve LevelIntro)
1. **App'e giriş kartının açık olup olmadığını bildiren bir özellik ekle.** `public bool IntroShowing => levelIntro != null;` ve kart kapanınca tetiklenen `event Action IntroClosed`. Etki: yüksek, efor: küçük.
2. **Giriş kartı sürerken oyun dünyasını gizle.** Her oyunun Begin'inde (`PinGame.cs:93`, `RunGame.cs:159`, `SortGame.cs:50`) giriş kartı açıkken `root.gameObject.SetActive(false)` çağır, `IntroClosed` gelince geri aç. Pim Çek'te tahta açılırken 0.25 sn'de 0.9'dan 1'e ölçeklensin. Renkli Su'da tüpler 0.05 sn arayla yukarıdan düşsün. Etki: yüksek, efor: küçük.
3. **Çağlar Boyu Savaş'ta mod seçiciyi giriş kartından sonra aç.** `AgeWarGame.cs:89/95`: `ShowChooser` çağrısını `IntroClosed` olayına bağla. 2. bölümden önce seçiciyi hiç gösterme, doğrudan `StartWar(false)` çağır; Uzun Savaş 3. bölümde açılsın. Boss bölümünde başlık "BOSS: <ad>" olsun. Etki: yüksek, efor: küçük.

### G2: Sonuç ekranı ve ödül (Core/App.cs:940-1110, RewardShow.cs)
1. **Sonuç panelini her şeyin üstüne al.** resultRoot'a ayrı bir Canvas ver: `overrideSorting = true`, `sortingOrder = 100`. Etki: yüksek, efor: küçük.
2. **Silahşör'ün silah etiketini sonuçta gizle.** Kazanma ve kaybetme anında `weaponPill.SetActive(false)` çağır (`ShootGame.cs:175`). Etki: yüksek, efor: küçük.
3. **Başlığın iç kutuya binmesini düzelt.** Ribbon'un üst ofsetini 220'den 360'a çek. Panel yüksekliği metne göre ayarlansın: `640 + m.preferredHeight + extra`. Etki: yüksek, efor: küçük.
4. **resultRoot'u Destroy ettikten sonra null'la** (`App.cs:1002` ve `1085`). Aksi halde aynı karede gelen Win/Lose sonucu yutuluyor ve oyun kilitleniyor. Etki: orta, efor: küçük.
5. **Devam düğmelerinin birlikte basılmasını engelle.** Reklam düğmesine basılınca hem `ad` hem `g` düğmesi `interactable = false` olsun. Altın yetmezse altın düğmesi devre dışı kalsın ve altında "Sende: X" yazsın. Etki: orta, efor: küçük.
6. **Altınla devam fiyatını düzelt.** Fiyat `100 << Mathf.Min(goldRevives, 2)` olsun (en çok 400). Restart'ta `goldRevives = 0` yapılsın. Bir koşuda en fazla 3 kez altınla devam edilebilsin. Etki: orta, efor: küçük.
7. **Kazanılan altını sayaçla göster.** 72pt, altın ikonlu bir sayaç 0.8 sn içinde artsın ve her adımda `Sfx.Play("coin")` çalsın. RewardShow.cs:135'teki uçan altın kodu `FlyCoins` adlı yardımcıya çıkarılıp burada da kullanılsın. Reklamla ikiye katlamada `msg.Replace` yerine sayaç animasyonla iki katına çıksın, "×2" damgası ve konfeti gelsin. Etki: yüksek, efor: orta.
8. **Kayıp ekranında düğme önceliğini düzelt.** "Tekrar dene" mavi olsun, devam satırı 0.55/0.45 oranında bölünsün. Etki: orta, efor: küçük.
9. **Mini boss tutarsızlığını gider.** Mini boss bölümünde ya ×1.5 ödül ve "Mini boss ×1.5" satırı ver, ya da başlığı "Kazandın!" yap (run_03 vakası). Etki: orta, efor: küçük.
10. **Boss zaferini görsel olarak ayır.** "BOSS ×3" kurdelesi ve altın kenarlıklı panel varyantı kullan. Etki: orta, efor: orta.
11. **Küçük iyileştirmeler** (hepsi etki düşük, efor küçük):
    - Paylaş düğmesi sağ üstte yuvarlak bir ikon olsun ve çift tıklamaya karşı kilitlensin.
    - Konfeti resultRoot içinde çıksın.
    - Son bölüm ekranındaki birincil düğme "Yeni oyun" olsun.

### G3: Menü (Core/App.cs:360-700, MenuUnlock.cs, Intro.cs, Guide.cs)
1. **Devam kartındaki taşmayı düzelt** (`App.cs:419-422`). Başlık, durum etiketi ve bölüm numarası ayrı Txt'ler olsun. Başlıkta bestFit 34-52 kullanılsın. Etiket ve başlık bantları çakışmayacak şekilde ayrılsın. Etki: yüksek, efor: küçük.
2. **Logodaki satır çakışmasını gider** (`App.cs:360-365`). `l1.Fill(0, .55f, 1, 1)` ve `l2.Fill(0, 0, 1, .55f)` kullan, ikisi de ortalı olsun. Yıldız "OYUN" kelimesinin sağına taşınsın. Etki: yüksek, efor: küçük.
3. **Günlük ödül popup'ındaki gün tutarsızlığını düzelt** (`App.cs:438`). Popup'taki gün, şeritle aynı slot değişkeninden üretilsin. DailyVerify'a bunun testi eklensin. Etki: orta, efor: küçük.
4. **Nabız animasyonunu tek öğeye indir.** Breathe yalnızca tek öğeye verilsin: hazır günlük ödül varsa o, yoksa devam kartı. Devam kartında genlik 1.03 ile sınırlansın ve kart diğer panellerle aynı kenar boşluğunu kullansın. Etki: orta, efor: küçük.
5. **Oyun kartı metinlerini kısalt.**
   - Yıldız sayacı tek satır olsun: "★ 0/90 · sandık 15", 28pt (`App.cs:700`). Sandık hazırken de yıldız bilgisi görünsün.
   - Silahşör açıklaması 2 satıra insin ya da bestFit 26-32 kullansın.

   Etki: orta, efor: küçük.
6. **Reklam izni popup'ını erteleme.** Popup ilk ödüllü reklam düğmesine basılınca çıksın. X kaldırılsın, yalnızca Vazgeç kalsın. Etki: orta, efor: küçük.
7. **Kademeli açılımı doğrula.** QA kaydı tam açıksa ayrı bir "yeni kullanıcı" kaydı ekle. Kilit bandına ilerleme çubuğu ekle (`MenuUnlock.Progress01`). Etki: orta, efor: küçük.
8. **Alt başlığın kontrastını artır.** Renk beyaz, alfa 0.85, hafif gölgeli olsun. Etki: düşük, efor: küçük.

### G4: Ekonomi, görevler ve kayıt (DailySim, QuestSim, Quests, Save, CloudSave, PartyKit)
1. **Saat oynamasına karşı koruma.**
   - `DailySim.Clamp(today)`: `lastClaim > today` ise lastClaim'i `today - 1` yap.
   - `QuestSim.Roll`: gelecekteki günü sıfırla ama ödül verme.
   - `maxSeenDay` kaydı: 2 günden büyük sıçrama varsa ödül Slot 0'a düşsün.
   - Bunların testleri eklensin.

   Etki: yüksek, efor: küçük.
2. **Yapılamayan görevleri havuzdan çıkar.** `For(day, partyOpen, maxProgress)`: Parti açık değilse PlayParty, hiç 10. bölüme ulaşılmamışsa BeatBoss görev havuzuna girmesin. Etki: yüksek, efor: küçük.
3. **Bulut çekmesini oyun sırasında erteleme** (`CloudSave.cs:231`). Oyun açıkken `pullPending = true` olsun, çekme ShowMenuNow'da yapılsın. App'e `InGame` özelliği eklensin. Etki: yüksek, efor: küçük.
4. **Tek harcama noktası.** `Save.TrySpend` ve `Save.Add` eklensin, setter'da `Math.Max(0, value)` kullanılsın. Harcama yapan 4 yer bunlara çevrilsin: Sort:369, Run:65, Shoot:240, App:1014. Etki: orta, efor: küçük.
5. **Tekrar oynamayla görev kasılmasını engelle.** EarnStars'a yalnızca yeni kazanılan yıldızlar gitsin. WinGame ilerlemesi yalnızca son 3 bölümde sayılsın. Etki: orta, efor: küçük.
6. **Günlük sayaçları buluta ekle.** `bonusDay`, `bonusUsed`, `partyRewDay` ve `partyRewN` IntKeys'e eklensin. `PartyKit.cs:14` da gün için `Monetize.Today` kullansın. Etki: orta, efor: küçük.
7. **Görev bildirimlerini birleştir.** `Quests.ReportMany`: tek yükleme, tek kayıt, tek toast. Etki: düşük, efor: küçük.
8. **Bulut kaydını sağlamlaştır.**
   - Pakete bir rev sayacı ekle; birleştirmede önce rev'e, eşitse savedAt'e bakılsın.
   - Günlük seri tek anahtarda tutulsun: `daily = day|last`.
   - Değerler kaçış karakterleriyle yazılsın, bilinmeyen anahtarlar filtrelensin.

   Etki: orta, efor: orta.

### G5: App'te sağlamlık (App.cs:162-200, 411, 578; Ads.cs; Monetize.cs)
1. **Odak kaybında duraklatma.** `OnApplicationFocus(false)` gelince ShowPause açılsın ve `timeScale = 0` olsun. Reklam ve paylaşım ekranı açıkken bu tetiklenmesin. StartNow ve ShowMenuNow'da `timeScale = 1` yapılsın. Etki: yüksek, efor: orta.
2. **Geri tuşundaki hataları düzelt.**
   - Geçiş sırasında (`fader.Busy`) ve sonuç beklerken (`pendingResult != null`) Back hiçbir şey yapmasın.
   - Kapatılacak modal en büyük sibling index'e göre seçilsin.

   Etki: orta, efor: küçük.
3. **Reklam sağlamlığı.**
   - `Show` başında `pending != null` ise yeni isteği reddet.
   - Yükleme hatasında 30 sn'den başlayıp 300 sn'ye kadar üstel geri çekilme uygula.
   - `Monetize.Later` callback'leri try/catch içinde çalışsın.

   Etki: orta, efor: küçük.
4. **Null korumaları.** `App.cs:411` ve `578`'deki `Games.Find` sonuçları null'a karşı korunsun. Etki: düşük, efor: küçük.

### G6: Ses ve performans altyapısı (Sfx.cs, Art.cs, Fx.cs, Music*.cs)
1. **Ses havuzu.** 8 AudioSource'luk havuz kurulsun. Aynı ses 0.04 sn içinde tekrar gelirse çalınmasın ya da kısılsın. Bir sesten aynı anda en fazla 3 kopya çalsın. Master ses 0.7 olsun. Etki: yüksek, efor: küçük.
2. **`Art.Hex` için önbellek** (Dictionary). Tek satırlık değişiklik, 117 çağrıyı birden kapsar. Etki: orta, efor: küçük.
3. **Fx'i düşük cihaza uyarla.**
   - Düşük cihazda parçacık sayısı yarıya insin (`Fx.Scale = .5`).
   - 150 parçacık açılışta önceden oluşturulsun.
   - P nesneleri havuzlansın.
   - `App.LowEnd` bayrağı eklensin: oyunda 45 fps hedeflensin, Ordu Koşusu'nda en çok 70 asker gösterilsin.

   Etki: orta, efor: orta.
4. **Müzik.** A-A'-B-A yapısında bir varyant ya da menü için ayrı bir klip üretilsin. `SetData` intro bittikten sonra çağrılsın. Etki: orta, efor: orta.
5. **Editörde RoundRect anahtar çakışma uyarısı.** Etki: düşük, efor: küçük.

### G7: Pim Çek (PinGame.cs, PinSim.cs, PinLevels.cs, PinVerify.cs)
1. **Kaybetme anını uzat** (`PinGame.cs:43`). 1.2 sn boyunca `timeScale = 0.35` olsun, kahramanda kırmızı flaş ve kararma, duman parçacıkları, `Shake(0.4f)`, ardından App.Lose çağrılsın. Etki: yüksek, efor: küçük.
2. **Hedefe ulaşma anını kutla.** `PinSim.Reached` olayı eklensin. Bu olayda `Sfx.Play("win")`, 20 kıvılcım ve HUD'da nabız gösterilsin. Etki: yüksek, efor: küçük.
3. **Zorluk eğrisini testle zorla** (`PinVerify.cs:33`). maxRatio bölüme göre 0.6, 0.4 ve 0.25 olsun; en kısa çözüm uzunluğu en az 2 ya da 3 olsun. Düzgün düşmeyen bölümler için uyarı versin. Etki: yüksek, efor: küçük.
4. **Tahtayı büyüt ve üste yasla.**
   - Halka bar'ın ucunda duvara gömülsün: `x = (x1-x0)/2*cs + cs*.6`, ölçek `cs*3.4`.
   - Bu sayede alan payı `W+5` yerine `W+2.6` olabilir.
   - `org.y = area.yMax - cs*1.5`.
   - Alttaki boşluğa hazine sandığı konsun.

   Etki: yüksek, efor: orta.
5. **Sürüklenerek çekilen pim.** Pim en fazla 1.5 hücre dirençle parmağı izlesin, bırakınca hızlanarak ekran dışına uçsun. Halka zıplasın, `Shake(.08f)` olsun. Ses arkadaki malzemeye göre seçilsin. Etki: yüksek, efor: orta.
6. **Dikey pim desteği** (`MakePin`/`FindPin`: `vert` bayrağı) ve yeni yapı taşları: FunnelSide, Vertical, Stair. En az 8 bölüm bunlarla yeniden kurulsun. Etki: yüksek, efor: orta.
7. **Sıvı görünümü.** Derinliğe göre renk gradyanı, dalgalı yüzey bandı, lav kabarcıkları, FS değeri 6. Etki: yüksek, efor: orta.
8. **Arka plan ve tema.** Mağara gradyanı (#2A1E3F'den #120A1F'ye), koyu iç dolgu (#2B1F33), tahtanın arkasında ışıma. Etki: orta, efor: küçük.
9. **Küçük geri bildirimler** (etki orta, efor küçük):
   - Altın ölçeği `cs*2.2`, dönme ve parıltı.
   - Buhar 3-4 parçacık.
   - Canavar ölümünde ezilme ve damlacıklar.
   - Kahraman zaferinde konfeti.
   - Konuşma balonu "Canavar var!" desin ve pop yapsın.
10. **İpuçları çözümü söylemesin** (`PinLevels.cs:219-243`). Bölüme 3 kez kaybedince çözümdeki ilk pim gösterilsin (`PinLevel.solution`). Etki: orta, efor: orta.
11. **Boss bölümleri** (20 ve 30). Canavar 1.6 kat büyüsün, boss sprite'ı kullanılsın, `MonsterDied` olayında `boss.SetHp(0)` çağrılsın. Etki: düşük, efor: küçük.
12. **Her karedeki List ayırmasını kaldır.** `gone` listesi alan olsun (`PinGame.cs:365`). Etki: düşük, efor: küçük.
13. **İleride (büyük işler):** bomba fıçısı mekaniği (21. bölümden sonra), canavarın kahramana yürümesi, kahramanın ikinci bekleme noktası.

### G8: Ordu Koşusu (RunGame.cs, RunSim.cs, RunVerify)
1. **Takviye düğmesini aşağı taşı:** `At(.5f, 0, .5f, 0, 0, 320, 620, 130)`. Altın simgesi eklensin. Takviye ölçeklensin: `Max(5, start*2)`. Satın alınca FloatText ve Burst gösterilsin. Etki: yüksek, efor: küçük.
2. **Uzaktaki kapıları soldur.** Uzaklık 26'dan büyükse gizle, 18-26 arasında soldur. Değişim yazısı ordunun hızıyla birlikte yukarı süzülsün. Etki: yüksek, efor: küçük.
3. **Ordu sayısı yavaşça değişsin.** `shownF = MoveTowards` ile sayı ve görünen asker sayısı akıcı değişsin, yeni askerler büyüyerek belirsin, etiket punch yapsın. Etki: yüksek, efor: orta.
4. **Boss kamerası.** Kamera uzaklığı 17 olsun ve yükselsin, boss etiketi baş hizasına (y = 6.8) taşınsın, ordu sayısı da gösterilsin. Etki: yüksek, efor: orta.
5. **Etiket çakışmaları.** Ordu etiketi 2.0'a yükselsin, düşman etiketi z = +0.6'ya alınsın ve 4 birimden yakınken gizlensin. Etki: orta, efor: küçük.
6. **Denge.**
   - Ordu/düşman oranı tabanı 0.72 olsun, boss bölümlerinde +0.08 eklensin. RunVerify'a "kötü kapıyı seçen pilot kaybeder" testi eklensin.
   - Bölüm 1'deki ilk kapı `G(8, '+', 3, 'x', 2)` olsun.

   Etki: orta, efor: küçük.
7. **Küçük işler** (etki düşük):
   - Savaşta alt başlık güncellensin.
   - BossTap hasarı yazıyla gösterilsin.
   - Düşman kalabalığının ölçeği sayıya göre logaritmik büyüsün.
   - HUD sayacı yalnızca değer değişince yazılsın.

### G9: Silahşör (ShootGame.cs, ShootSim.cs, ShootVerify)
1. **Silah gücü çarpımsal olsun.** `gunMul = 1 + .1f*GunLevel`, `Dmg = Round((W.dmg + dmgLvl) * gunMul)`. Bu değişiklik `BuyGun:243`'te de yapılsın. Verify'a üst sınır testi eklensin. Etki: yüksek, efor: küçük.
2. **Uyarı temizliği.** Revive ve Lost'ta `warn` nesnesi Destroy edilsin. Etki: yüksek, efor: küçük.
3. **Silah gücü düğmesi.** `At(.5f, 0, .5f, 0, 0, 260, 640, 130)`, iki satır: seviye/maliyet ve "+%10 hasar". Altın yetmiyorsa eldeki altın yazsın. Satın aldıktan sonra düğme kaybolmasın, yenilensin. Etki: orta, efor: küçük.
4. **Yumruk uyarısı dünyada görünsün.** Vurulacak şeritte yolda büyüyen kırmızı bir işaret çıksın, kaçış oku gösterilsin, darbe anında toz ve sarsıntı olsun. Kenardaki UI dikdörtgeni yalnızca vinyete insin. Vuruş bölgesi de değişsin: `slamSide > 0 ? px > -.3f : px < .3f`. Etki: yüksek, efor: orta.
5. **HUD ve dünya yazıları.**
   - Boss sırasında sayaç `"Can " + hearts + " · BOSS"` olsun.
   - Boss etiketi y = 0.35, ölçek 0.55 olsun.
   - Kapı yazısı UI'da toast olarak gösterilsin ya da dünyada h = 0.35 kullanılsın.

   Etki: orta, efor: küçük.
6. **Vuruş hissi.** Boss'a her 3 vuruşta bir hasar sayısı çıksın, 0.08 sn sınırla ses çalsın. Pompalıda tek ses ve geri tepme olsun. Etki: orta, efor: küçük.
7. **Denge.** Bölüm 5 bossu 450 olsun, kapı çiftlerinden biri (-2, +2) olsun, Generate oranı tabanı 0.62 olsun. Etki: orta, efor: küçük.
8. **Kod temizliği ve ipucu.**
   - `valueShadow` alanı eklensin; sibling-index hilesi kalksın.
   - Her karedeki `gone` listesi ve yürüme sprite stringleri önbelleğe alınsın.
   - 1-2. bölümlerde "Kırmızı kapıyı vur" ipucu gösterilsin.

   Etki: düşük.

### G10: Renkli Su (SortGame.cs, SortSim.cs)
1. **Gizli katmanları tek tek çiz.** Gizli birimler birleşmesin, her birinde "?" ve ayırıcı çizgi olsun. Renk ya desenli bir sprite ya da #6B5FA8 tonu olsun. Etki: yüksek, efor: orta.
2. **Ücretli ipucunu onaya bağla.** İlk ücretli kullanımda onay istensin (ilk dokunuşta toast, 2 sn içinde ikinci dokunuş). Rozet altın renginde ve coin ikonlu olsun. Etki: yüksek, efor: küçük.
3. **Çözücü donmasın.** Çözüm arka planda ya da coroutine ile önceden hesaplanıp önbelleğe alınsın. Durum anahtarı string yerine ulong olsun. Etki: yüksek, efor: orta.
4. **Boss bölümünde alan.** `GameArea(boss ? 340 : 220)` kullanılsın. Etki: orta, efor: küçük.
5. **11. bölümde gizli mekaniği açıkla.** HUD ipucu ve intro metni gizli katmanları anlatsın. Etki: orta, efor: küçük.
6. **Görsel iyileştirmeler.**
   - Gizli katman açılınca renk geçişi, pop ve burst olsun.
   - İpucunda kaynak tüp kalksın, hedefin üstünde ok olsun, parıltı alfa 0.35 olsun.
   - Dökme akışı ağızdan çıksın ve kalınlığı sinüsle yumuşasın.

   Etki: orta, efor: küçük.
7. **Küçük işler** (etki düşük):
   - Yıldız hesabı ipucu ve +1 Tüp kullanımını dikkate alsın.
   - Geri al ile gizli katman tutarlılığı (ya da kodda yorumla netleştirme).
   - "Çıkış yok" mesajı toast olsun.

### G11: Tabu (TabuSim.cs, TabuGame.cs, TabuWords.cs, Editor/TabuVerify.cs)
1. **Çıkışta onay iste.** Oyun sürerken çıkış onay modalı açsın ve sim duraklasın. Etki: yüksek, efor: küçük.
2. **Kart havuzunu büyüt.** Ajanın listesindeki 36 aile dostu kart eklensin. "kurabiye kalıbı" yerine "süt" yazılsın. "PATLAMIŞ MISIR" kartında "patlamak" yasaklısı kelimenin parçası olduğu için zayıf; yerine "mısır" olmasın, "tane" gibi bir kelime seçilsin. Etki: yüksek, efor: küçük.
3. **Kart değişiklikleri.** KUMBARA kartında "domuz" yerine "kasa". KOPYA yerine TEBEŞİR kartı, ASKER UĞURLAMA yerine YAZ TATİLİ kartı. DİŞ FIRÇASI kartında "gece" yerine "diş". TabuVerify'a yapı testi eklensin: 6 öğe, boş öğe yok, tekrar yok. Etki: orta, efor: küçük.
4. **Görülen kartlar.** Görülen kart indeksleri PlayerPrefs'te saklansın (`int[] seen`), görülmemiş kartlar desteye önce girsin. Etki: yüksek, efor: orta.
5. **Kural ve adalet.**
   - Doğru/Tabu/Pas düğmelerine 0.35 sn kilit eklensin.
   - Süre bitince 2 sn ek pay olsun, süre halkasına dokununca duraklasın.
   - Başlayan takım rastgele olsun, beraberlikte bir uzatma turu oynansın.

   Etki: orta, efor: küçük.
6. **Ekranlar ve ayarlar.**
   - Tur sonunda kartların listesi (turnLog) ve "TUR SONU" yazısı gösterilsin.
   - Süre (45/60/90 sn) ve tur sayısı seçilebilsin.
   - Aile/Karışık deste seçimi olsun.

   Etki: orta, efor: orta.
7. **Küçük işler.** Süre halkası radyal dolum ve nabızla çalışsın. CultureInfo statik olsun. Sonuçta en iyi tur gösterilsin. Etki: düşük.

### G12: Arı Kalkanı (BeeSim.cs, BeeGame.cs)
1. **Mürekkep bitince savunmayı başlatma.** StartDefense çağrısı kaldırılsın, mürekkep bitince Başla düğmesi nabız yapsın. Etki: yüksek, efor: küçük.
2. **Kovan dalı çizimi.** Dal, aynı x'te üstte bir kovan varsa onun altından başlasın; altında platform varsa dal çizilmesin. Bölüm üretiminde iki kovan arasında `|dx| >= 70` kuralı olsun, y 70-330 aralığında kalsın. Etki: yüksek, efor: küçük.
3. **Çizgi uçları birleşsin.** Yeni çizginin ucu 14 birim yakınlıktaki uca yapışsın ve burst gösterilsin. Sil sonrası ipucu geri gelsin, ayrıca "Geri Al" seçeneği eklensin. Etki: orta, efor: küçük.
4. **Zafer gecikmesi ve mürekkep rengi.** Kazanma ekranı 0.8 sn gecikmeli gelsin ve kahraman rotasyonu 0 olsun. Aktif çizginin rengi mürekkep azaldıkça değişsin. Etki: orta, efor: küçük.
5. **Reklamla devamda yeniden çizim.** Durum Draw'a dönsün ve mürekkebin %50'si geri verilsin. Etki: orta, efor: orta.
6. **Yıldız eşikleri bölüme göre** değişsin, kıl payı kurtulmada en çok 2 yıldız verilsin. Etki: orta, efor: küçük.
7. **Küçük işler** (etki düşük):
   - Savunma sırasında alt yazı güncellensin.
   - Platformlu bölümde kayıp mesajı ayrı olsun.
   - Arılar birbirini itsin.
   - Çarpışma kalınlığı görünen çizgiyle eşleşsin.
   - Kovanlarda tehdit animasyonu ve arı sayısı etiketi.
   - Dayanma sayacı yalnızca değer değişince yazılsın.

### G13: Çağlar Boyu Savaş (AgeWarGame.cs, AgeWarSim.cs, AgeWarVerify)
İki ajanın bulguları birleştirildi.
1. **Boş HUD sayacını gizle.** `hud.counterBox.SetActive(false)`. Etki: yüksek, efor: küçük.
2. **Savaş alanını büyüt.** groundY 0.2 olsun, unitH 1.7 olsun, toprak boyu 4 olsun. Arka plan zemine hizalansın, gökyüzüne bulut eklensin. Üsler tamamen ekranda kalsın: `block = Max(w/2, area.width*.07f)`. Etki: yüksek, efor: orta.
3. **Asker düğmeleri.**
   - İkon üst yarıda, yazı alt yarıda olsun.
   - "> nişancı" gibi karşı asker satırı yazsın.
   - Karşı asker gerektiğinde ilgili düğme Breathe yapsın.

   Etki: yüksek, efor: küçük.
4. **Asker türleri ayırt edilsin.** Her türe ayrı karakter rengi ve rozet sprite'ı (silah veya binek) verilsin. Can çubuğu türün rengini alsın. Etki: yüksek, efor: orta.
5. **Öğretici.** 1-2. bölümlerde `tutStep` ile adım adım ipuçları gösterilsin (PlayerPrefs `warTut`). Düşman çeşitliliği kademeli açılsın (`AgeWarSim.cs:294`). Etki: yüksek, efor: orta.
6. **Metinler ve uyarılar.**
   - Tecrübe "%32" biçiminde yazsın ve sonraki çağın adı görünsün.
   - Özel saldırının adı bekleme süresinde de görünsün.
   - Dalga sayacı her zaman görünsün, 10 sn altında kırmızı olsun.
   - Düşman kule kurunca toast çıksın.

   Etki: orta, efor: küçük.
7. **Denge.**
   - Özel saldırı hasarı düşman çağına göre ölçeklensin, devlere en az %35 hasar versin.
   - Uzun savaşta düşman öfkesi en çok ×1.35 olsun.
   - Uzatmada oyuncu üssü düşmanınkinin %75'i hızında çöksün.
   - Verify'a süre ve kazanma oranı testi eklensin.

   Etki: orta, efor: orta.
8. **Görsel iyileştirmeler.**
   - Can çubuğu can tamken gizlensin.
   - Top menzili ve kule menzili şeritle gösterilsin; kule satışı uzun basmaya bağlansın.
   - Üs can çubukları sahneye taşınsın, alt panel 580'den 460'a insin.
   - Boss bölümünde düşman üssü boss sprite'ıyla gösterilsin.

   Etki: orta, efor: orta.
9. **Performans.** Refresh yalnızca değer değişince yazsın, sprite ve boyutlar önbelleğe alınsın, `ended` olunca Update erken dönsün. Etki: yüksek (GC), efor: orta.

### G14: Parti Odası mevcut oyunlar (ZoneSims.cs, ZoneGame.cs, PartyGame.cs, CarGame.cs, PartySim.cs, PartyHub.cs, PartyCatalog.cs)
1. **Beraberlik çözümü.** ZoneSim'e `FinishBest()` eklensin: eşitlik varsa 5 sn "UZATMA" oynansın. Köstebek Avı'ndaki eşitlik hatası bununla düzelir. `lockT` ve `Locked` yardımcıları da eklensin. Etki: yüksek, efor: küçük.
2. **Çıkış düğmesi.** 96x96'ya küçülsün; 2 kişide sol kenarda dursun, 4 kişide yarı saydam olsun. Party, Zone ve Car oyunlarının hepsinde. Etki: yüksek, efor: küçük.
3. **Oyun kuralları.**
   - Bomba Pası'nda ilk tutan sırayla dönsün, ilk fitil en az 3 sn olsun.
   - Balon Şişir'de rakibin sayısı gizlensin, son 2 sn'de dokunuşlar kilitlensin.

   Etki: orta, efor: küçük.
4. **Okunabilirlik.**
   - Arabalı oyunların giriş ekranında koyu panel olsun.
   - Kural metinleri 8 kelimeye insin, 4 kişide bestFit kullanılsın, ilk oynanışta 5 sn gösterilsin.
   - Erken basışta "ERKEN! -1" ve kırmızı flaş çıksın.

   Etki: orta, efor: küçük.
5. **Tıklama Yarışı** 3 tur × 30 dokunuş olsun ve dolgu çubuğu eklensin. "Güç" kategorisi kaldırılsın. Etki: orta, efor: orta.
6. **Küçük işler.**
   - Hub'da kaydırma ofseti ayarlansın.
   - Köstebek skorunda "x vuruş" yazsın.
   - Parti ödülü rozetinde kazanan belirtilsin.
   - `tap` sesinin pitch'i skora bağlansın.

   Etki: düşük.

### G15: Android derleme ve ayarları (ProjectSetup.cs, ShareCard.cs, Plugins/Android, Editor/AndroidVerify.cs)
1. **IL2CPP + ARM64, targetSdk 35, forceInternetPermission, ikonlar (SetIcons).** Etki: yüksek, efor: küçük.
2. **`BuildAndroid()`.** AAB üretsin, keystore şifresini ortam değişkeninden (`RO_KS_PASS`) okusun, versionCode'u otomatik artırsın. Etki: yüksek, efor: orta.
3. **Paylaşımda FileProvider kullan.** `ShareRes.androidlib` + `share_paths.xml` eklensin, StrictMode satırları silinsin. Etki: orta, efor: orta.
4. **Fiyat boşsa IAP satın alma düğmesini gizle** (`Store.cs`). Etki: orta, efor: küçük.
5. **`AndroidVerify.cs`.** Bu ayarlardan biri tutmazsa Exit(1) versin. Etki: düşük, efor: küçük.

### G16: iOS ve gizlilik (IosAdsPostProcess.cs, Plugins/iOS, SettingsPanel.cs, Monetize.cs, MAGAZA.md)
1. **Info.plist eklemeleri.** `NSPhotoLibraryAddUsageDescription` (bu olmadan paylaşımdaki kaydetme çöker) ve `ITSAppUsesNonExemptEncryption = false`. Etki: yüksek, efor: küçük.
2. **Ayarlar'a "Gizlilik politikası" düğmesi** ekle (URL doluysa görünsün). Etki: yüksek, efor: küçük.
3. **`PrivacyInfo.xcprivacy`** dosyası eklensin (UserDefaults CA92.1, tracking domains). Etki: orta, efor: orta.
4. **SKAdNetwork listesini tamamla.** Etki: orta, efor: küçük.
5. **ATT reddinde toast**, geri yükleme hatasında hata metni gösterilsin. Etki: orta, efor: küçük.
6. **Derleme numarası ve metinler.** iOS buildNumber otomatik artsın, ATT açıklama metni güncellensin, MAGAZA.md kontrol listesi ve App Privacy tablosu düzeltilsin. Etki: düşük, efor: küçük.

### G17: QA çekimi (Assets/Editor, ekran görüntüsü betiği)
1. **Pim Çek akışını çek.** `c_mid`'den önce DebugPull(ilk pim) çağrılsın, 0.7 sn beklensin; ayrıca `d_flow` karesi eklensin. Etki: yüksek, efor: küçük.
2. **Mağaza boyutu.** Mağaza çıktıları 1080x1920 (9:16) olsun. Etki: orta, efor: küçük.
3. **Splash ve Guide çekimine 0.5 sn bekleme**, ayrıca yeni kullanıcı kaydıyla menü çekimi. Etki: orta, efor: küçük.
4. **Eksik kareler.** Çağlar Boyu Savaş için 4 çağın karesi; yeni parti oyunları için a/b/c aşamaları. Etki: düşük, efor: küçük.

### G18: Parti altyapısı ve yeni oyunlar
Ayrıntılar bir sonraki bölümde. Önerilen sıra:
1. **Altyapı.** PartyCatalog'a `maxPlayers`, `minP` ve "Düello" kategorisi eklensin. ZoneSim'e `board`, `UsesBoard`, `ToBoardX/Y`, `Drag`, `aspect` ve `Anim` eklensin. ZoneGame'de board katmanı ve sürükleme işleyicisi (IDragHandler) olsun. Sesler mevcut kliplerle eşlensin (`bounce`, `capture`, `hit`, `splash`). PartyVerify döngüsü maxPlayers'a göre dönsün.
2. **Dört yeni oyun**, her biri kendi commit'inde ve Verify testiyle.

---

## Yeni çok oyunculu oyunlar: seçilen 4

Seçim ölçütleri: mevcut mimariye ne kadar uyduğu, Kenney görsellerinin yeterli olması, bilinen bir oyunun kopyası olmaması ve reklamlık bir an üretmesi.

### 1. Halat Çekme Taktiği (2 kişi, Düello, index 17)
- **Kurallar:**
  - Ortada bir bayrak var, konumu -1 ile 1 arasında. Bayrağı ±1'e götüren tur puanını alır.
  - Her oyuncunun 3 hamlesi var:
    - Çek: 0.04.
    - Güçlü Çek: 0.12, 3 stamina harcar.
    - Diren: 0.6 sn boyunca rakibin çekişini %70 azaltır, 2 stamina harcar.
  - Stamina 0-10 arasında, saniyede 1.5 dolar.
  - 25 sn sonunda bayrak hangi yarıdaysa o kazanır; tam 0'da kalırsa iki taraf da puan alır (PointAll). 3 tur alan kazanır.
- **Mimari:**
  - `TugSim : ZoneSim`, `UsesBoard = true`.
  - Board'da zincir ve oyuncu renginde bayrak. Her köşede 3 düğme; `small[i]` stamina çubuğunu gösterir.
  - Testler: ayna simetrisi (aynı seed, ters dokunuşlar), stamina 0'ken Güçlü Çek'in etkisiz kalması.

### 2. Gizli Hamle (2 kişi, Düello, index 19)
- **Kurallar:**
  - Her tur iki oyuncu da gizlice bir kart seçer: Saldırı, Kalkan ya da Hile. 4 sn içinde seçmeyen için rastgele seçilir.
  - Kartlar aynı anda açılır. Saldırı Hile'yi, Hile Kalkan'ı, Kalkan Saldırı'yı yener.
  - Kazanan rakibin 1 canını alır; herkesin 5 canı var.
  - Aynı kartı üst üste 2 kez oynayan "Güçlü" olur ve kazanırsa 2 can alır. Aynı kart 3. kez seçilemez.
- **Mimari:**
  - `ClashSim : ZoneSim`.
  - Kartların işaretleri yalnızca oyuncunun kendi köşesinde görünür; seçim yapılınca köşede yalnızca "HAZIR" yazar. Çarpışma board'da gösterilir.
  - Başlayan oyuncu `rnd.Next(2)` ile seçilir.
  - Test: 9 kombinasyonun tablosu ve 3. tekrar yasağı.

### 3. Kim Bu Yabancı? (4-8 kişi, Sözlü, index 20)
- **Kurallar:**
  - Bir yer seçilir (en az 40 yerlik liste). Gizlice bir oyuncu "Yabancı" olur; diğerleri yeri görür.
  - Telefon elden ele dolaşır, herkes rolünü basılı tutarak görür.
  - 4 dakika boyunca herkes sırayla birine yerle ilgili soru sorar.
  - Sonra gizli oylama yapılır. Yabancı yakalanırsa son bir şansı var: 8 seçenek arasından yeri tahmin eder.
  - Puanlar: Yabancı yakalanır ve yeri bilemezse diğer herkes +1 alır; aksi halde Yabancı +2 alır. 3 el oynanır.
- **Mimari:**
  - Ortak `PassKit.cs`: `PassQueue` ve `Curtain` (basılı tutunca gösterir, bırakınca gizler).
  - `YabanciSim` (YPhase, spy, votes) ve `YabanciGame`.
  - `PartyNames` ile isteğe bağlı oyuncu adları.
  - App'teki TabuCard genel bir `VerbalCard(entry)` metoduna çevrilir (`VerbalFirst = 20`, oyuncu sayısı 4-8).
  - Test: Yabancı her zaman 0 ile n-1 arasında, eşit oyda Yabancı kazanır, doğru tahminde +2.

### 4. Anahtar Kapma (2-4 kişi, Refleks, index 18)
- **Kurallar:**
  - Her köşede 4 renkli kilit var; konumları her tur karışır.
  - Ortada bir anahtar belirir. Doğru renkteki kilide ilk dokunan +1 alır.
  - Yanlış kilide dokunan o tur kilitlenir.
  - Turların %20'sinde anahtar yerine bomba çıkar; o turda dokunan -1 alır.
  - Aynı karede dokunanların hepsi puan alır (PointAll). 5 puana ilk ulaşan kazanır.
- **Mimari:**
  - `AnahtarSim : ZoneSim`.
  - Bütün köşelerin planı aynı rnd dizisinden üretilir. İsabet `Dist` ile ölçülür ve `aspect` ile normalize edilir.
  - Kenney `lock_*`, `key_*` ve `bomb` görselleri kullanılır.
  - Test: herkesin planı aynı, yanlış dokunuşta kilit, eşzamanlı dokunuşta PointAll.

Değerlendirilen ama elenenler:
- **Kale Topu (raketli oyun):** büyük efor, tünelleme riski.
- **Çizgi Zinciri:** büyük efor, metin girişi gerekiyor.
- **Arı Kovala:** sürükleme altyapısı gerekiyor; ikinci dalgaya bırakıldı.
- Kurbağa, Fener Sayacı, Yay Gerdir, Tek Kelime Fark ve Alın: daha zayıf ya da tekrar eden mekanikler.

---

## Mağaza engelleri

### Kodla çözülebilir (G15, G16, G17)
- **Android:**
  - IL2CPP + ARM64, targetSdk 35, `BuildAndroid` (AAB, versionCode artırımı), ikonlar.
  - Paylaşımda FileProvider, StrictMode satırlarının silinmesi.
  - Fiyat boşken IAP düğmesinin gizlenmesi, AndroidVerify.
- **iOS:**
  - `NSPhotoLibraryAddUsageDescription`, `ITSAppUsesNonExemptEncryption`, PrivacyInfo.xcprivacy.
  - SKAdNetwork listesi, buildNumber otomatik artırımı, ATT toast'ı.
- **Her iki mağaza:**
  - Ayarlar'da gizlilik bağlantısı. URL sabitini sizin vereceğiniz adres doldurur.
  - Mağaza görselleri 1080x1920 (oran 2'yi aşamaz).
  - İlk sürümde iPad hedefini kapatmak (`targetDevice = iPhone Only`), ayar dosyasında yapılabilir.

### Kullanıcının yapması gerekenler
- Gizlilik politikası sayfasını yayınlamak (GitHub Pages olabilir) ve URL'yi vermek.
- LevelPlay'de Android ve iOS uygulamalarını açıp app key ve rewarded unit ID'lerini vermek.
- Upload keystore oluşturup repo dışında yedeklemek, Play App Signing'i açmak, şifreyi `RO_KS_PASS` ortam değişkenine yazmak.
- EDM4U Android Resolver ile Force Resolve çalıştırmak (Unity'de, proje kilidine dikkat) ve manifestte AD_ID iznini doğrulamak.
- Play Console'da:
  - Reklam ID beyanı, Data safety formu, IARC anketi, hedef kitle (13+).
  - IAP ürününü aynı ID ile oluşturmak.
  - İç test kanalına AAB yükleyip lisans test hesabıyla satın almayı denemek.
  - 512px ikon ve 1024x500 feature graphic.
- Apple tarafında:
  - Developer hesabı ve Team ID, Automatic Signing.
  - App ID'de iCloud KVS ve In-App Purchase yetenekleri.
  - App Store Connect'te App Privacy formu (reklam gerçekten açıksa), yaş derecelendirmesi anketi, App Review notu.
  - iPad desteği kapatılmazsa 13 inç iPad ekran görüntüleri.