using System.Collections.Generic;
using UnityEngine;

namespace PlayMates
{
    /// <summary>
    /// Snap Slap for 1–4 players. Cards flip one by one onto a shared pile in the middle of the phone;
    /// slap your own zone the moment the new card matches the one under it (same critter, or same colour).
    /// First slap on a match +1 · a slap with no match −1 (never below 0), and that player sits out the
    /// next card · nobody slaps: nothing happens.
    /// With company it's first to <see cref="Target"/>, or the highest score when the 60 s run out.
    /// Solo is 45 s against the clock: beat your best.
    /// The difficulty slider is the spec's KID / NORMAL / PRO: slower flips and critter-only matches on
    /// Easy; faster flips, hat-colour decoys and the odd quick double flip on Hard.
    /// Cards come from a seeded generator and the round lives in plain fields (<see cref="Top"/>,
    /// <see cref="FlipNo"/>, <see cref="LockedUntil"/>...), so a Wi-Fi host could share it later.
    /// </summary>
    public class SnapSlapGame : MiniGame
    {
        public const int Target = 10;
        const float MultiSeconds = 60f, SoloSeconds = 45f;

        /// <summary>One card: a critter on a colour panel. A mole also wears a hard hat: white, or on PRO
        /// sometimes the colour of the card underneath, as a decoy (only the panel's colour counts).</summary>
        public struct Card
        {
            public int Critter;   // index into Critters
            public int Colour;    // index into CardColors
            public int Hat;       // a mole's hat: -1 white, else a CardColors index
        }

        static readonly Icons.Critter[] Critters = { Icons.Critter.Mole, Icons.Critter.Golden, Icons.Critter.Bomb, Icons.Critter.Steel };
        static readonly Color[] CardColors = { Palette.Pink, Palette.Purple, Palette.Teal, Palette.Orange };

        // ── The round, in plain fields ───────────────────────────────────────────────────
        public int[] Scores { get; private set; }
        protected override int[] HudScores => Scores;
        /// <summary>Seeds the card generator. Set before Init to replay a round (0: pick one).</summary>
        public int Seed;
        /// <summary>The card on top of the pile, and the one under it (when <see cref="HasTop"/> / <see cref="HasUnder"/>).</summary>
        public Card Top, Under;
        public bool HasTop, HasUnder;
        /// <summary>How many cards have flipped this round.</summary>
        public int FlipNo { get; private set; }
        /// <summary>Who took the card on top (-1: nobody yet).</summary>
        public int ClaimedBy { get; private set; } = -1;
        /// <summary>Seconds until the next card flips.</summary>
        public float FlipIn { get; private set; }
        public float TimeLeft { get; private set; }
        /// <summary>Per seat: locked out while <see cref="FlipNo"/> is below this (a wrong slap).</summary>
        public int[] LockedUntil { get; private set; }
        System.Random rng;
        float clock;        // game time since GO (stops while paused)
        float flipAt;       // clock when the top card landed
        float sweepIn;      // > 0: the snapped pile slides to its winner in this many seconds
        int shownSecs = -1;

        public override int ScoreTarget => PlayerCount > 1 ? Target : 0;
        public override bool UsesCentre => true;

        float FlipSeconds => Difficulty switch { 0 => 1.8f, 2 => 0.7f, _ => 1.2f };
        int ColoursInPlay => Difficulty == 0 ? 3 : 4;
        float MatchChance => Difficulty switch { 0 => 0.42f, 2 => 0.34f, _ => 0.38f };
        /// <summary>A match: the same critter, or (not on Easy) the same colour.</summary>
        bool IsMatch(Card a, Card b) => a.Critter == b.Critter || (Difficulty != 0 && a.Colour == b.Colour);
        /// <summary>True while a wrong slap keeps this seat out.</summary>
        public bool IsLocked(int seat) => FlipNo < LockedUntil[seat];

        // Round stats per seat, for the results.
        int[] slaps, snaps, wrong, late;
        float[] fastest;   // quickest snap after its card landed, in seconds (0: none yet)

