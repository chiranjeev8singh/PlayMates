using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PlayMates
{
    /// <summary>
    /// App entry point: builds the canvas and swaps between the home screen and a running game.
    /// Created automatically after the first scene loads, so no scene wiring is needed.
    /// </summary>
    public class AppRoot : MonoBehaviour
    {
        public static AppRoot Instance { get; private set; }

        public int PlayerCount = 1;
        public RectTransform Canvas { get; private set; }
        public MonoBehaviour Current { get; private set; }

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

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
                es.transform.SetParent(transform, false);
                es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
        }

        void Start() => ShowHome();

        void Swap(MonoBehaviour screen)
        {
            if (Current != null) Destroy(Current.gameObject);
            Current = screen;
        }

        public void ShowHome()
        {
            var home = HomeScreen.Create(Canvas, PlayerCount);
            home.PlayRequested += (game, players) =>
            {
                PlayerCount = players;
                ShowGame(game);
            };
            Swap(home);
        }

        public void ShowGame(GameInfo game)
        {
            var host = GameHost.Create(Canvas, game, PlayerCount);
            host.Closed += ShowHome;
            Swap(host);
        }
    }
}
