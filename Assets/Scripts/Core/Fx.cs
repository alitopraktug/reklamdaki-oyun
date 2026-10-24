using System.Collections.Generic;
using UnityEngine;

namespace RO
{
    /// Dünya uzayında hafif parçacıklar (kıvılcım, buhar, altın pırıltısı).
    public class Fx : MonoBehaviour
    {
        class P { public SpriteRenderer sr; public Vector2 v; public float life, max, grav, size; public Color col; }
        readonly List<P> live = new List<P>();
        readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();

        public void Spawn(Vector3 pos, Vector2 vel, Color col, float size, float life, float grav)
        {
            if (live.Count > 400) return;
            var sr = pool.Count > 0 ? pool.Pop() : MakeSr();
            sr.gameObject.SetActive(true);
            sr.transform.position = pos;
            sr.color = col;
            live.Add(new P { sr = sr, v = vel, life = life, max = life, grav = grav, size = size, col = col });
        }

        public void Burst(Vector3 pos, Color col, int n, float speed, float size, float grav = -12f, float life = 0.8f)
        {
            for (int i = 0; i < n; i++)
            {
                float a = Random.value * Mathf.PI * 2, s = speed * (0.4f + Random.value * 0.8f);
                Spawn(pos, new Vector2(Mathf.Cos(a) * s, Mathf.Sin(a) * s + speed * 0.4f), col, size * (0.6f + Random.value * 0.7f), life * (0.7f + Random.value * 0.6f), grav);
            }
        }

        SpriteRenderer MakeSr()
        {
            var go = new GameObject("p");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Art.Dot();
            sr.sortingOrder = 2000; // her oyunda sahnenin üstünde
            return sr;
        }

        public void Clear()
        {
            foreach (var p in live) { p.sr.gameObject.SetActive(false); pool.Push(p.sr); }
            live.Clear();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var p = live[i];
                p.life -= dt;
                if (p.life <= 0) { p.sr.gameObject.SetActive(false); pool.Push(p.sr); live.RemoveAt(i); continue; }
                p.v.y += p.grav * dt;
                p.sr.transform.position += (Vector3)(p.v * dt);
                float k = p.life / p.max;
                var c = p.col; c.a *= Mathf.Clamp01(k * 1.5f);
                p.sr.color = c;
                p.sr.transform.localScale = Vector3.one * p.size * (0.5f + 0.5f * k);
            }
        }
    }
}
