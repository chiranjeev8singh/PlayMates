using System;
using System.Collections;
using TMPro;
using UnityEngine;

namespace PlayMates
{
    /// <summary>
    /// Shown before a game: the game's colour panel with its title, rules and icon, then
    /// who's playing, a difficulty picker (Easy / Normal / Hard) and a big PLAY button.
    /// </summary>
    public class GameIntro : MonoBehaviour
    {
        public event Action Back;
        public event Action<int> Play;
        public int Difficulty { get; private set; } = 1;
        public GameInfo Info { get; private set; }
        public Pressable PlayButton { get; private set; }

        static readonly string[] Levels = { "EASY", "NORMAL", "HARD" };
        static readonly Icons.Mood[] Moods = { Icons.Mood.Happy, Icons.Mood.Cool, Icons.Mood.Fierce };
        static Color LevelColor(int k) => k switch { 0 => Palette.Hex(0x3DBE7A), 1 => Palette.Hex(0xF5A623), _ => Palette.Hex(0xF25F5C) };

        readonly Pressable[] chips = new Pressable[3];
        readonly TextMeshProUGUI[] chipLabels = new TextMeshProUGUI[3];
        TextMeshProUGUI levelName;
        ShapeGraphic bigFace;

        public static GameIntro Create(RectTransform parent, GameInfo info, int players)
        {
            var rt = UI.Rect("Intro", parent).Stretch();
            var intro = rt.gameObject.AddComponent<GameIntro>();
            intro.Info = info;
            intro.Difficulty = Mathf.Clamp(PlayerPrefs.GetInt($"pm.diff.{info.Id}", 1), 0, 2);
            intro.Build(rt, players);
            return intro;
        }

        /// <summary>Big soft tone-on-tone circles: the house background texture.</summary>
        public static void PaintBubbles(Painter p, Rect r, Color c)
        {
            float w = r.width;
            p.Circle(new Vector2(r.xMin + w * 0.05f, r.yMax - w * 0.1f), w * 0.32f, c);
            p.Circle(new Vector2(r.xMax - w * 0.02f, r.yMin + r.height * 0.42f), w * 0.22f, c);
            p.Circle(new Vector2(r.xMin + w * 0.22f, r.yMin + w * 0.3f), w * 0.12f, c);
            p.Circle(new Vector2(r.xMax - w * 0.25f, r.yMax - w * 0.04f), w * 0.08f, c);
        }

        void Build(RectTransform root, int players)
        {
            var col = Info.Color;
            UI.Box(root, Palette.Paper, 0, "Background");

            // ── Top: the game's colour panel ─────────────────────────────────────────
            var top = UI.Rect("Top", root);
            top.anchorMin = new Vector2(0, 0.48f);
            top.anchorMax = Vector2.one;
            top.offsetMin = top.offsetMax = Vector2.zero;
            UI.Shape(top, (p, r) =>
            {
                // Square top, rounded bottom corners that overlap the light area.
                float rad = 56f;
                p.RoundedRect(new Rect(r.x, r.y, r.width, r.height + rad), rad, col);
                PaintBubbles(p, r, Palette.Darken(col, 0.1f));
            }, "Panel");

            // Content lives in one full-screen safe rect (SafeArea anchors are screen fractions).
            var safe = UI.Rect("Safe", root).Stretch();
            safe.gameObject.AddComponent<SafeArea>();
            var safeTop = UI.Rect("TopContent", safe).Anchor(new Vector2(0, 0.48f), Vector2.one);

            var backRT = UI.Rect("Back", safeTop);
            backRT.anchorMin = backRT.anchorMax = new Vector2(0, 1);
            backRT.pivot = new Vector2(0, 1);
            backRT.sizeDelta = new Vector2(84, 84);
            backRT.anchoredPosition = new Vector2(20, -16);
            var back = UI.Button(backRT, null, Palette.Cream, 0, 42, 6, "Button");
            UI.Shape(back.Content, (p, r) => Icons.Back(p, r, col), "Chevron");
            back.Clicked += () => Back?.Invoke();

            var title = UI.Text(safeTop, Info.Title.ToUpperInvariant(), 62, Palette.Cream, TextLook.Outline, "Title");
            title.rectTransform.anchorMin = new Vector2(0, 1);
            title.rectTransform.anchorMax = new Vector2(1, 1);
            title.rectTransform.pivot = new Vector2(0.5f, 1);
            title.rectTransform.sizeDelta = new Vector2(-220, 84);
            title.rectTransform.anchoredPosition = new Vector2(0, -16);
            title.enableAutoSizing = true;
            title.fontSizeMin = 36;
            title.fontSizeMax = 62;

            var rules = UI.Text(safeTop, Info.Rules ?? Info.Subtitle, 32, Palette.Cream, TextLook.Outline, "Rules");
            rules.textWrappingMode = TextWrappingModes.Normal;
            rules.alignment = TextAlignmentOptions.Top;
            rules.rectTransform.anchorMin = new Vector2(0, 1);
            rules.rectTransform.anchorMax = new Vector2(1, 1);
            rules.rectTransform.pivot = new Vector2(0.5f, 1);
            rules.rectTransform.sizeDelta = new Vector2(-70, 130);
            rules.rectTransform.anchoredPosition = new Vector2(0, -118);
            rules.enableAutoSizing = true;
            rules.fontSizeMin = 24;
            rules.fontSizeMax = 32;

            var icon = UI.Rect("Icon", safeTop);
            icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 0.36f);
            icon.sizeDelta = new Vector2(380, 330);
            icon.anchoredPosition = Vector2.zero;
            UI.Shape(icon, Info.PaintIcon, "IconShape");
            Bob.On(icon, 8f, 2f, 0f, 3f);

