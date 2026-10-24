using System.Collections.Generic;
using UnityEngine;

namespace RO
{
    public static class Sfx
    {
        static AudioSource src;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

        public static void Init(GameObject host)
        {
            src = host.AddComponent<AudioSource>();
            src.playOnAwake = false;
            foreach (var n in new[] { "coin", "select", "magic", "hurt", "disappear", "bump", "gem", "jump", "jump-high", "throw" })
                clips[n] = Resources.Load<AudioClip>("Audio/sfx_" + n);
        }

        public static void Play(string name, float vol = 1f, float pitch = 1f)
        {
            if (src == null || !Settings.Sound || !clips.TryGetValue(name, out var c) || c == null) return;
            src.pitch = pitch;
            src.PlayOneShot(c, vol);
        }
    }
}
