# Reklamdaki Oyun

Reklamlarda görünen ama indirince çıkmayan oyunları gerçekten oynanabilir yapan Unity mobil oyunu.

> **In English:** A Unity 6 mobile game that makes the fake games from mobile ads actually playable: six level-based games with 170 levels and 15 bosses, a small town to build, and a party mode for 2 to 4 players on one phone. Game rules live in plain C# simulations, so levels can be checked automatically.

<img src="StoreArt/logo.png" alt="Reklamdaki Oyun logosu" width="420">

**Durum:** geliştiriliyor, mağazada değil.

## Oyunlar

| Oyun | Ne yapılır? |
|---|---|
| Pim Çek | Pimler doğru sırayla çekilir, altın kahramana, lav uzağa gider |
| Ordu Koşusu | Matematik kapılarından geçip ordu büyütülür |
| Silahşör | Koşarken ateş edilir, kapılarla güçlenilir |
| Renkli Su | Sular tüplere renk renk ayrılır |
| Arı Kalkanı | Tek çizgiyle kahraman arılardan korunur |
| Çağlar Boyu Savaş | Asker ve kuleyle çağ atlanır, düşman üssü yıkılır |

Ayrıca: tek telefonda 2-4 kişilik **Parti Odası** (16 oyun), **Tabu** (beta) ve altınla büyüyen **Kasabam**.

## Teknik

- Oyun kuralları görüntüden ayrı, sade C# simülasyonlarında yazıldı.
- `Assets/Editor` altındaki 12 Verify takımı bölümleri ve kuralları otomatik sınar; örneğin Pim Çek bölümlerinin çözülebilir olduğunu denetler.
- `Tools/headless/run.sh` oyun kodunu Unity kurmadan derler ve saf testleri çalıştırır.
- Reklam izni verilmeden reklam SDK'sı başlatılmaz; reklam yalnızca oyuncu isterse oynar.
- İmza bilgileri ve reklam anahtarları depoda yoktur.

**Teknolojiler:** Unity 6 (6000.6.3f1), C#, Objective-C++ (iCloud kaydı ve paylaşım eklentileri), Python (mağaza görselleri)

## Çalıştırma

Projeyi Unity Hub ile açın, `Assets/Scenes/Main.unity` sahnesini başlatın.

## Kullanılan içerikler

- Görseller ve sesler: [Kenney](https://kenney.nl) (CC0)
- Yazı tipi: Nunito (SIL Open Font License 1.1)

Lisans metinleri `Assets/ThirdPartyLicenses` klasöründedir.
