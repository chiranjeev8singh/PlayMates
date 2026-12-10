using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlayMates
{
    /// <summary>
    /// Count It for 1–4 players.
    ///
    /// Moles in coloured hard hats pop up for a moment (every zone sees the very same moles), then hide,
    /// and a question appears: "How many PURPLE?" Tap the number on your pad (0–9). The first exact
    /// answer scores +2, every later exact answer +1; a wrong answer locks that pad for 1 s (try again).
    /// The round ends when everyone has scored or after 6 s, then the answer is shown on the moles.
    /// Hat colours never match a zone: purple, pink, teal and gold (white instead of gold when P4's
    /// marigold is playing). The question shows a little hat as well as the colour's name.
    /// KID seats: an exact answer is always +2, and one off still scores +1. PRO seats sometimes get
    /// "How many NOT purple?". First to 12, or the best score after 16 rounds.
    /// Solo: 10 questions, quicker is better (3 / 2 / 1 points under 2 / 4 / 6 s), wrong −1.
    /// </summary>
    public class CountItGame : MiniGame
    {
        public const int Target = 12;
        public const int MaxRounds = 16;
        public const int SoloRounds = 10;
        const float AnswerSeconds = 6f, RevealSeconds = 1.3f, LockSeconds = 1f;

        /// <summary>Where a round is: before GO, moles showing, answering, or showing the answer.</summary>
        public enum Phase { Ready, Flash, Question, Reveal }

        /// <summary>One mole of the shared flash: where it pops (0..1 of the field), its hat, and when it pops.</summary>
        public struct Mole { public Vector2 At; public int Hat; public float Delay; }

        /// <summary>A seat's question: count the <see cref="Hat"/> colour (or every other colour if <see cref="Not"/>).</summary>
        public struct Question { public int Hat; public bool Not; public int Answer; }

        public int[] Scores { get; private set; }
        protected override int[] HudScores => Scores;
        public override int ScoreTarget => PlayerCount > 1 ? Target : 0;
        public Phase State { get; private set; }
        public int Round { get; private set; }
        /// <summary>The hat colours in play this game (index = <see cref="Mole.Hat"/>).</summary>
        public Color[] Hats { get; private set; }
        public string[] HatNames { get; private set; }
        /// <summary>This round's moles, the same on every board.</summary>
        public Mole[] Moles { get; private set; } = new Mole[0];
        public Question[] Questions { get; private set; }
        /// <summary>Has this seat scored this round (and so is done)?</summary>
        public bool[] Answered { get; private set; }

        bool Solo => PlayerCount == 1;
        int[] levels;
        float clock, phaseLeft, phaseLength, questionStart;
        int exactSoFar;          // exact answers this round (the first one gets +2)
        float[] lockedUntil, botAt;
        int popped;              // moles popped so far this flash (one boop each)
        int shownSecs = -2;      // what the timer pill shows (-1 is the "-" between questions)
        // Round stats: exact answers, wrong taps, quickest exact answer.
        int[] exact, wrongs;
        float[] fastest;

        ZoneHeader[] headers;
        TextMeshProUGUI[] prompts;
        ShapeGraphic[] hatIcons, fields, bars;
        RectTransform[] cards, pads;
        ChunkyBox[][] keys;
        FreezeCover[] covers;
        Color[] keyCols;

        protected override void BuildZone(int i, RectTransform zone)
        {
            if (Scores == null)
            {
                int n = PlayerCount;
                Scores = new int[n];
                levels = PuzzleKit.Levels(n);
                Questions = new Question[n];
                Answered = new bool[n];
                lockedUntil = new float[n];
                botAt = new float[n];
                exact = new int[n]; wrongs = new int[n];
                fastest = new float[n];
                for (int s = 0; s < n; s++) { botAt[s] = -1; fastest[s] = -1; }
                Huds = headers = new ZoneHeader[n];
                prompts = new TextMeshProUGUI[n];
                hatIcons = new ShapeGraphic[n];
                fields = new ShapeGraphic[n];
                bars = new ShapeGraphic[n];
                cards = new RectTransform[n];
                pads = new RectTransform[n];
                keys = new ChunkyBox[n][];
                covers = new FreezeCover[n];
                keyCols = new Color[n];
                // Purple, pink, teal and gold: none of them a zone colour. Gold sits too close to P4's
                // marigold, so with four players it becomes white.
                Hats = new[] { Palette.Purple, Palette.Pink, Palette.Teal, n >= 4 ? Palette.Cream : Palette.Gold };
                HatNames = new[] { "PURPLE", "PINK", "TEAL", n >= 4 ? "WHITE" : "GOLD" };
                HudPips = Solo;
            }
            headers[i] = new ZoneHeader(zone, i, Compact, true, 0, hasTarget: !Solo, emblem: !Solo);
            float headerH = ZoneHeader.Height(Compact);
            var body = UI.Rect("Body", zone).Stretch(16, headerH + 8, 16, Solo ? 100 : 44);
            int seat = i;

            // The question card along the top: a hat, the words, and a thin time bar.
            float cardH = Compact ? 104 : 136;
            var card = UI.Rect("Card", body).TopStrip(cardH);
            cards[i] = card;
            UI.Chunky(card, Palette.Cream, Compact ? 26 : 34, 8, "Box");
            var icon = UI.Rect("Hat", card);
            icon.anchorMin = new Vector2(0, 0);
            icon.anchorMax = new Vector2(0, 1);
            icon.pivot = new Vector2(0, 0.5f);
            icon.offsetMin = new Vector2(10, 14);
            icon.offsetMax = new Vector2(10 + cardH - 24, -6);
            hatIcons[i] = UI.Shape(icon, (p, r) => PaintHatIcon(seat, p, r), "Icon");
            prompts[i] = UI.Text(card, "", Compact ? 30 : 42, Palette.Ink, TextLook.Plain, "Prompt");
            prompts[i].rectTransform.Stretch(cardH - 8, 16, 12, 6);
            prompts[i].textWrappingMode = TextWrappingModes.Normal;
            prompts[i].enableAutoSizing = true;
            prompts[i].fontSizeMin = 18;
            prompts[i].fontSizeMax = Compact ? 30 : 42;
            var barRT = UI.Rect("Bar", card);
            barRT.anchorMin = new Vector2(0, 0);
            barRT.anchorMax = new Vector2(1, 0);
            barRT.offsetMin = new Vector2(22, 10);
            barRT.offsetMax = new Vector2(-22, 18);
            bars[i] = UI.Shape(barRT, (p, r) => PaintBar(seat, p, r), "Fill");

            // Under it: the moles during the flash, the number pad during the question.
            var area = UI.Rect("Area", body).Stretch(0, 0, 0, cardH + 10);
            fields[i] = UI.Shape(area, (p, r) => PaintField(seat, p, r), "Field");

            var padArea = UI.Rect("PadArea", area).Stretch();
            var pad = UI.Rect("Pad", padArea);
            var fit = pad.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1.05f;   // three keys across, four down, keys a little wider than tall
            pads[i] = pad;
            keyCols[i] = PlayerStyle.Tone(i, 0.22f);
            keys[i] = new ChunkyBox[10];
            for (int d = 0; d <= 9; d++)
            {
                int col = d == 0 ? 1 : (d - 1) % 3, row = d == 0 ? 3 : (d - 1) / 3;
                var cell = UI.Rect($"Key{d}", pad).Anchor(new Vector2(col / 3f, 1 - (row + 1) / 4f), new Vector2((col + 1) / 3f, 1 - row / 4f), Compact ? 5 : 7);
                keys[i][d] = UI.Chunky(cell, keyCols[i], Compact ? 20 : 26, 10, "Box");
                var label = UI.Text(cell, d.ToString(), Compact ? 44 : 60, Palette.Cream, TextLook.Outline, "Label");
                label.rectTransform.Stretch(0, 8, 0, 0);
            }
            covers[i] = new FreezeCover(pad, Compact, Compact ? 20 : 26);
            pad.gameObject.SetActive(false);
        }

        protected override void OnStart()
        {
            State = Phase.Ready;
            for (int i = 0; i < PlayerCount; i++) prompts[i].text = "COUNT THE HATS!";
            RefreshHud();
        }

        protected override void OnBegin() => StartFlash();

        // ── Rounds ───────────────────────────────────────────────────────────────────

        /// <summary>How long the moles stay up: shorter on harder levels and as the rounds go by.</summary>
        float FlashSeconds() => Difficulty switch
        {
            0 => 2.5f,
            2 => Mathf.Max(1.0f, 1.25f - 0.03f * Round),
            _ => Mathf.Max(1.3f, 1.8f - 0.05f * Round),
        };

        /// <summary>Picks this round's moles: first how many of each colour (so every answer stays 0–9),
        /// then where they pop, on a loose 4×4 grid.</summary>
        void MakeMoles()
        {
            int total, colours;
            switch (Difficulty)
            {
                case 0: total = Random.Range(3, 6); colours = 2; break;
                case 2: total = Random.Range(7, 13); colours = 4; break;
                default: total = Random.Range(4, 9); colours = 3; break;
            }
            var counts = new int[Hats.Length];
            var order = new List<int> { 0, 1, 2, 3 };
            PuzzleKit.Shuffle(order);
            for (int k = 0; k < total; k++)
            {
                // Pick a colour that still has room (no colour, nor "all but one colour", above 9).
                int c = order[Random.Range(0, colours)];
                if (counts[c] >= 9) { k--; continue; }
                counts[c]++;
            }
            var slots = new List<int>(16);
            for (int s = 0; s < 16; s++) slots.Add(s);
            PuzzleKit.Shuffle(slots);
            var hats = new List<int>(total);
            for (int c = 0; c < counts.Length; c++)
                for (int k = 0; k < counts[c]; k++) hats.Add(c);
            PuzzleKit.Shuffle(hats);
            float popWindow = FlashSeconds() * 0.4f;
            Moles = new Mole[total];
            for (int k = 0; k < total; k++)
            {
                int s = slots[k];
                var at = new Vector2((s % 4 + 0.5f + Random.Range(-0.14f, 0.14f)) / 4f, (s / 4 + 0.5f + Random.Range(-0.14f, 0.14f)) / 4f);
                Moles[k] = new Mole { At = at, Hat = hats[k], Delay = popWindow * k / Mathf.Max(1, total - 1) };
            }
            // Questions: everyone counts the same colour (it must be one that was in play). PRO seats on
            // Normal or Hard sometimes count everything that ISN'T that colour.
            var inPlay = new List<int>();
            for (int k = 0; k < colours; k++) inPlay.Add(order[k]);
            int ask = inPlay[Random.Range(0, inPlay.Count)];
            bool notRound = Difficulty > 0 && Random.value < 0.35f;
            for (int i = 0; i < PlayerCount; i++)
            {
                bool not = notRound && levels[i] == SeatLevels.Pro && total - counts[ask] <= 9;
                Questions[i] = new Question { Hat = ask, Not = not, Answer = not ? total - counts[ask] : counts[ask] };
            }
        }

        void StartFlash()
        {
            if (Done) return;
            Round++;
            MakeMoles();
            State = Phase.Flash;
            phaseLength = phaseLeft = FlashSeconds();
            popped = 0;
            exactSoFar = 0;
            for (int i = 0; i < PlayerCount; i++)
            {
                Answered[i] = false;
                botAt[i] = -1;
                lockedUntil[i] = 0;
                covers[i].Hide();
                pads[i].gameObject.SetActive(false);
                fields[i].gameObject.SetActive(true);
                prompts[i].text = Compact ? "COUNT THEM!" : "COUNT THE HATS!";
                hatIcons[i].Redraw();
            }
            RefreshHud();
        }

        void StartQuestion()
        {
            State = Phase.Question;
            phaseLength = phaseLeft = AnswerSeconds;
            questionStart = clock;
            for (int i = 0; i < PlayerCount; i++)
            {
                fields[i].gameObject.SetActive(false);
                pads[i].gameObject.SetActive(true);
                for (int d = 0; d <= 9; d++) keys[i][d].SetFill(keyCols[i]);
                Spring.Pop(pads[i], 3f);
                var q = Questions[i];
                prompts[i].text = q.Not ? $"How many <color=#{ColorUtility.ToHtmlStringRGB(Palette.Bad)}>NOT</color>\n<b>{HatNames[q.Hat]}</b>?" : $"How many\n<b>{HatNames[q.Hat]}</b>?";
                hatIcons[i].Redraw();
                Spring.Pop(cards[i], 3f);
                if (levels[i] == SeatLevels.Bot)
                    botAt[i] = clock + PuzzleKit.BotDelay(Difficulty, 0.4f + 0.06f * Moles.Length);
            }
            Sfx.Play(Sfx.Id.Beep, 0.7f, 1.3f, 0f);
        }

        void StartReveal()
        {
            State = Phase.Reveal;
            phaseLength = phaseLeft = RevealSeconds;
            for (int i = 0; i < PlayerCount; i++)
            {
                botAt[i] = -1;
                covers[i].Hide();
                pads[i].gameObject.SetActive(false);
                fields[i].gameObject.SetActive(true);
                fields[i].Redraw();
                var q = Questions[i];
                prompts[i].text = q.Not ? $"{q.Answer} NOT {HatNames[q.Hat]}!" : $"{q.Answer} {HatNames[q.Hat]}!";
                Spring.Pop(cards[i], 4f);
            }
        }

        void NextRound()
        {
            int lastRound = Solo ? SoloRounds : MaxRounds;
            if (Round >= lastRound) { End(); return; }
            StartFlash();
        }

        // ── Play ─────────────────────────────────────────────────────────────────────

        protected override void Tick(float dt)
        {
            clock += dt;
            phaseLeft -= dt;
            for (int i = 0; i < PlayerCount; i++)
                if (covers[i].Visible && clock >= lockedUntil[i]) covers[i].Hide();
            switch (State)
            {
                case Phase.Flash:
                    // One "boop" per mole as it pops (shared by every board, so it plays once).
                    float t = phaseLength - phaseLeft;
                    while (popped < Moles.Length && t >= Moles[popped].Delay)
                    {
                        Sfx.Play(Sfx.Id.Pop, 0.45f, 1.05f + 0.05f * popped, 0.02f);
                        popped++;
                    }
                    for (int i = 0; i < PlayerCount; i++) fields[i].Redraw();
                    if (phaseLeft <= 0) StartQuestion();
                    break;
                case Phase.Question:
                    for (int i = 0; i < PlayerCount && State == Phase.Question && !Done; i++)
                        if (botAt[i] >= 0 && clock >= botAt[i]) BotMove(i);
                    if (State == Phase.Question && phaseLeft <= 0) StartReveal();
                    break;
                case Phase.Reveal:
                    if (phaseLeft <= 0) NextRound();
                    break;
            }
            for (int i = 0; i < PlayerCount; i++) bars[i].Redraw();
            RefreshHud();
        }

        protected override void OnTouch(int player, Vector2 screenPos)
        {
            if (State != Phase.Question || levels[player] == SeatLevels.Bot) return;
            for (int d = 0; d <= 9; d++)
                if (Contains(keys[player][d].rectTransform, screenPos))
                {
                    Answer(player, d);
                    return;
                }
        }

        /// <summary><paramref name="player"/> answers <paramref name="number"/>. Public for tests.</summary>
        public void Answer(int player, int number)
        {
            if (State != Phase.Question || Done || Answered[player] || clock < lockedUntil[player]) return;
            var q = Questions[player];
            int off = Mathf.Abs(number - q.Answer);
            bool kid = levels[player] == SeatLevels.Kid;
            float took = clock - questionStart;
            int pts;
            if (Solo)
            {
                // Solo: quicker is better. A KID's near miss still counts a point; a KID never loses one.
                if (off == 0) pts = took < 2f ? 3 : took < 4f ? 2 : 1;
                else if (kid && off == 1) pts = 1;
                else pts = kid ? 0 : -1;
            }
            else if (off == 0) pts = kid || exactSoFar == 0 ? 2 : 1;
            else pts = kid && off == 1 ? 1 : 0;

            bool scored = off == 0 || (kid && off == 1);
            if (scored)
            {
                Answered[player] = true;
                Scores[player] += pts;
                if (off == 0)
                {
                    exactSoFar++;
                    exact[player]++;
                    if (fastest[player] < 0 || took < fastest[player]) fastest[player] = took;
                }
                // Done for this round: the pad goes away and the card says how it went.
                prompts[player].text = off == 0 ? (Solo ? "RIGHT!" : "SPOT ON!") : "SO CLOSE! +1";
                pads[player].gameObject.SetActive(false);
                fields[player].gameObject.SetActive(true);
                fields[player].Redraw();
                PlayRight(player, number, pts, off == 0);
                headers[player].SetScore(Scores[player]);
                if (!Solo && Scores[player] >= Target) { End(); return; }
                if (AllAnswered()) StartReveal();
            }
            else
            {
                wrongs[player]++;
                Scores[player] += pts;   // solo only: −1
                lockedUntil[player] = clock + LockSeconds;
                covers[player].Show($"LOCKED {Mathf.CeilToInt(LockSeconds)}s", Palette.A(PlayerStyle.Tone(player, 0.5f), 0.55f));
                PlayWrong(player, number, pts);
                headers[player].SetScore(Scores[player]);
            }
        }

        bool AllAnswered()
        {
            for (int i = 0; i < PlayerCount; i++) if (!Answered[i]) return false;
            return true;
        }

        void BotMove(int seat)
        {
            botAt[seat] = -1;
            var q = Questions[seat];
            if (Random.value < PuzzleKit.BotMistakes(Difficulty))
            {
                int miss = q.Answer + (q.Answer == 0 || Random.value < 0.5f ? 1 : -1);
                Answer(seat, Mathf.Clamp(miss, 0, 9));
                if (!Answered[seat]) botAt[seat] = lockedUntil[seat] + PuzzleKit.BotDelay(Difficulty, 0.3f);
            }
            else Answer(seat, q.Answer);
        }

        void End()
        {
            if (Done) return;
            RefreshHud();
            Finish(Scores);
        }

        // ── Feedback ─────────────────────────────────────────────────────────────────

        void PlayRight(int player, int number, int pts, bool exactly)
        {
            if (!Shows(player)) return;
            var key = keys[player][number];
            StartCoroutine(PressKey(key, Palette.Good, keyCols[player]));
            Sfx.Play(Sfx.Id.Correct, 1f, exactly ? 1f : 0.9f);
            if (pts >= 2) Sfx.Play(Sfx.Id.Golden, 0.5f);
            if (levels[player] != SeatLevels.Bot) Haptics.Play(Haptics.Kind.Medium);
            Burst(player, key.rectTransform, 12, Fx.GoldSparks, UIParticles.Kind.Star, 600, 22, 0.5f);
            var local = (Vector2)Zones[player].InverseTransformPoint(cards[player].position);
            Fx.FloatText(this, Zones[player], local, $"+{pts}", Palette.Gold, Compact ? 58 : 76, 60f);
        }

        void PlayWrong(int player, int number, int pts)
        {
            if (!Shows(player)) return;
            var key = keys[player][number];
            StartCoroutine(PressKey(key, Palette.Bad, keyCols[player]));
            Shaker.Shake(key.rectTransform, 8f);
            Sfx.Play(Sfx.Id.Wrong, 0.8f);
            Sfx.Play(Sfx.Id.Miss, 0.6f, 0.8f);
            if (levels[player] != SeatLevels.Bot) Haptics.Play(Haptics.Kind.Error);
            Shake(player, 8f);
            if (pts < 0)
            {
                var local = (Vector2)Zones[player].InverseTransformPoint(cards[player].position);
                Fx.FloatText(this, Zones[player], local, pts.ToString(), Palette.Bad, Compact ? 50 : 64, -60f);   // losses fall
            }
        }

        IEnumerator PressKey(ChunkyBox box, Color flash, Color normal)
        {
            box.SetFill(flash);
            box.SetPress(1);
            yield return Ease.Tween(0.3f, k => { if (box) box.SetPress(1 - k); }, Ease.OutCubic, unscaled: false);
            if (box) box.SetFill(normal);
        }

        // ── Look ─────────────────────────────────────────────────────────────────────

        /// <summary>The moles: popping up one by one in the flash; in the reveal, the ones that count wear a
        /// white ring and the rest dim.</summary>
        void PaintField(int seat, Painter p, Rect r)
        {
            p.RoundedRect(r, Compact ? 24 : 32, PlayerStyle.Tone(seat, 0.12f));
            if (State != Phase.Flash && State != Phase.Reveal) return;
            float cell = Mathf.Min(r.width, r.height) / 4f;
            float rad = cell * 0.42f;
            var field = new Rect(r.center.x - cell * 2, r.center.y - cell * 2, cell * 4, cell * 4);
            float t = phaseLength - phaseLeft;
            var q = Questions[seat];
            var dim = Palette.A(PlayerStyle.Tone(seat, 0.12f), 0.65f);
            var disc = PlayerStyle.Tone(seat, 0.24f);
            foreach (var m in Moles)
            {
                var c = new Vector2(field.x + m.At.x * field.width, field.yMax - m.At.y * field.height);
                float k = State == Phase.Flash ? Mathf.Clamp01((t - m.Delay) / 0.2f) : 1f;
                if (k <= 0) continue;
                float s = Mathf.LerpUnclamped(0.2f, 1f, Ease.OutBack(k));
                p.Circle(c - new Vector2(0, rad * 0.05f), rad * s, disc);
                Icons.PaintCritterRound(p, c, rad * 0.94f * s, Icons.Critter.Mole, false, 0, Hats[m.Hat]);
                if (State != Phase.Reveal) continue;
                bool counts = (m.Hat == q.Hat) != q.Not;
                if (counts) p.Annulus(c, rad * 1.06f, rad * 0.13f, Palette.Cream);
                else p.Circle(c, rad * 1.04f, dim);
            }
        }

        /// <summary>The little mole in the asked-for hat beside the question (hidden during the flash).</summary>
        void PaintHatIcon(int seat, Painter p, Rect r)
        {
            if (State != Phase.Question && State != Phase.Reveal) return;
            var q = Questions[seat];
            float rad = Mathf.Min(r.width, r.height) * 0.46f;
            p.Circle(r.center, rad, Palette.Paper);
            Icons.PaintCritterRound(p, r.center, rad * 0.9f, Icons.Critter.Mole, false, 0, Hats[q.Hat]);
            if (q.Not)
            {
                // A red "no" slash across it.
                var d = new Vector2(rad * 0.72f, rad * 0.72f);
                p.Line(r.center - d, r.center + new Vector2(d.x, d.y), rad * 0.16f, Palette.A(Palette.Bad, 0.9f));
            }
        }

        /// <summary>A thin bar along the card's foot: how much of the flash or the answer time is left.</summary>
        void PaintBar(int seat, Painter p, Rect r)
        {
            if (State != Phase.Flash && State != Phase.Question) return;
            float h = r.height;
            p.RoundedRect(r, h / 2, PlayerStyle.Tone(seat, 0.08f));
            float k = phaseLength > 0 ? Mathf.Clamp01(phaseLeft / phaseLength) : 0f;
            if (k <= 0) return;
            var fill = State == Phase.Flash ? PlayerStyle.Color(seat) : k < 0.3f ? Palette.Bad : Palette.Gold;
            p.RoundedRect(new Rect(r.x, r.y, Mathf.Max(h, r.width * k), h), h / 2, fill);
        }

        void RefreshHud()
        {
            // The timer pill counts down the answer time (blank between questions).
            int secs = State == Phase.Question ? Mathf.CeilToInt(Mathf.Max(0, phaseLeft)) : -1;
            bool hurry = State == Phase.Question && secs <= 2;
            bool tick = secs != shownSecs;
            shownSecs = secs;
            int lastRound = Solo ? SoloRounds : MaxRounds;
            for (int i = 0; i < PlayerCount; i++)
            {
                headers[i].SetScore(Scores[i]);
                if (tick) headers[i].SetTimer(secs >= 0 ? secs.ToString() : "-", hurry);
                if (Solo) headers[i].SetPips(State == Phase.Reveal || Done ? Round : Mathf.Max(0, Round - 1), lastRound);
                else if (!Done && Shows(i)) headers[i].SetToGo(Target - Scores[i]);
                if (covers[i].Visible) covers[i].SetText($"LOCKED {Mathf.Max(1, Mathf.CeilToInt(lockedUntil[i] - clock))}s");
            }
        }

        /// <summary>The home-screen card: three moles in coloured hats and a white badge asking "how many?".</summary>
        public static void CardIcon(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            float rad = s * 0.17f;
            Icons.PaintCritterRound(p, c + new Vector2(-s * 0.24f, -s * 0.14f), rad, Icons.Critter.Mole, false, 0, Palette.Purple);
            Icons.PaintCritterRound(p, c + new Vector2(s * 0.06f, -s * 0.2f), rad, Icons.Critter.Mole, false, 0, Palette.Pink);
            Icons.PaintCritterRound(p, c + new Vector2(-s * 0.06f, s * 0.16f), rad, Icons.Critter.Mole, false, 0, Palette.Purple);
            // The badge: three tally dots.
            var b = c + new Vector2(s * 0.27f, s * 0.2f);
            p.Circle(b, s * 0.15f, Palette.Cream);
            for (int k = -1; k <= 1; k++) p.Circle(b + new Vector2(k * s * 0.07f, 0), s * 0.03f, Palette.Purple);
        }

        // ── Results ──────────────────────────────────────────────────────────────────

        public override string RoundStatLine(int seat)
        {
            if (exact == null || seat < 0 || seat >= exact.Length) return null;
            if (exact[seat] == 0) return wrongs[seat] > 0 ? $"No exact counts · {wrongs[seat]} wrong" : "No exact counts";
            return $"{exact[seat]} spot on · quickest {fastest[seat]:0.0}s";
        }

        /// <summary>QUICK COUNT for the fastest exact answer, SHARP EYES for the most exact answers.</summary>
        public override (int seat, string title)[] RoundAwards
        {
            get
            {
                if (exact == null || PlayerCount < 2) return null;
                var list = new List<(int, string)>(2);
                int quick = -1;
                for (int s = 0; s < PlayerCount; s++)
                    if (fastest[s] >= 0 && (quick < 0 || fastest[s] < fastest[quick])) quick = s;
                if (quick >= 0) list.Add((quick, "QUICK COUNT"));
                int sharp = -1;
                for (int s = 0; s < PlayerCount; s++)
                    if (s != quick && exact[s] > 0 && (sharp < 0 || exact[s] > exact[sharp])) sharp = s;
                if (sharp >= 0) list.Add((sharp, "SHARP EYES"));
                return list.Count > 0 ? list.ToArray() : null;
            }
        }
    }
}
