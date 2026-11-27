using UnityEngine;
using UnityEngine.UI;

namespace RO
{
    /// "Reklamsız + Destek" ekranı: tek seferlik isteğe bağlı satın alma ve satın alımları geri yükleme.
    /// Oyunun hiçbir parçası buna bağlı değil; bu yüzden metin bir bağış gibi yazıldı.
    public static class SupportPanel
    {
        public const string Pitch =
            "Reklamdaki Oyun tamamen ücretsiz: bütün bölümler, Kasaba ve Parti Modu herkese açık. " +
            "Beğendiysen tek seferlik bir destekle yeni oyunlar yapmamıza yardım edebilirsin.";

        public static readonly string Perks =
            "Ödüller reklam izlemeden gelir\nMenüde Destekçi rozeti\n" + SupportSim.ThanksCoins + " altın teşekkür hediyesi";

        public static void Show(Transform canvas)
        {
            var mon = Monetize.I;
            var m = Modal.Build(canvas, "Support", "DESTEK OL", 1440);

            var heart = UI.Img(m.rows, Art.Tile("heart"), Color.white, "heart");
            heart.preserveAspect = true;
            UI.Size(heart, 150);
            heart.gameObject.AddComponent<Breathe>();

            m.Text(Pitch, 38, 250);
            var perks = m.Text(Perks, 40, 190, UI.Sun);
            perks.font = UI.Display;

            if (mon.sim.supporter)
            {
                m.Text("Teşekkürler, sen bir destekçisin!", 48, 120, Color.white).font = UI.Display;
            }
            else if (mon.store.Price.Length == 0 && !Application.isEditor)
            {
                m.Text("Mağazaya şu an ulaşılamıyor, birazdan tekrar dene.", 36, 110, new Color(1, 1, 1, .75f));
            }
            else
            {
                string price = mon.store.Price;
                Button buy = null;
                buy = m.Button("Yellow", price.Length > 0 ? "Destek ol · " + price : "Destek ol", 52, UI.Ink, () =>
                {
                    buy.interactable = false;
                    mon.Buy((ok, err) =>
                    {
                        if (ok) { m.Close(); return; }
                        if (buy) buy.interactable = true;
                        Toast.Show(err);
                    });
                }, 160);
                buy.gameObject.AddComponent<Breathe>();
            }

            Button restore = null;
            restore = m.Button("Blue", "Satın alımları geri yükle", 40, Color.white, () =>
            {
                restore.interactable = false;
                mon.Restore(ok => { if (ok) m.Close(); else if (restore) restore.interactable = true; });
            }, 120);

            m.Text("Tek seferlik ödeme, abonelik değil. Satın alım Apple ya da Google hesabına bağlıdır; yeni telefonda \"geri yükle\" ile döner.", 28, 130, new Color(1, 1, 1, .6f));
            m.Fit();
        }
    }
}
