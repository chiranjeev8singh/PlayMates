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

        LevelSlider slider;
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

            float y = -40;
            if (Info.HasDifficulty)
            {
                // The face sits on a white disc so every level colour reads on the light background.
                bigFace = UI.Shape(safeBottom, (p, r) =>
                {
                    p.Circle(r.center, r.width * 0.5f, Palette.Cream);
                    Icons.Face(p, new Rect(r.x + r.width * 0.1f, r.y + r.height * 0.1f, r.width * 0.8f, r.height * 0.8f), LevelColor(Difficulty), Moods[Difficulty]);
                }, "LevelFace");
                var fRT = bigFace.rectTransform;
                fRT.anchorMin = fRT.anchorMax = new Vector2(0.5f, 1);
                fRT.pivot = new Vector2(0.5f, 1);
                fRT.sizeDelta = new Vector2(170, 170);
                fRT.anchoredPosition = new Vector2(0, y);

                levelName = UI.Text(safeBottom, "", 72, LevelColor(Difficulty), TextLook.Plain, "LevelName");
                var lRT = levelName.rectTransform;
                lRT.anchorMin = new Vector2(0, 1);
                lRT.anchorMax = new Vector2(1, 1);
                lRT.pivot = new Vector2(0.5f, 1);
                lRT.sizeDelta = new Vector2(0, 86);
                lRT.anchoredPosition = new Vector2(0, y - 180);

                var sRT = UI.Rect("Slider", safeBottom);
                sRT.anchorMin = sRT.anchorMax = new Vector2(0.5f, 1);
                sRT.pivot = new Vector2(0.5f, 1);
                sRT.sizeDelta = new Vector2(420, 84);
                sRT.anchoredPosition = new Vector2(0, y - 276);
                slider = sRT.gameObject.AddComponent<LevelSlider>();
                slider.Build(Difficulty, LevelColor);
                slider.Changed += level => SetDifficulty(level);

                var hint = UI.Text(safeBottom, "Slide to pick how hard", 30, Palette.Muted, TextLook.Plain, "Hint");
                var hRT = hint.rectTransform;
                hRT.anchorMin = new Vector2(0, 1);
                hRT.anchorMax = new Vector2(1, 1);
                hRT.pivot = new Vector2(0.5f, 1);
                hRT.sizeDelta = new Vector2(0, 44);
                hRT.anchoredPosition = new Vector2(0, y - 372);
                SetDifficulty(Difficulty, silent: true);
            }
            else
            {
                var line = UI.Text(safeBottom, players == 1 ? "Solo run!\nBeat your best." : $"{players} players.\nGet ready!", 64, Palette.Ink, TextLook.Plain, "Ready");
                line.textWrappingMode = TextWrappingModes.Normal;
                var lRT = line.rectTransform;
                lRT.anchorMin = new Vector2(0, 1);
                lRT.anchorMax = new Vector2(1, 1);
                lRT.pivot = new Vector2(0.5f, 1);
                lRT.sizeDelta = new Vector2(-60, 200);
                lRT.anchoredPosition = new Vector2(0, y - 60);
            }

            var playRT = UI.Rect("Play", safeBottom);
            playRT.anchorMin = playRT.anchorMax = new Vector2(0.5f, 0);
            playRT.pivot = new Vector2(0.5f, 0);
            playRT.sizeDelta = new Vector2(360, 124);
            playRT.anchoredPosition = new Vector2(-20, 46);
            PlayButton = UI.Button(playRT, "PLAY", Palette.Hex(0x3DBE7A), 64, 62, 10, "Button");
            PlayButton.Clicked += () =>
            {
                PlayerPrefs.SetInt($"pm.diff.{Info.Id}", Difficulty);
                Play?.Invoke(Difficulty);
            };
            StartCoroutine(Breathe(playRT));

            // "?" help bubble beside PLAY.
            var helpRT = UI.Rect("Help", safeBottom);
            helpRT.anchorMin = helpRT.anchorMax = new Vector2(0.5f, 0);
            helpRT.pivot = new Vector2(0, 0);
            helpRT.sizeDelta = new Vector2(100, 104);
            helpRT.anchoredPosition = new Vector2(180, 56);
            var help = UI.Button(helpRT, "?", Palette.Ink, 64, 50, 6, "Button");
            help.Clicked += () => ShowHelp(root);
        }

        /// <summary>How-to-play card over a dimmed screen. Tap anywhere to close.</summary>
        public void ShowHelp(RectTransform root)
        {
            var over = UI.Rect("HelpOverlay", root).Stretch();
            var dim = UI.Box(over, Palette.A(Palette.Ink, 0.6f), 0, "Dim");
            dim.raycastTarget = true;
            var cardRT = UI.Rect("Card", over);
            cardRT.anchorMin = cardRT.anchorMax = new Vector2(0.5f, 0.5f);
            cardRT.sizeDelta = new Vector2(600, 560);
            UI.Chunky(cardRT, Palette.Cream, 48, 0, "Box");
            var t = UI.Text(cardRT, "HOW TO PLAY", 56, Info.Color, TextLook.Plain, "Title");
            t.rectTransform.anchorMin = new Vector2(0, 1);
            t.rectTransform.anchorMax = new Vector2(1, 1);
            t.rectTransform.pivot = new Vector2(0.5f, 1);
            t.rectTransform.sizeDelta = new Vector2(0, 80);
            t.rectTransform.anchoredPosition = new Vector2(0, -34);
            var body = UI.Text(cardRT, (Info.Rules ?? Info.Subtitle) + "\n\nEach player plays on their own side of the screen. Hold the phone flat between you!", 34, Palette.Ink, TextLook.Plain, "Body");
            body.textWrappingMode = TextWrappingModes.Normal;
            body.alignment = TextAlignmentOptions.Top;
            body.rectTransform.Stretch(44, 90, 44, 130);
            var close = UI.Text(cardRT, "Tap anywhere to close", 28, Palette.Muted, TextLook.Plain, "Close");
            close.rectTransform.anchorMin = Vector2.zero;
            close.rectTransform.anchorMax = new Vector2(1, 0);
            close.rectTransform.pivot = new Vector2(0.5f, 0);
            close.rectTransform.sizeDelta = new Vector2(0, 60);
            close.rectTransform.anchoredPosition = new Vector2(0, 26);
            var closer = over.gameObject.AddComponent<Pressable>();
            closer.Silent = true;
            closer.Clicked += () => Destroy(over.gameObject);
            cardRT.localScale = Vector3.one * 0.6f;
            StartCoroutine(Ease.Tween(0.3f, k => { if (cardRT) cardRT.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1f, k); }, Ease.OutBack));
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
            slider?.SetLevel(Difficulty, animate: !silent);
            levelName.text = Levels[Difficulty];
            levelName.color = LevelColor(Difficulty);
            bigFace.Redraw();
            if (!silent)
            {
                Spring.Pop(bigFace.transform, 5f);
            }
        }
    }

    /// <summary>
    /// A chunky three-stop slider: a grey track with a white knob holding a coloured dot.
    /// Tap or drag anywhere on it; the knob snaps to Easy, Normal or Hard.
    /// </summary>
    public class LevelSlider : MonoBehaviour, UnityEngine.EventSystems.IPointerDownHandler, UnityEngine.EventSystems.IDragHandler
    {
        public event Action<int> Changed;
        public int Level { get; private set; }
        Func<int, Color> colorOf;
        RectTransform knob;
        ShapeGraphic knobG, fill;
        float knobX, targetX;

        public void Build(int level, Func<int, Color> color)
        {
            colorOf = color;
            var rt = (RectTransform)transform;
            var hit = UI.Box(rt, new Color(0, 0, 0, 0), 0, "Hit");
            hit.raycastTarget = true;
            fill = UI.Shape(rt, (p, r) =>
            {
                float h = r.height * 0.62f;
                var track = new Rect(r.x, r.center.y - h / 2, r.width, h);
                p.RoundedRect(track, h / 2, Palette.Hex(0xB9C2D6));
                // Filled part of the track up to the knob, in the level colour.
                float w = Mathf.Max(h, knobX + r.width / 2 + h / 2);
                p.RoundedRect(new Rect(r.x, track.y, Mathf.Min(w, r.width), h), h / 2, Palette.A(colorOf(Level), 0.35f));
            }, "Track");
            knob = UI.Rect("Knob", rt);
            knob.anchorMin = knob.anchorMax = new Vector2(0.5f, 0.5f);
            knob.sizeDelta = new Vector2(96, 96);
            knobG = UI.Shape(knob, (p, r) =>
            {
                p.Circle(r.center + new Vector2(0, -4), r.width * 0.5f, Palette.A(Palette.Ink, 0.15f));
                p.Circle(r.center, r.width * 0.5f, Palette.Cream);
                p.Circle(r.center, r.width * 0.27f, colorOf(Level));
            }, "Face");
            SetLevel(level, false);
        }

        float XFor(int level) => (level - 1) * (((RectTransform)transform).rect.width / 2f - 42f);

        public void SetLevel(int level, bool animate)
        {
            Level = Mathf.Clamp(level, 0, 2);
            targetX = XFor(Level);
            if (!animate) knobX = targetX;
            knobG.Redraw();
            fill.Redraw();
            if (animate) Spring.Pop(knob, 4f);
        }

        void Update()
        {
            targetX = XFor(Level);
            knobX = Mathf.Lerp(knobX, targetX, 1 - Mathf.Exp(-18f * Time.unscaledDeltaTime));
            knob.anchoredPosition = new Vector2(knobX, 0);
            fill.Redraw();
        }

        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData e) => Pick(e);
        public void OnDrag(UnityEngine.EventSystems.PointerEventData e) => Pick(e);

        void Pick(UnityEngine.EventSystems.PointerEventData e)
        {
            var rt = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var local)) return;
            float half = rt.rect.width / 2f - 42f;
            int level = Mathf.Clamp(Mathf.RoundToInt(local.x / half) + 1, 0, 2);
            if (level == Level) return;
            Sfx.Play(Sfx.Id.Tick, 0.8f, 1f + 0.15f * level, 0);
            Haptics.Play(Haptics.Kind.Light);
            Changed?.Invoke(level);
        }
    }
}
