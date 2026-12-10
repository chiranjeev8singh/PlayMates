using System.Collections;
using System.Collections.Generic;
using PlayMates.Logic;
using UnityEngine;

namespace PlayMates
{
    /// <summary>
    /// Stack Up for 1–4 players: a block slides to and fro along a rail at the top of your zone;
    /// tap to drop it on your tower. Whatever hangs over the edge is sliced off, so the next block is
    /// narrower. A perfect drop cuts nothing and grows the block back a little (more on a combo).
    /// Missing the tower altogether finishes it, except for a KID seat (or on Easy), where a miss just
    /// leaves a thin sliver. The tallest tower when the 45 s run out wins.
    ///
    /// Block positions and widths are in zone widths (the zone is 1 wide), so the same rules work in a
    /// full-width zone and a quarter; only the block height is in canvas units. All game state sits in
    /// plain per-seat arrays so a Wi-Fi version could sync it later.
    /// </summary>
    public class StackUpGame : MiniGame
    {
        public const float RoundLength = 45f;
        const float FallTime = 0.12f;          // the drop from the rail onto the tower
        const float EdgePad = 0.02f;           // the sliding block stays this far inside the zone's edges
        /// <summary>Solo medal lines: bronze, silver, gold.</summary>
        public static readonly int[] Medals = { 10, 18, 26 };

        public int[] Heights { get; private set; }
        protected override int[] HudScores => Heights;
        public float TimeLeft { get; private set; } = RoundLength;

        // ── Per-seat state (plain fields, so it could be synced later) ──────────────────────
        int[] levels;                 // SeatLevels.Normal / Kid / Pro / Bot
        List<Vector2>[] towers;       // every block: (centre x, width), base first
        float[] slideX, slideW, phase;
        bool[] outOf;                 // this tower is finished
        float[] fall;                 // drop progress 0..1, or -1 when the block is on the rail
        DropResult[] pending;         // what the falling block will do when it lands
        float[] scroll, waited;       // tower scroll (canvas units); seconds this block has been on the rail
        int[] combo, bestCombo, perfects, drops;
        // Bots: where (relative to the top block) the bot means to drop, and the last side of it.
        float[] botAim, botLast;

        // ── View ───────────────────────────────────────────────────────────────────────────
        ZoneHeader[] headers;
        RectTransform[] areas, sliders;
        ShapeGraphic[] towerViews;
        int shownSecs = -1;
        bool anyBot;

        float BlockH => Compact ? 22f : SoloLayout ? 34f : 28f;
        bool Forgiving(int s) => levels[s] == SeatLevels.Kid || Difficulty == 0;
        float StartWidth(int s) => levels[s] == SeatLevels.Kid ? 0.62f : levels[s] == SeatLevels.Pro ? 0.42f : 0.52f;
        float PerfectWindow(int s) => levels[s] == SeatLevels.Kid ? 0.025f : levels[s] == SeatLevels.Pro ? 0.008f : 0.012f;
        const float MinWidth = 0.1f;   // a forgiving miss keeps a block this wide

        /// <summary>Seconds for one sweep across the rail: slower for KID, faster for PRO and on Hard,
        /// and a little faster every 5 blocks.</summary>
        float SweepSeconds(int s)
        {
            float t = levels[s] == SeatLevels.Kid ? 1.5f : levels[s] == SeatLevels.Pro ? 0.85f : 1.1f;
            t *= Difficulty == 0 ? 1.2f : Difficulty == 2 ? 0.85f : 1f;
            t *= Mathf.Pow(0.92f, Heights[s] / 5);
            return Mathf.Max(0.45f, t);
        }