        ZoneHeader[] headers;
        RectTransform[] pads;
        ShapeGraphic[] padShapes;
        Vector2 cardSize;
        RectTransform pile;
        readonly CardView[] views = new CardView[3];
        int topView = -1, underView = -1;   // which views show Top and Under (-1: none)
        float PileY => SoloLayout ? 0.6f : 0.5f;

        protected override void BuildZone(int i, RectTransform zone)
        {
            if (Scores == null)
            {
                int n = PlayerCount;
                Scores = new int[n];
                LockedUntil = new int[n];
                slaps = new int[n]; snaps = new int[n]; wrong = new int[n]; late = new int[n];
                fastest = new float[n];
                Huds = headers = new ZoneHeader[n];
                pads = new RectTransform[n];
                padShapes = new ShapeGraphic[n];
                cardSize = Compact ? new Vector2(118, 165) : SoloLayout ? new Vector2(180, 252) : new Vector2(150, 210);
                TimeLeft = n > 1 ? MultiSeconds : SoloSeconds;
            }
            headers[i] = new ZoneHeader(zone, i, Compact, true, 0, hasTarget: PlayerCount > 1, emblem: PlayerCount > 1);
            float headerH = ZoneHeader.Height(Compact);

            // The slap pad fills the zone between the header and the pile (which reaches in from the seam).
            float reach = cardSize.y * 0.62f + 14;
            var area = UI.Rect("PadArea", zone);
            if (SoloLayout)
            {
                area.anchorMin = Vector2.zero;
                area.anchorMax = new Vector2(1, PileY);
                area.offsetMin = new Vector2(16, headerH + 10);
                area.offsetMax = new Vector2(-16, -reach);
            }
            else area.Stretch(16, headerH + 10, 16, reach);
            var pad = UI.Rect("Pad", area);
            var fit = pad.gameObject.AddComponent<UnityEngine.UI.AspectRatioFitter>();
            fit.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1f;
            pads[i] = pad;
            int seat = i;
            padShapes[i] = UI.Shape(pad, (p, r) => PaintPad(p, r, seat), "Hand");
        }

        protected override void OnStart()
        {
            rng = new System.Random(Seed != 0 ? Seed : Random.Range(1, int.MaxValue));

            // The pile sits on the seam, over every zone, so all players share it.
            pile = UI.Rect("Pile", transform);
            pile.anchorMin = pile.anchorMax = new Vector2(0.5f, PileY);
            pile.sizeDelta = new Vector2(cardSize.x * 1.8f, cardSize.y * 1.2f);
            for (int k = 0; k < views.Length; k++) views[k] = new CardView(pile, cardSize, $"Card{k}");
            // A face-down card waits on the pile through the countdown.
            views[0].Show(default, true);
            views[0].Jump(Vector2.zero, -4, 1, 1);
            Refresh();
        }

        protected override void OnBegin() => Flip();

        protected override void Update()
        {
            base.Update();
            foreach (var v in views) v?.Step(Time.deltaTime);
        }

        protected override void Tick(float dt)
        {
            clock += dt;
            TimeLeft -= dt;
            if (TimeLeft <= 0)
            {
                TimeLeft = 0;
                Refresh();
                End();
                return;
            }
            if (sweepIn > 0 && (sweepIn -= dt) <= 0) Sweep();
            FlipIn -= dt;
            if (FlipIn <= 0) Flip();
            Refresh();
        }

        /// <summary>The next card: a match on the card on top about <see cref="MatchChance"/> of the time.</summary>
        Card Deal()
        {
            bool wantMatch = HasTop && rng.NextDouble() < MatchChance;
            var c = new Card { Hat = -1 };
            for (int tries = 0; tries < 40; tries++)
            {
                c.Critter = rng.Next(Critters.Length);
                c.Colour = rng.Next(ColoursInPlay);
                if (!HasTop || IsMatch(c, Top) == wantMatch) break;
            }
            // PRO decoy: a mole that matches nothing, wearing a hat in the colour underneath.
            if (Difficulty == 2 && HasTop && c.Critter == 0 && !IsMatch(c, Top) && rng.NextDouble() < 0.5) c.Hat = Top.Colour;
            return c;
        }

