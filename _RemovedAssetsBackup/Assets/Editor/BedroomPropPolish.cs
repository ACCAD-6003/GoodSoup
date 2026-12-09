using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;

public static class BedroomPropPolish
{
    const string ScenePath = "Assets/Scenes/InGame/Bedroom Lighting Prototype.unity";
    const string Art = "Assets/Scenes/InGame/Room Lighting Prototype Assets/";
    const string KeyMeshPath = "Assets/Models/Bedroom/key & lanyard.blend";

    [MenuItem("Tools/Good Soup/Polish Bedroom Props")]
    public static void Apply()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath);
        var objects = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
        var camera = objects.Select(item => item.GetComponent<Camera>())
            .First(item => item && item.isActiveAndEnabled && item.GetComponent<CameraShake>());
        var structure = objects.Single(item => item.name == "WallsAndFloor");
        var rug = objects.Single(item => item.name == "Rug").GetComponent<MeshRenderer>();
        var floor = structure.Find("Plane").GetComponent<MeshRenderer>();

        TrimRug(rug);
        AdjustReturn(structure.Find("Plane (7)"), "Bedroom left doorway return",
            vertex => new Vector3(vertex.x, vertex.y, Mathf.Lerp(4.65f, vertex.z, .74f)));
        AdjustReturn(structure.Find("Plane (2)"), "Bedroom right doorway return",
            vertex => new Vector3(vertex.x, Mathf.Max(vertex.y, -1.60f), vertex.z));
        var example = floor.sharedMaterial;
        int books = PolishBooks(objects, example);
        PolishFan(objects.Single(item => item.GetComponent<RotateFan>()), example);
        int keys = ReplaceKeyVisuals(objects, floor.bounds.max.y);
        // Match MoveObject's initial unmoved state in the editor too. The interaction still
        // switches both variants when the player moves the rug or loads a saved state.
        var hiddenKey = objects.Single(item => item.name == "LanyardUnderRug");
        hiddenKey.gameObject.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(hiddenKey.gameObject);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save bedroom prototype.");
        BedroomSurfacePolish.Capture(camera, "Bedroom-Prop-Polish.png");
        Debug.Log($"Bedroom prop polish saved and captured. {books} interactive books and {keys} key visual states.");
    }

    static void AdjustReturn(Transform source, string childName, Func<Vector3, Vector3> transform)
    {
        var original = source.GetComponent<ProBuilderMesh>();
        var child = source.Find(childName).GetComponent<MeshFilter>();
        var mesh = child.sharedMesh;
        mesh.vertices = original.positions.Select(transform).ToArray();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        AssetDatabase.SaveAssetIfDirty(mesh);
    }

    static void TrimRug(MeshRenderer rug)
    {
        const string path = Art + "Bedroom bound rug texture.asset";
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (!texture)
        {
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(source, File.ReadAllBytes("Assets/Models/Rug.png")))
                throw new InvalidOperationException("Could not read Bedroom rug artwork.");
            int width = source.width, height = source.height;
            var input = source.GetPixels32();
            var output = new Color32[input.Length];
            // Keep the woven pattern and bind its perimeter. Loose threads are outside this shape.
            const int left = 7, right = 56, bottom = 15, top = 175, round = 4;
            Color32 binding = new Color32(161, 112, 155, 255);
            for (int y = bottom; y <= top; y++)
            {
                int sy = Mathf.RoundToInt(Mathf.Lerp(19, 174, (y - bottom) / (float)(top - bottom)));
                int sourceLeft = 6, sourceRight = width - 6;
                while (sourceLeft < width / 2 && input[sy * width + sourceLeft].a < 180) sourceLeft++;
                while (sourceRight > width / 2 && input[sy * width + sourceRight].a < 180) sourceRight--;
                for (int x = left; x <= right; x++)
                {
                    int end = Mathf.Min(y - bottom, top - y);
                    int side = Mathf.Min(x - left, right - x);
                    if (end < round && side < round && (end - round) * (end - round) + (side - round) * (side - round) > round * round)
                        continue;
                    int sx = Mathf.RoundToInt(Mathf.Lerp(sourceLeft, sourceRight, (x - left) / (float)(right - left)));
                    Color32 color = input[sy * width + sx];
                    if (color.a < 100) color = input[sy * width + width / 2];
                    if (end < 2 || side < 2) color = Color32.Lerp(color, binding, .52f);
                    color.a = 255;
                    output[y * width + x] = color;
                }
            }
            texture = SaveTexture(path, width, height, output);
            UnityEngine.Object.DestroyImmediate(source);
        }
        var material = rug.sharedMaterial;
        material.SetTexture("_BaseMap", texture);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
    }

    static int PolishBooks(Transform[] objects, Material example)
    {
        var books = objects.Where(item => item.GetComponent<PullObjectWithPhysics>() &&
            PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(item.gameObject) == "Assets/Prefab/Book.prefab")
            .OrderBy(item => item.position.z).ToArray();
        if (books.Length != 3) throw new InvalidOperationException($"Expected three shelf books, found {books.Length}.");
        var pages = Paint(example, "Book ivory pages", new Color(.86f, .77f, .60f));
        var ink = Paint(example, "Book page fold", new Color(.68f, .58f, .45f));
        var colors = new[] { new Color(.55f,.25f,.57f), new Color(.19f,.54f,.56f), new Color(.24f,.39f,.66f) };
        for (int i = 0; i < books.Length; i++)
        {
            var book = books[i];
            if (book.Find("Bound book art")) continue;
            var original = book.Find("Cube.001").GetComponent<MeshRenderer>();
            var oldBox = book.Find("Book");
            var group = Group(book, "Bound book art", oldBox.localPosition, oldBox.localRotation, oldBox.localScale);
            var cover = Paint(example, $"Book {i + 1} cloth cover", colors[i]);
            var spine = Paint(example, $"Book {i + 1} spine", Color.Lerp(colors[i], new Color(.16f,.10f,.20f), .30f));
            var gilt = Paint(example, $"Book {i + 1} spine bands", Color.Lerp(colors[i], new Color(.92f,.74f,.51f), .51f));
            Piece(group, "Pages", PrimitiveType.Cube, new Vector3(.025f,0,0), new Vector3(.87f,.88f,.73f), pages);
            Piece(group, "Front cover", PrimitiveType.Cube, new Vector3(0,0,.44f), new Vector3(1,1,.12f), cover);
            Piece(group, "Back cover", PrimitiveType.Cube, new Vector3(0,0,-.44f), new Vector3(1,1,.12f), cover);
            Piece(group, "Spine", PrimitiveType.Cube, new Vector3(-.45f,0,0), new Vector3(.13f,1,.95f), spine);
            foreach (float y in new[] { -.31f, .31f })
                Piece(group, "Spine band", PrimitiveType.Cube, new Vector3(-.521f,y,0), new Vector3(.015f,.06f,.78f), gilt);
            Piece(group, "Page edges", PrimitiveType.Cube, new Vector3(.462f,0,0), new Vector3(.016f,.85f,.055f), ink);
            original.enabled = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(original);
        }
        return books.Length;
    }

    static void PolishFan(Transform fan, Material example)
    {
        var model = fan.GetComponentsInChildren<Transform>(true).Single(item => item.name == "FanModel");
        if (model.Find("Fan grille")) return;
        var enamel = Paint(example, "Fan muted teal enamel", new Color(.24f,.51f,.53f));
        var blades = Paint(example, "Fan pale teal blades", new Color(.55f,.71f,.68f));
        var motor = Paint(example, "Fan dark teal motor", new Color(.20f,.32f,.36f));
        var cap = Paint(example, "Fan gold centre cap", new Color(.83f,.65f,.38f));
        foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
        {
            var materials = renderer.sharedMaterials;
            Material finish = renderer.name.StartsWith("Prism", StringComparison.Ordinal) ? blades :
                renderer.name == "Cylinder" ? motor : enamel;
            for (int i = 0; i < materials.Length; i++) materials[i] = finish;
            renderer.sharedMaterials = materials;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }
        var face = Group(model, "Fan grille", new Vector3(.69f,1.784f,.018f), Quaternion.identity, Vector3.one);
        var ring = AssetDatabase.LoadAssetAtPath<Mesh>(Art + "Fan grille rim.asset");
        if (!ring)
        {
            const int sides = 16;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                float angle = 2 * Mathf.PI * i / sides;
                Vector3 radial = new Vector3(0, Mathf.Cos(angle), Mathf.Sin(angle));
                vertices.Add(radial * .525f + Vector3.right * .034f);
                vertices.Add(radial * .466f + Vector3.right * .034f);
                vertices.Add(radial * .525f - Vector3.right * .034f);
                int a = i * 3, next = (i + 1) % sides * 3;
                triangles.AddRange(new[] { a,next,a+1, a+1,next,next+1, a,a+2,next, a+2,next+2,next });
            }
            ring = new Mesh { name = "Fan grille rim" };
            ring.SetVertices(vertices);
            ring.SetTriangles(triangles,0);
            ring.RecalculateNormals();
            AssetDatabase.CreateAsset(ring, Art + "Fan grille rim.asset");
        }
        var rim = Group(face, "Faceted outer rim", Vector3.zero, Quaternion.identity, Vector3.one);
        rim.gameObject.AddComponent<MeshFilter>().sharedMesh = ring;
        rim.gameObject.AddComponent<MeshRenderer>().sharedMaterial = enamel;
        Piece(face, "Centre cap", PrimitiveType.Cylinder, Vector3.right * .033f, new Vector3(.25f,.033f,.25f), cap)
            .localRotation = Quaternion.Euler(0,0,90);
        for (int i = 0; i < 6; i++)
        {
            float angle = i * 60f;
            var rotation = Quaternion.Euler(angle,0,0);
            Piece(face, "Guard spoke", PrimitiveType.Cube, rotation * (Vector3.up * .29f),
                new Vector3(.039f,.42f,.035f), enamel).localRotation = rotation;
        }
    }

    static int ReplaceKeyVisuals(Transform[] objects, float floorTop)
    {
        var keys = objects.Select(item => item.GetComponent<MeshRenderer>()).Where(renderer =>
            renderer && renderer.sharedMaterials.Any(material => material && material.name == "lanyard") &&
            renderer.GetComponent<MeshFilter>() &&
            AssetDatabase.GetAssetPath(renderer.GetComponent<MeshFilter>().sharedMesh) == KeyMeshPath).ToArray();
        if (keys.Length != 2) throw new InvalidOperationException($"Expected two key visuals, found {keys.Length}.");
        var material = KeyMaterial();
        foreach (var key in keys)
        {
            var existingArt = key.transform.Find("Flat key and lanyard art");
            if (existingArt)
            {
                existingArt.SetParent(null, true);
                existingArt.localScale = new Vector3(1.10f,.68f,1);
                existingArt.SetParent(key.transform, true);
                continue;
            }
            var centre = key.bounds.center;
            centre.y = floorTop + .028f;
            var art = GameObject.CreatePrimitive(PrimitiveType.Quad);
            art.name = "Flat key and lanyard art";
            art.layer = key.gameObject.layer;
            UnityEngine.Object.DestroyImmediate(art.GetComponent<Collider>());
            art.transform.SetPositionAndRotation(centre, Quaternion.Euler(90,-31,0));
            art.transform.localScale = new Vector3(1.10f,.68f,1);
            art.transform.SetParent(key.transform, true);
            var renderer = art.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            key.enabled = false;
        }
        var exposedRoot = objects.Single(item => item.name == "KeyAndLanyardExposed");
        foreach (var renderer in exposedRoot.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mesh = renderer.GetComponent<MeshFilter>();
            if (mesh && AssetDatabase.GetAssetPath(mesh.sharedMesh) == KeyMeshPath)
                renderer.enabled = false;
        }
        return keys.Length;
    }

    static Material KeyMaterial()
    {
        string path = Art + "Bedroom key cutout.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material) return material;
        string[] art =
        {
            "........................",
            "..................sss...",
            "..............ssssllss..",
            "............ssllll..ls..",
            "..........sslls.....ls..",
            "...ddd...sslss.....ls...",
            "..dhhgd.sls.......ls....",
            ".dh..gdsls.....sss......",
            ".dg..gdlssssssslls......",
            "..dggddhgggdddss........",
            "...dddddgdddd...........",
            ".......dgd.dg...........",
            "........d...d...........",
            "........................"
        };
        var colors = new Dictionary<char, Color32>
        {
            ['s'] = new Color32(64,42,66,255), ['l'] = new Color32(140,101,145,255),
            ['d'] = new Color32(111,73,45,255), ['g'] = new Color32(237,179,79,255),
            ['h'] = new Color32(255,224,133,255)
        };
        int width = art[0].Length, height = art.Length;
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
            if (colors.TryGetValue(art[height - 1 - y][x], out var color)) pixels[y * width + x] = color;
        var texture = SaveTexture(Art + "Bedroom key pixel art.asset", width, height, pixels);
        var rugCutout = AssetDatabase.LoadAssetAtPath<Material>(Art + "Bedroom rug cutout.mat");
        material = new Material(rugCutout) { name = "Bedroom key cutout" };
        material.SetTexture("_BaseMap", texture);
        material.SetColor("_BaseColor", Color.white);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    static Texture2D SaveTexture(string path, int width, int height, Color32[] pixels)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = Path.GetFileNameWithoutExtension(path), filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply();
        AssetDatabase.CreateAsset(texture, path);
        return texture;
    }

    internal static Material Paint(Material example, string name, Color color)
    {
        string path = Art + name + ".mat";
        var paint = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (paint) return paint;
        paint = new Material(example) { name = name };
        paint.SetTexture("_BaseMap", null);
        paint.SetTexture("_MainTex", null);
        paint.SetColor("_BaseColor", color);
        paint.SetColor("_AmbientLight", new Color(.34f,.31f,.42f));
        paint.SetFloat("_Smoothness", .12f);
        paint.SetFloat("COLOR_GRADING", 0);
        paint.DisableKeyword("COLOR_GRADING_ON");
        AssetDatabase.CreateAsset(paint, path);
        return paint;
    }

    internal static Transform Group(Transform parent, string name, Vector3 position, Quaternion rotation, Vector3 scale)
    {
        var group = new GameObject(name) { layer = parent.gameObject.layer }.transform;
        group.SetParent(parent, false);
        group.localPosition = position;
        group.localRotation = rotation;
        group.localScale = scale;
        return group;
    }

    internal static Transform Piece(Transform parent, string name, PrimitiveType type, Vector3 center, Vector3 size, Material material)
    {
        var piece = GameObject.CreatePrimitive(type);
        piece.name = name;
        piece.layer = parent.gameObject.layer;
        UnityEngine.Object.DestroyImmediate(piece.GetComponent<Collider>());
        piece.transform.SetParent(parent, false);
        piece.transform.localPosition = center;
        piece.transform.localScale = size;
        piece.GetComponent<MeshRenderer>().sharedMaterial = material;
        return piece.transform;
    }
}