        protected override void BuildZone(int i, RectTransform zone)
        {
            if (Heights == null)
            {
                int n = PlayerCount;
                Heights = new int[n];
                levels = new int[n];
                towers = new List<Vector2>[n];
                slideX = new float[n]; slideW = new float[n]; phase = new float[n];
                outOf = new bool[n]; fall = new float[n]; pending = new DropResult[n];
                scroll = new float[n]; waited = new float[n];
                combo = new int[n]; bestCombo = new int[n]; perfects = new int[n]; drops = new int[n];
                botAim = new float[n]; botLast = new float[n];
                Huds = headers = new ZoneHeader[n];
                areas = new RectTransform[n]; sliders = new RectTransform[n];
                towerViews = new ShapeGraphic[n];
                for (int s = 0; s < n; s++)
                {
                    levels[s] = SeatLevels.Get(s, n);
                    if (levels[s] == SeatLevels.Bot) anyBot = true;
                }
            }

            headers[i] = new ZoneHeader(zone, i, Compact, true, 0, emblem: PlayerCount > 1);
            float headerH = ZoneHeader.Height(Compact);

            // The tower area: the rail along its top, the tower standing on its bottom edge.
            var area = UI.Rect("Tower", zone).Stretch(Compact ? 8 : 14, headerH + 8, Compact ? 8 : 14, SoloLayout ? 100 : 26);
            areas[i] = area;
            int seat = i;
            towerViews[i] = UI.Shape(area, (p, r) => PaintTower(p, r, seat), "Blocks");

            float w = StartWidth(i);
            towers[i] = new List<Vector2> { new Vector2(0, w) };
            fall[i] = -1;
            NewBlock(i);

            // The sliding block: a white bar, moved (not redrawn) every frame.
            var slider = UI.Rect("Slider", area);
            slider.anchorMin = slider.anchorMax = new Vector2(0.5f, 0);
            slider.pivot = new Vector2(0.5f, 0.5f);
            UI.Box(slider, Palette.Cream, BlockH * 0.32f, "Face");
            sliders[i] = slider;
        }

        protected override void OnStart()
        {
            for (int i = 0; i < PlayerCount; i++)
            {
                headers[i].SetScore(0);
                PlaceSlider(i);
            }
            RefreshTimer();
        }

        // ── The round ──────────────────────────────────────────────────────────────────────

        protected override void Tick(float dt)
        {
            TimeLeft = Mathf.Max(0, TimeLeft - dt);
            RefreshTimer();
            for (int s = 0; s < PlayerCount && !Done; s++)
            {
                if (outOf[s]) continue;
                if (fall[s] >= 0)
                {
                    fall[s] += dt / FallTime;
                    if (fall[s] >= 1f) Land(s);
                }
                else
                {
                    phase[s] += dt / SweepSeconds(s);
                    waited[s] += dt;
                    slideX[s] = StackRules.SlideX(phase[s], SlideHalf(s));
                    if (anyBot && levels[s] == SeatLevels.Bot) BotStep(s);
                }
                ScrollStep(s, dt);
                PlaceSlider(s);
                if (Heights[s] > 15) towerViews[s].Redraw();   // the tall tower sways
            }
            if (!Done && TimeLeft <= 0) Finish(Heights);
        }

        /// <summary>How far the sliding block's centre travels each side of the middle (zone widths).</summary>
        float SlideHalf(int s) => Mathf.Max(0.05f, 0.5f - EdgePad - slideW[s] / 2);

        /// <summary>A fresh block on the rail, as wide as the tower's top, starting from alternate ends.</summary>
        void NewBlock(int s)
        {
            var top = towers[s][towers[s].Count - 1];
            slideW[s] = top.y;
            phase[s] = towers[s].Count % 2;   // 0 starts at the left end, 1 at the right
            slideX[s] = StackRules.SlideX(phase[s], SlideHalf(s));
            waited[s] = 0;
            fall[s] = -1;
            // A bot picks where it will let go: near the middle of the top block, give or take.
            float err = Difficulty == 0 ? 0.06f : Difficulty == 2 ? 0.018f : 0.035f;
            if (Random.value < (Difficulty == 0 ? 0.12f : Difficulty == 2 ? 0.04f : 0.08f)) err *= 3f;   // a fumble
            botAim[s] = Random.Range(-err, err);
            botLast[s] = 0;
        }

