using UnityEngine;
using UnityEngine.UI;

namespace RO
{
    /// Bölüm seçimi penceresi: 30 bölüm, her 10'u kendi dünyasının başlığıyla (Çayır, Çöl, Mantar Diyarı).
    /// Henüz açılmamış dünyalar soluk görünür; bitmiş bölümlerin altında yıldızlar durur.
    public static class LevelSelect
    {
        public static void Show(Transform canvas, GameDef d)
        {
            var m = Modal.Build(canvas, "Levels", d.title, 1700);
            int done = Save.Progress(d.id);
            for (int w = 0; w * 10 < d.levels; w++)
            {
                var th = Theme.Get(w * 10);
                bool open = w * 10 <= done;
                var head = UI.Txt(m.rows, (w * 10 + 1) + "–" + Mathf.Min(d.levels, w * 10 + 10) + "  ·  " + (d.id == "war" ? (w == 0 ? "İlk savaşlar" : "Büyük savaşlar") : th.name), 40, open ? UI.Sun : new Color(1, 1, 1, .45f), TextAnchor.LowerLeft);
                UI.Size(head, 64);

                var grid = UI.Node(m.rows, "World" + w);
                UI.Size(grid, 2 * 150 + 16);
                var gl = grid.gameObject.AddComponent<GridLayoutGroup>();
                gl.cellSize = new Vector2(140, 150);
                gl.spacing = new Vector2(18, 16);
                gl.childAlignment = TextAnchor.UpperCenter;
                gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                gl.constraintCount = 5;
                for (int i = w * 10; i < Mathf.Min(d.levels, w * 10 + 10); i++)
                {
                    int lv = i;
                    bool isDone = i < done, locked = i > done;
                    var b = UI.Btn(grid, Art.Ui(locked ? "Grey" : isDone ? "Green" : "Yellow", "button_round_depth_gradient"), locked ? "" : (i + 1).ToString(), 54,
                        UI.Ink, () => { m.Close(); App.I.StartGame(d, lv); });
                    b.interactable = !locked;
                    b.GetComponent<Image>().preserveAspect = true;
                    if (locked)
                    {
                        var lk = UI.Img(b.transform, Art.Tile("lock_yellow"), new Color(1, 1, 1, .8f), "lock");
                        lk.rectTransform.Fill(0, 0, 1, 1, 40, 52, 40, 30);
                        lk.preserveAspect = true;
                    }
                    else b.transform.GetChild(0).GetComponent<RectTransform>().Fill(0, 0, 1, 1, 6, 34, 6, 0);
                    if (!locked && !isDone) b.gameObject.AddComponent<Breathe>();
                    if (isDone)
                    {
                        int s = Save.Stars(d.id, i);
                        for (int k = 0; k < 3; k++)
                        {
                            var si = UI.Img(b.transform, Art.Ui("Yellow", k < s ? "star" : "star_outline"), k < s ? Color.white : new Color(0.1f, 0.25f, 0.1f, 0.5f), "s");
                            si.rectTransform.At(.5f, 0, .5f, 0, (k - 1) * 34, 26, 34, 34);
                        }
                    }
                }
            }
            m.Fit();
        }
    }
}
