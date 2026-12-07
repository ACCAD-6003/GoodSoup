#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// One-off helper: runs ProPixelizer 2.0's own material updater over every material in the project,
/// instead of pressing "Update" in the inspector of each material one at a time.
/// Menu: Tools > Good Soup > Migrate ProPixelizer Materials.
/// Safe to delete once the materials have been migrated.
/// </summary>
public static class MigrateProPixelizerMaterials
{
    // ProPixelizer's updaters live in another assembly, so they are looked up by name.
    private static readonly string[] UpdaterTypes =
    {
        // Renames 1.x properties and moves PixelizedWithOutline materials onto the 2.0 Uber shader.
        "ProPixelizer.Tools.Migration.ProPixelizer2_0b1MaterialUpdater",
    };

    // ProPixelizer/SRP/PixelizedWithOutline (the two ids ProPixelizer itself recognises).
    private static readonly string[] OldShaderGuids =
    {
        "71d6765ad72e11541bc1448c891bbcf9",
        "8dd346b62451e76418dabc2355815f15",
    };

    [MenuItem("Tools/Good Soup/Migrate ProPixelizer Materials")]
    public static void Migrate()
    {
        var updaters = UpdaterTypes
            .Select(FindType)
            .Where(t => t != null)
            .Select(t => new { instance = Activator.CreateInstance(t), type = t })
            .ToList();
        if (updaters.Count == 0)
        {
            Debug.LogError("ProPixelizer material updaters not found. Is ProPixelizer 2.x imported and compiling?");
            return;
        }

        int migrated = 0, failed = 0, total = 0;
        string[] guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets" });
        try
        {
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                EditorUtility.DisplayProgressBar("Migrating ProPixelizer materials", path, (float)i / guids.Length);
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null) continue;
                // Only real material files that are on the old ProPixelizer shader. The updater itself does not
                // check this, and would happily move fonts, mirrors and URP Lit materials onto the Uber shader.
                if (!path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) continue;
                if (material.shader == null
                    || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(material.shader, out string shaderGuid, out long _)
                    || Array.IndexOf(OldShaderGuids, shaderGuid) < 0) continue;
                total++;

                bool changed = false;
                foreach (var updater in updaters)
                {
                    try
                    {
                        var so = new SerializedObject(material);
                        var check = updater.type.GetMethod("CheckForUpdate", new[] { typeof(SerializedObject) });
                        var update = updater.type.GetMethod("DoUpdate", new[] { typeof(SerializedObject) });
                        if (check == null || update == null) continue;
                        if (!(bool)check.Invoke(updater.instance, new object[] { so })) continue;
                        update.Invoke(updater.instance, new object[] { so });
                        so.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(material);
                        changed = true;
                    }
                    catch (Exception e)
                    {
                        failed++;
                        Debug.LogError($"Could not migrate {path}: {(e is TargetInvocationException t && t.InnerException != null ? t.InnerException : e)}", material);
                    }
                }
                if (changed)
                {
                    migrated++;
                    Debug.Log($"Migrated {path} -> {material.shader.name}", material);
                }
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"ProPixelizer migration finished: {migrated} migrated, {failed} failed, {total} materials checked.");
    }

    private static Type FindType(string fullName)
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            var type = assembly.GetType(fullName, false);
            if (type != null) return type;
        }
        return null;
    }
}
#endif