        protected override void OnTouch(int player, Vector2 screenPos)
        {
            if (levels[player] == SeatLevels.Bot) return;   // the phone plays this seat
            Drop(player);
        }

        /// <summary>Let go of the sliding block. It lands (and is sliced) a moment later.</summary>
        void Drop(int s)
        {
            if (outOf[s] || fall[s] >= 0 || Done) return;
            var top = towers[s][towers[s].Count - 1];
            int nextCombo = combo[s] + 1;   // only used if this one is perfect
            pending[s] = StackRules.Drop(top.x, top.y, slideX[s], slideW[s], PerfectWindow(s), StartWidth(s),
                nextCombo, Forgiving(s), MinWidth);
            drops[s]++;
            fall[s] = 0;
            if (levels[s] != SeatLevels.Bot) Sfx.Play(Sfx.Id.Tap, 0.5f, 1.1f);
        }

        void Land(int s)
        {
            var r = pending[s];
            var area = areas[s];
            var col = PlayerStyle.Color(s);
            float bh = BlockH;
            bool human = levels[s] != SeatLevels.Bot;
            var at = LocalOnTower(s, slideX[s], TopY(s) + bh / 2);

            if (r.Kind == DropKind.Miss)
            {
                // The whole block tumbles away and this tower is done.
                Tumble(s, r.CutX, r.CutWidth, TopY(s) + bh / 2, Palette.Cream);
                outOf[s] = true;
                sliders[s].gameObject.SetActive(false);
                combo[s] = 0;
                Sfx.Play(Sfx.Id.Wrong, 0.9f);
                if (human) Haptics.Play(Haptics.Kind.Heavy);
                Shake(s, 18f);
                ShowOut(s);
                CheckEarlyEnd();
                return;
            }

            towers[s].Add(new Vector2(r.X, r.Width));
            Heights[s]++;
            headers[s].SetScore(Heights[s]);
            if (r.CutWidth > 0.002f) Tumble(s, r.CutX, r.CutWidth, TopY(s) - bh / 2, Palette.Lighten(col, 0.3f));

            switch (r.Kind)
            {
                case DropKind.Perfect:
                    combo[s]++;
                    perfects[s]++;
                    bestCombo[s] = Mathf.Max(bestCombo[s], combo[s]);
                    Sfx.Play(Sfx.Id.Golden, 0.6f, 1f + 0.06f * Mathf.Min(combo[s], 8), 0f);
                    Sfx.Play(Sfx.Id.Whack, 0.5f, 0.8f + 0.05f * Mathf.Min(combo[s], 8), 0f);   // the thunk, higher each perfect
                    if (human) Haptics.Double(this, Haptics.Kind.Light);
                    Fx.Flash(this, ZoneEdgeOf(s), Palette.A(Palette.Gold, 0.28f), 0.25f);
                    Fx.FloatText(this, Zones[s], ZonePoint(s, at), combo[s] >= 2 ? $"PERFECT ×{combo[s]}" : "PERFECT!",
                        Palette.Gold, Compact ? 40 : 54, 50f, 0.8f);
                    Fx.Layer?.Ring(sliders[s].position, Palette.Gold, Mathf.Max(60, r.Width * area.rect.width * 0.6f), 0.35f);
                    Burst(s, sliders[s], 10, Fx.GoldSparks, UIParticles.Kind.Star, 520, 20, 0.5f, 900);
                    break;
                case DropKind.Saved:
                    combo[s] = 0;
                    Sfx.Play(Sfx.Id.Miss, 0.8f);
                    if (human) Haptics.Play(Haptics.Kind.Medium);
                    Shake(s, 8f);
                    Fx.FloatText(this, Zones[s], ZonePoint(s, at), "SAVED!", Palette.Cream, Compact ? 36 : 46, 45f);
                    break;
                default:
                    combo[s] = 0;
                    Sfx.Play(Sfx.Id.Whack, 0.6f, 0.8f, 0.04f);   // thunk
                    Sfx.Play(Sfx.Id.Whoosh, 0.35f, 1.5f);         // the swish of the slice
                    if (human) Haptics.Play(Haptics.Kind.Light);
                    Shake(s, 3f);
                    break;
            }
            towerViews[s].Redraw();
            NewBlock(s);
            CheckEarlyEnd();
        }

