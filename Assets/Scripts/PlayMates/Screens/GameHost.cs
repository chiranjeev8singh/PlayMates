using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PlayMates
{
    /// <summary>Runs one game, then celebrates the results with Play Again / Home.</summary>
    public class GameHost : MonoBehaviour
    {
        public event Action Closed;
        /// <summary>Back to this game's intro to change the level or series length.</summary>
        public event Action ChangeSetup;
        public MiniGame Game { get; private set; }
        public GameInfo Info { get; private set; }
        public int PlayerCount { get; private set; }
        /// <summary>The results overlay, while it is showing.</summary>
        public RectTransform Results => results;

        RectTransform area, results, pauseSheet;
        Pressable close;
        RectTransform closeRT;
        /// <summary>The pause sheet, while it is open.</summary>
        public RectTransform PauseSheet => pauseSheet;
        UIParticles fx;

        public int Difficulty { get; private set; } = 1;

        /// <summary>The Wi-Fi round this screen plays (null on one phone).</summary>
        public StartInfo Net => net;
        StartInfo net;
        WifiSession session;

        public static GameHost Create(RectTransform parent, GameInfo info, int players, int difficulty = 1)
        {
            var rt = UI.Rect("GameHost", parent).Stretch();
            var host = rt.gameObject.AddComponent<GameHost>();
            host.Info = info;
            host.PlayerCount = players;
            host.Difficulty = difficulty;
            host.Build(rt);
            return host;
        }

        /// <summary>A Wi-Fi round: this phone's own board, full screen. The host runs the game; a joiner's is a
        /// puppet. Pausing is for everyone and the host decides what follows the results.</summary>
        public static GameHost CreateNet(RectTransform parent, StartInfo round, WifiSession session)
        {
            var rt = UI.Rect("GameHost", parent).Stretch();
            var host = rt.gameObject.AddComponent<GameHost>();
            host.Info = round.Game;
            host.PlayerCount = round.Players;
            host.Difficulty = round.Difficulty;
            host.net = round;
            host.session = session;
            session.PausedChanged += host.OnNetPaused;
            session.PauseAsked += host.Pause;
            host.Build(rt);
            return host;
        }

        /// <summary>Wi-Fi: the next round (a rematch) on this same screen.</summary>
        public void NewRound(StartInfo round)
        {
            net = round;
            PlayerCount = round.Players;
            Difficulty = round.Difficulty;
            NewRound();
        }

        void Build(RectTransform root)
        {
            UI.Box(root, Palette.Cream, 0, "Background");   // shows as thin white lines between zones
            area = UI.Rect("Area", root).Stretch();
            var safe = area.gameObject.AddComponent<SafeArea>();
            safe.Sides = false;

            fx = UIParticles.Create(root, "Fx");
            Fx.Layer = fx;

            // Round close button, top-left inside the safe area.
            var closeArea = UI.Rect("CloseArea", root).Stretch();
            closeArea.gameObject.AddComponent<SafeArea>();
            var crt = UI.Rect("Close", closeArea);
            if (PlayerCount == 1 || net != null)   // Wi-Fi: one board per phone, so the solo corner
            {
                crt.anchorMin = crt.anchorMax = new Vector2(0, 1);
                crt.pivot = new Vector2(0, 1);
                crt.anchoredPosition = new Vector2(14, -14);
            }
            else
            {
                // Where the players' halves meet, so it sits in nobody's corner.
                crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
                crt.pivot = new Vector2(0.5f, 0.5f);
                crt.anchoredPosition = Vector2.zero;
            }
            crt.sizeDelta = new Vector2(70, 72);
            closeRT = crt;
            close = UI.Button(crt, "", Palette.Cream, 14, 35, 4, "Button");
            UI.Shape(close.Content, (p, r) => Glyphs.Pause(p, r, Palette.Ink), "II");
            close.Clicked += Pause;   // a sheet, so a stray elbow can't end the game

            NewRound();
        }

        void OnEnable() { if (fx != null) Fx.Layer = fx; }

        void OnDestroy()
        {
            SetPaused(false);
            if (session != null)
            {
                session.PausedChanged -= OnNetPaused;
                session.PauseAsked -= Pause;
            }
        }

        /// <summary>A phone call or a swipe home mid-round opens the pause sheet, so nobody loses the round.
        /// (A Wi-Fi joiner's sheet comes from the host; the session decides if a long sleep means it left.)</summary>
        void OnApplicationPause(bool paused)
        {
            if (paused && (net == null || net.IsHost)) Pause();
        }

        bool Joiner => net != null && !net.IsHost;

        /// <summary>Wi-Fi: the host paused or resumed everyone.</summary>
        void OnNetPaused(bool on)
        {
            if (on) OpenPause(true);
            else if (pauseSheet != null) ClosePause();
        }

        static void SetPaused(bool on)
        {
            MiniGame.Paused = on;
            Time.timeScale = on ? 0f : 1f;
        }

        /// <summary>Freeze the round and show Resume / Restart / Home. Public for tests.
        /// On Wi-Fi it pauses everyone. A joiner only asks: its sheet opens when the host's Paused arrives,
        /// so it can never be frozen while the host plays on.</summary>
        public void Pause()
        {
            if (Joiner) { if (Game != null && !Game.Done) session.RequestPause(); return; }
            OpenPause(false);
        }

        void OpenPause(bool fromNet)
        {
            if (pauseSheet != null || Game == null || Game.Done) return;
            SetPaused(true);
            Haptics.Play(Haptics.Kind.Light);
            var over = UI.Rect("Pause", transform).Stretch();
            pauseSheet = over;
            var dim = UI.Box(over, Palette.A(Palette.Shade, 0.75f), 0, "Dim");
            dim.raycastTarget = true;
            var card = UI.Rect("Card", over);
            card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(500, 540);
            UI.Chunky(card, Palette.Cream, 48, 0, "Box");
            var title = UI.Text(card, "PAUSED", 64, Palette.Ink, TextLook.Plain, "Title");
            title.rectTransform.TopStrip(100);
            title.rectTransform.anchoredPosition = new Vector2(0, -26);

            Pressable Row(string label, Color fill, Color text, float y, Action act, Action<Painter, Rect> glyph)
            {
                var rt = UI.Rect(label, card);
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1);
                rt.pivot = new Vector2(0.5f, 1);
                rt.sizeDelta = new Vector2(400, 108);
                rt.anchoredPosition = new Vector2(0, y);
                var b = UI.Button(rt, label, fill, 46, 54, 8, "Button", text);
                b.Content.Find("Label").GetComponent<TextMeshProUGUI>().rectTransform.offsetMin = new Vector2(50, 0);
                var g = UI.Rect("Glyph", b.Content);
                g.anchorMin = g.anchorMax = new Vector2(0, 0.5f);
                g.sizeDelta = new Vector2(76, 76);
                g.anchoredPosition = new Vector2(62, 0);
                UI.Shape(g, glyph, "Icon");
                b.Clicked += act;
                return b;
            }
            if (Joiner)
            {
                // Wi-Fi joiner: only the host resumes or quits for everyone; this phone can leave.
                card.sizeDelta = new Vector2(500, 420);
                var wait = UI.Text(card, $"{net.HostName} can resume", 36, Palette.Muted, TextLook.Plain, "Waiting");
                wait.rectTransform.TopStrip(60);
                wait.rectTransform.anchoredPosition = new Vector2(0, -150);
                var leave = Row("LEAVE", Palette.Paper, Palette.Ink, -250, LeaveGame, (p, r) => Glyphs.House(p, r, Palette.Ink));
                leave.Content.Find("Label").GetComponent<TextMeshProUGUI>().fontSharedMaterial = Fonts.Get(TextLook.Plain);
            }
            else
            {
                Row("RESUME", Palette.Hex(0x3DBE7A), Palette.Cream, -140, Resume, (p, r) => PlayGlyph(p, r, Palette.Cream));
                // Wi-Fi host: RESTART is a rematch for everyone, HOME ends the game for everyone.
                Action restartAct = net != null ? () => session.After(WifiSession.Rematch) : () => AppRoot.Instance.Go(NewRound);
                Action homeAct = net != null ? () => session.After(WifiSession.EndGame) : () => Closed?.Invoke();
                var restart = Row("RESTART", Palette.Paper, Palette.Ink, -264, restartAct, (p, r) => Glyphs.Replay(p, r, Palette.Ink));
                var home = Row("HOME", Palette.Paper, Palette.Ink, -388, homeAct, (p, r) => Glyphs.House(p, r, Palette.Ink));
                foreach (var b in new[] { restart, home })
                    b.Content.Find("Label").GetComponent<TextMeshProUGUI>().fontSharedMaterial = Fonts.Get(TextLook.Plain);
            }
            card.localScale = Vector3.one * 0.7f;
            StartCoroutine(Ease.Tween(0.28f, k => { if (card) card.localScale = Vector3.one * Mathf.LerpUnclamped(0.7f, 1f, k); }, Ease.OutBack));
            if (net != null && net.IsHost && !fromNet) session.SetPausedForAll(true);
        }

        /// <summary>Close the pause sheet and carry on. Public for tests. On Wi-Fi only the host resumes, for everyone.</summary>
        public void Resume()
        {
            if (Joiner) return;
            ClosePause();
            if (net != null) session.SetPausedForAll(false);
        }

        void ClosePause()
        {
            if (pauseSheet != null) Destroy(pauseSheet.gameObject);
            pauseSheet = null;
            SetPaused(false);
        }

        /// <summary>Wi-Fi joiner: leave the game (the host's phone gives this seat to a bot).</summary>
        void LeaveGame()
        {
            session.LeaveSession();
            Closed?.Invoke();
        }

        static void PlayGlyph(Painter p, Rect r, Color col)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            p.Polygon(new[] { c + new Vector2(-s * 0.16f, s * 0.24f), c + new Vector2(s * 0.24f, 0), c + new Vector2(-s * 0.16f, -s * 0.24f) }, col);
        }

        /// <summary>Start a fresh round of the same game. Public for tests.</summary>
        public void NewRound()
        {
            StopAllCoroutines();   // an old round's end sequence must never touch the new round
            if (results != null) { Destroy(results.gameObject); results = null; }
            if (pauseSheet != null) { Destroy(pauseSheet.gameObject); pauseSheet = null; }
            SetPaused(false);
            if (Game != null) { Destroy(Game.gameObject); Game = null; }
            fx.Clear();
            var rt = UI.Rect(Info.Id, area).Stretch();
            Game = (MiniGame)rt.gameObject.AddComponent(Info.GameType);
            if (Game.UsesCentre && PlayerCount > 1 && net == null)
            {
                // The middle holds the game's shared pile or panel: the pause button waits at the seam's left end.
                closeRT.anchorMin = closeRT.anchorMax = new Vector2(0, 0.5f);
                closeRT.pivot = new Vector2(0, 0.5f);
                closeRT.anchoredPosition = new Vector2(14, 0);
            }
            Game.Difficulty = Difficulty;
            Game.EdgeInsets = UnsafeBands();
            Game.Finished += OnFinished;
            if (net != null && Game is WhackAMoleGame wifiGame) session.Attach(wifiGame);   // seat, puppet, levels, countdown time
            Game.Init(PlayerCount);
            close.transform.parent.gameObject.SetActive(true);
            if (net != null && session.PausedForAll) OpenPause(true);   // paused before this screen was built
        }

        /// <summary>The bands outside the safe area (below, above), in canvas units: the zones' colour fills them.</summary>
        Vector2 UnsafeBands()
        {
            var sa = Screen.safeArea;
            float h = ((RectTransform)transform).rect.height;
            if (Screen.height <= 0 || h <= 0) return Vector2.zero;
            return new Vector2(sa.yMin / Screen.height * h, (Screen.height - sa.yMax) / Screen.height * h);
        }

        void OnFinished(int[] scores)
        {
            if (net != null && pauseSheet != null) ClosePause();   // Wi-Fi: the results came in while paused
            StartCoroutine(EndRound(scores));
        }

        /// <summary>Who won the round: a player index, or -1 for a tie (or a solo round that ran out of time).</summary>
        int WinnerOf(int[] scores) => WinnerOf(Game, scores);

        /// <summary>Rounds a player needs to take a best-of-<paramref name="bestOf"/> series.</summary>
        public static int WinsNeeded(int bestOf) => bestOf / 2 + 1;

        /// <summary>A round win for <paramref name="winner"/> and, in 2v2, their team mate
        /// (<paramref name="teamOf"/> null: no teams).</summary>
        public static void CountWin(int winner, int[] teamOf, int players, int[] wins)
        {
            if (winner < 0 || wins == null) return;
            for (int i = 0; i < players && i < wins.Length; i++)
                if (i == winner || (teamOf != null && teamOf[winner] >= 0 && teamOf[i] == teamOf[winner])) wins[i]++;
        }

        /// <summary><see cref="CountWin(int, int[], int, int[])"/> with <paramref name="game"/>'s teams.</summary>
        public static void CountWin(MiniGame game, int winner, int[] wins)
        {
            var teamOf = new int[game.PlayerCount];
            for (int i = 0; i < teamOf.Length; i++) teamOf[i] = game.TeamOf(i);
            CountWin(winner, teamOf, teamOf.Length, wins);
        }

        /// <summary>Who won <paramref name="game"/>'s round (the Wi-Fi host counts wins with this too).</summary>
        public static int WinnerOf(MiniGame game, int[] scores)
        {
            if (game != null && game.TeamOf(0) >= 0)
            {
                // 2v2: the team with more points; the winner shown is that team's top scorer.
                var tot = TeamTotals(scores, t => game.TeamOf(t));
                int a = game.TeamOf(0), w = -1;
                bool tie = true;
                for (int i = 0; i < scores.Length; i++) if (tot[i] != tot[0]) tie = false;
                if (tie) return -1;
                for (int i = 0; i < scores.Length; i++)
                    if (w < 0 || tot[i] > tot[w] || (tot[i] == tot[w] && scores[i] > scores[w])) w = i;
                return w;
            }
            int n = scores.Length, best = int.MinValue, at = -1, ties = 0;
            for (int i = 0; i < n; i++)
            {
                if (scores[i] > best) { best = scores[i]; at = i; ties = 1; }
                else if (scores[i] == best) ties++;
            }
            if (n == 1) return game != null && game.ReachedTarget ? 0 : -1;
            return ties == 1 ? at : -1;
        }

        /// <summary>Each seat's team total (or its own score when <paramref name="teamOf"/> gives -1).</summary>
        static int[] TeamTotals(int[] scores, Func<int, int> teamOf)
        {
            var tot = new int[scores.Length];
            for (int i = 0; i < scores.Length; i++)
                for (int q = 0; q < scores.Length; q++)
                    if (q == i || (teamOf(i) >= 0 && teamOf(q) == teamOf(i))) tot[i] += scores[q];
            return tot;
        }

        IEnumerator EndRound(int[] scores)
        {
            // The win moment (about 1.6 s): play freezes, the winner's score pill grows in their own zone
            // with a crown and a star burst, the others dim, and a wipe in the winner's colour leads
            // into the results. A round the clock ended says "TIME'S UP!" first.
            var game = Game;
            close.transform.parent.gameObject.SetActive(false);
            Haptics.Play(Haptics.Kind.Heavy);
            int winner = WinnerOf(scores);
            bool timedOut = !game.ReachedTarget;
            var teamOf = new int[scores.Length];
            for (int i = 0; i < scores.Length; i++) teamOf[i] = game.TeamOf(i);
            bool teamGame = teamOf.Length > 0 && teamOf[0] >= 0;
            var shownScores = teamGame ? TeamTotals(scores, t => teamOf[t]) : scores;
            bool OnWinningSide(int i) => i == winner || (teamGame && winner >= 0 && teamOf[i] == teamOf[winner]);
            if (timedOut)
            {
                Sfx.Play(Sfx.Id.Beep, 1f, 0.8f, 0);
                var stamp = UI.Text(area, Info.Id == "reaction" ? "FINISH!" : "TIME'S UP!", 120, Palette.Gold, TextLook.Outline, "TimesUp");
                stamp.rectTransform.localEulerAngles = new Vector3(0, 0, -6);
                stamp.rectTransform.localScale = Vector3.zero;
                yield return Ease.Tween(0.3f, k => stamp.rectTransform.localScale = Vector3.one * k, Ease.OutBack);
                yield return new WaitForSecondsRealtime(0.45f);
                yield return Ease.Tween(0.15f, k => stamp.rectTransform.localScale = Vector3.one * (1 - k), Ease.InCubic);
                Destroy(stamp.gameObject);
            }

            Vector3 wipeFrom = area.position;
            if (winner >= 0 && game.Huds != null && game.Huds[winner] != null)
            {
                var zone = game.ZoneOf(winner);
                for (int i = 0; i < scores.Length && i < game.Huds.Length; i++) game.Huds[i]?.SetScore(shownScores[i]);
                game.Huds[winner].Highlight();
                var pill = game.Huds[winner].ScoreRect;
                Sfx.Play(Sfx.Id.Golden);
                // Everyone else: a scrim and a kind word, facing them.
                int runnerUp = -1;
                for (int i = 0; i < scores.Length; i++)
                    if (!OnWinningSide(i) && (runnerUp < 0 || shownScores[i] > shownScores[runnerUp])) runnerUp = i;
                for (int i = 0; i < scores.Length; i++)
                {
                    if (i == winner || !game.Shows(i)) continue;   // Wi-Fi: only this phone's own board
                    if (OnWinningSide(i))
                    {
                        // The winner's teammate: no scrim, a cheer of their own.
                        var tz = game.ZoneOf(i);
                        var cheer = UI.Text(tz, "WE WIN!", game.Compact ? 52 : 68, Palette.Cream, TextLook.Outline, "TeamWin");
                        cheer.rectTransform.localScale = Vector3.zero;
                        StartCoroutine(Ease.Tween(0.3f, k => { if (cheer) cheer.rectTransform.localScale = Vector3.one * k; }, Ease.OutBack));
                        continue;
                    }
                    if (teamGame) runnerUp = -1;   // a team loses together: "NICE TRY!" for both
                    var z = game.ZoneOf(i);
                    var scrim = UI.Box(z, Palette.A(Palette.Shade, 0.45f), 0, "LoseScrim");
                    game.FullBleed(scrim.rectTransform, i);
                    scrim.color = new Color(1, 1, 1, 0);   // a tint over the fill: fades the scrim in
                    var word = UI.Text(z, i == runnerUp ? "SO CLOSE!" : "NICE TRY!", game.Compact ? 48 : 60, Palette.A(Palette.Cream, 0.85f), TextLook.Outline, "LoseWord");
                    word.rectTransform.localScale = Vector3.zero;
                    StartCoroutine(Ease.Tween(0.3f, k =>
                    {
                        if (scrim) scrim.color = new Color(1, 1, 1, Mathf.Clamp01(k));
                        if (word) word.rectTransform.localScale = Vector3.one * k;
                    }, Ease.OutBack));
                }

                if (!game.Shows(winner))
                    yield return new WaitForSecondsRealtime(1.0f);   // Wi-Fi: someone else's board won; only this phone's reaction shows
                else
                {
                    // The winner's pill slides to the middle of their zone and grows.
                    pill.SetParent(zone, true);
                    pill.SetAsLastSibling();
                    // Centre the pivot (the corner pill is left-pivoted) without moving it, so it grows from its middle.
                    var wc = pill.TransformPoint(pill.rect.center);
                    pill.pivot = new Vector2(0.5f, 0.5f);
                    pill.position += wc - pill.TransformPoint(pill.rect.center);
                    Vector3 start = pill.localPosition;
                    Vector3 end = (Vector3)zone.rect.center + new Vector3(0, game.Compact ? 20 : 40, 0);
                    var spring = Spring.On(pill);
                    var youWin = UI.Text(zone, "YOU WIN!", game.Compact ? 52 : 68, Palette.Cream, TextLook.Outline, "YouWin");
                    var yrt = youWin.rectTransform;
                    yrt.anchorMin = yrt.anchorMax = new Vector2(0.5f, 0.5f);
                    yrt.sizeDelta = new Vector2(500, 90);
                    yrt.anchoredPosition = (Vector2)end - zone.rect.center + new Vector2(0, game.Compact ? -80 : -110);
                    yrt.localScale = Vector3.zero;
                    var crown = UI.Rect("WinCrown", pill);
                    crown.anchorMin = crown.anchorMax = new Vector2(0.5f, 1f);
                    crown.sizeDelta = new Vector2(64, 48);
                    UI.Shape(crown, (p, r) => Icons.Crown(p, new Vector2(r.center.x, r.yMin + 2), r.width * 0.9f, 0), "Icon");
                    crown.anchoredPosition = new Vector2(0, 260);
                    yield return Ease.Tween(0.4f, k =>
                    {
                        if (!pill) return;
                        pill.localPosition = Vector3.LerpUnclamped(start, end, k);
                        spring.SetRest(Vector3.one * Mathf.LerpUnclamped(1f, 1.6f, k));
                        crown.anchoredPosition = new Vector2(0, Mathf.Lerp(260, 6, OutBounce(k)));
                    }, Ease.OutCubic);
                    fx.transform.SetAsLastSibling();
                    fx.Burst(pill.position, 24, new[] { Palette.Gold, Palette.Hex(0xFFF4CF), Palette.Cream }, UIParticles.Kind.Star, 900, 26, 0.8f, 0, zone.up);
                    Haptics.Play(Haptics.Kind.Medium);
                    StartCoroutine(Ease.Tween(0.3f, k => { if (yrt) yrt.localScale = Vector3.one * k; }, Ease.OutBack));
                    wipeFrom = pill.position;
                    yield return new WaitForSecondsRealtime(0.6f);
                }
            }
            else yield return new WaitForSecondsRealtime(0.2f);

            // Circle wipe in the winner's colour (Ink for a tie) from their pill; results build under it.
            var colour = winner >= 0 ? PlayerStyle.Color(winner) : Palette.Ink;
            var wipe = UI.Rect("WinWipe", transform).Stretch();
            Vector2 c0 = wipe.InverseTransformPoint(wipeFrom);
            float radius = 0;
            var wipeG = UI.Shape(wipe, (p, r) => { if (radius > 0) p.Circle(c0, radius, colour); }, "Circle");
            float reach = 0;
            {
                var r = wipe.rect;
                foreach (var corner in new[] { new Vector2(r.xMin, r.yMin), new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax) })
                    reach = Mathf.Max(reach, Vector2.Distance(corner, c0));
            }
            Sfx.Play(Sfx.Id.Whoosh);
            yield return Ease.Tween(0.45f, k => { radius = reach * k + 4; wipeG.Redraw(); }, Ease.InCubic);

            // Read what the results need from the game before it goes.
            bool raceBest = game != null && game.BestIsTime;
            float raceSeconds = raceBest && game.ReachedTarget ? game.RoundSeconds : -1f;
            string bestSuffix = game != null ? game.BestKeySuffix : "";
            var statLines = new string[scores.Length];
            for (int i = 0; i < scores.Length; i++) statLines[i] = game != null ? game.RoundStatLine(i) : null;
            var awards = game != null ? game.RoundAwards : null;
            if (game != null) Destroy(game.gameObject);
            if (Game == game) Game = null;
            fx.Clear();
            if (net != null) AppRoot.Instance?.SetWins(session.Wins);   // Wi-Fi: the host keeps the count
            results = BuildResults(scores, winner, raceBest, raceSeconds, bestSuffix, statLines, awards, teamGame ? teamOf : null);
            wipe.SetAsLastSibling();
            yield return Ease.Tween(0.25f, k => wipeG.color = new Color(1, 1, 1, 1 - k), Ease.Linear);
            Destroy(wipe.gameObject);
        }

        static float OutBounce(float x)
        {
            const float n1 = 7.5625f, d1 = 2.75f;
            if (x < 1 / d1) return n1 * x * x;
            if (x < 2 / d1) return n1 * (x -= 1.5f / d1) * x + 0.75f;
            if (x < 2.5 / d1) return n1 * (x -= 2.25f / d1) * x + 0.9375f;
            return n1 * (x -= 2.625f / d1) * x + 0.984375f;
        }

        /// <param name="raceBest">Solo best is the fastest time to the target (Whack-a-Mole).</param>
        /// <param name="raceSeconds">This round's time to the target, or -1 if it ran out of time.</param>
        RectTransform BuildResults(int[] scores, int winner, bool raceBest = false, float raceSeconds = -1f, string bestSuffix = "",
            string[] statLines = null, (int seat, string title)[] awards = null, int[] teamOf = null)
        {
            bool teamGame = teamOf != null;
            bool Mates(int a, int b) => a == b || (teamGame && teamOf[a] == teamOf[b]);
            var teamTot = teamGame ? TeamTotals(scores, t => teamOf[t]) : scores;
            // "P1" alone, or the pair in 2v2: "P1 + P2".
            string SideName(int seat)
            {
                if (!teamGame) return PlayerStyle.Name(seat);
                string s = null;
                for (int q = 0; q < scores.Length; q++) if (Mates(seat, q)) s = s == null ? PlayerStyle.Name(q) : $"{s} + {PlayerStyle.Name(q)}";
                return s;
            }
            string StatOf(int i) => statLines != null && i < statLines.Length ? statLines[i] : null;
            int n = scores.Length;
            var app = AppRoot.Instance;
            bool multi = n > 1;
            if (!multi) winner = -1;   // solo rounds celebrate the score, not a seat
            bool wifi = net != null;   // Wi-Fi: the wins were already counted, by the host
            if (winner >= 0 && app != null && !wifi)
            {
                CountWin(winner, teamOf, n, app.SessionWins);
                CountWin(winner, teamOf, n, app.SeriesWins);
            }
            int bestOf = wifi ? session.BestOf : app != null ? app.BestOf : 1;
            int need = WinsNeeded(bestOf);
            int seriesWinner = -1;
            if (app != null && bestOf > 1)
                for (int i = 0; i < n; i++) if (app.SeriesWins[i] >= need) seriesWinner = i;

            bool newBest = false;
            int bestEver = 0;
            string bestLine = null;
            if (n == 1 && raceBest)
            {
                // A race to the target: the best is the fastest time, and only a finished race counts.
                string key = $"pm.besttime.{Info.Id}{bestSuffix}";
                float best = PlayerPrefs.GetFloat(key, -1f);
                float time = raceSeconds;
                if (time > 0 && (best < 0 || time < best))
                {
                    newBest = best >= 0;
                    best = time;
                    PlayerPrefs.SetFloat(key, best);
                }
                string bestText = best > 0 ? $"Best {best:0.0}s" : "Best --";
                bestLine = time > 0 ? $"Time {time:0.0}s  ·  {bestText}" : $"Out of time  ·  {bestText}";
            }
            else if (n == 1)
            {
                string key = $"pm.best.{Info.Id}";
                bestEver = PlayerPrefs.GetInt(key, int.MinValue);
                if (scores[0] > bestEver) { newBest = bestEver != int.MinValue; bestEver = scores[0]; PlayerPrefs.SetInt(key, bestEver); }
                if (bestEver == int.MinValue) bestEver = scores[0];
            }

            var root = UI.Rect("Results", transform).Stretch();
            var heroColor = winner >= 0 ? PlayerStyle.Color(winner) : multi ? Palette.Ink : Palette.Purple;
            Backdrop.Create(root, heroColor, heroColor, "ResultsBackdrop");
            UI.Shape(root, (p, r) => GameIntro.PaintBubbles(p, r, winner >= 0 || !multi ? Palette.Darken(heroColor, 0.12f) : Palette.Hex(0x353E70)), "Bubbles");
            var safe = UI.Rect("Safe", root).Stretch();
            safe.gameObject.AddComponent<SafeArea>();
            var content = UI.Rect("Content", safe).Stretch(30, 24, 30, n == 2 ? 190 : n >= 3 ? 130 : 170);

            // 2P: a small mirrored headline at the top, for the player across the table.
            if (n == 2 && !wifi)
            {
                var mirror = UI.Text(safe, winner >= 0 ? $"{PlayerStyle.Name(winner)} WINS!" : "IT'S A TIE!", 44, Palette.A(Palette.Cream, 0.9f), TextLook.Outline, "Mirrored");
                var mrt = mirror.rectTransform;
                mrt.TopStrip(70);
                mrt.pivot = new Vector2(0.5f, 0.5f);   // spin about its middle so it stays in place
                mrt.anchoredPosition = new Vector2(0, -60);
                mrt.localEulerAngles = new Vector3(0, 0, 180);
            }

            // Hero: winner's face (or trophy) bouncing over the banner.
            var hero = UI.Rect("Hero", content);
            hero.anchorMin = hero.anchorMax = new Vector2(0.5f, 1f);
            hero.sizeDelta = new Vector2(210, 210);
            hero.anchoredPosition = new Vector2(0, -130);
            if (winner >= 0)
            {
                var face = UI.Rect("Face", hero).Stretch();
                UI.Shape(face, (p, r) =>
                {
                    // White disc so a face in the winner's colour stands out on their background.
                    p.Circle(r.center, Mathf.Min(r.width, r.height) * 0.5f, Palette.Cream);
                    Icons.Face(p, new Rect(r.x + r.width * 0.08f, r.y + r.height * 0.08f, r.width * 0.84f, r.height * 0.84f), heroColor, Icons.Mood.Cool);
                }, "WinnerFace");
                var crown = UI.Rect("Crown", hero);
                crown.anchorMin = crown.anchorMax = new Vector2(0.5f, 1f);
                crown.sizeDelta = new Vector2(140, 100);
                crown.anchoredPosition = new Vector2(0, 6);
                crown.localEulerAngles = new Vector3(0, 0, 10);
                UI.Shape(crown, (p, r) => Icons.Crown(p, new Vector2(r.center.x, r.yMin + 8), r.width * 0.8f, 5f), "Icon");
            }
            else UI.Shape(hero, Icons.Trophy, "Trophy");
            Bob.On(hero, 10f, 1.4f, 0f, 4f);

            string bannerText = n == 1 ? (newBest ? "NEW BEST!" : "NICE ONE!")
                              : seriesWinner >= 0 ? $"{SideName(seriesWinner)} {(teamGame ? "TAKE" : "TAKES")} IT!"
                              : winner >= 0 ? $"{SideName(winner)} {(teamGame ? "WIN" : "WINS")}!" : "IT'S A TIE!";
            var banner = UI.Text(content, bannerText, 96, winner >= 0 ? Palette.Cream : Palette.Gold, TextLook.Outline, "Banner");
            var brt = banner.rectTransform;
            brt.anchorMin = new Vector2(0, 1);
            brt.anchorMax = new Vector2(1, 1);
            brt.sizeDelta = new Vector2(0, 120);
            brt.anchoredPosition = new Vector2(0, -305);
            brt.localEulerAngles = new Vector3(0, 0, -4);
            banner.enableAutoSizing = true;
            banner.fontSizeMin = 56;
            banner.fontSizeMax = 96;

            // Series strip: every seat's dot and round wins (and the best-of status).
            float y = -380;
            RectTransform strip = null;
            RectTransform winnerDot = null;
            if (multi && app != null)
            {
                var wins = bestOf > 1 ? app.SeriesWins : app.SessionWins;
                strip = UI.Rect("Series", content);
                strip.anchorMin = strip.anchorMax = new Vector2(0.5f, 1);
                strip.pivot = new Vector2(0.5f, 1);
                float seatW = 92;
                float w = 150 + n * seatW;
                strip.sizeDelta = new Vector2(w, 64);
                strip.anchoredPosition = new Vector2(0, y);
                UI.Chunky(strip, Palette.A(Palette.Cream, 0.7f), 32, 0, "Pill");
                var lab = UI.Text(strip, "SERIES", 30, Palette.Ink, TextLook.Plain, "Label");
                lab.alignment = TextAlignmentOptions.Left;
                lab.rectTransform.Stretch(26, 0, 0, 0);
                for (int i = 0; i < n; i++)
                {
                    var seat = UI.Rect($"Seat{i}", strip);
                    seat.anchorMin = seat.anchorMax = new Vector2(0, 0.5f);
                    seat.sizeDelta = new Vector2(seatW, 56);
                    seat.anchoredPosition = new Vector2(150 + seatW * (i + 0.5f), 0);
                    var dot = UI.Rect("Dot", seat);
                    dot.anchorMin = dot.anchorMax = new Vector2(0, 0.5f);
                    dot.sizeDelta = new Vector2(34, 34);
                    dot.anchoredPosition = new Vector2(24, 0);
                    var dc = PlayerStyle.Color(i);
                    UI.Shape(dot, (p, r) => Glyphs.SeatDot(p, r.center, 12, dc), "Dot");
                    var count = UI.Text(seat, wins[i].ToString(), 38, Palette.Ink, TextLook.Plain, "Wins");
                    count.alignment = TextAlignmentOptions.Left;
                    count.rectTransform.Stretch(48, 0, 0, 0);
                    if (i == winner) winnerDot = seat;
                }
                y -= 70;
                if (bestOf > 1)
                {
                    string status;
                    if (seriesWinner >= 0) status = $"{SideName(seriesWinner)} {(teamGame ? "WIN" : "WINS")} THE BEST OF {bestOf}!";
                    else
                    {
                        int lead = 0;
                        for (int i = 0; i < n; i++) if (app.SeriesWins[i] > app.SeriesWins[lead]) lead = i;
                        status = app.SeriesWins[lead] == need - 1 && app.SeriesWins[lead] > 0 ? "MATCH POINT!" : $"BEST OF {bestOf} · FIRST TO {need}";
                    }
                    var st = UI.Text(content, status, 32, Palette.Cream, TextLook.Outline, "SeriesStatus");
                    st.rectTransform.TopStrip(44);
                    st.rectTransform.anchoredPosition = new Vector2(0, y);
                    y -= 48;
                }
                if (teamGame)
                {
                    // The team score: the pair at the bottom against the pair at the top.
                    int a = teamTot[0], b = teamTot[n - 1];
                    var ts = UI.Text(content, $"{SideName(0)}  {a} – {b}  {SideName(n - 1)}", 36, Palette.Cream, TextLook.Outline, "TeamScore");
                    ts.rectTransform.TopStrip(48);
                    ts.rectTransform.anchoredPosition = new Vector2(0, y);
                    y -= 52;
                }
                y -= 10;
            }
            else y -= 10;

            // Score panel.
            var panelRT = UI.Rect("Panel", content);
            panelRT.anchorMin = new Vector2(0, 1);
            panelRT.anchorMax = new Vector2(1, 1);
            panelRT.pivot = new Vector2(0.5f, 1);
            float rowH = n >= 3 ? 86 : 100;
            bool soloStats = n == 1 && StatOf(0) != null;
            float panelH = n == 1 ? (soloStats ? 290 : 250) : n * rowH + 48;
            panelRT.sizeDelta = new Vector2(0, panelH);
            panelRT.anchoredPosition = new Vector2(0, y);
            UI.Chunky(panelRT, Palette.Cream, 40, 14, "Box");
            var rows = UI.Rect("Rows", panelRT).Stretch(24, 26, 24, 18);

            var countUps = new (TextMeshProUGUI label, int value)[n];
            if (n == 1)
            {
                var big = UI.Text(rows, "0", 150, heroColor, TextLook.Outline, "Score");
                big.rectTransform.Stretch(0, soloStats ? 100 : 60, 0, 0);
                if (soloStats)
                {
                    var st = UI.Text(rows, StatOf(0), 30, Palette.Muted, TextLook.Plain, "Stats");
                    st.rectTransform.anchorMin = st.rectTransform.anchorMax = new Vector2(0.5f, 0);
                    st.rectTransform.pivot = new Vector2(0.5f, 0);
                    st.rectTransform.sizeDelta = new Vector2(600, 44);
                    st.rectTransform.anchoredPosition = new Vector2(0, 54);
                }
                countUps[0] = (big, scores[0]);
                var bestL = UI.Text(rows, bestLine ?? $"Best: {bestEver}", 40, Palette.Ink, TextLook.Plain, "Best");
                bestL.rectTransform.anchorMin = bestL.rectTransform.anchorMax = new Vector2(0.5f, 0);
                bestL.rectTransform.pivot = new Vector2(0.5f, 0);
                bestL.rectTransform.sizeDelta = new Vector2(560, 60);
                bestL.rectTransform.anchoredPosition = Vector2.zero;
            }
            else
            {
                var order = new int[n];
                for (int i = 0; i < n; i++) order[i] = i;
                // Ranked by team total in 2v2 (teammates share a medal), then by their own score.
                Array.Sort(order, (a, b) => teamTot[b] != teamTot[a] ? teamTot[b].CompareTo(teamTot[a])
                                          : scores[b] != scores[a] ? scores[b].CompareTo(scores[a]) : a.CompareTo(b));
                int rank = 0;
                for (int pos = 0; pos < n; pos++)
                {
                    int i = order[pos];
                    if (pos > 0 && (teamGame ? teamTot[i] < teamTot[order[pos - 1]] : scores[i] < scores[order[pos - 1]])) rank = teamGame ? rank + 1 : pos;
                    var row = UI.Rect($"Row{pos}", rows);
                    row.anchorMin = new Vector2(0, 1);
                    row.anchorMax = new Vector2(1, 1);
                    row.pivot = new Vector2(0.5f, 1);
                    row.sizeDelta = new Vector2(0, rowH - 8);
                    row.anchoredPosition = new Vector2(0, -pos * rowH);

                    var medalRT = UI.Rect("Medal", row);
                    medalRT.anchorMin = medalRT.anchorMax = new Vector2(0, 0.5f);
                    medalRT.sizeDelta = new Vector2(66, 66);
                    medalRT.anchoredPosition = new Vector2(35, 0);
                    int rk = rank;
                    UI.Shape(medalRT, (p, r) => Icons.Medal(p, r, rk), "Icon");
                    UI.Text(medalRT, (rank + 1).ToString(), 36, Palette.Ink, TextLook.Plain, "Rank");

                    var faceRT = UI.Rect("Face", row);
                    faceRT.anchorMin = faceRT.anchorMax = new Vector2(0, 0.5f);
                    faceRT.sizeDelta = new Vector2(76, 76);
                    faceRT.anchoredPosition = new Vector2(125, 0);
                    int pi = i;
                    var mood = rank == 0 ? Icons.Mood.Happy : Icons.Mood.Sad;
                    UI.Shape(faceRT, (p, r) => Icons.Face(p, r, PlayerStyle.Color(pi), mood), "Avatar");

                    var name = UI.Text(row, PlayerStyle.Name(i), 46, PlayerStyle.Color(i), TextLook.Outline, "Name");
                    name.alignment = TextAlignmentOptions.Left;
                    string stat = StatOf(i);
                    if (stat == null) name.rectTransform.Stretch(180, 0, 0, 0);
                    else
                    {
                        // Name on top, one short line of round stats under it.
                        float statH = n >= 3 ? 28 : 32;
                        name.rectTransform.Stretch(180, 2, 0, 0);
                        name.alignment = TextAlignmentOptions.TopLeft;
                        name.fontSize = n >= 3 ? 40 : 44;
                        var st = UI.Text(row, stat, n >= 3 ? 22 : 25, Palette.Muted, TextLook.Plain, "Stats");
                        st.alignment = TextAlignmentOptions.BottomLeft;
                        st.rectTransform.anchorMin = new Vector2(0, 0);
                        st.rectTransform.anchorMax = new Vector2(1, 0);
                        st.rectTransform.pivot = new Vector2(0.5f, 0);
                        st.rectTransform.offsetMin = new Vector2(182, 4);
                        st.rectTransform.offsetMax = new Vector2(-130, statH);
                    }

                    var score = UI.Text(row, "0", 58, PlayerStyle.Color(i), TextLook.Outline, "Score");
                    score.alignment = TextAlignmentOptions.Right;
                    score.rectTransform.Stretch(0, 0, 8, 0);
                    countUps[pos] = (score, scores[i]);
                }
            }
            y -= panelH + 30;

            // Awards: up to three little pills under the scores, each in a different player's colour.
            var badges = new List<RectTransform>();
            if (awards != null && awards.Length > 0 && multi)
            {
                var row = UI.Rect("Awards", content);
                row.anchorMin = new Vector2(0, 1);
                row.anchorMax = new Vector2(1, 1);
                row.pivot = new Vector2(0.5f, 1);
                row.sizeDelta = new Vector2(0, 60);
                row.anchoredPosition = new Vector2(0, y + 12);
                float gap = 14;
                var widths = new float[awards.Length];
                float total = -gap;
                for (int k = 0; k < awards.Length; k++) { widths[k] = 70 + 17f * awards[k].title.Length; total += widths[k] + gap; }
                float x = -total / 2;
                for (int k = 0; k < awards.Length; k++)
                {
                    var (seat, title) = awards[k];
                    var pill = UI.Rect($"Award{k}", row);
                    pill.anchorMin = pill.anchorMax = new Vector2(0.5f, 0.5f);
                    pill.sizeDelta = new Vector2(widths[k], 56);
                    pill.anchoredPosition = new Vector2(x + widths[k] / 2, 0);
                    x += widths[k] + gap;
                    UI.Chunky(pill, Palette.Cream, 28, 6, "Pill");
                    var dc = PlayerStyle.Color(seat);
                    UI.Shape(pill, (p, r) => Glyphs.SeatDot(p, new Vector2(r.xMin + 30, r.center.y + 3), 12, dc), "Dot");
                    var t = UI.Text(pill, title, 28, dc, TextLook.Plain, "Title");
                    t.alignment = TextAlignmentOptions.Left;
                    t.rectTransform.Stretch(52, 6, 10, 0);
                    badges.Add(pill);
                }
                y -= 78;
            }

            // Buttons: a big REMATCH, and two small circles under it (Home, Setup).
            var buttons = UI.Rect("Buttons", content);
            buttons.anchorMin = new Vector2(0, 1);
            buttons.anchorMax = new Vector2(1, 1);
            buttons.pivot = new Vector2(0.5f, 1);
            buttons.sizeDelta = new Vector2(0, 270);
            buttons.anchoredPosition = new Vector2(0, y);

            var reRT = UI.Rect("RematchArea", buttons);
            reRT.anchorMin = new Vector2(0, 1);
            reRT.anchorMax = new Vector2(1, 1);
            reRT.pivot = new Vector2(0.5f, 1);
            reRT.sizeDelta = new Vector2(0, 124);
            reRT.anchoredPosition = Vector2.zero;
            if (wifi && Joiner)
            {
                // Wi-Fi joiner: the host chooses what's next; this phone follows (or leaves).
                var wait = UI.Text(reRT, $"Waiting for {net.HostName}…", 46, Palette.Cream, TextLook.Outline, "Waiting");
                wait.rectTransform.Stretch(0, 0, 0, 0);
                reRT = null;
            }
            string rematchLabel = seriesWinner >= 0 ? "NEW SERIES" : "REMATCH";
            var again = reRT == null ? null : UI.Button(reRT, rematchLabel, Palette.Hex(0x3DBE7A), 60, 62, 10, "Rematch");
            if (again != null)
            {
                var againLabel = again.Content.Find("Label").GetComponent<TextMeshProUGUI>();
                againLabel.rectTransform.offsetMin = new Vector2(70, 0);
                var reGlyph = UI.Rect("Glyph", again.Content);
                reGlyph.anchorMin = reGlyph.anchorMax = new Vector2(0.5f, 0.5f);
                reGlyph.sizeDelta = new Vector2(86, 86);
                reGlyph.anchoredPosition = new Vector2(seriesWinner >= 0 ? -190 : -150, 0);
                UI.Shape(reGlyph, (p, r) => Glyphs.Replay(p, r, Palette.Cream), "Icon");
                again.Clicked += () =>
                {
                    if (wifi) { session.After(WifiSession.Rematch); return; }   // a new series starts on the host's side
                    if (seriesWinner >= 0) app?.ResetSeries();
                    AppRoot.Instance.Go(NewRound);
                };
            }

            void Circle(string name, string label, float x, Action<Painter, Rect> glyph, Action act)
            {
                var rt = UI.Rect(name, buttons);
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1);
                rt.pivot = new Vector2(0.5f, 1);
                rt.sizeDelta = new Vector2(96, 98);
                rt.anchoredPosition = new Vector2(x, -146);
                var b = UI.Button(rt, null, Palette.Cream, 0, 48, 6, "Button");
                UI.Shape(b.Content, glyph, "Glyph");
                b.Clicked += act;
                var l = UI.Text(rt, label, 28, Palette.Cream, TextLook.Outline, "Label");
                l.rectTransform.anchorMin = new Vector2(0.5f, 0);
                l.rectTransform.anchorMax = new Vector2(0.5f, 0);
                l.rectTransform.pivot = new Vector2(0.5f, 1);
                l.rectTransform.sizeDelta = new Vector2(200, 36);
                l.rectTransform.anchoredPosition = new Vector2(0, -4);
            }
            if (!wifi)
            {
                Circle("Home", "HOME", -90, (p, r) => Glyphs.House(p, r, Palette.Ink), () => Closed?.Invoke());
                Circle("Setup", "SETUP", 90, (p, r) => Glyphs.Sliders(p, r, Palette.Ink), () => ChangeSetup?.Invoke());
            }
            else if (Joiner) Circle("Leave", "LEAVE", 0, (p, r) => Glyphs.House(p, r, Palette.Ink), LeaveGame);
            else
            {
                Circle("Lobby", "LOBBY", -90, (p, r) => Glyphs.Sliders(p, r, Palette.Ink), () => session.After(WifiSession.ToLobby));
                Circle("End", "END", 90, (p, r) => Glyphs.House(p, r, Palette.Ink), () => session.After(WifiSession.EndGame));
            }

            fx.transform.SetAsLastSibling();
            StartCoroutine(Celebrate(root, hero, brt, strip, winnerDot, panelRT, buttons, reRT, countUps, winner >= 0 || newBest || n == 1, badges));
            return root;
        }

        IEnumerator Celebrate(RectTransform root, RectTransform hero, RectTransform banner, RectTransform strip, RectTransform winnerDot,
            RectTransform panel, RectTransform buttons, RectTransform rematch, (TextMeshProUGUI label, int value)[] countUps, bool party,
            List<RectTransform> badges = null)
        {
            // Sting → hero → banner → series → payoff (scores count up) → REMATCH.
            Sfx.Play(Sfx.Id.Win, 1f, 1f, 0);
            foreach (var t in new Transform[] { hero, banner, strip, panel, buttons }) if (t) t.localScale = Vector3.zero;
            if (badges != null) foreach (var b in badges) if (b) b.localScale = Vector3.zero;

            yield return Ease.Tween(0.4f, k => hero.localScale = Vector3.one * k, Ease.OutBack);
            if (party) fx.Confetti(110);
            fx.Burst(hero.position, 30, Palette.Confetti, UIParticles.Kind.Star, 900, 26, 0.9f, 1200);
            yield return Ease.Tween(0.3f, k => banner.localScale = Vector3.one * k, Ease.OutBack);
            if (strip)
            {
                yield return Ease.Tween(0.25f, k => strip.localScale = Vector3.one * k, Ease.OutBack);
                if (winnerDot)
                {
                    Spring.Pop(winnerDot, 8f);
                    fx.Burst(winnerDot.position, 10, Fx.GoldSparks, UIParticles.Kind.Star, 420, 18, 0.5f, 0);
                    Sfx.Play(Sfx.Id.Tick, 0.8f, 1.5f, 0);
                }
            }
            yield return Ease.Tween(0.3f, k => panel.localScale = Vector3.one * k, Ease.OutBack);

            // Count the scores up.
            int maxAbs = 1;
            foreach (var c in countUps) maxAbs = Mathf.Max(maxAbs, Mathf.Abs(c.value));
            float dur = Mathf.Clamp(maxAbs * 0.04f, 0.4f, 1.1f);
            int lastShown = 0;
            yield return Ease.Tween(dur, k =>
            {
                foreach (var (label, value) in countUps)
                    if (label != null) label.text = Mathf.RoundToInt(value * k).ToString();
                int shown = Mathf.RoundToInt(maxAbs * k);
                if (shown != lastShown) { lastShown = shown; Sfx.Play(Sfx.Id.Tick, 0.5f, 1f + k * 0.6f, 0); }
            }, Ease.OutCubic);
            foreach (var (label, _) in countUps) if (label != null) Spring.Pop(label.transform, 5f);

            // Award pills pop one after another.
            if (badges != null)
                foreach (var b in badges)
                {
                    if (!b) continue;
                    Sfx.Play(Sfx.Id.Pop, 0.6f, 1.2f);
                    Haptics.Play(Haptics.Kind.Light);
                    yield return Ease.Tween(0.22f, k => { if (b) b.localScale = Vector3.one * k; }, Ease.OutBack);
                }

            yield return Ease.Tween(0.3f, k => buttons.localScale = Vector3.one * k, Ease.OutBack);
            Haptics.Play(Haptics.Kind.Medium);

            // REMATCH breathes after a moment, so the next round is the obvious tap.
            yield return new WaitForSecondsRealtime(2f);
            while (rematch != null)
            {
                Spring.Pop(rematch, 1.6f);
                yield return new WaitForSecondsRealtime(1.6f);
            }
        }
    }
}