        /// <summary>Flips the next card onto the pile. Public so tests can drive the game.</summary>
        public void Flip()
        {
            if (Done) return;
            FlipNo++;
            var next = Deal();
            HasUnder = HasTop;
            if (HasTop) Under = Top;
            Top = next;
            HasTop = true;
            ClaimedBy = -1;
            flipAt = clock;
            FlipIn = FlipSeconds;
            // PRO: now and then a quick second flip (only over a card that wasn't a match, so no snap is stolen).
            if (Difficulty == 2 && !(HasUnder && IsMatch(Top, Under)) && rng.NextDouble() < 0.15) FlipIn = 0.35f;

            ShowFlip();
            Sfx.Play(Sfx.Id.Whoosh, 0.45f, 1.35f);
            Sfx.Play(Sfx.Id.Tick, 0.35f, 1.1f);
            Haptics.Play(Haptics.Kind.Light);
            for (int i = 0; i < PlayerCount; i++) padShapes[i].Redraw();   // a lock may have just run out
        }

        /// <summary>A slap by <paramref name="player"/> on the card on top. Public for tests.</summary>
        public void Slap(int player)
        {
            if (Done || !Begun || !HasTop) return;
            if (ClaimedBy == player) return;   // a double tap on the card you just took
            Spring.Squash(pads[player], 6f);
            if (ClaimedBy >= 0)
            {
                // Somebody got there first: no harm done.
                late[player]++;
                Sfx.Play(Sfx.Id.Miss, 0.6f);
                Say(player, "TOO LATE", PlayerStyle.Tone(player, 0.45f), 0.8f);
                return;
            }
            if (IsLocked(player))
            {
                Sfx.Play(Sfx.Id.Miss, 0.5f, 0.8f);
                Shake(player, 6f);
                Say(player, "LOCKED", PlayerStyle.Tone(player, 0.45f), 0.8f);
                return;
            }
            slaps[player]++;
            Sfx.Play(Sfx.Id.Whack, 0.9f);
            if (HasUnder && IsMatch(Top, Under)) Snap(player);
            else Miss(player);
        }

        protected override void OnTouch(int player, Vector2 screenPos) => Slap(player);

        /// <summary>First on a match: +1, sparkles round the pile, and the pile slides to the winner.</summary>
        void Snap(int player)
        {
            ClaimedBy = player;
            Scores[player]++;
            snaps[player]++;
            float react = clock - flipAt;
            if (fastest[player] <= 0 || react < fastest[player]) fastest[player] = react;
            // The pile goes to the winner, then a fresh pile starts.
            sweepIn = 0.4f;
            FlipIn = Mathf.Max(FlipIn, 0.95f);

            Sfx.Play(Sfx.Id.Correct);
            Haptics.Play(Haptics.Kind.Heavy);
            if (Fx.Layer != null)
            {
                Fx.Layer.Burst(pile.position, 22, Fx.GoldSparks, UIParticles.Kind.Star, 700, 24, 0.7f, 0);
                Fx.Layer.Ring(pile.position, Palette.Gold, cardSize.x * 1.1f, 0.4f);
            }
            Spring.Pop(pads[player], 8f);
            Burst(player, pads[player], 10, Fx.HitStars, UIParticles.Kind.Star, 560, 22, 0.5f);
            Say(player, "SNAP! +1", Palette.Gold, 1.1f);
            for (int q = 0; q < PlayerCount; q++)
                if (q != player) Say(q, "TOO LATE", PlayerStyle.Tone(q, 0.45f), 0.8f);
            headers[player].SetScore(Scores[player]);
            if (PlayerCount > 1 && Scores[player] >= Target) End();   // the winning slap ends it, not the next tick
        }

