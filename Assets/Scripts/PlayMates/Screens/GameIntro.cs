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
        /// <summary>PLAY ON SEPARATE PHONES (Whack-a-Mole only): host or join a Wi-Fi game.</summary>
        public event Action Wifi;
        public int Difficulty { get; private set; } = 1;
        public GameInfo Info { get; private set; }
        public Pressable PlayButton { get; private set; }
        /// <summary>The Wi-Fi button under PLAY (null for games without Wi-Fi play).</summary>
        public Pressable WifiButton { get; private set; }

        internal static readonly string[] Levels = { "EASY", "NORMAL", "HARD" };
        static readonly Icons.Mood[] Moods = { Icons.Mood.Happy, Icons.Mood.Cool, Icons.Mood.Fierce };
        internal static Color LevelColor(int k) => k switch { 0 => Palette.Hex(0x3DBE7A), 1 => Palette.Hex(0xF5A623), _ => Palette.Hex(0xF25F5C) };

        /// <summary>Where the colour header ends (fraction of the height from the bottom): it takes the top 44%.</summary>
        const float Split = 0.56f;
        static readonly int[] BestOfs = { 1, 3, 5 };

        LevelSlider slider;
        TextMeshProUGUI bestOfLabel;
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

        int players;

        void Build(RectTransform root, int players)
        {
            this.players = players;
            var col = Info.Color;
            // Whack-a-Mole also plays across phones: its lower half makes room for a second button under
            // PLAY by closing up the gaps (every element keeps its size).
            bool wifi = Info.Id == "whack";
            UI.Box(root, Palette.Paper, 0, "Background");

            // ── Top: the game's colour panel ─────────────────────────────────────────
            var top = UI.Rect("Top", root);
            top.anchorMin = new Vector2(0, Split);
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
            var safeTop = UI.Rect("TopContent", safe).Anchor(new Vector2(0, Split), Vector2.one);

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
            rules.rectTransform.sizeDelta = new Vector2(-70, 96);
            rules.rectTransform.anchoredPosition = new Vector2(0, -118);
            rules.enableAutoSizing = true;
            rules.fontSizeMin = 24;
            rules.fontSizeMax = 32;

            var icon = UI.Rect("Icon", safeTop);
            icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 0.3f);
            icon.sizeDelta = new Vector2(323, 280);
            icon.anchoredPosition = Vector2.zero;
            UI.Shape(icon, Info.PaintIcon, "IconShape");
            Bob.On(icon, 8f, 2f, 0f, 3f);

            // ── Bottom: who's playing, difficulty, PLAY ──────────────────────────────
            var safeBottom = UI.Rect("BottomContent", safe).Anchor(Vector2.zero, new Vector2(1, Split));

            // Seat strip: who is playing, in their colours ("● P1  ● P2"). In games with seat levels each
            // seat is a chip you tap to cycle NORMAL → KID → PRO, so a small kid can play a grown-up.
            var seats = UI.Rect("Seats", safeBottom);
            seats.anchorMin = seats.anchorMax = new Vector2(0.5f, 1);
            seats.pivot = new Vector2(0.5f, 1);
            bool seatLevels = Info.HasSeatLevels;
            float seatW = seatLevels ? (players >= 4 ? 160 : 176) : 116;
            seats.sizeDelta = new Vector2(seatW * players, 48);
            seats.anchoredPosition = new Vector2(0, -26);
            for (int i = 0; i < players; i++)
            {
                var seat = UI.Rect($"Seat{i}", seats);
                seat.anchorMin = seat.anchorMax = new Vector2(0, 0.5f);
                seat.sizeDelta = new Vector2(seatW, 48);
                seat.anchoredPosition = new Vector2(seatW * (i + 0.5f), 0);
                var dc = PlayerStyle.Color(i);
                if (seatLevels)
                {
                    BuildSeatChip(seat, i, safeBottom, players);
                    continue;
                }
                var dot = UI.Shape(seat, (p, r) => Glyphs.SeatDot(p, new Vector2(r.xMin + 26, r.center.y), 11, dc), "Dot");
                var name = UI.Text(seat, PlayerStyle.Name(i), 36, dc, TextLook.Plain, "Name");
                name.alignment = TextAlignmentOptions.Left;
                name.rectTransform.Stretch(48, 0, 0, 0);
            }

            float y = wifi ? -88 : -96;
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

                hint = UI.Text(safeBottom, HintText, 30, Palette.Muted, TextLook.Plain, "Hint");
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

            // Chips: the win condition (read-only) and the series length (tap to cycle 1 / 3 / 5).
            var chips = UI.Rect("Chips", safeBottom);
            chips.anchorMin = chips.anchorMax = new Vector2(0.5f, 0);
            chips.pivot = new Vector2(0.5f, 0);
            chips.sizeDelta = new Vector2(560, 56);
            chips.anchoredPosition = new Vector2(0, wifi ? 216 : 196);
            if (!string.IsNullOrEmpty(Info.Chip))
            {
                var c1 = UI.Rect("Target", chips);
                c1.anchorMin = new Vector2(players == 1 ? 0.25f : 0, 0);
                c1.anchorMax = new Vector2(players == 1 ? 0.75f : 0.5f, 1);
                c1.offsetMin = new Vector2(0, 0);
                c1.offsetMax = new Vector2(-8, 0);
                if (players == 4 && Info.TeamChip != null)
                {
                    // Four players: tap the win condition to switch to 2v2 (bottom pair vs top pair).
                    var teamBtn = UI.Button(c1, null, Palette.Cream, 0, 28, 0, "Button");
                    var teamLabel = UI.Text(teamBtn.Content, "", 30, Palette.Ink, TextLook.Plain, "Label");
                    teamLabel.rectTransform.offsetMax = new Vector2(-30, 0);
                    UI.Shape(teamBtn.Content, (p, r) =>
                    {
                        var c = new Vector2(r.xMax - 30, r.center.y);
                        p.Polygon(new[] { c + new Vector2(-8, 6), c + new Vector2(8, 6), c + new Vector2(0, -6) }, Palette.Muted);
                    }, "Caret");
                    void ShowTeams() => teamLabel.text = AppRoot.Instance != null && AppRoot.Instance.Teams ? Info.TeamChip : Info.Chip;
                    ShowTeams();
                    teamBtn.Clicked += () =>
                    {
                        var app = AppRoot.Instance;
                        if (app == null) return;
                        app.Teams = !app.Teams;
                        app.ResetSeries();
                        ShowTeams();
                        Spring.Pop(c1, 5f);
                        Haptics.Play(Haptics.Kind.Light);
                        if (hint != null)
                            StartCoroutine(ExplainInHint(app.Teams ? "2V2: your teammate's hats count too!" : "Everyone for themselves!", Palette.Ink));
                    };
                }
                else
                {
                    UI.Chunky(c1, Palette.Cream, 28, 0, "Pill");
                    UI.Text(c1, Info.Chip, 30, Palette.Ink, TextLook.Plain, "Label");
                }
            }
            bool solo = players == 1;   // a series needs rivals
            var c2 = UI.Rect("BestOf", chips);
            c2.gameObject.SetActive(!solo);
            c2.anchorMin = new Vector2(string.IsNullOrEmpty(Info.Chip) ? 0.25f : 0.5f, 0);
            c2.anchorMax = new Vector2(string.IsNullOrEmpty(Info.Chip) ? 0.75f : 1f, 1);
            c2.offsetMin = new Vector2(8, 0);
            c2.offsetMax = Vector2.zero;
            var bestOfBtn = UI.Button(c2, null, Palette.Cream, 0, 28, 0, "Button");
            bestOfLabel = UI.Text(bestOfBtn.Content, "", 30, Palette.Ink, TextLook.Plain, "Label");
            bestOfLabel.rectTransform.offsetMax = new Vector2(-30, 0);
            UI.Shape(bestOfBtn.Content, (p, r) =>
            {
                // A small "cycle" chevron on the right tells it can be tapped.
                var c = new Vector2(r.xMax - 30, r.center.y);
                p.Polygon(new[] { c + new Vector2(-8, 6), c + new Vector2(8, 6), c + new Vector2(0, -6) }, Palette.Muted);
            }, "Caret");
            ShowBestOf();
            bestOfBtn.Clicked += CycleBestOf;

            var playRT = UI.Rect("Play", safeBottom);
            playRT.anchorMin = playRT.anchorMax = new Vector2(0.5f, 0);
            playRT.pivot = new Vector2(0.5f, 0);
            playRT.sizeDelta = new Vector2(360, 124);
            playRT.anchoredPosition = new Vector2(-20, wifi ? 80 : 46);
            PlayButton = UI.Button(playRT, "PLAY", Palette.Hex(0x3DBE7A), 64, 62, 10, "Button");
            PlayButton.Clicked += () =>
            {
                Haptics.Play(Haptics.Kind.Medium);
                PlayerPrefs.SetInt($"pm.diff.{Info.Id}", Difficulty);
                Play?.Invoke(Difficulty);
            };
            StartCoroutine(Breathe(playRT));

            // "?" help bubble beside PLAY.
            var helpRT = UI.Rect("Help", safeBottom);
            helpRT.anchorMin = helpRT.anchorMax = new Vector2(0.5f, 0);
            helpRT.pivot = new Vector2(0, 0);
            helpRT.sizeDelta = new Vector2(100, 104);
            helpRT.anchoredPosition = new Vector2(180, wifi ? 90 : 56);
            var help = UI.Button(helpRT, "?", Palette.Ink, 64, 50, 6, "Button");
            help.Clicked += () => ShowHelp(root);

            if (wifi) BuildWifiButton(safeBottom);
        }

        /// <summary>The secondary pill under PLAY and "?": a white face, a Wi-Fi glyph and an Ink label.</summary>
        void BuildWifiButton(RectTransform parent)
        {
            var rt = UI.Rect("Wifi", parent);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0);
            rt.pivot = new Vector2(0.5f, 0);
            rt.sizeDelta = new Vector2(480, 66);
            rt.anchoredPosition = new Vector2(40, 4);   // spans PLAY and "?" above it
            WifiButton = UI.Button(rt, null, Palette.Cream, 0, 33, 6, "Button");
            const string text = "PLAY ON SEPARATE PHONES";
            var label = UI.Text(WifiButton.Content, text, 28, Palette.Ink, TextLook.Plain, "Label");
            const float glyph = 44, gap = 8;
            float w = label.GetPreferredValues(text).x;
            label.rectTransform.Stretch(glyph + gap, 0, 0, 0);
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            label.rectTransform.sizeDelta = new Vector2(w, 50);
            label.rectTransform.anchoredPosition = new Vector2((glyph + gap) / 2, 0);
            var icon = UI.Shape(WifiButton.Content, (p, r) => Glyphs.Wifi(p, r, Palette.Ink), "Glyph");
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            icon.rectTransform.sizeDelta = new Vector2(glyph, glyph);
            icon.rectTransform.anchoredPosition = new Vector2(-(w + gap) / 2, 2);
            WifiButton.Clicked += () => Wifi?.Invoke();
        }

        /// <summary>Series length: best of 1, 3 or 5. Public for tests.</summary>
        public void CycleBestOf()
        {
            var app = AppRoot.Instance;
            if (app == null) return;
            int k = Array.IndexOf(BestOfs, app.BestOf);
            app.BestOf = BestOfs[(k + 1) % BestOfs.Length];
            ShowBestOf();
            Spring.Pop(bestOfLabel.transform.parent, 5f);
        }

        void ShowBestOf()
        {
            int b = AppRoot.Instance != null ? AppRoot.Instance.BestOf : 1;
            bestOfLabel.text = b == 1 ? "ONE ROUND" : $"BEST OF {b}";
        }

        /// <summary>How-to-play card over a dimmed screen: three picture rows and GOT IT.
        /// Tapping outside the card also closes it.</summary>
        /// <summary>A tappable seat chip: "● P1 ▾", or "● P1 KID" / "● P1 PRO". Each tap cycles the level
        /// and shows a one-line explanation in the hint line under the slider.</summary>
        const string HintText = "Slide to pick how hard";
        TMP_Text hint;
        int hintTicket;

        /// <summary>Shows a level explanation in the hint line under the slider, then puts the hint back.</summary>
        System.Collections.IEnumerator ExplainInHint(string text, Color c)
        {
            int t = ++hintTicket;
            hint.text = text;
            hint.color = c;
            Spring.Pop(hint.rectTransform, 3f);
            yield return new WaitForSeconds(2.4f);
            if (t != hintTicket || hint == null) yield break;
            hint.text = HintText;
            hint.color = Palette.Muted;
        }

        void BuildSeatChip(RectTransform seat, int i, RectTransform explainParent, int players)
        {
            var dc = PlayerStyle.Color(i);
            var holder = UI.Rect("Chip", seat).Stretch(6, 0, 6, 0);
            var btn = UI.Button(holder, null, Palette.Cream, 0, 24, 0, "Button");
            UI.Shape(btn.Content, (p, r) => Glyphs.SeatDot(p, new Vector2(r.xMin + 24, r.center.y), 10, dc), "Dot");
            var name = UI.Text(btn.Content, PlayerStyle.Name(i), 32, dc, TextLook.Plain, "Name");
            name.alignment = TextAlignmentOptions.Left;
            name.rectTransform.Stretch(42, 0, 0, 0);
            var tag = UI.Text(btn.Content, "", 26, Palette.Ink, TextLook.Plain, "Tag");
            tag.alignment = TextAlignmentOptions.Right;
            tag.rectTransform.Stretch(0, 0, 16, 0);
            var caret = UI.Shape(btn.Content, (p, r) =>
            {
                var c = new Vector2(r.xMax - 24, r.center.y);
                p.Polygon(new[] { c + new Vector2(-8, 6), c + new Vector2(8, 6), c + new Vector2(0, -6) }, Palette.Muted);
            }, "Caret");

            void Show(int level)
            {
                tag.text = SeatLevels.Tag(level);
                caret.enabled = level == SeatLevels.Normal;   // the caret says "tap me" until a level is picked
            }
            Show(SeatLevels.Get(i, players));
            btn.Clicked += () =>
            {
                int level = SeatLevels.Next(SeatLevels.Get(i, players), players);
                SeatLevels.Set(i, level);
                Show(level);
                Spring.Pop(holder, 5f);
                Haptics.Play(Haptics.Kind.Light);
                if (hint != null)
                {
                    StartCoroutine(ExplainInHint($"{PlayerStyle.Name(i)} {SeatLevels.Explain(level)}", Palette.Ink));
                    return;
                }
                var at = (Vector2)explainParent.InverseTransformPoint(seat.position) + new Vector2(0, -58);
                at.x = 0;
                Fx.FloatText(this, explainParent, at, $"{PlayerStyle.Name(i)} {SeatLevels.Explain(level)}", Palette.Ink, 28, 0f, 1.8f);
            };
        }

        public void ShowHelp(RectTransform root)
        {
            var over = UI.Rect("HelpOverlay", root).Stretch();
            var dim = UI.Box(over, Palette.A(Palette.Ink, 0.6f), 0, "Dim");
            dim.raycastTarget = true;
            var closer = over.gameObject.AddComponent<Pressable>();
            closer.Silent = true;
            closer.Clicked += () => Destroy(over.gameObject);

            var rowsData = Info.Help ?? new[] { new HelpRow(Info.PaintIcon, Info.Rules ?? Info.Subtitle) };
            float rowH = 112;
            var cardRT = UI.Rect("Card", over);
            cardRT.anchorMin = cardRT.anchorMax = new Vector2(0.5f, 0.5f);
            cardRT.sizeDelta = new Vector2(620, 150 + rowsData.Length * rowH + 110 + 130);
            var cardBox = UI.Chunky(cardRT, Palette.Cream, 52, 0, "Box");
            cardBox.raycastTarget = true;   // taps on the card itself don't close it
            var t = UI.Text(cardRT, "HOW TO PLAY", 56, Info.Color, TextLook.Plain, "Title");
            t.rectTransform.TopStrip(80);
            t.rectTransform.anchoredPosition = new Vector2(0, -36);

            for (int k = 0; k < rowsData.Length; k++)
            {
                var row = UI.Rect($"Row{k}", cardRT);
                row.TopStrip(rowH - 12, 44, 44);
                row.anchoredPosition = new Vector2(0, -136 - k * rowH);
                var disc = UI.Rect("Icon", row);
                disc.anchorMin = disc.anchorMax = new Vector2(0, 0.5f);
                disc.pivot = new Vector2(0, 0.5f);
                disc.sizeDelta = new Vector2(96, 96);
                var paint = rowsData[k].Icon;
                UI.Shape(disc, (p, r) =>
                {
                    p.Circle(r.center, r.width * 0.5f, Palette.Paper);
                    paint?.Invoke(p, new Rect(r.x + r.width * 0.12f, r.y + r.height * 0.12f, r.width * 0.76f, r.height * 0.76f));
                }, "Disc");
                var line = UI.Text(row, rowsData[k].Text, 34, Palette.Ink, TextLook.Plain, "Text");
                line.alignment = TextAlignmentOptions.Left;
                line.textWrappingMode = TextWrappingModes.Normal;
                line.rectTransform.Stretch(122, 0, 0, 0);
                line.enableAutoSizing = true;
                line.fontSizeMin = 24;
                line.fontSizeMax = 34;
            }

            bool twoVsTwo = players == 4 && Info.TeamHelpFooter != null && AppRoot.Instance != null && AppRoot.Instance.Teams;
            var foot = UI.Text(cardRT, (twoVsTwo ? Info.TeamHelpFooter : Info.HelpFooter) ?? "Hold the phone flat between you!", 28, Palette.Muted, TextLook.Plain, "Footer");
            foot.textWrappingMode = TextWrappingModes.Normal;
            foot.rectTransform.anchorMin = new Vector2(0, 0);
            foot.rectTransform.anchorMax = new Vector2(1, 0);
            foot.rectTransform.pivot = new Vector2(0.5f, 0);
            foot.rectTransform.sizeDelta = new Vector2(-88, 90);
            foot.rectTransform.anchoredPosition = new Vector2(0, 138);

            var gotRT = UI.Rect("GotIt", cardRT);
            gotRT.anchorMin = gotRT.anchorMax = new Vector2(1, 0);
            gotRT.pivot = new Vector2(1, 0);
            gotRT.sizeDelta = new Vector2(230, 96);
            gotRT.anchoredPosition = new Vector2(-36, 34);
            var got = UI.Button(gotRT, "GOT IT", Palette.Ink, 40, 48, 6, "Button");
            got.Clicked += () => Destroy(over.gameObject);

            cardRT.localScale = Vector3.one * 0.6f;
            StartCoroutine(Ease.Tween(0.3f, k => { if (cardRT) cardRT.localScale = Vector3.one * Mathf.LerpUnclamped(0.6f, 1f, k); }, Ease.OutBack));
        }

        /// <summary>A slow "press me" pulse on the PLAY button.</summary>
        IEnumerator Breathe(RectTransform rt)
        {
            yield return new WaitForSecondsRealtime(3f);
            while (rt != null)
            {
                Spring.Pop(rt, 1.2f);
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
