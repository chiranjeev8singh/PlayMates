using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlayMates
{
    /// <summary>
    /// Home-screen design options (home-v3 preview). Every option keeps every element of the
    /// approved home: the header (title, tagline, sound / music / haptics toggles), the
    /// "WHO'S PLAYING?" label, the 1–4 seat picker with seat dots, and one card per game with
    /// its title, subtitle, icon, rule chip and the LAST PLAYED tag.
    /// <see cref="Style"/> 0 builds the approved home in HomeScreen.cs, unchanged.
    /// </summary>
    public partial class HomeScreen
    {
        /// <summary>0 = approved home (default), 1 = A "Polished list", 2 = B "Hero + shelf",
        /// 3 = C "Big tiles, picker at the thumb", 4 = D "Party board" (HomeScreenD.cs). Read when the screen is built.</summary>
        public static int Style = 4;   // the user chose D (2026-12-06)

        RectTransform v3Cards;
        string v3Ids;
        readonly float[] dotPopAt = new float[4];
        RectTransform segHighlight;
        Coroutine segSlide;

        // ── Build ─────────────────────────────────────────────────────────────────────────

        void BuildV3(RectTransform root, int players)
        {
            if (Style == 4) { BuildD(root, players); return; }   // option D, HomeScreenD.cs
            Backdrop.Create(root, Palette.Paper, Palette.Paper);

            var safe = UI.Rect("Safe", root).Stretch();
            safe.gameObject.AddComponent<SafeArea>();
            var content = UI.Rect("Content", safe).Stretch(26, 0, 26, 0);
            var col = content.gameObject.AddComponent<VerticalLayoutGroup>();
            col.spacing = 18;
            col.padding = new RectOffset(0, 0, 0, 14);
            col.childControlWidth = col.childControlHeight = true;
            col.childForceExpandWidth = true;
            col.childForceExpandHeight = false;

            BuildHeaderV3(content, Style == 1 ? 320 : 280, Style == 1 ? 112 : 100);

            if (Style == 3)
            {
                // Games first, the player picker in thumb reach at the bottom.
                v3Cards = UI.Rect("Cards", content);
                v3Cards.Layout(flexHeight: 1);
                PlayersLabel(content);
                BuildSegmented(content);
            }
            else
            {
                PlayersLabel(content);
                BuildPickerRow(content);
                v3Cards = UI.Rect("Cards", content);
                v3Cards.Layout(flexHeight: 1);
            }

            fx = UIParticles.Create(root, "Fx");
            Fx.Layer = fx;
            Select(players, silent: true);
        }

        void BuildHeaderV3(RectTransform content, float height, float titleMax)
        {
            var header = UI.Rect("Header", content);
            header.Layout(prefHeight: height, flexHeight: 0);
            UI.Shape(header, (p, r) =>
            {
                var panel = new Rect(r.x - 26, r.y, r.width + 52, r.height + 2000);
                p.RoundedRect(panel, 60, Palette.Ink);
                var tone = Palette.Hex(0x353E70);
                p.Circle(new Vector2(panel.xMin + 70, r.yMax - 40), 150, tone);
                p.Circle(new Vector2(panel.xMax - 60, r.y + 110), 110, tone);
            }, "Panel");

            // Toggles: 88u circles (≈ 48pt), comfortably above the 44pt minimum.
            var bar = UI.Rect("Toggles", header);
            bar.anchorMin = new Vector2(0, 1);
            bar.anchorMax = new Vector2(1, 1);
            bar.pivot = new Vector2(0.5f, 1);
            bar.sizeDelta = new Vector2(0, 92);
            bar.anchoredPosition = new Vector2(0, -12);
            MakeToggleV3(bar, 0, (p, r) => Icons.Speaker(p, r, Sfx.SoundOn), () => Sfx.SoundOn = !Sfx.SoundOn);
            MakeToggleV3(bar, 1, (p, r) => Icons.Note(p, r, Sfx.MusicOn), () => Sfx.MusicOn = !Sfx.MusicOn);
            MakeToggleV3(bar, 2, (p, r) => Glyphs.Phone(p, r, Haptics.On), () => { Haptics.On = !Haptics.On; Haptics.Play(Haptics.Kind.Medium); });

            var title = UI.Text(header, "PLAYMATES", titleMax, Palette.Cream, TextLook.Outline, "Title");
            title.rectTransform.anchorMin = new Vector2(0, 0);
            title.rectTransform.anchorMax = new Vector2(1, 0);
            title.rectTransform.pivot = new Vector2(0.5f, 0);
            title.rectTransform.sizeDelta = new Vector2(0, titleMax + 10);
            title.rectTransform.anchoredPosition = new Vector2(0, Style == 1 ? 78 : 70);
            title.enableAutoSizing = true;
            title.fontSizeMin = 70;
            title.fontSizeMax = titleMax;
            StartCoroutine(DropIn(title.rectTransform, 0f));

            var tag = UI.Text(header, "Party games for 1-4 players on one phone!", 32, Palette.A(Palette.Cream, 0.92f), TextLook.Outline, "Tagline");
            tag.rectTransform.anchorMin = new Vector2(0, 0);
            tag.rectTransform.anchorMax = new Vector2(1, 0);
            tag.rectTransform.pivot = new Vector2(0.5f, 0);
            tag.rectTransform.sizeDelta = new Vector2(0, 44);
            tag.rectTransform.anchoredPosition = new Vector2(0, Style == 1 ? 34 : 26);
        }

        void MakeToggleV3(RectTransform bar, int slot, Action<Painter, Rect> icon, Action toggle)
        {
            var rt = UI.Rect($"Toggle{slot}", bar);
            rt.anchorMin = rt.anchorMax = new Vector2(1, 0.5f);
            rt.pivot = new Vector2(1, 0.5f);
            rt.sizeDelta = new Vector2(88, 92);
            rt.anchoredPosition = new Vector2(-slot * 102, 0);
            var b = UI.Button(rt, null, Palette.Cream, 0, 44, 6, "Button");
            var g = UI.Shape(b.Content, (p, r) => icon(p, r), "Icon");
            b.Clicked += () => { toggle(); g.Redraw(); };
            rt.localScale = Vector3.zero;
            StartCoroutine(Ease.Delay(0.15f + slot * 0.07f, () =>
            {
                if (rt == null) return;
                rt.localScale = Vector3.one;
                Spring.On(b.transform).SetRest(Vector3.one);
                Spring.Pop(b.transform, 5f);
            }));
        }

        void PlayersLabel(RectTransform content)
        {
            var l = UI.Text(content, "WHO'S PLAYING?", 34, Palette.Muted, TextLook.Plain, "PlayersLabel");
            l.Layout(prefHeight: 40, flexHeight: 0);
        }

        // ── Player picker ─────────────────────────────────────────────────────────────────

        /// <summary>A / B: four equal pills that line up with the card edges.</summary>
        void BuildPickerRow(RectTransform content)
        {
            var seg = UI.Rect("PlayerPicker", content);
            seg.Layout(prefHeight: 128, flexHeight: 0);
            var row = seg.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 16;
            row.padding = new RectOffset(0, 0, 4, 4);
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = true;
            for (int n = 1; n <= 4; n++)
            {
                int count = n;
                var cell = UI.Rect($"Players{n}", seg);
                var b = UI.Button(cell, null, Palette.Cream, 0, 40, 10, "Button");
                SeatFace(b, count);
                b.Clicked += () => Select(count);
                segments.Add(b);
            }
        }

        /// <summary>C: one chunky white track; an Ink pill slides to the chosen count.</summary>
        void BuildSegmented(RectTransform content)
        {
            var seg = UI.Rect("PlayerPicker", content);
            seg.Layout(prefHeight: 136, flexHeight: 0);
            var track = UI.Chunky(seg, Palette.Cream, 50, 14, "Track");
            var slots = UI.Rect("Slots", seg).Stretch(10, 10 + track.Depth, 10, 10);
            segHighlight = UI.Rect("Highlight", slots);
            UI.Chunky(segHighlight, Palette.Ink, 42, 10, "Pill");
            for (int n = 1; n <= 4; n++)
            {
                int count = n;
                var cell = UI.Rect($"Players{n}", slots);
                cell.anchorMin = new Vector2((n - 1) / 4f, 0);
                cell.anchorMax = new Vector2(n / 4f, 1);
                cell.offsetMin = cell.offsetMax = Vector2.zero;
                var b = UI.Button(cell, null, new Color(1, 1, 1, 0), 0, 42, 0, "Button");
                b.Box.LipColor = new Color(0, 0, 0, 0);
                SeatFace(b, count);
                b.Clicked += () => Select(count);
                segments.Add(b);
            }
        }

        /// <summary>The number over that many seat dots; the dots pop in one after another.</summary>
        void SeatFace(Pressable b, int count)
        {
            var num = UI.Text(b.Content, count.ToString(), 56, Palette.Ink, TextLook.Plain, "Number");
            num.rectTransform.Stretch(0, 40, 0, 0);
            int slot = count - 1;
            var dots = UI.Shape(b.Content, (p, r) =>
            {
                bool on = PlayerCount == count;
                float d = 28f, y = r.yMin + 30f;
                float x0 = r.center.x - (count - 1) * d / 2f;
                for (int k = 0; k < count; k++)
                {
                    float s = DotScale(slot, k);
                    Glyphs.SeatDot(p, new Vector2(x0 + k * d, y), 9.5f * s, PlayerStyle.Color(k), on ? Palette.Cream : Palette.A(Palette.Cream, 0f));
                }
            }, "Seats");
            numbers.Add(num);
            seatDots.Add(dots);
        }

        float DotScale(int slot, int k)
        {
            if (dotPopAt[slot] <= 0) return 1f;
            float t = (Time.unscaledTime - dotPopAt[slot] - k * 0.06f) / 0.3f;
            if (t >= 1) return 1f;
            return 0.35f + 0.65f * Ease.OutBack(Mathf.Clamp01(t));
        }

        IEnumerator RedrawFor(ShapeGraphic g, float secs)
        {
            float end = Time.unscaledTime + secs;
            while (g != null && Time.unscaledTime < end) { g.Redraw(); yield return null; }
            if (g != null) g.Redraw();
        }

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

        // ── Select ────────────────────────────────────────────────────────────────────────

        void SelectV3(int n, bool silent)
        {
            if (Style == 4) { SelectD(n, silent); return; }
            PlayerCount = n;
            for (int k = 0; k < segments.Count; k++)
            {
                bool on = k + 1 == n;
                if (Style != 3)
                {
                    segments[k].Box.SetFill(on ? Palette.Ink : Palette.Cream);
                    Spring.On(segments[k].transform).SetRest(Vector3.one * (on ? 1.04f : 1f));
                }
                numbers[k].color = on ? Palette.Cream : Palette.Ink;
                if (on && !silent)
                {
                    Spring.Pop(segments[k].transform, 7f);
                    Haptics.Play(Haptics.Kind.Light);
                    dotPopAt[k] = Time.unscaledTime;
                    StartCoroutine(RedrawFor(seatDots[k], 0.6f));
                }
                seatDots[k].Redraw();
            }
            if (Style == 3) PlaceHighlight(n, !silent);

            var games = new List<GameInfo>();
            foreach (var g in GameCatalog.All)
                if (n >= g.MinPlayers && n <= g.MaxPlayers) games.Add(g);
            string ids = string.Join(",", games.ConvertAll(g => g.Id));
            if (ids == v3Ids)
            {
                // Same games: don't rebuild, just a little ripple down the list.
                for (int i = 0; i < cards.Count; i++)
                {
                    var t = cards[i].transform;
                    StartCoroutine(Ease.Delay(0.05f * i, () => { if (t != null) Spring.Pop(t, 1.6f); }));
                }
                return;
            }
            v3Ids = ids;

            cards.Clear();
            for (int c = v3Cards.childCount - 1; c >= 0; c--) Destroy(v3Cards.GetChild(c).gameObject);
            if (Style == 1) BuildListA(games);
            else if (Style == 2) BuildHeroShelf(games);
            else BuildTiles(games);
        }

        // ── Option A: polished list ───────────────────────────────────────────────────────

        void BuildListA(List<GameInfo> games)
        {
            var v = Layout(v3Cards, vertical: true, 16);
            v.childForceExpandHeight = true;
            for (int i = 0; i < games.Count; i++)
            {
                var g = games[i];
                var cell = UI.Rect(g.Id, v3Cards);
                var b = UI.Button(cell, null, g.Color, 0, 44, 12, "Card");
                var face = b.Content;

                UI.Shape(face, (p, r) =>
                {
                    var tone = Palette.Darken(g.Color, 0.1f);
                    p.Circle(new Vector2(r.xMax - 122, r.center.y), Mathf.Min(r.height * 0.44f, 98), tone);
                }, "Bubbles");

                var icon = UI.Rect("Icon", face);
                icon.anchorMin = icon.anchorMax = new Vector2(1, 0.5f);
                icon.sizeDelta = new Vector2(170, 160);
                icon.anchoredPosition = new Vector2(-122, 0);
                UI.Shape(icon, (p, r) => g.PaintIcon(p, Square(r)), "IconShape");
                Bob.On(icon, 5f, 1.8f, i * 0.27f, 3f);

                // Tag row, title, subtitle: one group centred in the card, the same on every card.
                const float tagH = 38, titleH = 62, subH = 38, G = tagH + 10 + titleH + subH;
                var grp = UI.Rect("Text", face);
                grp.anchorMin = new Vector2(0, 0.5f);
                grp.anchorMax = new Vector2(1, 0.5f);
                grp.offsetMin = new Vector2(34, -G / 2);
                grp.offsetMax = new Vector2(-236, G / 2);
                TagRow(grp, g, 0, tagH, 22);

                var title = UI.Text(grp, g.Title.ToUpperInvariant(), 54, Palette.Cream, TextLook.Outline, "Title");
                title.alignment = TextAlignmentOptions.Left;
                Band(title.rectTransform, tagH + 10, titleH);
                title.enableAutoSizing = true; title.fontSizeMin = 34; title.fontSizeMax = 54;

                var sub = UI.Text(grp, g.Subtitle, 28, Palette.Cream, TextLook.Outline, "Subtitle");
                sub.alignment = TextAlignmentOptions.Left;
                Band(sub.rectTransform, tagH + 10 + titleH, subH);
                sub.enableAutoSizing = true; sub.fontSizeMin = 20; sub.fontSizeMax = 28;

                Hook(b, g, i, 0.06f);
            }
        }

        // ── Option B: hero card + shelf ───────────────────────────────────────────────────

        void BuildHeroShelf(List<GameInfo> games)
        {
            if (games.Count == 0) return;
            var v = Layout(v3Cards, vertical: true, 16);
            v.childForceExpandHeight = false;
            var hero = games.Find(x => x.Id == AppRoot.LastPlayed) ?? games[0];

            var heroCell = UI.Rect(hero.Id, v3Cards);
            heroCell.Layout(flexHeight: 1);
            var hb = UI.Button(heroCell, null, hero.Color, 0, 56, 16, "Card");
            var face = hb.Content;
            UI.Shape(face, (p, r) =>
            {
                var tone = Palette.Darken(hero.Color, 0.1f);
                float s = Mathf.Min(r.width, r.height);
                p.Circle(new Vector2(r.center.x + r.width * 0.2f, r.yMax - r.height * 0.4f), s * 0.38f, tone);
                p.Circle(new Vector2(r.xMin + 60, r.yMax - r.height * 0.52f), 44, tone);
                p.Circle(new Vector2(r.xMax - 110, r.yMin + 90), 56, tone);
            }, "Bubbles");
            var icon = UI.Rect("Icon", face);
            icon.anchorMin = new Vector2(0.2f, 0.36f);
            icon.anchorMax = new Vector2(1f, 1f);
            icon.offsetMin = new Vector2(30, 0);
            icon.offsetMax = new Vector2(-30, -60);
            UI.Shape(icon, (p, r) => hero.PaintIcon(p, Square(r, 0.9f)), "IconShape");
            Bob.On(icon, 8f, 2f, 0f, 3f);
            TagRow(face, hero, 28, 42, 24, left: 32);

            var title = UI.Text(face, hero.Title.ToUpperInvariant(), 80, Palette.Cream, TextLook.Outline, "Title");
            title.alignment = TextAlignmentOptions.BottomLeft;
            BottomBand(title.rectTransform, 92, 90, 36);
            title.enableAutoSizing = true; title.fontSizeMin = 50; title.fontSizeMax = 80;
            var sub = UI.Text(face, hero.Subtitle, 34, Palette.Cream, TextLook.Outline, "Subtitle");
            sub.alignment = TextAlignmentOptions.BottomLeft;
            BottomBand(sub.rectTransform, 40, 48, 36);
            sub.enableAutoSizing = true; sub.fontSizeMin = 24; sub.fontSizeMax = 34;
            Hook(hb, hero, 0, 0f);

            var rest = games.FindAll(x => x != hero);
            if (rest.Count == 0) return;
            var row = UI.Rect("Shelf", v3Cards);
            row.Layout(prefHeight: 340, flexHeight: 0);
            var h = Layout(row, vertical: false, 16);
            h.childForceExpandWidth = h.childForceExpandHeight = true;
            for (int i = 0; i < rest.Count; i++)
            {
                var cell = UI.Rect(rest[i].Id, row);
                Tile(cell, rest[i], i + 1, big: false);
            }
        }

        // ── Option C: big tiles ───────────────────────────────────────────────────────────

        void BuildTiles(List<GameInfo> games)
        {
            var v = Layout(v3Cards, vertical: true, 18);
            v.childForceExpandHeight = true;
            for (int i = 0; i < games.Count; i += 2)
            {
                var row = UI.Rect("Row", v3Cards);
                var h = Layout(row, vertical: false, 18);
                h.childForceExpandWidth = h.childForceExpandHeight = true;
                for (int j = i; j < Mathf.Min(i + 2, games.Count); j++)
                    Tile(UI.Rect(games[j].Id, row), games[j], j, big: true);
                if (i + 1 >= games.Count) UI.Rect("Spacer", row);   // an odd last tile keeps half width
            }
        }

        /// <summary>A portrait tile: icon on a tone disc at the top, title and subtitle centred,
        /// the rule chip at the bottom and the LAST PLAYED tag as a sticker in the corner.</summary>
        void Tile(RectTransform cell, GameInfo g, int index, bool big)
        {
            var b = UI.Button(cell, null, g.Color, 0, big ? 48 : 38, big ? 14 : 12, "Card");
            var face = b.Content;

            float chipY = big ? 22 : 14, chipH = big ? 40 : 32;
            float subY = chipY + chipH + (big ? 10 : 6), subH = big ? 66 : 50;
            float titleY = subY + subH + 2, titleH = big ? 58 : 42;
            float iconBottom = titleY + titleH + (big ? 6 : 2);

            var art = UI.Rect("Art", face);
            art.Stretch(10, iconBottom, 10, big ? 18 : 12);
            UI.Shape(art, (p, r) =>
            {
                float s = Mathf.Min(r.width, r.height);
                p.Circle(r.center, s * 0.47f, Palette.Darken(g.Color, 0.1f));
            }, "Disc");
            var icon = UI.Rect("Icon", art).Stretch();
            UI.Shape(icon, (p, r) => g.PaintIcon(p, Square(r, 0.86f)), "IconShape");
            Bob.On(icon, big ? 6f : 4f, 1.8f, index * 0.27f, 3f);

            var title = UI.Text(face, g.Title.ToUpperInvariant(), big ? 48 : 32, Palette.Cream, TextLook.Outline, "Title");
            BottomBand(title.rectTransform, titleY, titleH, 12);
            title.enableAutoSizing = true; title.fontSizeMin = big ? 28 : 20; title.fontSizeMax = big ? 48 : 32;

            var sub = UI.Text(face, g.Subtitle, big ? 28 : 21, Palette.Cream, TextLook.Outline, "Subtitle");
            sub.textWrappingMode = TextWrappingModes.Normal;
            sub.alignment = TextAlignmentOptions.Center;
            BottomBand(sub.rectTransform, subY, subH, big ? 22 : 12);
            sub.enableAutoSizing = true; sub.fontSizeMin = big ? 20 : 17; sub.fontSizeMax = big ? 28 : 21;

            if (!string.IsNullOrEmpty(g.Chip))
                Pill(face, g.Chip, Palette.A(Palette.Cream, 0.85f), new Vector2(0.5f, 0), new Vector2(0, chipY), chipH, big ? 24 : 19, "Chip");
            if (g.Id == AppRoot.LastPlayed)
                Pill(face, "LAST PLAYED", Palette.Gold, new Vector2(0, 1), new Vector2(big ? 18 : 12, -(big ? 18 : 12)), big ? 40 : 32, big ? 24 : 19, "LastPlayed");

            Hook(b, g, index, 0.07f);
        }

        // ── Shared bits ───────────────────────────────────────────────────────────────────

        void Hook(Pressable b, GameInfo g, int index, float stagger)
        {
            b.Clicked += () => PlayRequested?.Invoke(g, PlayerCount);
            cards.Add(b);
            StartCoroutine(PopIn((RectTransform)b.transform, 0.12f + stagger * index));
        }

        /// <summary>The rule chip, then LAST PLAYED, left to right from (left, top).</summary>
        void TagRow(RectTransform parent, GameInfo g, float top, float h, float fs, float left = 0)
        {
            float x = left;
            if (!string.IsNullOrEmpty(g.Chip))
                x += Pill(parent, g.Chip, Palette.A(Palette.Cream, 0.85f), new Vector2(0, 1), new Vector2(x, -top), h, fs, "Chip") + 10;
            if (g.Id == AppRoot.LastPlayed)
                Pill(parent, "LAST PLAYED", Palette.Gold, new Vector2(0, 1), new Vector2(x, -top), h, fs, "LastPlayed");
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