        /// <summary>A slap with no match: −1 (never below 0), and this seat sits out the next card.</summary>
        void Miss(int player)
        {
            wrong[player]++;
            Scores[player] = Mathf.Max(0, Scores[player] - 1);
            LockedUntil[player] = FlipNo + 2;   // out for the rest of this card and all of the next
            padShapes[player].Redraw();
            Sfx.Play(Sfx.Id.Wrong);
            Haptics.Play(Haptics.Kind.Error);
            Shake(player, 16f);
            Say(player, "-1  LOCKED", Palette.Cream, 1f);
            headers[player].SetScore(Scores[player]);
        }

        /// <summary>Floating text in a seat's zone, just above its pad, the right way up for that player.</summary>
        void Say(int player, string text, Color col, float duration)
        {
            var zone = Zones[player];
            var at = (Vector2)zone.InverseTransformPoint(pads[player].position) + new Vector2(0, pads[player].rect.height * 0.32f);
            Fx.FloatText(this, zone, at, text, col, Compact ? 42 : 56, 50f, duration);
        }

        void End()
        {
            if (Done) return;
            foreach (var v in views) v.FadeOut();
            Finish(Scores);
        }

        void Refresh()
        {
            int secs = Mathf.CeilToInt(TimeLeft);
            bool timerChanged = secs != shownSecs;
            if (timerChanged && Begun && secs <= 5 && secs > 0) Sfx.Play(Sfx.Id.Tick, 1f, 1.2f, 0);
            shownSecs = secs;
            for (int i = 0; i < PlayerCount; i++)
            {
                if (timerChanged) headers[i].SetTimer(secs.ToString(), Begun && secs <= 5);
                headers[i].SetScore(Scores[i]);
                if (PlayerCount > 1 && !Done) headers[i].SetToGo(Target - Scores[i]);
            }
        }

        // ── The pile ────────────────────────────────────────────────────────────────────

        Vector2 TopSpot => new Vector2(cardSize.x * 0.36f, 0);
        Vector2 UnderSpot => new Vector2(-cardSize.x * 0.36f, 0);

        /// <summary>The new top card drops onto the pile; the old top slides over to be the card underneath.</summary>
        void ShowFlip()
        {
            int free = 0;
            while (free == topView || free == underView) free++;
            if (underView >= 0) views[underView].Go(UnderSpot - new Vector2(cardSize.x * 0.12f, 0), -12, 0.9f, 0);
            if (topView >= 0) views[topView].Go(UnderSpot, -7, 1, 1);
            underView = topView;
            // The first card flips over the face-down one from the countdown (view 0, never "top").
            topView = free;
            var v = views[free];
            v.Show(Top, false);
            v.Jump(TopSpot + new Vector2(0, cardSize.y * 0.08f), 24, 1.45f, 0);
            v.Go(TopSpot, 5, 1, 1);
            v.Root.SetAsLastSibling();
        }

        /// <summary>The snapped pile slides into the winner's zone and fades; the next card starts a new pile.</summary>
        void Sweep()
        {
            sweepIn = 0;
            HasTop = HasUnder = false;
            if (ClaimedBy < 0) return;
            var zone = Zones[ClaimedBy];
            Vector2 to = pile.InverseTransformPoint(zone.TransformPoint(zone.rect.center));
            if (topView >= 0) views[topView].Go(to, 0, 0.45f, 0);
            if (underView >= 0) views[underView].Go(to, 0, 0.45f, 0);
            topView = underView = -1;
            Sfx.Play(Sfx.Id.Whoosh, 0.5f, 0.9f);
        }

        // ── Art ─────────────────────────────────────────────────────────────────────────

        /// <summary>The seat's slap pad: a tone disc with a big white hand; padlocked while locked out.</summary>
        void PaintPad(Painter p, Rect r, int seat)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            bool locked = LockedUntil != null && IsLocked(seat);
            p.Circle(c, s * 0.48f, PlayerStyle.Tone(seat, locked ? 0.3f : 0.12f));
            var handRect = new Rect(c.x - s * 0.34f, c.y - s * 0.34f, s * 0.68f, s * 0.68f);
            PaintHand(p, handRect, locked ? PlayerStyle.Tone(seat, 0.45f) : Palette.Cream);
            if (locked) PaintLock(p, new Rect(c.x - s * 0.17f, c.y - s * 0.2f, s * 0.34f, s * 0.34f), Palette.Cream, PlayerStyle.Tone(seat, 0.45f));
        }

