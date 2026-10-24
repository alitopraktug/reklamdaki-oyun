using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RO.Town
{
    /// Kasabanı Kur ekranı: blok dünyası (dokun = koy/sil, sürükle = kaydır), blok çubuğu, görevler ve sakinler.
    public class TownGame : MonoBehaviour, IMiniGame
    {
        static readonly string[] Games = { "pin", "run", "shoot", "sort", "bee" };
        static readonly string[] ResidentSkins = { "beige", "green", "pink", "purple", "yellow" };

        TownSim sim;
        Transform root, world, hills;
        Hud hud;
        float bs, t, panX, minPan, maxPan, toastT;
        Vector2 baseOrg;
        int selected = 2;
        bool erase, pointerDown, panning;
        Vector3 downPos;
        float downPan;
        readonly Dictionary<int, SpriteRenderer> cells = new Dictionary<int, SpriteRenderer>();
        readonly List<(SpriteRenderer sr, float x, float dir, string skin)> residents = new List<(SpriteRenderer, float, float, string)>();
        readonly List<(Transform tr, float t)> pops = new List<(Transform, float)>();
        RectTransform bar, questPanel;
        Text toast, toolLabel;
        Image toolImg;
        Button questBtn;
        Text questBadge;
        readonly List<(Image bg, int id)> slots = new List<(Image, int)>();

        public void Begin(int level)
        {
            int stars = 0;
            foreach (var g in Games) stars += Save.TotalStars(g, SaveSnapshot.MaxLevels);
            sim = new TownSim(Save.Coins, stars, PlayerPrefs.GetString("town", ""));
            App.I.SetBackground(Art.Hex("#7CC8FF"), Art.Hex("#DDF3FF"));
            hud = App.I.ShowHud("Kasabanı Kur", "Dokun: blok koy · Sürükle: kaydır");
            BuildUi();

            root = new GameObject("Town").transform;
            root.SetParent(App.I.World, false);
            var area = App.I.GameArea(250);
            bs = area.height / 13f;
            baseOrg = new Vector2(area.xMin, area.yMin);
            world = new GameObject("grid").transform;
            world.SetParent(root, false);
            hills = RoadKit.Sr(root, "hills", Art.Bg("background_color_hills"), -80).transform;
            hills.localScale = Vector3.one * (area.height * 1.25f / hills.GetComponent<SpriteRenderer>().sprite.bounds.size.y);
            maxPan = 0;
            minPan = -(TownSim.W * bs - area.width);
            panX = Mathf.Clamp(-(TownSim.W * bs - area.width) / 2f, minPan, maxPan);
            for (int i = 0; i < TownSim.W * TownSim.H; i++) Refresh(i % TownSim.W, i / TownSim.W, false);
            for (int r = 0; r < sim.Residents; r++) AddResident(r);
            if (PlayerPrefs.GetInt("townWelcome", 0) == 0)
            {
                // ilk ziyarette hiç altını olmayan oyuncu da hemen inşa etmeye başlayabilsin
                PlayerPrefs.SetInt("townWelcome", 1);
                sim.coins += 50;
                Toast("Hoş geldin! İlk bloklar için 50 altın hediye.");
            }
            Apply();
            Layout();
        }

        public void Stop()
        {
            if (root) Destroy(root.gameObject);
            if (bar) Destroy(bar.gameObject);
            if (questPanel) Destroy(questPanel.gameObject);
            Destroy(gameObject);
        }

        Vector3 CellPos(int x, int y) => new Vector3(baseOrg.x + panX + (x + .5f) * bs, baseOrg.y + (y + .5f) * bs, 0);

        void Layout()
        {
            world.position = new Vector3(baseOrg.x + panX, baseOrg.y, 0);
            hills.position = new Vector3(baseOrg.x + panX * 0.4f + TownSim.W * bs * 0.3f, baseOrg.y + TownSim.GroundTop * bs + hills.GetComponent<SpriteRenderer>().bounds.extents.y * 0.85f, 0);
        }

        // ------------------------------------------------------------ ızgara

        void Refresh(int x, int y, bool pop)
        {
            int i = y * TownSim.W + x;
            var b = TownSim.B(sim.grid[i]);
            cells.TryGetValue(i, out var sr);
            if (b == null) { if (sr) { Destroy(sr.gameObject); cells.Remove(i); } return; }
            if (!sr)
            {
                sr = RoadKit.Sr(world, "b", null, 10);
                sr.transform.localPosition = new Vector3((x + .5f) * bs, (y + .5f) * bs, 0);
                cells[i] = sr;
            }
            sr.sprite = Art.Tile(b.sprite);
            sr.sortingOrder = b.plant ? 12 : 10;
            sr.transform.localScale = Vector3.one * bs * 1.01f;
            if (pop) pops.Add((sr.transform, 0));
        }

        // ------------------------------------------------------------ arayüz

        void BuildUi()
        {
            bar = UI.Node(hud.root, "BlockBar").Fill(0, 0, 1, 0, 0, 0, 0, -250);
            var bgImg = UI.Img(bar, Art.Gradient("barbg", new Color(0.04f, 0.09f, 0.32f, 0.92f), new Color(0.04f, 0.09f, 0.32f, 0.75f)), Color.white, "bg");
            bgImg.type = Image.Type.Simple;
            bgImg.rectTransform.Fill(0, 0, 1, 1);
            bgImg.raycastTarget = true;

            // Koy / Sil
            var tool = UI.Btn(bar, Art.Ui("Green", "button_square_depth_gradient"), null, 0, Color.white, ToggleTool);
            tool.GetComponent<RectTransform>().At(0, .5f, 0, .5f, 24, 4, 170, 190);
            toolImg = tool.GetComponent<Image>();
            toolLabel = UI.Txt(tool.transform, "KOY", 40, UI.Ink);
            toolLabel.rectTransform.Fill(0, 0, 1, 1, 0, 20, 0, 0);

            // blok listesi (yatay kaydırma)
            var scroll = UI.Node(bar, "scroll").Fill(0, 0, 1, 1, 210, 16, 10, 16);
            var sr = scroll.gameObject.AddComponent<ScrollRect>();
            sr.vertical = false;
            var vp = UI.Node(scroll, "vp").Fill(0, 0, 1, 1);
            vp.gameObject.AddComponent<RectMask2D>();
            vp.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0);
            var content = UI.Node(vp, "content");
            content.anchorMin = new Vector2(0, 0); content.anchorMax = new Vector2(0, 1); content.pivot = new Vector2(0, .5f);
            content.sizeDelta = Vector2.zero;
            var hl = content.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 14; hl.padding = new RectOffset(6, 20, 8, 8);
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandHeight = true; hl.childForceExpandWidth = false;
            content.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.viewport = vp; sr.content = content;

            for (int id = 1; id < TownSim.Blocks.Length; id++)
            {
                var b = TownSim.Blocks[id];
                int bid = id;
                var slot = UI.Btn(content, Art.RoundRect("slot", 128, 128, 30, Art.Hex("#24418F"), Art.Hex("#16306F"), Art.Hex("#081650"), 5), null, 0, Color.white, () => Select(bid), false);
                UI.Size(slot, 200, 150);
                var icon = UI.Img(slot.transform, Art.Tile(b.sprite), Color.white);
                icon.rectTransform.Fill(0, 0, 1, 1, 26, 70, 26, 14);
                if (sim.Unlocked(id))
                {
                    var price = UI.Txt(slot.transform, b.cost + " altın", 28, UI.Sun);
                    price.rectTransform.Fill(0, 0, 1, 0, 0, 10, 0, -60);
                }
                else
                {
                    icon.color = new Color(0.2f, 0.25f, 0.4f, 0.8f);
                    var si = UI.Img(slot.transform, Art.Ui("Yellow", "star"), Color.white);
                    si.rectTransform.At(.5f, 0, 1, 0, -6, 18, 40, 40);
                    var need = UI.Txt(slot.transform, b.stars.ToString(), 32, UI.Sun, TextAnchor.MiddleLeft);
                    need.rectTransform.At(.5f, 0, 0, 0, 0, 18, 70, 40);
                }
                slots.Add((slot.GetComponent<Image>(), id));
            }

            // görevler butonu
            questBtn = UI.Btn(hud.root, Art.Ui("Yellow", "button_rectangle_depth_gradient"), "Görevler", 38, UI.Ink, ShowQuests);
            questBtn.GetComponent<RectTransform>().At(1, 1, 1, 1, -30, -300, 250, 96);
            var badge = UI.Img(questBtn.transform, Art.RoundRect("badge", 64, 64, 32, UI.Red, Art.Hex("#C8302A"), Color.white, 4), Color.white, "badge");
            badge.rectTransform.At(0, 1, .5f, .5f, 10, -8, 60, 60);
            questBadge = UI.Txt(badge.transform, "0", 32, Color.white);
            questBadge.rectTransform.Fill(0, 0, 1, 1, 0, 2, 0, 0);

            toast = UI.Stroke(UI.Txt(hud.root, "", 46, Color.white), new Color(0, 0, 0, .5f), 3);
            toast.rectTransform.Fill(0, 1, 1, 1, 40, -420, 40, 330);
        }

        void Select(int id)
        {
            if (!sim.Unlocked(id)) { Toast(TownSim.B(id).stars + " yıldızla açılır. Oyunlarda yıldız topla!"); Sfx.Play("bump", 0.5f); return; }
            selected = id;
            erase = false;
            Apply();
        }

        void ToggleTool() { erase = !erase; Apply(); }

        void Apply()
        {
            toolLabel.text = erase ? "SİL" : "KOY";
            toolImg.sprite = Art.Ui(erase ? "Red" : "Green", "button_square_depth_gradient");
            foreach (var (bg, id) in slots)
                bg.color = !erase && id == selected ? Art.Hex("#FFE27A") : Color.white;
            hud.SetCounter("Altın " + sim.coins, sim.claimed.Count / (float)TownSim.Quests.Length);
            int c = sim.Claimable;
            questBadge.text = c.ToString();
            questBadge.transform.parent.gameObject.SetActive(c > 0);
            Save.Coins = sim.coins;
            PlayerPrefs.SetString("town", sim.Serialize());
            PlayerPrefs.Save();
        }

        void Toast(string s) { toast.text = s; toastT = 2.2f; }

        void ShowQuests()
        {
            if (questPanel) Destroy(questPanel.gameObject);
            questPanel = UI.Node(App.I.Canvas.transform, "Quests").Fill(0, 0, 1, 1);
            var dim = UI.Img(questPanel, null, new Color(0.02f, 0.06f, 0.2f, 0.7f), "dim");
            dim.rectTransform.Fill(0, 0, 1, 1);
            dim.raycastTarget = true;
            var panel = UI.Panel(questPanel, "panel", Art.Hex("#4A8BFF"), Art.Hex("#234DD3"), Art.Hex("#0B1D63"), 22);
            var host = (RectTransform)panel.transform.parent;
            host.At(.5f, .5f, .5f, .5f, 0, 0, 960, 1500);
            host.gameObject.AddComponent<Pop>();
            var title = UI.Stroke(UI.Txt(panel.transform, "Görevler", 80, UI.Sun), Art.Hex("#0B1D63"), 4);
            title.rectTransform.Fill(0, 1, 1, 1, 0, -130, 0, 30);
            var sub = UI.Txt(panel.transform, "Her görev altın ve kasabana yeni bir sakin getirir.", 34, UI.Soft, TextAnchor.MiddleCenter, false);
            sub.rectTransform.Fill(0, 1, 1, 1, 40, -190, 40, 130);

            var list = UI.Node(panel.transform, "list").Fill(0, 0, 1, 1, 40, 170, 40, 210);
            var vl = list.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 12;
            vl.childControlWidth = vl.childControlHeight = true;
            vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            foreach (var q in TownSim.Quests)
            {
                var quest = q;
                bool done = sim.Done(q), got = sim.claimed.Contains(q.id);
                var row = UI.Img(list, Art.RoundRect("qrow", 160, 100, 30, Art.Hex("#1B3FB8"), Art.Hex("#16359E"), Color.clear, 0), got ? new Color(1, 1, 1, .5f) : Color.white, "row");
                UI.Size(row, 104);
                var tt = UI.Txt(row.transform, q.title, 36, Color.white, TextAnchor.UpperLeft, false);
                tt.rectTransform.Fill(0, 0, 1, 1, 24, 40, 260, 12);
                var pbg = UI.Img(row.transform, Art.RoundRect("pbar", 64, 32, 16, Color.white, Color.white, Color.clear, 0), new Color(1, 1, 1, .15f), "pbg");
                pbg.rectTransform.Fill(0, 0, 1, 0, 24, 16, 260, -38);
                var pf = UI.Img(pbg.transform, Art.RoundRect("pbarfill", 64, 32, 12, Color.white, Color.white, Color.clear, 0), UI.Sun, "pf");
                pf.rectTransform.Fill(0, 0, sim.Progress(q) / (float)q.goal, 1, 3, 3, 3, 3);
                var pt = UI.Txt(pbg.transform, sim.Progress(q) + " / " + q.goal, 22, UI.Ink);
                pt.rectTransform.Fill(0, 0, 1, 1);

                if (got)
                {
                    var t2 = UI.Txt(row.transform, "Alındı", 34, UI.Soft);
                    t2.rectTransform.At(1, .5f, 1, .5f, -24, 0, 210, 80);
                }
                else
                {
                    var b = UI.Btn(row.transform, Art.Ui(done ? "Yellow" : "Grey", "button_rectangle_depth_gradient"), "+" + q.reward, 38, UI.Ink, () =>
                    {
                        if (!sim.Claim(quest)) { Toast("Önce görevi tamamla"); return; }
                        Sfx.Play("magic");
                        Confetti.Burst(App.I.Canvas.transform, 90);
                        AddResident(sim.Residents - 1);
                        Apply();
                        ShowQuests();
                    });
                    b.GetComponent<RectTransform>().At(1, .5f, 1, .5f, -20, 4, 220, 84);
                    if (done) b.gameObject.AddComponent<Breathe>();
                }
            }

            var close = UI.Btn(panel.transform, Art.Ui("Green", "button_rectangle_depth_gradient"), "Tamam", 48, UI.Ink, () => Destroy(questPanel.gameObject));
            close.GetComponent<RectTransform>().At(.5f, 0, .5f, 0, 0, 50, 420, 110);
        }

        // ------------------------------------------------------------ sakinler

        void AddResident(int index)
        {
            string skin = ResidentSkins[index % ResidentSkins.Length];
            var sr = RoadKit.Sr(world, "resident", Art.Char("character_" + skin + "_walk_a"), 20);
            sr.transform.localScale = Vector3.one * bs * 0.9f;
            float x = 4 + (index * 9.7f) % (TownSim.W - 8);
            residents.Add((sr, x, index % 2 == 0 ? 1 : -1, skin));
        }

        int SurfaceY(int x)
        {
            for (int y = TownSim.H - 1; y >= 0; y--)
            {
                var b = TownSim.B(sim.At(x, y));
                if (b != null && !b.plant && b.id != 8 && b.id != 9) return y + 1;
            }
            return TownSim.GroundTop;
        }

        // ------------------------------------------------------------ döngü

        void Update()
        {
            if (sim == null) return;
            t += Time.deltaTime;
            HandlePointer();

            for (int i = pops.Count - 1; i >= 0; i--)
            {
                var (tr, pt) = pops[i];
                if (!tr) { pops.RemoveAt(i); continue; }
                pt += Time.deltaTime * 5f;
                float s = pt >= 1 ? 1 : 0.6f + 0.4f * Mathf.Sin(pt * Mathf.PI * 0.5f) + Mathf.Sin(pt * Mathf.PI) * 0.15f;
                tr.localScale = Vector3.one * bs * 1.01f * s;
                if (pt >= 1) pops.RemoveAt(i); else pops[i] = (tr, pt);
            }

            for (int i = 0; i < residents.Count; i++)
            {
                var (sr, x, dir, skin) = residents[i];
                int cx = Mathf.Clamp(Mathf.FloorToInt(x), 0, TownSim.W - 1);
                int nx = Mathf.Clamp(Mathf.FloorToInt(x + dir * 0.6f), 0, TownSim.W - 1);
                if (Mathf.Abs(SurfaceY(nx) - SurfaceY(cx)) > 1 || x < 1 || x > TownSim.W - 1) dir = -dir;
                x += dir * Time.deltaTime * 1.3f;
                float y = Mathf.Lerp(sr.transform.localPosition.y / bs - 0.45f, SurfaceY(cx), Time.deltaTime * 8f);
                sr.transform.localPosition = new Vector3(x * bs, (y + 0.45f) * bs, 0);
                sr.flipX = dir < 0;
                sr.sprite = Art.Char("character_" + skin + (Mathf.Sin(t * 10 + i) > 0 ? "_walk_a" : "_walk_b"));
                residents[i] = (sr, x, dir, skin);
            }

            if (toastT > 0)
            {
                toastT -= Time.deltaTime;
                var c = toast.color; c.a = Mathf.Clamp01(toastT * 2); toast.color = c;
            }
        }

        void HandlePointer()
        {
            if (questPanel) return;
            if (Input.GetMouseButtonDown(0) && !App.I.PointerOverUI())
            {
                pointerDown = true; panning = false;
                downPos = Input.mousePosition;
                downPan = panX;
            }
            if (!pointerDown) return;
            if (Input.GetMouseButton(0))
            {
                float dx = Input.mousePosition.x - downPos.x;
                if (!panning && Mathf.Abs(dx) > Screen.width * 0.02f) panning = true;
                if (panning)
                {
                    float worldPerPx = App.I.Cam.orthographicSize * 2 / Screen.height;
                    panX = Mathf.Clamp(downPan + dx * worldPerPx, minPan, maxPan);
                    Layout();
                }
            }
            if (Input.GetMouseButtonUp(0))
            {
                pointerDown = false;
                if (!panning) Tap(App.I.Cam.ScreenToWorldPoint(downPos));
            }
        }

        void Tap(Vector3 w)
        {
            int x = Mathf.FloorToInt((w.x - baseOrg.x - panX) / bs), y = Mathf.FloorToInt((w.y - baseOrg.y) / bs);
            if (erase)
            {
                int refund = sim.Erase(x, y);
                if (refund < 0) { Sfx.Play("bump", 0.4f, 0.8f); return; }
                Refresh(x, y, false); Refresh(x, y + 1, false);
                App.I.Fx.Burst(CellPos(x, y), Art.Hex("#C9B08A"), 10, bs * 4, bs * 0.25f, -bs * 20, 0.5f);
                Sfx.Play("disappear", 0.5f, 1.3f);
            }
            else
            {
                var why = sim.WhyNot(x, y, selected);
                if (why != null)
                {
                    if (why != "Dolu") Toast(why);
                    Sfx.Play("bump", 0.4f, 0.8f);
                    return;
                }
                sim.Place(x, y, selected);
                Refresh(x, y, true);
                App.I.Fx.Burst(CellPos(x, y) - new Vector3(0, bs * 0.4f, 0), Color.white, 6, bs * 3, bs * 0.25f, -bs * 10, 0.4f);
                Sfx.Play("select", 0.5f, Random.Range(0.9f, 1.2f));
            }
            int before = int.Parse(questBadge.text);
            Apply();
            if (sim.Claimable > before) { Toast("Görev tamam! Ödülünü almayı unutma."); Sfx.Play("gem", 0.7f); questBtn.gameObject.AddComponent<Pop>(); }
        }
    }
}