        /// <summary>
        /// With company, the round ends early once every tower is finished, or when the one tower still
        /// going is already the tallest (nobody left to catch it). A survivor who is behind keeps stacking
        /// until they pass the leader, miss, or time runs out. Solo: a finished tower ends the run.
        /// </summary>
        void CheckEarlyEnd()
        {
            if (Done) return;
            int alive = -1, aliveCount = 0, bestOut = int.MinValue;
            for (int s = 0; s < PlayerCount; s++)
            {
                if (outOf[s]) bestOut = Mathf.Max(bestOut, Heights[s]);
                else { alive = s; aliveCount++; }
            }
            if (aliveCount == 0 || (PlayerCount > 1 && aliveCount == 1 && Heights[alive] > bestOut))
                Finish(Heights);
        }

        // ── Bots ───────────────────────────────────────────────────────────────────────────

        /// <summary>A bot lets go as the block passes its chosen spot (after a human-ish pause).</summary>
        void BotStep(int s)
        {
            if (fall[s] >= 0 || waited[s] < 0.4f) return;
            var top = towers[s][towers[s].Count - 1];
            float side = slideX[s] - (top.x + botAim[s]);
            // Let go as it passes the spot, or (if the spot is out of reach) after two sweeps anyway.
            if ((botLast[s] != 0 && Mathf.Sign(side) != Mathf.Sign(botLast[s])) || waited[s] > SweepSeconds(s) * 2f) Drop(s);
            else botLast[s] = side == 0 ? 0.0001f : side;
        }

        // ── View helpers ───────────────────────────────────────────────────────────────────

        /// <summary>The tower's top edge, in the tower area's local y (scroll applied).</summary>
        float TopY(int s)
        {
            var r = areas[s].rect;
            return r.yMin + towers[s].Count * BlockH - scroll[s];
        }

        /// <summary>The rail's centre line, in the tower area's local y.</summary>
        float RailY(int s) => areas[s].rect.yMax - BlockH;

        Vector2 LocalOnTower(int s, float x, float y) => new Vector2(areas[s].rect.center.x + x * areas[s].rect.width, y);

        /// <summary>A point in the tower area, as an anchored position in the zone (for floating text).</summary>
        Vector2 ZonePoint(int s, Vector2 local)
        {
            var world = areas[s].TransformPoint(local);
            var z = Zones[s];
            return (Vector2)z.InverseTransformPoint(world) - z.rect.center;
        }

        /// <summary>Keep the top of the tower in view: once it nears the rail, the tower slides down.</summary>
        void ScrollStep(int s, float dt)
        {
            float bh = BlockH, rail = RailY(s);
            float top = areas[s].rect.yMin + towers[s].Count * bh;
            float target = Mathf.Max(0, top - (rail - bh * 4.5f));
            if (Mathf.Abs(scroll[s] - target) < 0.1f) return;
            scroll[s] = Mathf.MoveTowards(scroll[s], target, dt * bh * 10f);
            towerViews[s].Redraw();
        }

        void PlaceSlider(int s)
        {
            var slider = sliders[s];
            var r = areas[s].rect;
            float bh = BlockH;
            float rail = RailY(s);
            float y = rail;
            if (fall[s] >= 0) y = Mathf.Lerp(rail, TopY(s) + bh / 2, Ease.InCubic(Mathf.Clamp01(fall[s])));
            slider.sizeDelta = new Vector2(slideW[s] * r.width, bh - 4);
            slider.anchoredPosition = new Vector2(slideX[s] * r.width, y - r.yMin);
        }

