using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class KitchenLightingPrototype
{
    const string Source = "Assets/Scenes/InGame/Kitchen.unity";
    const string Target = "Assets/Scenes/InGame/Kitchen Lighting Prototype.unity";
    const string Art = "Assets/Scenes/InGame/Kitchen Lighting Prototype Assets";

    [MenuItem("Tools/Good Soup/Open Kitchen Lighting Prototype")]
    public static void Open()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            EditorSceneManager.OpenScene(Target);
    }

    [MenuItem("Tools/Good Soup/Build Kitchen Lighting Prototype")]
    private static void BuildFromMenu()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build();
    }

    public static void Build()
    {
        if (File.Exists(Target))
            throw new InvalidOperationException("A prototype scene already exists. Move it before rebuilding.");
        if (!AssetDatabase.IsValidFolder(Art))
            AssetDatabase.CreateFolder("Assets/Scenes/InGame", "Kitchen Lighting Prototype Assets");

        var scene = EditorSceneManager.OpenScene(Source);
        var roots = scene.GetRootGameObjects();
        var camera = roots.SelectMany(root => root.GetComponentsInChildren<CameraShake>())
            .Select(shake => shake.GetComponent<Camera>()).First(cam => cam != null && cam.isActiveAndEnabled);
        var geometry = roots.SelectMany(root => root.GetComponentsInChildren<MeshRenderer>(true)).ToArray();
        var floor = geometry.Single(renderer => renderer.name == "Floor").bounds;
        var window = roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true))
            .Single(transform => transform.name == "Window");
        var windowMeshes = window.GetComponentsInChildren<MeshRenderer>();
        var windowBounds = windowMeshes.Length > 0 ? windowMeshes[0].bounds : new Bounds(window.position, Vector3.zero);
        foreach (var renderer in windowMeshes.Skip(1))
            windowBounds.Encapsulate(renderer.bounds);

        Debug.Log($"Kitchen prototype: camera {camera.name}, floor {floor}, window {windowBounds}");
        string captures = Environment.GetEnvironmentVariable("GOODSOUPlightingCaptures");
        if (string.IsNullOrEmpty(captures)) captures = Path.Combine("Recordings", "Kitchen Lighting Prototype");
        Directory.CreateDirectory(captures);
        TryCapture(camera, captures, "Kitchen-Original-Unity.png");

        var existing = roots.SelectMany(root => root.GetComponentsInChildren<Light>(true)).ToArray();
        foreach (var light in existing)
        {
            if (light.type != LightType.Spot) continue;
            bool windowLight = light.color.b < .4f;
            light.color = windowLight ? new Color(1f, .77f, .48f) : new Color(.82f, .85f, 1f);
            light.intensity *= windowLight ? .59f : .72f;
        }

        var variants = new Dictionary<Material, Material>();
        foreach (var renderer in geometry)
        {
            var slots = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < slots.Length; i++)
            {
                var original = slots[i];
                if (!original || !original.HasProperty("_BaseColor")) continue;
                string label = original.name.ToLowerInvariant();
                string path = AssetDatabase.GetAssetPath(original).ToLowerInvariant();
                bool boards = label == "wood floor";
                bool wall = label == "mat_blue" || label == "mat blue";
                bool cabinets = path.Contains("cabinets (top & bottom)") ||
                    label.Contains("cabinet") && !label.Contains("handle");
                if (!(boards || wall || cabinets)) continue;
                if (!variants.TryGetValue(original, out var material))
                {
                    material = new Material(original);
                    material.name = original.name + " - Kitchen Lighting";
                    if (wall) material.SetColor("_BaseColor", new Color(.76f, .73f, .87f));
                    else material.SetColor("_BaseColor", boards ? new Color(1f, .91f, .83f) : new Color(1f, .88f, .77f));
                    if (material.HasProperty("_AmbientLight"))
                        material.SetColor("_AmbientLight", wall ? new Color(.31f, .30f, .43f) : new Color(.34f, .26f, .25f));
                    if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", cabinets ? .19f : .08f);
                    if (material.HasProperty("COLOR_GRADING"))
                    {
                        material.SetFloat("COLOR_GRADING", 0f);
                        material.DisableKeyword("COLOR_GRADING_ON");
                    }
                    AssetDatabase.CreateAsset(material, AssetDatabase.GenerateUniqueAssetPath(Art + "/" + material.name + ".mat"));
                    variants.Add(original, material);
                }
                slots[i] = material;
                changed = true;
            }
            if (changed)
            {
                renderer.sharedMaterials = slots;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
        }

        var rig = new GameObject("Kitchen Lighting - Window and Fill");
        Vector3 inward = floor.center - windowBounds.center;
        inward.y = 0;
        inward.Normalize();
        float room = Mathf.Max(floor.size.x, floor.size.z);
        var aim = windowBounds.center + inward * room * .29f;
        aim.y = floor.max.y + .04f;
        var origin = windowBounds.center + inward * room * .035f + Vector3.up * room * .07f;
        var sun = AddSpot(rig.transform, "Amber window projection", origin, aim,
            new Color(1f, .73f, .40f), 95f, room, 61f);
        sun.cookie = MakeCookie();
        var fillPosition = floor.center + Vector3.up * room * .55f;
        fillPosition -= inward * room * .12f;
        AddSpot(rig.transform, "Lavender room bounce", fillPosition, floor.center + inward * room * .1f,
            new Color(.74f, .80f, 1f), 80f, room * 1.25f, 112f);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.31f, .18f, .20f);
        PrefabUtility.RecordPrefabInstancePropertyModifications(camera);

        if (!EditorSceneManager.SaveScene(scene, Target))
            throw new InvalidOperationException("Unity could not save the prototype scene.");

        Debug.Log($"Saved kitchen prototype with {variants.Count} local material variants.");
        TryCapture(camera, captures, "Kitchen-Lighting-Prototype-Unity.png");
    }

    [MenuItem("Tools/Good Soup/Refine Kitchen Lighting Prototype")]
    public static void Refine()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(Target);
        var roots = scene.GetRootGameObjects();
        var camera = roots.SelectMany(root => root.GetComponentsInChildren<CameraShake>())
            .Select(shake => shake.GetComponent<Camera>()).First(cam => cam != null && cam.isActiveAndEnabled);
        var rig = roots.Single(root => root.name == "Kitchen Lighting - Window and Fill");
        var windowLight = rig.transform.Find("Amber window projection").GetComponent<Light>();
        windowLight.intensity = 225f;
        windowLight.spotAngle = 49f;
        windowLight.innerSpotAngle = 40f;
        var fill = rig.transform.Find("Lavender room bounce").GetComponent<Light>();
        fill.intensity = 138f;
        fill.color = new Color(.87f, .88f, 1f);

        var geometry = roots.SelectMany(root => root.GetComponentsInChildren<MeshRenderer>(true)).ToArray();
        var walnut = AssetDatabase.LoadAssetAtPath<Material>(Art + "/Honey walnut.mat");
        foreach (var renderer in geometry)
        {
            var slots = renderer.sharedMaterials;
            bool updated = false;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null || slots[i].name != "mat_darkBrown") continue;
                if (walnut == null)
                {
                    walnut = new Material(slots[i]) { name = "Honey walnut" };
                    walnut.SetColor("_BaseColor", new Color(.47f, .24f, .105f));
                    walnut.SetColor("_AmbientLight", new Color(.34f, .276f, .25f));
                    walnut.SetFloat("_Smoothness", .20f);
                    if (walnut.HasProperty("COLOR_GRADING"))
                    {
                        walnut.SetFloat("COLOR_GRADING", 0);
                        walnut.DisableKeyword("COLOR_GRADING_ON");
                    }
                    AssetDatabase.CreateAsset(walnut, Art + "/Honey walnut.mat");
                }
                slots[i] = walnut;
                updated = true;
            }
            if (!updated) continue;
            renderer.sharedMaterials = slots;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { Art }))
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (!material.name.StartsWith("mat_blue", StringComparison.Ordinal)) continue;
            material.SetColor("_BaseColor", new Color(.88f, .82f, .95f));
            material.SetColor("_AmbientLight", new Color(.40f, .36f, .49f));
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
        }

        AddBackdrop(camera);
        EditorSceneManager.SaveScene(scene);
        TryCapture(camera, Path.Combine("Recordings", "Kitchen Lighting Prototype"), "Kitchen-Lighting-Prototype-Unity.png");
        Debug.Log("Refined kitchen prototype and rendered its room camera.");
    }
    static void AddBackdrop(Camera camera)
    {
        if (camera.transform.Find("Toasted rose backdrop") != null) return;
        var shader = Shader.Find("GoodSoup/Pixel Background");
        if (shader == null) return;
        var material = new Material(shader) { name = "Toasted rose backdrop" };
        material.SetColor("_ColA", new Color(.245f, .143f, .179f));
        material.SetColor("_ColB", new Color(.286f, .171f, .199f));
        material.SetColor("_ColC", new Color(.333f, .204f, .225f));
        material.SetColor("_ColD", new Color(.377f, .236f, .244f));
        material.SetColor("_MoteColor", new Color(1f, .80f, .53f));
        material.SetFloat("_Seed", 29);
        material.SetFloat("_MoteDensity", .0016f);
        AssetDatabase.CreateAsset(material, AssetDatabase.GenerateUniqueAssetPath(Art + "/Toasted rose backdrop.mat"));

        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Toasted rose backdrop";
        quad.layer = 3;
        UnityEngine.Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(camera.transform, false);
        quad.transform.localPosition = Vector3.forward * (camera.farClipPlane - 2f);
        float height = 2.1f * camera.orthographicSize;
        quad.transform.localScale = new Vector3(height * 2.65f, height, 1f);
        var renderer = quad.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }
    static Light AddSpot(Transform parent, string name, Vector3 origin, Vector3 aim,
        Color color, float intensity, float range, float angle)
    {
        var light = new GameObject(name).AddComponent<Light>();
        light.transform.SetParent(parent);
        light.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(aim - origin, Vector3.up));
        light.type = LightType.Spot;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.spotAngle = angle;
        light.innerSpotAngle = angle * .8f;
        return light;
    }

    static Texture2D MakeCookie()
    {
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = Mathf.Abs((x + .5f) / size - .5f);
            float v = Mathf.Abs((y + .5f) / size - .5f);
            float edge = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.39f, .31f, u)) *
                Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.37f, .30f, v));
            float cross = Mathf.SmoothStep(.17f, 1, Mathf.InverseLerp(.014f, .043f, Mathf.Min(u, v)));
            float transmission = edge * cross;
            pixels[y * size + x] = new Color(transmission, transmission, transmission, transmission);
        }
        tex.SetPixels(pixels);
        tex.Apply();
        tex.name = "Soft four-pane window cookie";
        tex.wrapMode = TextureWrapMode.Clamp;
        AssetDatabase.CreateAsset(tex, AssetDatabase.GenerateUniqueAssetPath(Art + "/Soft Window Cookie.asset"));
        return tex;
    }

    static void TryCapture(Camera camera, string folder, string name)
    {
        if (string.IsNullOrWhiteSpace(folder)) return;
        var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        var previous = camera.targetTexture;
        var active = RenderTexture.active;
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            File.WriteAllBytes(Path.Combine(folder, name), image.EncodeToPNG());
        }
        catch (Exception error)
        {
            Debug.LogWarning($"Could not capture {name}: {error.Message}");
        }
        finally
        {
            camera.targetTexture = previous;
            RenderTexture.active = active;
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(image);
        }
    }
}



