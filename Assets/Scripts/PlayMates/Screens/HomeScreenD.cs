using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlayMates
{
    /// <summary>
    /// The home screen, "party board" (chosen 2026-12-06).
    /// Light stage with tone-on-tone confetti; a two-colour wordmark with the sound toggles in a
    /// tray beside it; 2×2 game tiles with the picture in a tone window, a tone rule chip and a
    /// play disc; and an Ink dock at the bottom (it runs under the home bar) where you pick the
    /// players by their faces.
    /// </summary>
    public partial class HomeScreen
    {
        RectTransform tileArea;
        string shownIds;
        RectTransform segHighlight;
        Coroutine segSlide;

        static readonly Color StageTone = Palette.Hex(0xDCEAF8);   // a shade of Paper
        static readonly Color DockTone = Palette.Hex(0x3B4475);    // a shade of Ink

        void BuildD(RectTransform root, int players)
        {
            Backdrop.Create(root, Palette.Paper, Palette.Paper);
            var confetti = UI.Shape(root, PaintStageConfetti, "Confetti");
            confetti.raycastTarget = false;

            var safe = UI.Rect("Safe", root).Stretch();
            safe.gameObject.AddComponent<SafeArea>();
            var content = UI.Rect("Content", safe).Stretch(26, 0, 26, 0);
            var col = content.gameObject.AddComponent<VerticalLayoutGroup>();
            col.spacing = 18;
            col.padding = new RectOffset(0, 0, 6, 0);
            col.childControlWidth = col.childControlHeight = true;
            col.childForceExpandWidth = true;
            col.childForceExpandHeight = false;

            BuildHeaderD(content);
            tileArea = UI.Rect("Cards", content);
            tileArea.Layout(flexHeight: 1);
            BuildDock(content);

            fx = UIParticles.Create(root, "Fx");
            Fx.Layer = fx;
            Select(players, silent: true);
        }

        /// <summary>Big soft shapes a shade darker than the stage, so it isn't a blank sheet.</summary>
        static void PaintStageConfetti(Painter p, Rect r)
        {
            Vector2 P(float x, float y) => new Vector2(r.xMin + r.width * x, r.yMin + r.height * y);
            float u = r.width;
            p.Circle(P(1.02f, 0.93f), u * 0.24f, StageTone);
            p.Circle(P(-0.06f, 0.58f), u * 0.17f, StageTone);
            p.Star(P(0.9f, 0.42f), u * 0.09f, u * 0.045f, StageTone, 5);
            p.RotRect(P(0.08f, 0.86f), new Vector2(u * 0.12f, u * 0.12f), 0.5f, StageTone);
            p.Circle(P(0.55f, 0.99f), u * 0.05f, StageTone);
        }

        // ── Header: wordmark + tagline, toggle tray ───────────────────────────────────────

        void BuildHeaderD(RectTransform content)
        {
            var header = UI.Rect("Header", content);
            header.Layout(prefHeight: 142, flexHeight: 0);

            const float trayW = 3 * 76 + 2 * 10 + 2 * 10;
            var tray = UI.Rect("Toggles", header);
            tray.anchorMin = tray.anchorMax = tray.pivot = new Vector2(1, 1);
            tray.sizeDelta = new Vector2(trayW, 96);
            tray.anchoredPosition = new Vector2(0, -4);
            UI.Box(tray, StageTone, 48, "Tray");
            MakeToggleD(tray, 0, (p, r) => Icons.Speaker(p, r, Sfx.SoundOn), () => Sfx.SoundOn = !Sfx.SoundOn);
            MakeToggleD(tray, 1, (p, r) => Icons.Note(p, r, Sfx.MusicOn), () => Sfx.MusicOn = !Sfx.MusicOn);
            MakeToggleD(tray, 2, (p, r) => Glyphs.Phone(p, r, Haptics.On), () => { Haptics.On = !Haptics.On; Haptics.Play(Haptics.Kind.Medium); });

            // HUDDLE in Ink, UP in the big red button's colour.
            var sb = new System.Text.StringBuilder("HUDDLE <color=#").Append(ColorUtility.ToHtmlStringRGB(Palette.Bad)).Append(">UP</color>");
            var title = UI.Text(header, sb.ToString(), 78, Palette.Ink, TextLook.Plain, "Title");
            title.richText = true;
            title.alignment = TextAlignmentOptions.Left;
            title.rectTransform.anchorMin = new Vector2(0, 1);
            title.rectTransform.anchorMax = new Vector2(1, 1);
            title.rectTransform.pivot = new Vector2(0, 0.5f);   // drops in from its left edge
            title.rectTransform.offsetMin = new Vector2(4, -100);
            title.rectTransform.offsetMax = new Vector2(-trayW - 12, 0);
            title.enableAutoSizing = true;
            title.fontSizeMin = 48;
            title.fontSizeMax = 78;
            StartCoroutine(DropIn(title.rectTransform, 0f));

            var tag = UI.Text(header, "Party games for 1-4 players on one phone!", 25, Palette.Muted, TextLook.Plain, "Tagline");
            tag.alignment = TextAlignmentOptions.Left;
            tag.rectTransform.anchorMin = new Vector2(0, 0);
            tag.rectTransform.anchorMax = new Vector2(1, 0);
            tag.rectTransform.pivot = new Vector2(0.5f, 0);
            tag.rectTransform.offsetMin = new Vector2(6, 2);
            tag.rectTransform.offsetMax = new Vector2(0, 38);
        }

        void MakeToggleD(RectTransform tray, int slot, System.Action<Painter, Rect> icon, System.Action toggle)
        {
            var rt = UI.Rect($"Toggle{slot}", tray);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 0.5f);
            rt.sizeDelta = new Vector2(76, 80);
            rt.anchoredPosition = new Vector2(-10 - slot * 86, 2);
            var b = UI.Button(rt, null, Palette.Cream, 0, 38, 6, "Button");
            var g = UI.Shape(b.Content, (p, r) => icon(p, r), "Icon");
            b.Clicked += () => { toggle(); g.Redraw(); };
            rt.localScale = Vector3.zero;
            StartCoroutine(Ease.Delay(0.2f + slot * 0.07f, () =>
            {
                if (rt == null) return;
                rt.localScale = Vector3.one;
                Spring.On(b.transform).SetRest(Vector3.one);
                Spring.Pop(b.transform, 5f);
            }));
        }

        // ── Tiles ─────────────────────────────────────────────────────────────────────────

        /// <summary>Rows of two cards, three rows to a screen (the approved look). With more than six
        /// games the list scrolls: each row keeps the height it would have with six.</summary>
        void BuildTilesD(List<GameInfo> games)
        {
            const float spacing = 18;
            var scroll = tileArea.GetComponent<ScrollRect>();
            if (scroll == null)
            {
                tileArea.gameObject.AddComponent<RectMask2D>();   // the home screen is never rotated, so RectMask2D is safe here
                scroll = tileArea.gameObject.AddComponent<ScrollRect>();
                scroll.horizontal = false;
                scroll.movementType = ScrollRect.MovementType.Elastic;
                scroll.scrollSensitivity = 30;
                scroll.viewport = tileArea;
            }
            var list = UI.Rect("List", tileArea);
            list.anchorMin = new Vector2(0, 1); list.anchorMax = new Vector2(1, 1); list.pivot = new Vector2(0.5f, 1);
            list.anchoredPosition = Vector2.zero; list.sizeDelta = Vector2.zero;
            var v = Layout(list, vertical: true, spacing);
            v.childForceExpandHeight = false;
            list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = list;
            scroll.verticalNormalizedPosition = 1;

            var rows = new List<LayoutElement>();
            for (int i = 0; i < games.Count; i += 2)
            {
                var row = UI.Rect("Row", list);
                rows.Add(row.gameObject.AddComponent<LayoutElement>());
                var h = Layout(row, vertical: false, spacing);
                h.childForceExpandWidth = h.childForceExpandHeight = true;
                for (int j = i; j < Mathf.Min(i + 2, games.Count); j++)
                    TileD(UI.Rect(games[j].Id, row), games[j], j);
                if (i + 1 >= games.Count) UI.Rect("Spacer", row);
            }
            // Row height comes from the visible area, which is only known once the screen has laid out.
            int shown = Mathf.Min(3, rows.Count);
            void Size()
            {
                float rowH = (tileArea.rect.height - spacing * (shown - 1)) / Mathf.Max(1, shown);
                foreach (var le in rows) if (le != null) le.preferredHeight = rowH;
                scroll.vertical = rows.Count > 3;
            }
            Canvas.ForceUpdateCanvases();
            if (tileArea.rect.height > 1) Size();
            else StartCoroutine(Ease.Delay(0f, Size));
        }

        /// <summary>Picture in a tone window at the top; title and line; tone rule chip and a
        /// play disc along the bottom; LAST PLAYED as a tilted gold sticker on the window.</summary>
        void TileD(RectTransform cell, GameInfo g, int index)
        {
            var b = UI.Button(cell, null, g.Color, 0, 42, 12, "Card");
            var face = b.Content;
            const float side = 16, rowY = 16, rowH = 50, subH = 52, titleH = 50;
            float subY = rowY + rowH + 8, titleY = subY + subH;

            var window = UI.Rect("Window", face);
            window.Stretch(12, titleY + titleH + 6, 12, 12);
            var tone = Palette.Darken(g.Color, 0.1f);
            var spark = Palette.Lighten(g.Color, 0.16f);
            int seed = index;
            UI.Shape(window, (p, r) =>
            {
                p.RoundedRect(r, 32, tone);
                Vector2 P(float x, float y) => new Vector2(r.xMin + r.width * x, r.yMin + r.height * y);
                float u = Mathf.Min(r.width, r.height);
                bool flip = seed % 2 == 1;
                p.Star(P(0.13f, 0.82f), u * 0.07f, u * 0.03f, spark, 4);
                p.Circle(P(flip ? 0.1f : 0.88f, flip ? 0.3f : 0.24f), u * 0.035f, spark);
                p.Circle(P(flip ? 0.88f : 0.1f, 0.16f), u * 0.022f, spark);
            }, "Tone");
            var icon = UI.Rect("Icon", window).Stretch(6, 6, 6, 6);
            UI.Shape(icon, (p, r) => g.PaintIcon(p, Square(r, 0.9f)), "IconShape");
            Bob.On(icon, 6f, 1.8f, index * 0.27f, 3f);

            var title = UI.Text(face, g.Title.ToUpperInvariant(), 42, Palette.Cream, TextLook.Outline, "Title");
            BottomBand(title.rectTransform, titleY, titleH, side);
            title.alignment = TextAlignmentOptions.Left;
            title.enableAutoSizing = true; title.fontSizeMin = 26; title.fontSizeMax = 42;

            var sub = UI.Text(face, g.Subtitle, 21, Palette.A(Palette.Cream, 0.95f), TextLook.Outline, "Subtitle");
            sub.textWrappingMode = TextWrappingModes.Normal;
            sub.alignment = TextAlignmentOptions.TopLeft;
            BottomBand(sub.rectTransform, subY, subH, side);
            sub.enableAutoSizing = true; sub.fontSizeMin = 16; sub.fontSizeMax = 21;

            if (!string.IsNullOrEmpty(g.Chip))
            {
                Pill(face, g.Chip, Palette.Darken(g.Color, 0.22f), new Vector2(0, 0), new Vector2(side - 2, rowY + 7), 36, 19, "Chip");
                var label = face.Find("Chip/Label").GetComponent<TextMeshProUGUI>();
                label.color = Palette.Cream;
            }

            var play = UI.Rect("Play", face);
            play.anchorMin = play.anchorMax = play.pivot = new Vector2(1, 0);
            play.sizeDelta = new Vector2(rowH, rowH);
            play.anchoredPosition = new Vector2(-side + 4, rowY);
            var playG = UI.Shape(play, (p, r) =>
            {
                float s = r.width;
                p.Circle(r.center, s * 0.5f, Palette.Cream);
                var c = r.center + new Vector2(s * 0.04f, 0);
                p.Polygon(new[] { c + new Vector2(-s * 0.13f, s * 0.17f), c + new Vector2(s * 0.19f, 0), c + new Vector2(-s * 0.13f, -s * 0.17f) }, g.Color);
            }, "Disc");
            playG.raycastTarget = false;

            if (g.Id == AppRoot.LastPlayed)
            {
                Pill(face, "LAST PLAYED", Palette.Gold, new Vector2(0, 1), new Vector2(4, 2), 38, 20, "LastPlayed");
                face.Find("LastPlayed").localEulerAngles = new Vector3(0, 0, 5f);
            }

            Hook(b, g, index, 0.07f);
        }

        // ── Dock: who's playing, by faces ─────────────────────────────────────────────────

        void BuildDock(RectTransform content)
        {
            var dock = UI.Rect("Dock", content);
            dock.Layout(prefHeight: 214, flexHeight: 0);
            UI.Shape(dock, (p, r) =>
            {
                // Out to the screen edges and down under the home bar.
                p.RoundedRect(new Rect(r.x - 26, r.y - 400, r.width + 52, r.height + 400), 52, Palette.Ink);
            }, "Panel");

            var label = UI.Text(dock, "WHO'S PLAYING?", 26, Palette.A(Palette.Cream, 0.8f), TextLook.Plain, "PlayersLabel");
            Band(label.rectTransform, 16, 34);

            var track = UI.Rect("Track", dock).Stretch(0, 14, 0, 60);
            UI.Box(track, DockTone, 40, "TrackTone");
            var slots = UI.Rect("Slots", track).Stretch(8, 8, 8, 8);
            segHighlight = UI.Rect("Highlight", slots);
            UI.Chunky(segHighlight, Palette.Cream, 34, 8, "Pill");
            for (int n = 1; n <= 4; n++)
            {
                int count = n;
                var cell = UI.Rect($"Players{n}", slots);
                cell.anchorMin = new Vector2((n - 1) / 4f, 0);
                cell.anchorMax = new Vector2(n / 4f, 1);
                cell.offsetMin = cell.offsetMax = Vector2.zero;
                var b = UI.Button(cell, null, new Color(1, 1, 1, 0), 0, 34, 0, "Button");
                b.Box.LipColor = new Color(0, 0, 0, 0);
                var faces = UI.Shape(b.Content, (p, r) => PaintPlayerFaces(p, r, count), "Faces");
                faces.rectTransform.Stretch(6, 34, 6, 6);
                var num = UI.Text(b.Content, count == 1 ? "1 player" : $"{count} players", 21, Palette.Cream, TextLook.Plain, "Number");
                num.rectTransform.anchorMin = new Vector2(0, 0); num.rectTransform.anchorMax = new Vector2(1, 0);
                num.rectTransform.pivot = new Vector2(0.5f, 0);
                num.rectTransform.offsetMin = new Vector2(0, 6); num.rectTransform.offsetMax = new Vector2(0, 34);
                b.Clicked += () => Select(count);
                segments.Add(b);
                numbers.Add(num);
                seatDots.Add(faces);
            }
        }

        void SelectD(int n, bool silent)
        {
            PlayerCount = n;
            for (int k = 0; k < segments.Count; k++)
            {
                bool on = k + 1 == n;
                numbers[k].color = on ? Palette.Ink : Palette.A(Palette.Cream, 0.7f);
                seatDots[k].color = on ? Color.white : new Color(1, 1, 1, 0.5f);
                if (on && !silent)
                {
                    Spring.Pop(seatDots[k].transform, 9f);
                    Haptics.Play(Haptics.Kind.Light);
                }
            }
            PlaceHighlight(n, !silent);

            var games = new List<GameInfo>();
            foreach (var g in GameCatalog.All)
                if (n >= g.MinPlayers && n <= g.MaxPlayers) games.Add(g);
            string ids = string.Join(",", games.ConvertAll(g => g.Id));
            if (ids == shownIds)
            {
                for (int i = 0; i < cards.Count; i++)
                {
                    var t = cards[i].transform;
                    StartCoroutine(Ease.Delay(0.05f * i, () => { if (t != null) Spring.Pop(t, 1.6f); }));
                }
                return;
            }
            shownIds = ids;
            cards.Clear();
            for (int c = tileArea.childCount - 1; c >= 0; c--) Destroy(tileArea.GetChild(c).gameObject);
            BuildTilesD(games);
        }
        // ── Shared bits ───────────────────────────────────────────────────────────────────

        void PlaceHighlight(int n, bool animate)
        {
            if (segHighlight == null) return;
            Vector2 toMin = new Vector2((n - 1) / 4f, 0), toMax = new Vector2(n / 4f, 1);
            if (segSlide != null) StopCoroutine(segSlide);
            if (!animate)
            {
                segHighlight.anchorMin = toMin; segHighlight.anchorMax = toMax;
                segHighlight.offsetMin = segHighlight.offsetMax = Vector2.zero;
                return;
            }
            Vector2 fromMin = segHighlight.anchorMin, fromMax = segHighlight.anchorMax;
            segSlide = StartCoroutine(Ease.Tween(0.32f, k =>
            {
                if (segHighlight == null) return;
                segHighlight.anchorMin = Vector2.LerpUnclamped(fromMin, toMin, k);
                segHighlight.anchorMax = Vector2.LerpUnclamped(fromMax, toMax, k);
                segHighlight.offsetMin = segHighlight.offsetMax = Vector2.zero;
            }, Ease.OutBack));
        }

        void Hook(Pressable b, GameInfo g, int index, float stagger)
        {
            b.Clicked += () => PlayRequested?.Invoke(g, PlayerCount);
            cards.Add(b);
            StartCoroutine(PopIn((RectTransform)b.transform, 0.12f + stagger * index));
        }

        /// <summary>A flat pill sized to its label. anchor is used for anchors and pivot.</summary>
        static float Pill(RectTransform parent, string text, Color fill, Vector2 anchor, Vector2 pos, float h, float fs, string name)
        {
            var rt = UI.Rect(name, parent);
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            UI.Chunky(rt, fill, h / 2, 0, "Pill");
            var t = UI.Text(rt, text, fs, Palette.Ink, TextLook.Plain, "Label");
            float w = t.GetPreferredValues(text).x + h * 0.9f;
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = pos;
            return w;
        }

        static HorizontalOrVerticalLayoutGroup Layout(RectTransform rt, bool vertical, float spacing)
        {
            HorizontalOrVerticalLayoutGroup l = vertical
                ? rt.GetComponent<VerticalLayoutGroup>() ?? (HorizontalOrVerticalLayoutGroup)rt.gameObject.AddComponent<VerticalLayoutGroup>()
                : rt.GetComponent<HorizontalLayoutGroup>() ?? (HorizontalOrVerticalLayoutGroup)rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            l.spacing = spacing;
            l.childControlWidth = l.childControlHeight = true;
            l.childForceExpandWidth = true;
            return l;
        }

        /// <summary>Full width of the parent, <paramref name="h"/> tall, <paramref name="top"/> from its top.</summary>
        static void Band(RectTransform rt, float top, float h)
        {
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0.5f, 1);
            rt.offsetMin = new Vector2(0, -top - h); rt.offsetMax = new Vector2(0, -top);
        }

        /// <summary>Across the parent with side insets, <paramref name="h"/> tall, <paramref name="bottom"/> from its bottom.</summary>
        static void BottomBand(RectTransform rt, float bottom, float h, float side)
        {
            rt.anchorMin = new Vector2(0, 0); rt.anchorMax = new Vector2(1, 0); rt.pivot = new Vector2(0.5f, 0);
            rt.offsetMin = new Vector2(side, bottom); rt.offsetMax = new Vector2(-side, bottom + h);
        }

        /// <summary>The largest centred square in r (icon painters assume a square box).</summary>
        static Rect Square(Rect r, float scale = 1f)
        {
            float s = Mathf.Min(r.width, r.height) * scale;
            return new Rect(r.center.x - s / 2, r.center.y - s / 2, s, s);
        }
    }
}
