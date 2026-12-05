using System.Runtime.InteropServices;
using UnityEngine;

namespace PlayMates
{
    /// <summary>Short haptic taps. iOS uses UIFeedbackGenerator (Plugins/iOS/PMHaptics.mm);
    /// Android uses a short Vibrator pulse. Handheld.Vibrate() only does one long buzz.</summary>
    public static class Haptics
    {
        public enum Kind { Light = 0, Medium = 1, Heavy = 2, Error = 3 }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void PMHaptic(int style);
#endif

        static bool? on;
        /// <summary>The player's haptics switch (Home header), saved between launches.</summary>
        public static bool On
        {
            get => on ??= PlayerPrefs.GetInt("pm.haptics", 1) == 1;
            set { on = value; PlayerPrefs.SetInt("pm.haptics", value ? 1 : 0); }
        }

        /// <summary>Two quick taps (a golden mole).</summary>
        public static void Double(MonoBehaviour host, Kind kind)
        {
            Play(kind);
            if (host != null && host.isActiveAndEnabled) host.StartCoroutine(Ease.Delay(0.09f, () => Play(kind)));
        }

        public static void Play(Kind kind)
        {
            if (!On) return;
#if UNITY_IOS && !UNITY_EDITOR
            PMHaptic((int)kind);
#elif UNITY_ANDROID && !UNITY_EDITOR
            long ms = kind switch { Kind.Light => 20, Kind.Medium => 30, Kind.Heavy => 45, _ => 150 };
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                vibrator?.Call("vibrate", ms);
            }
            catch (System.Exception) { /* no vibrator */ }
#endif
        }

        // Never called. Referencing Handheld.Vibrate makes Unity add the Android VIBRATE permission.
        static void RequestVibratePermission() => Handheld.Vibrate();
    }
}
