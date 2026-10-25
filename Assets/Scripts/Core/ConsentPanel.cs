using System;
using UnityEngine;

namespace RO
{
    /// Reklam izni (KVKK/GDPR): ilk ödül düğmesinde ve Ayarlar → Reklam tercihleri'nden açılır.
    /// "Evet" ve "Hayır" aynı büyüklükte; vazgeçilirse hiçbir şey kaydedilmez ve reklam gösterilmez.
    public static class ConsentPanel
    {
        /// Gizlilik politikası sayfası. Mağazalar da bu bağlantıyı istiyor; yayından önce doldurulmalı.
        public const string PrivacyUrl = "";

        public const string Explain =
            "Ödüllü reklamlar tamamen isteğe bağlı: yalnızca sen düğmeye basınca oynar. Reklam ortağımız Unity LevelPlay, " +
            "reklam gösterebilmek için cihaz tanımlayıcısı ve IP adresi gibi verileri işler. İlgi alanlarına göre " +
            "(kişiselleştirilmiş) reklam görmek ister misin?";

        public static void Show(Transform canvas, Action done)
        {
            var m = Modal.Build(canvas, "Consent", "REKLAM İZNİ", 1360, false);
            m.closed = done;
            m.Text(Explain, 38, 400);
            m.Button("Green", "Evet, kişiselleştirilmiş", 46, UI.Ink, () => Choose(m, true));
            m.Button("Blue", "Hayır, yalnızca genel reklam", 46, Color.white, () => Choose(m, false));
            m.Text("Seçimin ne olursa olsun bütün oyun ücretsiz ve açık. Bu tercihi Ayarlar'dan istediğin zaman değiştirebilirsin.", 32, 150, UI.Soft);
            if (PrivacyUrl.Length > 0)
                m.Button("Grey", "Gizlilik politikası", 40, UI.Ink, () => Application.OpenURL(PrivacyUrl), 120);
            m.Button("Grey", "Vazgeç", 40, UI.Ink, m.Close, 120);
            m.Fit();
        }

        static void Choose(Modal m, bool personalized)
        {
            // ATT sorusu (iOS) gelirse panel arkada kalsın, cevap gelince kapansın
            Monetize.I.SetConsent(personalized, m.Close);
        }
    }
}
