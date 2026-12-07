#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Switches the shared room palette (Resources/Textures/GoodSoupPalette_LUT.png) on or off for every
/// ProPixelizer material that points at it, so the graded and ungraded looks can be compared quickly.
/// Menu: Tools > Good Soup > Room Palette.
/// </summary>
public static class RoomPaletteToggle
{
    private const string LutPath = "Assets/Resources/Textures/GoodSoupPalette_LUT.png";

    [MenuItem("Tools/Good Soup/Room Palette/On")]
    public static void On() => Set(true);

    [MenuItem("Tools/Good Soup/Room Palette/Off")]
    public static void Off() => Set(false);

    private static void Set(bool on)
    {
        var lut = AssetDatabase.LoadAssetAtPath<Texture2D>(LutPath);
        if (lut == null)
        {
            Debug.LogError("Palette texture not found at " + LutPath);
            return;
        }

        int changed = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".mat")) continue;
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null || !material.HasProperty("_PaletteLUT") || !material.HasProperty("COLOR_GRADING")) continue;
            if (material.GetTexture("_PaletteLUT") != lut) continue;

            material.SetFloat("COLOR_GRADING", on ? 1f : 0f);
            if (on) material.EnableKeyword("COLOR_GRADING_ON");
            else material.DisableKeyword("COLOR_GRADING_ON");
            EditorUtility.SetDirty(material);
            changed++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"Room palette {(on ? "on" : "off")} for {changed} materials.");
    }
}
#endif
