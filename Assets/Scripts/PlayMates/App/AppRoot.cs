using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PlayMates
{
    /// <summary>
    /// App entry point: builds the canvas, starts the synthesised audio, and swaps between the
    /// home screen and a running game behind a circle-wipe transition.
    /// Created automatically after the first scene loads, so no scene wiring is needed.
    /// </summary>
    public class AppRoot : MonoBehaviour
    {
        public static AppRoot Instance { get; private set; }

        public int PlayerCount = 2;
        public RectTransform Canvas { get; private set; }
        public MonoBehaviour Current { get; private set; }
        public Transition Wipe { get; private set; }

        /// <summary>Rounds won this session, per player. Reset when the player count changes.</summary>
        public int[] SessionWins { get; private set; } = new int[4];
        int winsForCount = -1;

        /// <summary>Series length chosen on the intro screen: best of 1, 3 or 5 rounds.</summary>
        public int BestOf
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt("pm.bestof", 1), 1, 5);
            set => PlayerPrefs.SetInt("pm.bestof", value);
        }
        /// <summary>2v2 with four players (in games that have teams): the bottom pair against the top pair.</summary>
        public bool Teams
        {
            get => PlayerPrefs.GetInt("pm.teams", 0) == 1;
            set => PlayerPrefs.SetInt("pm.teams", value ? 1 : 0);
        }
        /// <summary>Rounds won in the current series, per player. Reset when PLAY starts a new series.</summary>
        public int[] SeriesWins { get; private set; } = new int[4];
        public void ResetSeries() => SeriesWins = new int[4];
        /// <summary>Wi-Fi: the host's count of round wins, the same on every phone (session and series alike).</summary>
        public void SetWins(int[] wins)
        {
            var w = new int[4];
            for (int i = 0; i < w.Length && wins != null && i < wins.Length; i++) w[i] = wins[i];
            SessionWins = w;
            SeriesWins = (int[])w.Clone();
            winsForCount = -1;   // the next one-phone game starts its own count
        }
        /// <summary>Rounds a player needs to take the series.</summary>
        public int WinsNeeded => GameHost.WinsNeeded(BestOf);
        /// <summary>The id of the game played last (for the "LAST PLAYED" tag on Home).</summary>
        public static string LastPlayed => PlayerPrefs.GetString("pm.last", "");

        RectTransform screens;

        /// <summary>This phone's Wi-Fi game (idle unless hosting or joining).</summary>
        public WifiSession Wifi { get; private set; }
        GameInfo wifiGame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<AppRoot>() == null)
                new GameObject("PlayMates").AddComponent<AppRoot>();
        }

        void Awake()
        {
            Instance = this;
            Application.targetFrameRate = 60;
            Screen.orientation = ScreenOrientation.Portrait;
            PlayerCount = Mathf.Clamp(PlayerPrefs.GetInt("pm.players", 2), 1, 4);

            // The scene's camera only clears behind the UI; tint it so no default colour ever shows.
            var cam = Camera.main;
            if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Palette.Paper; }

            Sfx.Init(gameObject);

            var canvasGO = new GameObject("Canvas", typeof(RectTransform));
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGO.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(720, 1280);
            scaler.matchWidthOrHeight = 0;   // layouts are designed against a 720-wide portrait screen
            canvasGO.AddComponent<GraphicRaycaster>();
            Canvas = (RectTransform)canvasGO.transform;

            screens = UI.Rect("Screens", Canvas).Stretch();
            Wipe = Transition.Create(Canvas);

            Wifi = gameObject.AddComponent<WifiSession>();
            Wifi.RoundStarting += OnWifiRound;
            Wifi.AfterChosen += OnWifiAfter;
            Wifi.Problem += OnWifiProblem;

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
                es.transform.SetParent(transform, false);
                es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
        }

        void Start()
        {
            ShowHome();
            LaunchIntro.Create();   // the opening animation plays once over home
        }

        void Swap(MonoBehaviour screen)
        {
            if (Current != null) Destroy(Current.gameObject);
            Current = screen;
        }

        /// <summary>Change screens behind the circle wipe.</summary>
        public void Go(System.Action swap)
        {
            if (Current == null) { swap(); return; }
            Wipe.Run(this, swap);
        }

        public void ShowHome()
        {
            var home = HomeScreen.Create(screens, PlayerCount);
            home.PlayRequested += (game, players) =>
            {
                PlayerCount = players;
                PlayerPrefs.SetInt("pm.players", players);
                Go(() => ShowIntro(game));
            };
            Swap(home);
        }

        /// <summary>The rules + difficulty screen shown before a game starts.</summary>
        public void ShowIntro(GameInfo game)
        {
            var intro = GameIntro.Create(screens, game, PlayerCount);
            intro.Back += () => Go(ShowHome);
            intro.Play += difficulty => { ResetSeries(); Go(() => ShowGame(game, difficulty)); };
            intro.Wifi += () => Go(() => ShowWifi(game));
            Swap(intro);
        }

        public void ShowGame(GameInfo game) => ShowGame(game, PlayerPrefs.GetInt($"pm.diff.{game.Id}", 1));

        public void ShowGame(GameInfo game, int difficulty)
        {
            if (winsForCount != PlayerCount) { SessionWins = new int[4]; ResetSeries(); winsForCount = PlayerCount; }
            PlayerPrefs.SetString("pm.last", game.Id);
            var host = GameHost.Create(screens, game, PlayerCount, difficulty);
            host.Closed += () => Go(ShowHome);
            host.ChangeSetup += () => Go(() => ShowIntro(game));
            Swap(host);
        }

        // ── Wi-Fi ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// The Wi-Fi screens for a game (host or join, your name, the lobby, waiting). Every Wi-Fi exit lands
        /// here (the lobby after a round, a lost host, a joiner leaving); back goes to the game's intro.
        /// </summary>
        public void ShowWifi(GameInfo game)
        {
            wifiGame = game;
            var screen = WifiScreen.Create(screens, game, Wifi);
            screen.Back += () => Go(() => ShowIntro(game));
            Swap(screen);
        }

        bool InWifiRound => Current is GameHost gh && gh.Net != null;

        /// <summary>Wi-Fi screen changes come from the network, so one can land mid-wipe (which
        /// <see cref="Go"/> would drop): wait for the wipe to finish instead.</summary>
        void GoWifi(System.Action swap)
        {
            if (Current == null || !Wipe.Busy) { Go(swap); return; }
            StartCoroutine(AfterWipe(swap));
        }

        System.Collections.IEnumerator AfterWipe(System.Action swap)
        {
            while (Wipe.Busy) yield return null;
            Go(swap);
        }

        /// <summary>A Wi-Fi round is starting: this phone's own board, as host or joiner (a rematch reuses the screen).</summary>
        void OnWifiRound(StartInfo round)
        {
            wifiGame = round.Game;
            bool Stale() => Wifi.Round != round || Wifi.Current == WifiSession.Role.None;   // it ended while the wipe ran
            // Decided when the swap runs, not now: a swap queued before this one may have replaced the screen.
            GoWifi(() =>
            {
                if (Stale()) { ShowWifi(round.Game); return; }
                if (Current is GameHost gh && gh != null && gh.Net != null) { gh.NewRound(round); return; }
                var host = GameHost.CreateNet(screens, round, Wifi);
                host.Closed += () => GoWifi(() => ShowWifi(round.Game));
                Swap(host);
            });
        }

        void OnWifiAfter(byte choice)
        {
            if (choice == WifiSession.ToLobby) GoWifi(() => ShowWifi(wifiGame));
            else if (choice == WifiSession.EndGame && InWifiRound) GoWifi(ShowHome);
            else if (choice == WifiSession.EndGame && Current is WifiScreen) GoWifi(() => ShowIntro(wifiGame));   // the host closed the lobby
        }

        /// <summary>The Wi-Fi game ended under us (the host left, or this joiner slept): back to the Wi-Fi screens.</summary>
        void OnWifiProblem(string text)
        {
            if (InWifiRound) GoWifi(() => ShowWifi(wifiGame));
            else if (Current is WifiScreen screen) screen.ShowProblem(text);   // in the lobby, joining or waiting
        }

        /// <summary>A sleeping host pauses everyone; a joiner away for more than a moment leaves.</summary>
        void OnApplicationPause(bool paused) => Wifi?.AppPaused(paused);
    }
}
