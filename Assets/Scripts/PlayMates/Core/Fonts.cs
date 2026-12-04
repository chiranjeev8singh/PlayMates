using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace PlayMates
{
    public enum TextLook
    {
        Plain,      // flat colour
        Outline,    // bold display text with a soft drop shadow: titles, scores, anything that must pop
    }

    /// <summary>
    /// The app's one typeface, Lilita One (SIL Open Font License, Resources/Fonts), turned into a
    /// dynamic TMP font asset at runtime, plus one shared material per <see cref="TextLook"/>.
    /// Falls back to TMP's default font if the file is missing.
    /// </summary>
    public static class Fonts
    {
        static TMP_FontAsset main;
        static Material plain, outline;

        public static TMP_FontAsset Main { get { Init(); return main; } }

        public static Material Get(TextLook look)
        {
            Init();
            return look == TextLook.Outline ? outline : plain;
        }

        static void Init()
        {
            if (main != null) return;
            var font = Resources.Load<Font>("Fonts/LilitaOne-Regular");
            if (font != null)
                main = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);   // one atlas page, so the shared outline material always matches
            if (main == null)
            {
                Debug.LogWarning("PlayMates: Lilita One font missing, using the TMP default font.");
                main = TMP_Settings.defaultFontAsset;
            }
            main.name = "LilitaOne SDF (runtime)";

            plain = main.material;

            outline = new Material(plain) { name = "LilitaOne Shadow" };
            outline.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            outline.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0.08f, 0.1f, 0.25f, 0.28f));
            outline.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0f);
            outline.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.55f);
            outline.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.1f);
            outline.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.35f);
        }
    }
}
