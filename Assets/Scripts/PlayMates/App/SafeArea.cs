using UnityEngine;

namespace PlayMates
{
    /// <summary>Keeps a RectTransform inside the device safe area (notch, home indicator).</summary>
    [RequireComponent(typeof(RectTransform))]
    public class SafeArea : MonoBehaviour
    {
        public bool Top = true, Bottom = true, Sides = true;
        Rect applied;
        Vector2Int screen;

        void OnEnable() => Apply();
        void Update()
        {
            if (Screen.safeArea != applied || screen.x != Screen.width || screen.y != Screen.height) Apply();
        }

        void Apply()
        {
            applied = Screen.safeArea;
            screen = new Vector2Int(Screen.width, Screen.height);
            if (Screen.width <= 0 || Screen.height <= 0) return;
            var rt = (RectTransform)transform;
            var min = new Vector2(applied.xMin / Screen.width, applied.yMin / Screen.height);
            var max = new Vector2(applied.xMax / Screen.width, applied.yMax / Screen.height);
            if (!Sides) { min.x = 0; max.x = 1; }
            if (!Bottom) min.y = 0;
            if (!Top) max.y = 1;
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
