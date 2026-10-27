using System.Collections.Generic;
using UnityEngine;

namespace RO
{
    /// Ses efektleri: 8 kaynaklık havuz. Tek kaynakta pitch değişince çalan bütün sesler bozuluyordu.
    /// Aynı ses 0,04 sn içinde tekrar gelirse çalmaz; bir sesten aynı anda en çok 3 kopya çalar.
    public static class Sfx
    {
        const int Pool = 8, MaxSame = 3;
        const float MinGap = 0.04f, Master = 0.7f;
        static AudioSource[] srcs;
        static readonly string[] playing = new string[Pool];
        static int next;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static readonly Dictionary<string, float> lastAt = new Dictionary<string, float>();

        public static void Init(GameObject host)
        {
            srcs = new AudioSource[Pool];
            for (int i = 0; i < Pool; i++)
            {
                srcs[i] = host.AddComponent<AudioSource>();
                srcs[i].playOnAwake = false;
            }
            foreach (var n in new[] { "coin", "select", "magic", "hurt", "disappear", "bump", "gem", "jump", "jump-high", "throw" })
                clips[n] = Resources.Load<AudioClip>("Audio/sfx_" + n);
        }

        public static void Play(string name, float vol = 1f, float pitch = 1f)
        {
            if (srcs == null || !Settings.Sound || !clips.TryGetValue(name, out var c) || c == null) return;
            float now = Time.unscaledTime;
            if (lastAt.TryGetValue(name, out var t) && now - t < MinGap) return;
            int same = 0;
            for (int i = 0; i < Pool; i++) if (srcs[i].isPlaying && playing[i] == name) same++;
            if (same >= MaxSame) return;
            lastAt[name] = now;

            // boş kaynak; yoksa sıradaki (en eski) kaynak kesilir
            int k = -1;
            for (int i = 0; i < Pool; i++) if (!srcs[(next + i) % Pool].isPlaying) { k = (next + i) % Pool; break; }
            if (k < 0) k = next;
            next = (k + 1) % Pool;
            var s = srcs[k];
            s.Stop();
            s.clip = c;
            s.pitch = pitch;
            s.volume = Mathf.Clamp01(vol * Master);
            s.Play();
            playing[k] = name;
        }
    }
}