            // ── Bottom: who's playing, difficulty, PLAY ──────────────────────────────
            var safeBottom = UI.Rect("BottomContent", safe).Anchor(Vector2.zero, new Vector2(1, 0.48f));

            var who = UI.Rect("Players", safeBottom);
            who.anchorMin = who.anchorMax = new Vector2(0.5f, 1);
            who.pivot = new Vector2(0.5f, 1);
            who.sizeDelta = new Vector2(600, 64);
            who.anchoredPosition = new Vector2(0, -26);
            UI.Shape(who, (p, r) =>
            {
                float s = 54f, gap = 10f, total = players * s + (players - 1) * gap;
                float x = r.center.x - total / 2;
                for (int k = 0; k < players; k++, x += s + gap)
                    Icons.Face(p, new Rect(x, r.center.y - s / 2, s, s), PlayerStyle.Color(k));
            }, "Faces");

            float y = -104;
            if (Info.HasDifficulty)
            {
                bigFace = UI.Shape(safeBottom, (p, r) => Icons.Face(p, r, LevelColor(Difficulty), Moods[Difficulty]), "LevelFace");
                var fRT = bigFace.rectTransform;
                fRT.anchorMin = fRT.anchorMax = new Vector2(0.5f, 1);
                fRT.pivot = new Vector2(0.5f, 1);
                fRT.sizeDelta = new Vector2(130, 130);
                fRT.anchoredPosition = new Vector2(0, y);

                levelName = UI.Text(safeBottom, "", 58, LevelColor(Difficulty), TextLook.Plain, "LevelName");
                var lRT = levelName.rectTransform;
                lRT.anchorMin = new Vector2(0, 1);
                lRT.anchorMax = new Vector2(1, 1);
                lRT.pivot = new Vector2(0.5f, 1);
                lRT.sizeDelta = new Vector2(0, 70);
                lRT.anchoredPosition = new Vector2(0, y - 136);

                var row = UI.Rect("Chips", safeBottom);
                row.anchorMin = row.anchorMax = new Vector2(0.5f, 1);
                row.pivot = new Vector2(0.5f, 1);
                row.sizeDelta = new Vector2(560, 78);
                row.anchoredPosition = new Vector2(0, y - 214);
                for (int k = 0; k < 3; k++)
                {
                    int level = k;
                    var cell = UI.Rect($"Chip{k}", row).Anchor(new Vector2(k / 3f, 0), new Vector2((k + 1) / 3f, 1), 7);
                    chips[k] = UI.Button(cell, null, Palette.Cream, 0, 39, 6, "Button");
                    chipLabels[k] = UI.Text(chips[k].Content, Levels[k], 30, Palette.Muted, TextLook.Plain, "Label");
                    chips[k].Clicked += () => SetDifficulty(level);
                }
                SetDifficulty(Difficulty, silent: true);
            }
            else
            {
                var line = UI.Text(safeBottom, players == 1 ? "Solo run - beat your best!" : $"{players} players - get ready!", 40, Palette.Ink, TextLook.Plain, "Ready");
                var lRT = line.rectTransform;
                lRT.anchorMin = new Vector2(0, 1);
                lRT.anchorMax = new Vector2(1, 1);
                lRT.pivot = new Vector2(0.5f, 1);
                lRT.sizeDelta = new Vector2(0, 70);
                lRT.anchoredPosition = new Vector2(0, y - 40);
            }

            var playRT = UI.Rect("Play", safeBottom);
            playRT.anchorMin = playRT.anchorMax = new Vector2(0.5f, 0);
            playRT.pivot = new Vector2(0.5f, 0);
            playRT.sizeDelta = new Vector2(400, 124);
            playRT.anchoredPosition = new Vector2(0, 46);
            PlayButton = UI.Button(playRT, "PLAY", Palette.Hex(0x3DBE7A), 60, 62, 12, "Button");
            PlayButton.Clicked += () =>
            {
                PlayerPrefs.SetInt($"pm.diff.{Info.Id}", Difficulty);
                Play?.Invoke(Difficulty);
            };
            StartCoroutine(Breathe(playRT));
        }

        /// <summary>A slow "press me" pulse on the PLAY button.</summary>
        IEnumerator Breathe(RectTransform rt)
        {
            yield return new WaitForSecondsRealtime(0.8f);
            while (rt != null)
            {
                Spring.Pop(rt, 1.6f);
                yield return new WaitForSecondsRealtime(1.6f);
            }
        }

        /// <summary>Choose Easy (0), Normal (1) or Hard (2). Public for tests.</summary>
        public void SetDifficulty(int level, bool silent = false)
        {
            Difficulty = Mathf.Clamp(level, 0, 2);
            if (!Info.HasDifficulty) return;
            for (int k = 0; k < 3; k++)
            {
                bool on = k == Difficulty;
                chips[k].Box.SetFill(on ? LevelColor(k) : Palette.Cream);
                chipLabels[k].color = on ? Palette.Cream : Palette.Muted;
            }
            levelName.text = Levels[Difficulty];
            levelName.color = LevelColor(Difficulty);
            bigFace.Redraw();
            if (!silent)
            {
                Spring.Pop(bigFace.transform, 5f);
                Spring.Pop(chips[Difficulty].transform, 4f);
            }
        }
    }
}