        void RefreshTimer()
        {
            int secs = Mathf.CeilToInt(TimeLeft);
            if (secs == shownSecs) return;
            bool hurry = Begun && secs <= 5;
            if (hurry && secs > 0) Sfx.Play(Sfx.Id.Tick, 1f, 1.2f, 0f);
            shownSecs = secs;
            foreach (var h in headers) h.SetTimer(secs.ToString(), hurry);
        }

        /// <summary>A cut-off piece: it tips over the edge, falls and fades.</summary>
        void Tumble(int s, float x, float width, float y, Color col)
        {
            var r = areas[s].rect;
            var box = UI.Box(areas[s], col, BlockH * 0.3f, "Cut");
            var rt = box.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width * r.width, BlockH - 4);
            rt.anchoredPosition = new Vector2(x * r.width, y - r.yMin);
            float side = x >= towers[s][towers[s].Count - 1].x ? 1f : -1f;
            StartCoroutine(TumbleRoutine(box, side));
        }

        static IEnumerator TumbleRoutine(RoundedBox box, float side)
        {
            var rt = box.rectTransform;
            var vel = new Vector2(side * 140f, 120f);
            float spin = -side * 260f, t = 0;
            const float life = 0.8f;
            while (t < life && box != null)
            {
                float dt = Time.deltaTime;
                t += dt;
                vel.y -= 2200f * dt;
                rt.anchoredPosition += vel * dt;
                rt.localEulerAngles += new Vector3(0, 0, spin * dt);
                box.color = new Color(1, 1, 1, 1f - Mathf.Clamp01((t - life * 0.5f) / (life * 0.5f)));
                yield return null;
            }
            if (box != null) Destroy(box.gameObject);
        }

        /// <summary>A finished tower: the zone dims and says how tall it got.</summary>
        void ShowOut(int s)
        {
            var z = Zones[s];
            var scrim = UI.Box(z, Palette.A(Palette.Shade, 0.3f), 0, "OutScrim");
            FullBleed(scrim.rectTransform, s);
            var label = UI.Text(z, $"TOWER DONE!\n<size=60%>{Heights[s]} high</size>", Compact ? 44 : 60, Palette.Cream, TextLook.Outline, "Out");
            label.rectTransform.localScale = Vector3.zero;
            StartCoroutine(Ease.Tween(0.3f, k => { if (label) label.rectTransform.localScale = Vector3.one * k; }, Ease.OutBack, unscaled: false));
            headers[s].Root.SetAsLastSibling();   // the score stays readable over the scrim
        }

        /// <summary>The rail, the tower (scrolled), and in solo the medal lines. Blocks below the area are cut off.</summary>
        void PaintTower(Painter p, Rect r, int s)
        {
            if (towers == null || towers[s] == null) return;
            var col = PlayerStyle.Color(s);
            float bh = BlockH;
            float cx = r.center.x, w = r.width;

            // Rail along the top.
            float rail = r.yMax - bh;
            p.RoundedRect(new Rect(r.xMin + 6, rail - 4, w - 12, 8), 4, Palette.Darken(col, 0.14f));

            var tower = towers[s];
            int n = tower.Count;
            float sway = n > 16 ? Mathf.Min(0.012f, (n - 16) * 0.001f) : 0f;
            for (int i = 0; i < n; i++)
            {
                float y0 = r.yMin + i * bh - scroll[s];
                float y1 = y0 + bh - 4;
                if (y1 <= r.yMin) continue;
                y0 = Mathf.Max(y0, r.yMin);
                if (y1 - y0 < 2f) continue;
                float lean = sway > 0 ? sway * Mathf.Sin(Time.time * 2.2f + i * 0.12f) * (i / (float)n) * (i / (float)n) : 0f;
                var b = tower[i];
                var rect = new Rect(cx + (b.x + lean - b.y / 2) * w, y0, b.y * w, y1 - y0);
                var fill = i == 0 ? Palette.Darken(col, 0.12f) : Palette.Lighten(col, i % 2 == 0 ? 0.28f : 0.4f);
                p.RoundedRect(rect, Mathf.Min(bh * 0.3f, (y1 - y0) / 2), fill);
            }

            if (PlayerCount == 1)
                for (int m = 0; m < Medals.Length; m++)
                {
                    // The line sits on top of the block that reaches that height (the base is block 0).
                    float y = r.yMin + (Medals[m] + 1) * bh - scroll[s] - 2;
                    if (y < r.yMin || y > rail - bh) continue;
                    var lineCol = Palette.A(Palette.Cream, Heights[s] >= Medals[m] ? 0.85f : 0.4f);
                    for (float x = r.xMin + 46; x < r.xMax - 8; x += 26) p.RoundedRect(new Rect(x, y - 2, 14, 4), 2, lineCol);
                    Icons.Medal(p, new Rect(r.xMin + 2, y - 20, 40, 40), 2 - m);   // bronze, silver, gold
                }
        }

