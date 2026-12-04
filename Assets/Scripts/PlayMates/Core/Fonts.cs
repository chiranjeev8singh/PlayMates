using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace PlayMates
{
    public enum TextLook
    {
        Plain,      // flat colour
        Outline,    // thick ink outline + drop shadow: titles, scores, anything that must pop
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

            outline = new Material(plain) { name = "LilitaOne Outline" };
            outline.EnableKeyword(ShaderUtilities.Keyword_Outline);
            outline.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.24f);
            outline.SetColor(ShaderUtilities.ID_OutlineColor, Palette.Ink);
            outline.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            outline.SetColor(ShaderUtilities.ID_UnderlayColor, Palette.A(Palette.Ink, 0.9f));
            outline.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.15f);
            outline.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.75f);
            outline.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.24f);
            outline.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.05f);
            // Outline and underlay need room in the SDF; widen the face padding the shader samples.
            outline.SetFloat(ShaderUtilities.ID_FaceDilate, 0.05f);
        }
    }
}
