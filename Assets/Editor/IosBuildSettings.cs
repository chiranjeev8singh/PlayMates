#if UNITY_IOS
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace PlayMates.EditorTools
{
    /// <summary>Info.plist entries the App Store needs on every upload, plus the local-network keys for Wi-Fi games.</summary>
    public static class IosBuildSettings
    {
        [PostProcessBuild]
        public static void OnPostprocessBuild(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            string plistPath = path + "/Info.plist";
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            // The app uses no encryption beyond what iOS provides: skips the export-compliance question.
            plist.root.SetBoolean("ITSAppUsesNonExemptEncryption", false);
            // Wi-Fi games: iOS asks for local network access, and Bonjour only sees the types listed here.
            plist.root.SetString("NSLocalNetworkUsageDescription",
                "Huddle Up uses your Wi-Fi to find family games nearby and play together.");
            var bonjour = plist.root.CreateArray("NSBonjourServices");
            bonjour.AddString("_huddleup._tcp");
            plist.WriteToFile(plistPath);
        }
    }
}
#endif
