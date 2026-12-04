using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PlayMates
{
    /// <summary>
    /// Whack-a-Mole for 1–4 players.
    ///
    /// Every board gets the *same* pop-up sequence, so in multiplayer the fastest hands win,
    /// not the luckiest board.  mole +1 · golden mole (crown) +3, quick! · bomb −2.
    /// 30 seconds that speed up as time runs out.
    /// </summary>
    public class WhackAMoleGame : MiniGame
    {
        const float TickLength = 0.1f;
        const int PlayTicks = 300;       // 30s

        public int[] Scores { get; private set; }
        public HoleView[][] Boards { get; private set; }   // [player][hole]
        public int TicksLeft = PlayTicks;

        ZoneHeader[] headers;
        float acc;
        int lastSecond = -1;

        public static int Points(Icons.Critter k) => k switch
        {
            Icons.Critter.Golden => 3,
            Icons.Critter.Bomb => -2,
            _ => 1,
        };

        protected override void BuildZone(int i, RectTransform zone)
        {
            if (Scores == null)
            {
                Scores = new int[PlayerCount];
                Boards = new HoleView[PlayerCount][];
                headers = new ZoneHeader[PlayerCount];
            }

            // Single player: the header shares the top-left corner with the close button.
            headers[i] = new ZoneHeader(zone, i, Compact, true, PlayerCount == 1 ? 96 : 12);
            float headerH = (Compact ? 64 : 76) + 14;

            // Square lawn centred below the header.
            var area = UI.Rect("BoardArea", zone).Stretch(14, 14, 14, headerH + 6);
            var boardRT = UI.Rect("Board", area);
            var fitter = boardRT.gameObject.AddComponent<UnityEngine.UI.AspectRatioFitter>();
            fitter.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 0.95f;
            var lawn = UI.Chunky(boardRT, Palette.Grass, Compact ? 26 : 36, Compact ? 10 : 14, "Lawn");
            lawn.LipColor = Palette.Darken(Palette.GrassDark, 0.2f);
            lawn.Highlight = false;
            int seed = 11;
            UI.Shape(boardRT, (p, r) => PaintLawnDetail(p, lawn.Face, seed), "LawnDetail");

            var inner = UI.Rect("Holes", boardRT).Stretch(10, (Compact ? 10 : 14) + 10, 10, 8);
            var holes = new HoleView[9];
            for (int h = 0; h < 9; h++)
            {
                int col = h % 3, row = h / 3;   // row 0 = top
                holes[h] = HoleView.Create(inner);
                ((RectTransform)holes[h].transform).Anchor(
                    new Vector2(col / 3f, (2 - row) / 3f), new Vector2((col + 1) / 3f, (3 - row) / 3f), 2);
            }
            Boards[i] = holes;
        }

        /// <summary>Mowed stripes, grass tufts and a few flowers on the lawn's top face.</summary>
        static void PaintLawnDetail(Painter p, Rect face, int seed)
        {
            if (face.width < 10) return;
            var rnd = new System.Random(seed);
            float band = face.height / 6f;
            var stripe = new Color(1, 1, 1, 0.08f);
            for (int k = 1; k < 6; k += 2)
                p.Rect(new Rect(face.xMin + 8, face.yMin + k * band, face.width - 16, band), stripe);
            float u = face.height / 60f;
            for (int k = 0; k < 16; k++)
            {
                var at = new Vector2(face.xMin + (float)rnd.NextDouble() * face.width * 0.9f + face.width * 0.05f,
                                     face.yMin + (float)rnd.NextDouble() * face.height * 0.9f + face.height * 0.05f);
                if (k % 4 == 0)
                {
                    // Flower: five petals around a gold centre.
                    var petal = k % 8 == 0 ? Palette.Cream : Palette.Pink;
                    for (int q = 0; q < 5; q++)
                    {
                        float a = q * Mathf.PI * 2 / 5;
                        p.Circle(at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * u * 1.3f, u * 1.0f, petal);
                    }
                    p.Circle(at, u * 0.8f, Palette.Gold);
                }
                else
                {
                    // Grass tuft: three little triangle blades.
                    var g = Palette.GrassDark;
                    for (int b = -1; b <= 1; b++)
                    {
                        var foot = at + new Vector2(b * u * 0.8f, 0);
                        var tip = at + new Vector2(b * u * 1.6f, u * (b == 0 ? 2.8f : 2.0f));
                        p.Polygon(new[] { foot + new Vector2(-u * 0.45f, 0), foot + new Vector2(u * 0.45f, 0), tip }, g);
                    }
                }
            }
        }

        protected override void OnStart() => RefreshLabels();

        void RefreshLabels()
        {
            int secs = Mathf.CeilToInt(TicksLeft / 10f);
            bool hurry = Begun && secs <= 5;
            for (int i = 0; i < PlayerCount; i++)
            {
                headers[i].SetTimer(secs.ToString(), hurry);
                headers[i].SetScore(Scores[i]);
            }
            if (hurry && secs != lastSecond && secs > 0) Sfx.Play(Sfx.Id.Tick, 1f, 1.2f, 0f);
            lastSecond = secs;
        }

        protected override void Tick(float dt)
        {
            acc += dt;
            while (acc >= TickLength && !Done)
            {
                acc -= TickLength;
                Step();
            }
        }

        /// <summary>One 0.1s game tick. Public so tests can drive the game deterministically.</summary>
        public void Step()
        {
            TicksLeft--;
            float progress = 1f - (float)TicksLeft / PlayTicks;   // 0 → 1

            foreach (var b in Boards)
                foreach (var hv in b)
                    if (hv.Up && --hv.Ttl <= 0) hv.Duck();
            Spawn(progress);
            RefreshLabels();

            if (TicksLeft <= 0) Finish(Scores);
        }

        /// <summary>Pops one critter into the same hole on every board, getting faster over time.</summary>
        void Spawn(float progress)
        {
            float chance = 0.12f + 0.2f * progress;        // ~1.2/s → ~3.2/s
            int maxUp = 2 + (int)(progress * 2.5f);       // 2 → 4 at once
            if (Random.value >= chance) return;
            if (Boards.Any(b => b.Count(h => h.Up) >= maxUp)) return;

            var free = new List<int>();
            for (int h = 0; h < 9; h++)
                if (Boards.All(b => !b[h].Up)) free.Add(h);
            if (free.Count == 0) return;
            int slot = free[Random.Range(0, free.Count)];

            float roll = Random.value;
            var kind = roll < 0.08f ? Icons.Critter.Golden : roll < 0.28f ? Icons.Critter.Bomb : Icons.Critter.Mole;
            int baseTtl = (int)(16 - 8 * progress);        // 1.6s → 0.8s on screen
            int ttl = kind == Icons.Critter.Golden ? baseTtl * 2 / 3 : baseTtl + Random.Range(-2, 3);

            foreach (var b in Boards) b[slot].PopUp(kind, Mathf.Max(4, ttl));
            Sfx.Play(Sfx.Id.Pop, 0.45f, kind == Icons.Critter.Golden ? 1.3f : 1f);
        }

        protected override void OnTouch(int player, Vector2 screenPos)
        {
            foreach (var hv in Boards[player])
                if (Contains(hv.Rect, screenPos))
                {
                    WhackHole(player, hv);
                    return;
                }
        }

        /// <summary>Whack hole <paramref name="hole"/> on <paramref name="player"/>'s board. Public for tests.</summary>
        public void WhackHole(int player, int hole) => WhackHole(player, Boards[player][hole]);

        void WhackHole(int player, HoleView hv)
        {
            if (!hv.Up || hv.Hit)
            {
                // Miss: a little puff of dirt.
                Sfx.Play(Sfx.Id.Miss, 0.7f);
                Burst(player, hv.Rect, 5, new[] { Palette.DirtLight, Palette.Dirt }, UIParticles.Kind.Circle, 260, 14, 0.35f, 900, 160);
                return;
            }
            int pts = Points(hv.Kind);
            Scores[player] += pts;
            hv.Whack();
            headers[player].SetScore(Scores[player]);
            var at = hv.CritterRect;
            var zone = Zones[player];
            var local = (Vector2)zone.InverseTransformPoint(hv.Rect.position) + new Vector2(0, hv.Rect.rect.height * 0.15f);

            switch (hv.Kind)
            {
                case Icons.Critter.Bomb:
                    Sfx.Play(Sfx.Id.Boom);
                    Haptics.Play(Haptics.Kind.Error);
                    Burst(player, hv.Rect, 24, Fx.Fire, UIParticles.Kind.Circle, 700, 26, 0.55f, 300);
                    Burst(player, hv.Rect, 10, Fx.SmokeCols, UIParticles.Kind.Smoke, 220, 30, 0.9f, -200);
                    Fx.Layer?.Ring(hv.Rect.position, Palette.Bad, hv.Rect.rect.width * 0.9f, 0.4f);
                    Fx.Flash(this, zone, Palette.A(Palette.Bad, 0.55f), 0.35f);
                    Shake(player, 26f);
                    Fx.FloatText(this, zone, local, "-2", Palette.Bad, Compact ? 50 : 64, 55f);
                    break;
                case Icons.Critter.Golden:
                    Sfx.Play(Sfx.Id.Golden);
                    Sfx.Play(Sfx.Id.Whack, 0.6f);
                    Haptics.Play(Haptics.Kind.Heavy);
                    Burst(player, at, 20, Fx.GoldSparks, UIParticles.Kind.Star, 750, 26, 0.7f);
                    Fx.Layer?.Ring(hv.Rect.position, Palette.Gold, hv.Rect.rect.width * 0.8f);
                    Shake(player, 8f);
                    Fx.FloatText(this, zone, local, "+3", Palette.Gold, Compact ? 58 : 74, 55f);
                    break;
                default:
                    Sfx.Play(Sfx.Id.Whack, 1f, 1f + 0.04f * Mathf.Min(Scores[player], 10));
                    Haptics.Play(Haptics.Kind.Medium);
                    Burst(player, at, 10, Fx.HitStars, UIParticles.Kind.Star, 560, 22, 0.5f);
                    Fx.Layer?.Ring(hv.Rect.position, Palette.Cream, hv.Rect.rect.width * 0.65f, 0.3f);
                    Shake(player, 5f);
                    Fx.FloatText(this, zone, local, "+1", Palette.Cream, Compact ? 50 : 62, 55f);
                    break;
            }
        }
    }
}