        /// <summary>An open hand, palm towards you, fingers up: the slap.</summary>
        public static void PaintHand(Painter p, Rect r, Color col)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center + new Vector2(s * 0.03f, -s * 0.08f);
            p.RoundedRect(new Rect(c.x - s * 0.25f, c.y - s * 0.32f, s * 0.5f, s * 0.42f), s * 0.16f, col);
            float w = s * 0.11f;
            float[] len = { 0.3f, 0.38f, 0.36f, 0.28f };
            for (int k = 0; k < 4; k++)
            {
                float x = c.x - s * 0.18f + k * s * 0.12f;
                p.RoundedRect(new Rect(x - w / 2, c.y - s * 0.04f, w, (len[k] + 0.04f) * s), w / 2, col);
            }
            // The thumb, leaning out to the left.
            float a = 0.75f;
            var tc = c + new Vector2(-s * 0.29f, -s * 0.1f);
            var up = new Vector2(-Mathf.Sin(a), Mathf.Cos(a));
            p.RotRect(tc, new Vector2(w * 1.05f, s * 0.24f), a, col);
            p.Circle(tc + up * s * 0.12f, w * 0.52f, col);
        }

        /// <summary>A small padlock: a ring shackle over a rounded body with a keyhole.</summary>
        static void PaintLock(Painter p, Rect r, Color col, Color hole)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            var body = new Rect(c.x - s * 0.4f, c.y - s * 0.42f, s * 0.8f, s * 0.56f);
            p.Ring(new Vector2(c.x, body.yMax), s * 0.24f, s * 0.11f, col);
            p.RoundedRect(body, s * 0.12f, col);
            p.Circle(new Vector2(c.x, body.center.y + s * 0.04f), s * 0.08f, hole);
            p.Rect(new Rect(c.x - s * 0.035f, body.center.y - s * 0.14f, s * 0.07f, s * 0.16f), hole);
        }

        /// <summary>A small upright card (for the game card and help rows): white edge, colour panel, one critter.</summary>
        static void PaintMiniCard(Painter p, Vector2 c, float w, int critter, int colour)
        {
            float h = w * 1.4f, rad = w * 0.14f, e = w * 0.08f;
            var r = new Rect(c.x - w / 2, c.y - h / 2, w, h);
            p.RoundedRect(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), rad + 3, Palette.A(Palette.Ink, 0.15f));
            p.RoundedRect(r, rad, Palette.Cream);
            var col = CardColors[colour];
            p.RoundedRect(new Rect(r.x + e, r.y + e, r.width - 2 * e, r.height - 2 * e), rad * 0.7f, col);
            p.Circle(c, w * 0.33f, Palette.Lighten(col, 0.28f));
            var kind = Critters[critter];
            Icons.PaintCritterRound(p, c, w * 0.3f, kind, false, 0, kind == Icons.Critter.Mole ? Palette.Cream : (Color?)null);
        }

        /// <summary>The game card: two cards side by side, a match (same critter), and a slapping hand.</summary>
        public static void PaintCardIcon(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            PaintMiniCard(p, c + new Vector2(-s * 0.17f, s * 0.04f), s * 0.42f, 0, 1);
            PaintMiniCard(p, c + new Vector2(s * 0.17f, s * 0.0f), s * 0.42f, 0, 3);
            PaintHand(p, new Rect(c.x + s * 0.06f, c.y - s * 0.5f, s * 0.42f, s * 0.42f), Palette.Gold);
        }

        /// <summary>Help row: two cards with the same critter.</summary>
        public static void PaintSameCritter(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            PaintMiniCard(p, r.center + new Vector2(-s * 0.2f, 0), s * 0.38f, 2, 0);
            PaintMiniCard(p, r.center + new Vector2(s * 0.2f, 0), s * 0.38f, 2, 2);
        }

        /// <summary>Help row: two cards of the same colour.</summary>
        public static void PaintSameColour(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            PaintMiniCard(p, r.center + new Vector2(-s * 0.2f, 0), s * 0.38f, 1, 3);
            PaintMiniCard(p, r.center + new Vector2(s * 0.2f, 0), s * 0.38f, 3, 3);
        }

        /// <summary>Help row: a padlock (a wrong slap locks you out).</summary>
        public static void PaintLockIcon(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            p.Circle(c, s * 0.42f, Palette.Bad);
            PaintLock(p, new Rect(c.x - s * 0.22f, c.y - s * 0.24f, s * 0.44f, s * 0.44f), Palette.Cream, Palette.Bad);
        }

        // ── Results ─────────────────────────────────────────────────────────────────────

        public override string RoundStatLine(int seat)
        {
            if (slaps == null || seat < 0 || seat >= slaps.Length) return null;
            if (slaps[seat] == 0) return late[seat] > 0 ? "Always just too late!" : "No slaps";
            string line = $"{snaps[seat]} snaps · {wrong[seat]} wrong";
            if (fastest[seat] > 0) line += $" · best {fastest[seat]:0.00}s";
            return line;
        }

        /// <summary>Up to three fun awards, each to a different player where possible:
        /// QUICKEST HANDS (fastest snap), SHARP EYES (fewest wrong slaps), TRIGGER HAPPY (most wrong slaps).</summary>
        public override (int seat, string title)[] RoundAwards
        {
            get
            {
                if (slaps == null || PlayerCount < 2) return null;
                int n = PlayerCount;
                var given = new bool[n];
                var list = new List<(int, string)>(3);
                void Give(string title, System.Func<int, float> value, float min)
                {
                    if (list.Count >= Mathf.Min(3, n)) return;
                    int pick = -1;
                    for (int s = 0; s < n; s++)
                        if (!given[s] && value(s) >= min && (pick < 0 || value(s) > value(pick))) pick = s;
                    if (pick < 0) return;
                    given[pick] = true;
                    list.Add((pick, title));
                }
                Give("QUICKEST HANDS", s => fastest[s] > 0 ? 1f / fastest[s] : -1f, 0f);
                Give("SHARP EYES", s => slaps[s] >= 3 ? (float)snaps[s] / slaps[s] : -1f, 0.75f);
                Give("TRIGGER HAPPY", s => wrong[s], 2);
                return list.Count > 0 ? list.ToArray() : null;
            }
        }

        /// <summary>
        /// One card on the pile: a white edge round a colour panel with the same critter at each end, the
        /// far one upside down (like a court card), so it reads the right way up from either side of the
        /// phone. It glides towards where it's told to go; a face-down card shows its back.
        /// </summary>
        sealed class CardView
        {
            public readonly RectTransform Root;
            readonly CanvasGroup group;
            readonly ShapeGraphic face, low, high;
            Card card;
            bool faceDown = true;
            // Where it is and where it's heading (pile space): position, tilt in degrees, scale, alpha.
            Vector2 pos, toPos;
            float angle, toAngle, scale = 1, toScale = 1, alpha, toAlpha;

            public CardView(RectTransform parent, Vector2 size, string name)
            {
                Root = UI.Rect(name, parent);
                Root.anchorMin = Root.anchorMax = new Vector2(0.5f, 0.5f);
                Root.sizeDelta = size;
                group = Root.gameObject.AddComponent<CanvasGroup>();
                group.blocksRaycasts = false;
                group.interactable = false;
                face = UI.Shape(Root, PaintFace, "Face");
                var lowRT = UI.Rect("Near", Root).Anchor(Vector2.zero, new Vector2(1, 0.5f));
                low = UI.Shape(lowRT, PaintEnd, "Critter");
                var highRT = UI.Rect("Far", Root).Anchor(new Vector2(0, 0.5f), Vector2.one);
                highRT.localEulerAngles = new Vector3(0, 0, 180);   // faces the players on the other side
                high = UI.Shape(highRT, PaintEnd, "Critter");
                Jump(Vector2.zero, 0, 1, 0);
            }

            public void Show(Card c, bool down)
            {
                card = c;
                faceDown = down;
                face.Redraw();
                low.Redraw();
                high.Redraw();
            }

            /// <summary>Put it straight there.</summary>
            public void Jump(Vector2 p, float a, float s, float al)
            {
                pos = toPos = p;
                angle = toAngle = a;
                scale = toScale = s;
                alpha = toAlpha = al;
                Apply();
            }

            /// <summary>Glide there over the next few frames.</summary>
            public void Go(Vector2 p, float a, float s, float al)
            {
                toPos = p;
                toAngle = a;
                toScale = s;
                toAlpha = al;
            }

            public void FadeOut()
            {
                toAlpha = 0;
                toScale = scale * 0.85f;
            }

            public void Step(float dt)
            {
                if (pos == toPos && Mathf.Approximately(alpha, toAlpha) && Mathf.Approximately(scale, toScale) && Mathf.Approximately(angle, toAngle)) return;
                float k = 1f - Mathf.Exp(-dt * 16f);
                pos = Vector2.Lerp(pos, toPos, k);
                angle = Mathf.Lerp(angle, toAngle, k);
                scale = Mathf.Lerp(scale, toScale, k);
                alpha = Mathf.Lerp(alpha, toAlpha, k);
                if ((pos - toPos).sqrMagnitude < 0.01f) pos = toPos;
                if (Mathf.Abs(alpha - toAlpha) < 0.003f) alpha = toAlpha;
                if (Mathf.Abs(scale - toScale) < 0.001f) scale = toScale;
                if (Mathf.Abs(angle - toAngle) < 0.05f) angle = toAngle;
                Apply();
            }

            void Apply()
            {
                Root.anchoredPosition = pos;
                Root.localEulerAngles = new Vector3(0, 0, angle);
                Root.localScale = Vector3.one * scale;
                group.alpha = alpha;
            }

            void PaintFace(Painter p, Rect r)
            {
                float rad = r.width * 0.13f, e = r.width * 0.07f;
                p.RoundedRect(new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8), rad + 4, Palette.A(Palette.Ink, 0.18f));   // soft rim, the same from every side
                p.RoundedRect(r, rad, Palette.Cream);
                var inner = new Rect(r.x + e, r.y + e, r.width - 2 * e, r.height - 2 * e);
                if (faceDown)
                {
                    // The back: navy with a soft dot pattern and a gold star.
                    p.RoundedRect(inner, rad * 0.7f, Palette.Ink);
                    float step = inner.width / 4f;
                    for (float y = inner.yMin + step * 0.5f; y < inner.yMax; y += step)
                        for (float x = inner.xMin + step * 0.5f; x < inner.xMax; x += step)
                            p.Circle(new Vector2(x, y), step * 0.16f, Palette.A(Palette.Cream, 0.12f));
                    p.Star(inner.center, inner.width * 0.24f, inner.width * 0.1f, Palette.Gold, 5);
                    return;
                }
                var col = CardColors[card.Colour];
                p.RoundedRect(inner, rad * 0.7f, col);
                // A faint line across the middle: the card has two ends.
                p.Rect(new Rect(inner.x + e, inner.center.y - 1.5f, inner.width - 2 * e, 3f), Palette.A(Palette.Darken(col, 0.3f), 0.6f));
            }

            void PaintEnd(Painter p, Rect r)
            {
                if (faceDown) return;
                var col = CardColors[card.Colour];
                float rad = Mathf.Min(r.width, r.height) * 0.36f;
                var c = r.center;
                p.Circle(c, rad * 1.08f, Palette.Lighten(col, 0.28f));
                var kind = Critters[card.Critter];
                Color? hat = null;
                if (kind == Icons.Critter.Mole) hat = card.Hat >= 0 ? CardColors[card.Hat] : Palette.Cream;
                Icons.PaintCritterRound(p, c, rad, kind, false, 0, hat);
            }
        }
    }
}