        // ── Results ────────────────────────────────────────────────────────────────────────

        public override string RoundStatLine(int seat)
        {
            if (perfects == null || seat < 0 || seat >= perfects.Length) return null;
            if (drops[seat] == 0) return levels[seat] == SeatLevels.Bot ? "Bot · no drops" : "No drops";
            return perfects[seat] == 0 ? $"{drops[seat]} drops · no perfects" : $"{perfects[seat]} perfect · best ×{bestCombo[seat]}";
        }

        /// <summary>PERFECTIONIST (most perfect drops) and IN THE ZONE (longest perfect combo), to different seats.</summary>
        public override (int seat, string title)[] RoundAwards
        {
            get
            {
                if (perfects == null || PlayerCount < 2) return null;
                var list = new List<(int, string)>(2);
                int a = -1;
                for (int s = 0; s < PlayerCount; s++) if (perfects[s] > 0 && (a < 0 || perfects[s] > perfects[a])) a = s;
                if (a >= 0) list.Add((a, "PERFECTIONIST"));
                int b = -1;
                for (int s = 0; s < PlayerCount; s++) if (s != a && bestCombo[s] >= 2 && (b < 0 || bestCombo[s] > bestCombo[b])) b = s;
                if (b >= 0) list.Add((b, "IN THE ZONE"));
                return list.Count > 0 ? list.ToArray() : null;
            }
        }

        /// <summary>The game card picture: a tower of tone blocks with a white block sliding in.</summary>
        public static void Card(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            float bh = s * 0.12f, gap = s * 0.02f;
            float[] widths = { 0.62f, 0.56f, 0.5f, 0.46f };
            float[] offs = { 0f, 0.02f, -0.01f, 0.03f };
            Color[] cols = { Palette.Cream, Palette.Gold, Palette.Pink, Palette.Teal };
            float y = c.y - s * 0.4f;
            for (int i = 0; i < widths.Length; i++)
            {
                float bw = widths[i] * s;
                p.RoundedRect(new Rect(c.x + offs[i] * s - bw / 2, y, bw, bh), bh * 0.3f, cols[i]);
                y += bh + gap;
            }
            // The sliced-off bit tumbling away, and the next block sliding in.
            p.RotRect(new Vector2(c.x + s * 0.34f, c.y - s * 0.02f), new Vector2(s * 0.14f, bh), -0.5f, Palette.A(Palette.Cream, 0.75f));
            float nw = 0.42f * s;
            p.RoundedRect(new Rect(c.x + s * 0.08f - nw / 2, y + bh * 0.9f, nw, bh), bh * 0.3f, Palette.Cream);
            p.Line(new Vector2(c.x - s * 0.42f, y + bh * 1.4f), new Vector2(c.x - s * 0.24f, y + bh * 1.4f), s * 0.035f, Palette.A(Palette.Cream, 0.8f));
        }
    }
}
