using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class RoomLightingPrototypes
{
    const string Scenes = "Assets/Scenes/InGame/";
    const string Art = Scenes + "Room Lighting Prototype Assets/";
    const string CaptureFolder = "Recordings/Room Lighting Prototypes";

    sealed class Palette
    {
        public readonly string Scene;
        public readonly Color Paint;
        public readonly Color Key;
        public readonly Color Backdrop;
        public readonly float ExistingSpotScale;
        public readonly float Fill;

        public Palette(string scene, Color paint, Color key, Color backdrop, float spotScale, float fill)
        {
            Scene = scene;
            Paint = paint;
            Key = key;
            Backdrop = backdrop;
            ExistingSpotScale = spotScale;
            Fill = fill;
        }

        public string Source => Scenes + Scene + ".unity";
        public string Prototype => Scenes + Scene + " Lighting Prototype.unity";
    }

    static readonly Palette[] Rooms =
    {
        new Palette("Hallway", new Color(.80f,.56f,.67f), new Color(1f,.83f,.68f), new Color(.20f,.21f,.33f), .71f, .44f),
        new Palette("Bedroom", new Color(.66f,.59f,.84f), new Color(1f,.89f,.83f), new Color(.25f,.20f,.35f), .77f, .35f),
        new Palette("Bathroom", new Color(.78f,.77f,.88f), new Color(.87f,.95f,1f), new Color(.16f,.26f,.32f), .76f, .39f),
        new Palette("AtSchool", new Color(.43f,.46f,.55f), new Color(1f,.89f,.74f), new Color(.23f,.25f,.30f), .63f, .38f),
        new Palette("Kitchen", new Color(.74f,.69f,.85f), new Color(1f,.90f,.78f), new Color(.31f,.18f,.20f), 1f, .29f)
    };

    [MenuItem("Tools/Good Soup/Build Room Lighting Prototypes")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Directory.CreateDirectory(CaptureFolder);
        int success = 0;
        foreach (var look in Rooms)
        {
            try
            {
                Apply(look);
                success++;
            }
            catch (Exception error)
            {
                Debug.LogError($"Could not build lighting prototype for {look.Scene}: {error}");
            }
        }
        Debug.Log($"Room lighting prototypes saved and captured: {success}/{Rooms.Length}");
    }

    [MenuItem("Tools/Good Soup/Finish Apartment Walls and Bedroom Art")]
    public static void FinishWallsAndArt()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Directory.CreateDirectory(CaptureFolder);
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(Art + "Even Room Walls.shader");
        foreach (var look in Rooms.OrderBy(room => room.Scene == "Bedroom"))
        {
            var scene = EditorSceneManager.OpenScene(look.Prototype);
            var roots = scene.GetRootGameObjects();
            var renderers = roots.SelectMany(root => root.GetComponentsInChildren<MeshRenderer>(true)).ToArray();
            var floor = renderers.First(renderer => look.Scene == "Bedroom"
                ? renderer.name == "Plane" && renderer.transform.parent.name == "WallsAndFloor"
                : renderer.name == "Floor");
            var paint = AssetDatabase.LoadAssetAtPath<Material>(Art + look.Scene + " wall paint.mat");
            float wear = look.Scene == "AtSchool" ? .34f : look.Scene == "Bathroom" ? .64f : .89f;
            paint.SetFloat("_Wear", wear);
            paint.SetFloat("_FloorY", floor.bounds.max.y);
            EditorUtility.SetDirty(paint);
            AssetDatabase.SaveAssetIfDirty(paint);

            if (look.Scene == "Bedroom")
            {
                int total = BrightenBedroomArt(shader, renderers);
                if (total != 4) throw new InvalidOperationException($"Expected four bedroom paintings and posters, found {total}.");
                EditorSceneManager.SaveScene(scene);
            }
            Capture(RoomCamera(roots), look.Scene + "-Painted-Walls.png");
            Debug.Log($"Paint finish rendered for {look.Scene} at height {floor.bounds.max.y:F2} with wear {wear:F2}.");
        }
    }

    static int BrightenBedroomArt(Shader shader, MeshRenderer[] renderers)
    {
        string[] names = { "Avocado", "Beach", "Strawberry", "Poster" };
        var variants = new Dictionary<Material, Material>();
        foreach (string name in names)
        {
            var original = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/" + name + ".mat");
            if (!original) throw new InvalidOperationException("Missing artwork material " + name);
            string path = Art + "Bedroom artwork - " + name + ".mat";
            var variant = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!variant)
            {
                variant = new Material(shader) { name = "Bedroom artwork - " + name };
                variant.SetTexture("_BaseMap", original.GetTexture("_BaseMap"));
                variant.SetTextureScale("_BaseMap", original.GetTextureScale("_BaseMap"));
                variant.SetTextureOffset("_BaseMap", original.GetTextureOffset("_BaseMap"));
                // Keep the original image colors and a little face shading so the art still sits on the wall.
                variant.SetColor("_BaseColor", new Color(.99f, .985f, .98f));
                variant.SetFloat("_FaceShade", .3f);
                variant.SetFloat("_Wear", 0);
                AssetDatabase.CreateAsset(variant, path);
            }
            variants.Add(original, variant);
        }

        var seen = new HashSet<Material>();
        foreach (var renderer in renderers)
        {
            var slots = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null) continue;
                if (variants.TryGetValue(slots[i], out var variant))
                {
                    slots[i] = variant;
                    changed = true;
                }
                if (variants.ContainsValue(slots[i])) seen.Add(slots[i]);
            }
            if (!changed) continue;
            renderer.sharedMaterials = slots;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }
        return seen.Count;
    }
    static void Apply(Palette look)
    {
        var original = EditorSceneManager.OpenScene(look.Source);
        var originalCamera = RoomCamera(original.GetRootGameObjects());
        Capture(originalCamera, look.Scene + "-Original.png");

        bool exists = File.Exists(look.Prototype);
        var scene = exists ? EditorSceneManager.OpenScene(look.Prototype) : original;
        var roots = scene.GetRootGameObjects();
        var camera = RoomCamera(roots);
        var renderers = roots.SelectMany(root => root.GetComponentsInChildren<MeshRenderer>(true)).ToArray();
        var lights = roots.SelectMany(root => root.GetComponentsInChildren<Light>(true)).ToArray();
        bool kitchen = look.Scene == "Kitchen";
        int walls = SetWallPaint(look, renderers);
        if (walls == 0) throw new InvalidOperationException("Could not identify the visible wall meshes.");

        if (!exists)
        {
            foreach (var light in lights.Where(light => light.type == LightType.Spot))
            {
                light.intensity *= look.ExistingSpotScale;
                PrefabUtility.RecordPrefabInstancePropertyModifications(light);
            }
        }

        if (kitchen)
        {
            var window = lights.First(light => light.name == "Amber window projection");
            window.color = new Color(1f, .79f, .46f);
            window.intensity = 290f;
            var spot = lights.First(light => light.name == "Lavender room bounce");
            spot.intensity = 73f;
        }
        AddBroadFill(look, roots, camera);
        UseBackdrop(look, camera);

        if (!EditorSceneManager.SaveScene(scene, look.Prototype))
            throw new InvalidOperationException("Could not save " + look.Prototype);
        Capture(camera, look.Scene + "-Lighting-Prototype.png");
        Debug.Log($"Room lighting: {look.Scene}, {walls} structural wall renderers, {lights.Length} original lights.");
    }

    static Camera RoomCamera(GameObject[] roots)
    {
        var cameras = roots.SelectMany(root => root.GetComponentsInChildren<Camera>(false)).ToArray();
        return cameras.FirstOrDefault(camera => camera.isActiveAndEnabled && camera.GetComponent<CameraShake>()) ??
               cameras.First(camera => camera.isActiveAndEnabled && camera.orthographic);
    }

    static int SetWallPaint(Palette look, MeshRenderer[] renderers)
    {
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(Art + "Even Room Walls.shader");
        if (shader == null) throw new InvalidOperationException("Even Room Walls shader is missing.");
        int count = 0;
        foreach (var renderer in renderers)
        {
            if (!IsRoomWall(renderer, look.Scene)) continue;
            var slots = renderer.sharedMaterials;
            for (int i = 0; i < slots.Length; i++)
            {
                var source = slots[i];
                if (source == null || source.shader == shader) continue;
                var texture = source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap") : null;
                string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source));
                string path = Art + look.Scene + " wall " + (texture == null ? "paint" : guid) + ".mat";
                var paint = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (paint == null)
                {
                    paint = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) };
                    paint.SetColor("_BaseColor", look.Paint);
                    if (texture != null)
                    {
                        paint.SetTexture("_BaseMap", texture);
                        paint.SetTextureScale("_BaseMap", source.GetTextureScale("_BaseMap"));
                        paint.SetTextureOffset("_BaseMap", source.GetTextureOffset("_BaseMap"));
                    }
                    AssetDatabase.CreateAsset(paint, path);
                }
                slots[i] = paint;
            }
            renderer.sharedMaterials = slots;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            count++;
        }
        return count;
    }

    static bool IsRoomWall(MeshRenderer renderer, string scene)
    {
        string name = renderer.name.Replace(" ", "").ToLowerInvariant();
        if (name == "wall" || name == "wall1" || name == "wall2" ||
            name.StartsWith("wall1(", StringComparison.Ordinal) ||
            name.StartsWith("wall2(", StringComparison.Ordinal)) return true;
        if (scene != "Bedroom" || (name != "plane(1)" && name != "plane(2)" && name != "plane(7)")) return false;
        var bounds = renderer.bounds.size;
        if (bounds.y < .8f || Mathf.Max(bounds.x, bounds.z) < .8f) return false;
        for (var parent = renderer.transform.parent; parent != null; parent = parent.parent)
            if (parent.name == "WallsAndFloor") return true;
        return false;
    }

    static void AddBroadFill(Palette look, GameObject[] roots, Camera camera)
    {
        const string name = "Broad room fill";
        var existing = roots.FirstOrDefault(root => root.name == name);
        var light = existing ? existing.GetComponent<Light>() : new GameObject(name).AddComponent<Light>();
        light.type = LightType.Directional;
        light.shadows = LightShadows.None;
        light.transform.rotation = Quaternion.Euler(56f, camera.transform.eulerAngles.y + 20f, 0);
        light.color = look.Key;
        light.intensity = look.Fill;
    }

    static void UseBackdrop(Palette look, Camera camera)
    {
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = look.Backdrop;
        PrefabUtility.RecordPrefabInstancePropertyModifications(camera);
        if (look.Scene == "Kitchen" || camera.transform.Find("Room lighting backdrop") != null) return;
        var shader = Shader.Find("GoodSoup/Pixel Background");
        if (shader == null) return;
        string path = Art + look.Scene + " backdrop.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader) { name = look.Scene + " backdrop" };
            material.SetColor("_ColA", look.Backdrop * .79f);
            material.SetColor("_ColB", look.Backdrop * .90f);
            material.SetColor("_ColC", look.Backdrop * 1.05f);
            material.SetColor("_ColD", look.Backdrop * 1.17f);
            material.SetColor("_MoteColor", Color.Lerp(look.Key, Color.white, .4f));
            material.SetFloat("_MoteDensity", .0018f);
            AssetDatabase.CreateAsset(material, path);
        }
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "Room lighting backdrop";
        quad.layer = 3;
        UnityEngine.Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(camera.transform, false);
        quad.transform.localPosition = Vector3.forward * (camera.farClipPlane - 2f);
        float height = camera.orthographicSize * 2.1f;
        quad.transform.localScale = new Vector3(height * 2.65f, height, 1f);
        var renderer = quad.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    static void Capture(Camera camera, string filename)
    {
        var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            File.WriteAllBytes(Path.Combine(CaptureFolder, filename), image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = previousTarget;
            RenderTexture.active = previousActive;
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(image);
        }
    }
}


