using UnityEngine;
using UnityEngine.UI;

namespace RO
{
    /// Sonuç ekranında kazanılan altını sayarak gösterir: metindeki "+N altın" 0'dan N'ye 0,8 sn'de çıkar, her adımda altın sesi.
    public class CountUp : MonoBehaviour
    {
        Text text;
        string template;      // "{0}" yerine sayı
        int from, to;
        float t, dur = 0.8f, delay;
        int lastShown = -1;

        public static CountUp Run(Text text, string fullText, int amount, float delay = 0.35f)
        {
            string token = "+" + amount + " altın";
            int at = fullText.LastIndexOf(token);
            if (at < 0 || amount <= 0) { text.text = fullText; return null; }
            var c = text.gameObject.GetComponent<CountUp>() ?? text.gameObject.AddComponent<CountUp>();
            c.text = text;
            string Esc(string x) => x.Replace("{", "{{").Replace("}", "}}");
            c.template = Esc(fullText.Substring(0, at)) + "+{0} altın" + Esc(fullText.Substring(at + token.Length));
            c.from = 0; c.to = amount; c.t = 0; c.delay = delay; c.lastShown = -1;
            text.text = string.Format(c.template, 0);
            return c;
        }

        /// Reklamla ikiye katlama: mevcut değerden yeni değere sayar.
        public void To(int amount) { from = to; to = amount; t = 0; delay = 0; dur = 0.6f; lastShown = -1; enabled = true; }

        void Update()
        {
            if (text == null) { Destroy(this); return; }
            if (delay > 0) { delay -= Time.unscaledDeltaTime; return; }
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / dur);
            int v = Mathf.RoundToInt(Mathf.Lerp(from, to, 1 - (1 - k) * (1 - k)));
            if (v != lastShown)
            {
                text.text = string.Format(template, v);
                if (lastShown >= 0 && (v - from) % Mathf.Max(1, (to - from) / 8) == 0) Sfx.Play("coin", 0.35f, 1f + 0.5f * k);
                lastShown = v;
            }
            if (k >= 1) enabled = false;
        }
    }
}
