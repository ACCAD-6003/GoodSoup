using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;

public static class BedroomSurfacePolish
{
    const string ScenePath = "Assets/Scenes/InGame/Bedroom Lighting Prototype.unity";
    const string Art = "Assets/Scenes/InGame/Room Lighting Prototype Assets/";
    const string CaptureFolder = "Recordings/Room Lighting Prototypes";

    [MenuItem("Tools/Good Soup/Polish Bedroom Surfaces")]
    public static void Apply()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var transforms = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
        var structure = transforms.Single(item => item.name == "WallsAndFloor");
        var camera = transforms.Select(item => item.GetComponent<Camera>())
            .First(item => item && item.isActiveAndEnabled && item.GetComponent<CameraShake>());
        var rug = transforms.Single(item => item.name == "Rug").GetComponent<MeshRenderer>();
        var floor = structure.Find("Plane").GetComponent<ProBuilderMesh>();
        var farWall = structure.Find("Plane (2)").GetComponent<ProBuilderMesh>();
        var doorwayReturn = structure.Find("Plane (7)");
        var floorTop = floor.GetComponent<Renderer>().bounds.max.y;

        ApplyRug(rug, floorTop);
        RemapFloor(floor);
        RestoreDecoration(structure.Find("Avocado"), "Assets/Resources/Materials/Avocado.mat");
        RestoreDecoration(structure.Find("Plane (6)"), "Assets/mat_black_real.mat");
        RestoreDecoration(structure.Find("Quad"), "Assets/Resources/Materials/FillerBg.mat");

        // The extension of the left return runs almost two metres behind the wall plane.
        // Compress just its visible mesh towards the jamb. Its original collider stays in place.
        ShortenRenderMesh(doorwayReturn.GetComponent<ProBuilderMesh>(), "Bedroom left doorway return",
            vertex => new Vector3(vertex.x, vertex.y, Mathf.Lerp(4.65f, vertex.z, .46f)));
        // The opposite threshold has a second set of vertices on a recessed parallel plane.
        ShortenRenderMesh(farWall, "Bedroom right doorway return",
            vertex => new Vector3(vertex.x, Mathf.Max(vertex.y, -.70f), vertex.z));

        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save bedroom prototype.");
        Capture(camera);
        Debug.Log("Bedroom surface polish saved and captured.");
    }

    static void ApplyRug(MeshRenderer rug, float floorTop)
    {
        string path = Art + "Bedroom rug cutout.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader) throw new InvalidOperationException("Could not find Universal Render Pipeline/Unlit.");
            material = new Material(shader) { name = "Bedroom rug cutout" };
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Models/Rug.png"));
            material.SetColor("_BaseColor", new Color(.96f, .89f, .95f));
            material.SetFloat("_AlphaClip", 1);
            material.SetFloat("_Cutoff", .48f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = (int)RenderQueue.AlphaTest;
            AssetDatabase.CreateAsset(material, path);
        }
        var position = rug.transform.position;
        position.y += floorTop + .012f - rug.bounds.min.y;
        rug.transform.position = position;
        rug.sharedMaterial = material;
        rug.shadowCastingMode = ShadowCastingMode.Off;
        rug.receiveShadows = false;
        PrefabUtility.RecordPrefabInstancePropertyModifications(rug);
        PrefabUtility.RecordPrefabInstancePropertyModifications(rug.transform);
    }

    static void RemapFloor(ProBuilderMesh floor)
    {
        var positions = floor.positions;
        var uv = new List<Vector4>(positions.Count);
        foreach (var vertex in positions)
        {
            var offset = floor.transform.TransformVector(vertex);
            uv.Add(new Vector4(offset.x / 2.15f, offset.z / 2.15f, 0, 0));
        }
        foreach (var face in floor.faces) face.manualUV = true;
        floor.SetUVs(0, uv);
        floor.ToMesh();
        floor.Refresh();
        EditorUtility.SetDirty(floor);
        var renderer = floor.GetComponent<MeshRenderer>();
        string path = Art + "Bedroom floorboards.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/wood floor.mat"))
                { name = "Bedroom floorboards" };
            material.SetTextureScale("_BaseMap", Vector2.one);
            material.SetTextureOffset("_BaseMap", Vector2.zero);
            material.SetColor("_OutlineColor", Color.clear);
            material.SetFloat("_PixelSize", 2);
            AssetDatabase.CreateAsset(material, path);
        }
        renderer.sharedMaterial = material;
    }

    static void RestoreDecoration(Transform child, string materialPath)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (!material) throw new InvalidOperationException("Could not load " + materialPath);
        child.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    static void ShortenRenderMesh(ProBuilderMesh source, string name, Func<Vector3, Vector3> adjust)
    {
        if (source.transform.Find(name)) return;
        source.ToMesh();
        source.Refresh();
        var original = source.GetComponent<MeshRenderer>();
        var mesh = UnityEngine.Object.Instantiate(source.GetComponent<MeshFilter>().sharedMesh);
        mesh.name = name;
        mesh.vertices = mesh.vertices.Select(adjust).ToArray();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, Art + name + ".asset");
        var replacement = new GameObject(name) { layer = source.gameObject.layer };
        replacement.transform.SetParent(source.transform, false);
        replacement.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = replacement.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = original.sharedMaterials;
        renderer.shadowCastingMode = original.shadowCastingMode;
        renderer.receiveShadows = original.receiveShadows;
        original.enabled = false;
    }

    internal static void Capture(Camera camera, string filename = "Bedroom-Surface-Polish.png")
    {
        Directory.CreateDirectory(CaptureFolder);
        var previous = camera.targetTexture;
        var active = RenderTexture.active;
        var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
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
            camera.targetTexture = previous;
            RenderTexture.active = active;
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(image);
        }
    }
}

