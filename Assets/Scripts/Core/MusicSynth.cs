using System;

namespace RO
{
    /// Arka plan müziğini koddan üretir: neşeli, 8 ölçülük, kesintisiz dönen bir döngü (C–G–Am–F).
    /// Unity'den bağımsızdır; Music bileşeni sonucu AudioClip'e çevirir. Her nota kendi
    /// sekizlik aralığının içinde biter, bu yüzden döngünün başı ile sonu tıkırtısız birleşir.
    public static class MusicSynth
    {
        public const int Rate = 22050;
        public const double Bpm = 116;
        public const int Bars = 8;
        public const int Rest = -1, Hold = -2;

        public static int Eighth => (int)Math.Round(Rate * 60.0 / Bpm / 2);
        public static int Length => Bars * 8 * Eighth;

        // ölçü başına akor kökü (MIDI) ve minör olup olmadığı
        static readonly int[] Roots = { 48, 43, 45, 41, 48, 43, 41, 43 };
        static readonly bool[] Minor = { false, false, true, false, false, false, false, false };

        // melodi: ölçü başına 8 sekizlik; Rest = sus, Hold = önceki notayı uzat
        public static readonly int[] Melody =
        {
            76, 79, 76, 72, 74, 76, 79, Hold,
            74, Hold, 71, 74, 79, Hold, Rest, Rest,
            72, 76, 81, Hold, 79, 76, 72, Hold,
            69, 72, 77, Hold, 76, Hold, 74, Rest,
            76, 79, 84, Hold, 83, 79, 76, 79,
            74, Hold, 79, Hold, 83, Hold, 81, 79,
            81, 79, 77, 76, 74, Hold, 72, 74,
            71, 74, 79, Hold, Hold, Hold, Rest, Rest,
        };

        enum Wave { Sine, Triangle, Pulse }

        static uint noise;

        public static float[] Render()
        {
            var buf = new float[Length];
            int e = Eighth;
            noise = 22222;
            for (int bar = 0; bar < Bars; bar++)
            {
                int root = Roots[bar];
                int[] chord = { root, root + (Minor[bar] ? 3 : 4), root + 7, root + (Minor[bar] ? 3 : 4) };
                int bs = bar * 8 * e;
                for (int k = 0; k < 8; k++)
                {
                    int s = bs + k * e;
                    // bas: kök ile bir oktav üstü arasında zıplar
                    Note(buf, s, e * 9 / 10, Freq(root + (k % 2 == 1 ? 12 : 0)), 0.24f, Wave.Triangle, 0.004, 0.22, 0);
                    // arpej: on altılıklarla akor notaları, parıltı gibi
                    for (int h = 0; h < 2; h++)
                        Note(buf, s + h * (e / 2), e / 2 - 12, Freq(chord[(k * 2 + h) % 4] + 24), 0.05f, Wave.Sine, 0.002, 0.05, 0);
                    // davul: 1 ve 3'te kick, 2 ve 4'te trampet, ara sekizliklerde zil
                    if (k % 4 == 0) Kick(buf, s, Math.Min(e, (int)(0.12 * Rate)));
                    if (k % 4 == 2) Snare(buf, s, Math.Min(e, (int)(0.14 * Rate)));
                    if (k % 2 == 1) Hat(buf, s, (int)(0.04 * Rate));
                }
                for (int k = 0; k < 8; k++)
                {
                    int n = Melody[bar * 8 + k];
                    if (n < 0) continue;
                    int len = 1;
                    while (k + len < 8 && Melody[bar * 8 + k + len] == Hold) len++;
                    Note(buf, bs + k * e, len * e - e / 8, Freq(n), 0.14f, Wave.Pulse, 0.006, 0.5, 0.22);
                }
            }

            float peak = 0;
            foreach (var v in buf) peak = Math.Max(peak, Math.Abs(v));
            if (peak > 0)
            {
                float g = 0.85f / peak;
                for (int i = 0; i < buf.Length; i++) buf[i] *= g;
            }
            return buf;
        }

        public static double Freq(int midi) => 440.0 * Math.Pow(2, (midi - 69) / 12.0);

        /// Tek nota: kısa atak, üstel sönüm, sonda 8 ms'lik yumuşak kapanış. lp > 0 ise tek kutuplu alçak geçiren süzgeç.
        static void Note(float[] buf, int start, int len, double freq, float amp, Wave wave, double attack, double decay, double lp)
        {
            int a = Math.Max(1, (int)(attack * Rate));
            int rel = Math.Max(1, Math.Min(len, (int)(0.008 * Rate)));
            double ph = 0, dph = freq / Rate, y = 0;
            for (int i = 0; i < len && start + i < buf.Length; i++)
            {
                double env = i < a ? (double)i / a : Math.Exp(-(i - a) / (decay * Rate));
                if (i > len - rel) env *= (double)(len - i) / rel;
                double v;
                switch (wave)
                {
                    case Wave.Sine: v = Math.Sin(2 * Math.PI * ph); break;
                    case Wave.Triangle: v = 1 - 4 * Math.Abs(ph - 0.5); break;
                    default: v = ph < 0.25 ? 1 : -0.33; break;
                }
                if (lp > 0) { y += (v - y) * lp; v = y; }
                buf[start + i] += (float)(v * env * amp);
                ph += dph;
                if (ph >= 1) ph -= 1;
            }
        }

        static double Noise()
        {
            noise = noise * 1664525u + 1013904223u;
            return (noise >> 8) / (double)(1 << 24) * 2 - 1;
        }

        static void Kick(float[] buf, int start, int len)
        {
            double ph = 0;
            for (int i = 0; i < len && start + i < buf.Length; i++)
            {
                double t = (double)i / Rate;
                double f = 55 + 110 * Math.Exp(-t * 30);
                ph += f / Rate;
                double env = Math.Exp(-t * 22) * Math.Min(1, i / (0.002 * Rate)) * Math.Min(1, (len - i) / (0.005 * Rate));
                buf[start + i] += (float)(Math.Sin(2 * Math.PI * ph) * env * 0.5);
            }
        }

        static void Snare(float[] buf, int start, int len)
        {
            for (int i = 0; i < len && start + i < buf.Length; i++)
            {
                double t = (double)i / Rate;
                double tail = Math.Min(1, (len - i) / (0.005 * Rate));
                double v = Noise() * Math.Exp(-t * 28) * 0.16 + Math.Sin(2 * Math.PI * 190 * t) * Math.Exp(-t * 40) * 0.12;
                buf[start + i] += (float)(v * tail);
            }
        }

        static void Hat(float[] buf, int start, int len)
        {
            double prev = 0;
            for (int i = 0; i < len && start + i < buf.Length; i++)
            {
                double t = (double)i / Rate;
                double n = Noise();
                double tail = Math.Min(1, (len - i) / (0.004 * Rate));
                buf[start + i] += (float)((n - prev) * Math.Exp(-t * 90) * 0.05 * tail);
                prev = n;
            }
        }
    }
}
