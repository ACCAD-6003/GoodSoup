using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static BedroomPropPolish;

public static class RentalApartmentPolish
{
    const string Scenes = "Assets/Scenes/InGame/";
    const string Art = Scenes + "Room Lighting Prototype Assets/";

    [MenuItem("Tools/Good Soup/Refine Rental Apartment Props")]
    public static void Apply()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        foreach (string room in new[] { "Hallway", "Kitchen", "Bathroom", "Bedroom" })
        {
            var scene = EditorSceneManager.OpenScene(Scenes + room + " Lighting Prototype.unity");
            var roots = scene.GetRootGameObjects();
            var camera = roots.SelectMany(root => root.GetComponentsInChildren<Camera>(false))
                .First(cam => cam.isActiveAndEnabled && cam.GetComponent<CameraShake>());
            var wallPaint = AssetDatabase.LoadAssetAtPath<Material>(Art + room + " wall paint.mat");
            wallPaint.SetFloat("_RentalRepairs", room == "Bathroom" ? .52f : .85f);
            EditorUtility.SetDirty(wallPaint);
            AssetDatabase.SaveAssetIfDirty(wallPaint);

            if (room == "Bedroom")
            {
                var props = roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
                var example = AssetDatabase.LoadAssetAtPath<Material>(Art + "Bedroom floorboards.mat");
                RefineFan(props.Single(prop => prop.GetComponent<RotateFan>()), example);
                var pickup = props.Select(prop => prop.GetComponent<AmberGrabBackpack>()).Single(component => component);
                var bag = (GameObject)new SerializedObject(pickup).FindProperty("_backpackInWorld").objectReferenceValue;
                CloseBackpack(bag.transform, camera, example);
                AddOldOutlet(props.Single(prop => prop.name == "WallsAndFloor"), example);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("Could not save the bedroom rental polish.");
            }
            BedroomSurfacePolish.Capture(camera, room + "-Rental-Polish.png");
            Debug.Log("Rendered rental apartment polish for " + room + ".");
        }
    }

    [MenuItem("Tools/Good Soup/Match Bedroom Props to Pixel Style")]
    public static void MatchBedroomProps()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(Scenes + "Bedroom Lighting Prototype.unity");
        var roots = scene.GetRootGameObjects();
        var objects = roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
        var camera = roots.SelectMany(root => root.GetComponentsInChildren<Camera>(false))
            .First(cam => cam.isActiveAndEnabled && cam.GetComponent<CameraShake>());
        var fan = objects.Single(item => item.name == "Desk fan housing");
        var pack = objects.Single(item => item.name == "Closed canvas backpack");
        SimplifyFan(fan);
        RoundBackpack(pack);
        MatchPropMaterials();
        MoveLeekPoster(objects.Single(item => item.name == "FallingPoster"),
            objects.Single(item => item.name == "Shelf"),
            objects.Single(item => item.name == "WallsAndFloor").Find("Plane (1)"));

        if (!EditorSceneManager.SaveScene(scene))
            throw new InvalidOperationException("Could not save the bedroom prop adjustments.");
        BedroomSurfacePolish.Capture(camera, "Bedroom-Matched-Props.png");
        Debug.Log("Bedroom pixel-style prop adjustments and relocated leek poster rendered.");
    }

    static void SimplifyFan(Transform fan)
    {
        RewriteMesh("Desk fan open cage mesh", DoubleSided(RoundBody(new[]
        {
            new Vector2(.47f,.53f), new Vector2(.52f,.62f), new Vector2(.76f,.62f),
            new Vector2(.82f,.56f), new Vector2(.82f,.475f), new Vector2(.75f,.525f),
            new Vector2(.52f,.525f), new Vector2(.47f,.47f)
        }, 8, true)));
        RewriteMesh("Desk fan faceted motor mesh", RoundBody(new[]
        {
            new Vector2(-.16f,.001f), new Vector2(-.16f,.24f), new Vector2(-.08f,.28f),
            new Vector2(.31f,.28f), new Vector2(.42f,.19f), new Vector2(.42f,.001f)
        }, 8));
        RewriteMesh("Desk fan three swept blades mesh", MakeBlades(new[]
        {
            new Vector2(.10f,-.045f), new Vector2(.19f,-.11f), new Vector2(.45f,-.10f),
            new Vector2(.46f,.105f), new Vector2(.27f,.12f)
        }));
        fan.Find("Cream front lip").gameObject.SetActive(false);
        var bars = fan.Cast<Transform>().Where(child => child.name == "Safety grille bar").ToArray();
        for (int i = 0; i < bars.Length; i++)
        {
            bars[i].gameObject.SetActive(i < 2);
            if (i >= 2) continue;
            bars[i].localRotation = Quaternion.Euler(i * 90f,0,0);
            var centre = fan.Find("Faceted front and rear cage rims").localPosition;
            bars[i].localPosition = centre + Vector3.right * .815f;
            bars[i].localScale = new Vector3(.038f,.97f,.058f);
            bars[i].GetComponent<MeshRenderer>().sharedMaterial =
                AssetDatabase.LoadAssetAtPath<Material>(Art + "Desk fan yellowed cream guard.mat");
        }
    }

    static void RoundBackpack(Transform pack)
    {
        RewriteMesh("Closed backpack rounded shell mesh", SoftLoft(new[]
        {
            new Vector3(0,.74f,.68f), new Vector3(.07f,.91f,.87f), new Vector3(.19f,.99f,.95f),
            new Vector3(.52f,1,1), new Vector3(.72f,.94f,.94f), new Vector3(.85f,.78f,.80f),
            new Vector3(.95f,.50f,.54f), new Vector3(.985f,.27f,.30f), new Vector3(1,.10f,.12f)
        }, 2.6f));
        RewriteMesh("Backpack low poly pocket mesh", SoftLoft(new[]
        {
            new Vector3(0,.61f,.73f), new Vector3(.12f,.85f,.94f), new Vector3(.52f,1,1),
            new Vector3(.81f,.92f,.86f), new Vector3(1,.68f,.63f)
        }, 2.6f));
        // Smaller and slimmer than the original backpack's bounds, so it doesn't read as a chunky block.
        // Worked out from the original model each time, so running this again gives the same size.
        var original = pack.parent.GetComponentsInChildren<MeshRenderer>(true)
            .Where(renderer => !renderer.transform.IsChildOf(pack)).ToArray();
        var size = LocalBounds(pack.parent, original).size;
        pack.localScale = new Vector3(Mathf.Max(size.x, size.z) * .80f, size.y * .80f, Mathf.Min(size.x, size.z) * .66f);
        pack.Find("Closed front pocket").localScale = new Vector3(.70f,.36f,.23f);
        pack.Find("Closed front pocket").localPosition = new Vector3(0,.105f,.446f);
        pack.Find("Front pocket zip").localScale = new Vector3(.48f,.022f,.019f);
        pack.Find("Front pocket zip").localPosition = new Vector3(0,.398f,.57f);
        pack.Find("Front pocket pull").localPosition = new Vector3(.14f,.381f,.585f);
        pack.Find("Stitched tag").localPosition = new Vector3(-.137f,.220f,.57f);
        pack.Find("Stitched tag").localScale = new Vector3(.105f,.070f,.017f);
        pack.Find("Main zip seam").gameObject.SetActive(false);
        pack.Find("Main zip pull").localPosition = new Vector3(-.18f,.79f,.408f);

        if (pack.Find("Curved zipper seam") != null) return;
        var seam = Group(pack, "Curved zipper seam", Vector3.zero, Quaternion.identity, Vector3.one);
        var zipper = AssetDatabase.LoadAssetAtPath<Material>(Art + "Backpack charcoal zip.mat");
        var points = new[]
        {
            new Vector3(-.31f,.72f,.386f), new Vector3(-.21f,.81f,.407f),
            new Vector3(0,.85f,.417f), new Vector3(.21f,.81f,.407f), new Vector3(.31f,.72f,.386f)
        };
        for (int i = 1; i < points.Length; i++)
        {
            Vector3 delta = points[i] - points[i-1];
            var segment = Piece(seam, "Main zip piping", PrimitiveType.Cube, (points[i] + points[i-1]) * .5f,
                new Vector3(delta.magnitude + .01f,.019f,.020f), zipper);
            segment.localRotation = Quaternion.FromToRotation(Vector3.right, delta);
        }
    }

    // The new props were painted from the prototype floorboards, which draw at pixel size 2 with no outline and
    // a brighter ambient, so they looked finer and flatter than every original prop around them. Take every
    // setting from one of the game's own prop materials instead and only keep each prop's colour.
    static void MatchPropMaterials()
    {
        var reference = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/Brown.mat");
        if (!reference) throw new InvalidOperationException("Missing reference material Brown.mat");
        var colors = new Dictionary<string, Color>
        {
            ["Outlet yellowed plastic"] = new Color(.66f,.62f,.50f),
            ["Outlet dark slots"] = new Color(.27f,.23f,.27f),
            ["Desk fan faded enamel"] = new Color(.34f,.52f,.50f),
            ["Desk fan ivory blades"] = new Color(.84f,.80f,.64f),
            ["Desk fan motor housing"] = new Color(.26f,.32f,.33f),
            ["Desk fan yellowed cream guard"] = new Color(.78f,.73f,.56f),
            ["Desk fan worn switch"] = new Color(.46f,.31f,.26f),
            ["Backpack faded petrol canvas"] = new Color(.21f,.34f,.61f),
            ["Backpack seam panel"] = new Color(.18f,.29f,.53f),
            ["Backpack charcoal zip"] = new Color(.07f,.06f,.11f),
            ["Backpack brass hardware"] = new Color(.50f,.80f,.89f),
            ["Backpack worn webbing"] = new Color(.15f,.22f,.42f)
        };
        foreach (var entry in colors)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(Art + entry.Key + ".mat");
            if (!material) { Debug.LogWarning("Missing prop material " + entry.Key); continue; }
            material.shader = reference.shader;
            // Pixel size, outline, ambient, lighting ramp, palette, dithering, smoothness and keywords.
            material.CopyPropertiesFromMaterial(reference);
            material.SetColor("_BaseColor", entry.Value);
            material.SetColor("_Color", entry.Value);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
        }
    }

    static void MoveLeekPoster(Transform poster, Transform shelf, Transform wall)
    {
        // The brightened artwork variant uses the wall shader, which has no cut-out, so the poster's transparent
        // edges came out solid. The game's own poster material cuts them out, so put that back.
        var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/Poster.mat");
        if (!material) throw new InvalidOperationException("Missing the original poster material Poster.mat");
        var renderer = poster.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // From the back wall onto the left wall, into the empty stretch beside the bookshelf. The plane faces
        // out of the wall along its local Y and its picture runs down local X, as it did on the back wall:
        // facing +X (into the room), top still up, not mirrored. Same gap from the wall as it had before.
        const float gapFromWall = .134f;
        poster.SetPositionAndRotation(
            new Vector3(wall.position.x + gapFromWall, poster.position.y, shelf.position.z - 1.78f),
            Quaternion.LookRotation(Vector3.forward, Vector3.right));
    }

    static void RewriteMesh(string name, Mesh updated)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(Art + name + ".asset");
        if (!existing) throw new InvalidOperationException("Missing generated mesh " + name);
        updated.name = existing.name;
        EditorUtility.CopySerialized(updated, existing);
        EditorUtility.SetDirty(existing);
        AssetDatabase.SaveAssetIfDirty(existing);
        UnityEngine.Object.DestroyImmediate(updated);
    }

    static Mesh SoftLoft(Vector3[] profile, float roundness)
    {
        const int sides = 16;
        var vertices = new List<Vector3>();
        var indices = new List<int>();
        foreach (var ring in profile)
        for (int i = 0; i < sides; i++)
        {
            float angle = -i * 2 * Mathf.PI / sides;
            float x = Mathf.Cos(angle), z = Mathf.Sin(angle);
            vertices.Add(new Vector3(Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), 2 / roundness) * ring.y * .5f,
                ring.x, Mathf.Sign(z) * Mathf.Pow(Mathf.Abs(z), 2 / roundness) * ring.z * .5f));
        }
        for (int row = 0; row < profile.Length - 1; row++)
        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides, lower = row * sides, upper = (row + 1) * sides;
            indices.AddRange(new[] { lower+i, lower+next, upper+i, lower+next, upper+next, upper+i });
        }
        int top = (profile.Length - 1) * sides;
        for (int i = 1; i < sides - 1; i++)
            indices.AddRange(new[] { 0, i+1, i, top, top+i, top+i+1 });
        var mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
    static void RefineFan(Transform fan, Material example)
    {
        var model = fan.GetComponentsInChildren<Transform>(true).Single(item => item.name == "FanModel");
        if (model.Find("Desk fan housing")) return;
        var rotor = model.GetComponentInChildren<Rotating>(true).transform;
        foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
        {
            renderer.enabled = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }

        var enamel = Paint(example, "Desk fan faded enamel", new Color(.29f,.55f,.54f));
        var cream = Paint(example, "Desk fan yellowed cream guard", new Color(.78f,.73f,.55f));
        var bladePaint = Paint(example, "Desk fan ivory blades", new Color(.87f,.82f,.65f));
        var motor = Paint(example, "Desk fan motor housing", new Color(.19f,.32f,.34f));
        var switchPaint = Paint(example, "Desk fan worn switch", new Color(.56f,.26f,.17f));

        var body = Group(model, "Desk fan housing", Vector3.zero, Quaternion.identity, Vector3.one);
        // The spindle turns around local X. The cage and stand follow the existing swivel.
        var axle = new Vector3(0, rotor.localPosition.y, rotor.localPosition.z);
        var caseMesh = MeshAsset("Desk fan faceted motor mesh", () => RoundBody(new[] { new Vector2(-.16f,.001f), new Vector2(-.16f,.22f),
            new Vector2(-.08f,.29f), new Vector2(.26f,.29f), new Vector2(.42f,.19f), new Vector2(.42f,.001f) }, 12));
        Attach(body, "Motor can", axle, caseMesh, motor);
        var guard = MeshAsset("Desk fan open cage mesh", () => RoundBody(new[] { new Vector2(.43f,.58f),
            new Vector2(.50f,.65f), new Vector2(.76f,.65f), new Vector2(.82f,.57f),
            new Vector2(.82f,.515f), new Vector2(.75f,.57f), new Vector2(.50f,.57f), new Vector2(.43f,.52f) }, 16, true));
        Attach(body, "Faceted front and rear cage rims", axle, guard, enamel);
        var lip = MeshAsset("Desk fan cream trim mesh", () => RoundBody(new[] { new Vector2(.80f,.58f),
            new Vector2(.838f,.56f), new Vector2(.838f,.512f), new Vector2(.80f,.53f) }, 16, true));
        Attach(body, "Cream front lip", axle, lip, cream);
        for (int i = 0; i < 4; i++)
        {
            var rotation = Quaternion.Euler(i * 90 + 45, 0, 0);
            Piece(body, "Safety grille bar", PrimitiveType.Cube,
                axle + new Vector3(.815f,0,0) + rotation * (Vector3.up * .30f),
                new Vector3(.032f,.42f,.031f), cream).localRotation = rotation;
        }

        var fanBlades = MeshAsset("Desk fan three swept blades mesh", () => MakeBlades());
        Attach(rotor, "Three swept blades", new Vector3(.16f,0,0), fanBlades, bladePaint);
        Attach(rotor, "Central hub", Vector3.zero, MeshAsset("Desk fan hub mesh",
            () => RoundBody(new[] { new Vector2(.08f,.12f), new Vector2(.25f,.15f),
                new Vector2(.33f,.125f), new Vector2(.34f,.001f) }, 12)), cream);
        var baseMesh = MeshAsset("Desk fan plinth mesh", () => Loft(new[]
        {
            new Vector3(0,.91f,.87f), new Vector3(.12f,1,1), new Vector3(.83f,.95f,.94f), new Vector3(1,.78f,.79f)
        }));
        var plinth = Attach(body, "Weighted desk base", new Vector3(.10f,1.22f,.018f), baseMesh, enamel);
        plinth.localScale = new Vector3(.94f,.15f,.77f);
        Piece(body, "Short tilt stand", PrimitiveType.Cube, new Vector3(.025f,1.49f,.018f),
            new Vector3(.23f,.32f,.25f), enamel).localRotation = Quaternion.Euler(0,0,-12);
        Piece(body, "Speed switch", PrimitiveType.Cube, new Vector3(.39f,1.383f,.17f),
            new Vector3(.11f,.036f,.12f), switchPaint);
    }

    static void CloseBackpack(Transform bag, Camera camera, Material example)
    {
        if (bag.Find("Closed canvas backpack")) return;
        var old = bag.GetComponentsInChildren<MeshRenderer>(true);
        if (old.Length == 0) throw new InvalidOperationException("Could not find the original backpack meshes.");
        var bounds = LocalBounds(bag, old);
        foreach (var renderer in old)
        {
            renderer.enabled = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }
        Vector3 towardCamera = bag.InverseTransformDirection(camera.transform.position - bag.position);
        bool depthAlongZ = bounds.size.z <= bounds.size.x;
        Vector3 front = depthAlongZ
            ? Vector3.forward * Mathf.Sign(towardCamera.z)
            : Vector3.right * Mathf.Sign(towardCamera.x);
        float width = Mathf.Max(bounds.size.x, bounds.size.z) * .94f;
        float depth = Mathf.Min(bounds.size.x, bounds.size.z) * .84f;
        float height = bounds.size.y * .92f;
        var centre = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        var shell = Group(bag, "Closed canvas backpack", centre, Quaternion.LookRotation(front), new Vector3(width,height,depth));
        var canvas = Paint(example, "Backpack faded petrol canvas", new Color(.30f,.52f,.55f));
        var pocketCanvas = Paint(example, "Backpack seam panel", new Color(.23f,.40f,.43f));
        var zipper = Paint(example, "Backpack charcoal zip", new Color(.19f,.23f,.25f));
        var brass = Paint(example, "Backpack brass hardware", new Color(.78f,.62f,.37f));
        var webbing = Paint(example, "Backpack worn webbing", new Color(.28f,.32f,.34f));

        var body = MeshAsset("Closed backpack rounded shell mesh", () => Loft(new[]
        {
            new Vector3(0,.82f,.77f), new Vector3(.10f,1,.97f), new Vector3(.55f,1,1),
            new Vector3(.80f,.92f,.96f), new Vector3(.94f,.73f,.80f), new Vector3(1,.52f,.64f)
        }));
        Attach(shell, "Zipped rounded body", Vector3.zero, body, canvas);
        var pocket = MeshAsset("Backpack low poly pocket mesh", () => Loft(new[]
        {
            new Vector3(0,.77f,.77f), new Vector3(.12f,1,1), new Vector3(.81f,1,1), new Vector3(1,.80f,.72f)
        }));
        var pocketShape = Attach(shell, "Closed front pocket", new Vector3(0,.10f,.48f), pocket, pocketCanvas);
        pocketShape.localScale = new Vector3(.72f,.36f,.26f);
        Piece(shell, "Front pocket zip", PrimitiveType.Cube, new Vector3(0,.41f,.615f),
            new Vector3(.56f,.025f,.025f), zipper);
        Piece(shell, "Front pocket pull", PrimitiveType.Cube, new Vector3(.17f,.383f,.636f),
            new Vector3(.038f,.064f,.025f), brass);
        Piece(shell, "Main zip seam", PrimitiveType.Cube, new Vector3(0,.865f,.443f),
            new Vector3(.65f,.025f,.023f), zipper);
        Piece(shell, "Main zip pull", PrimitiveType.Cube, new Vector3(-.22f,.831f,.467f),
            new Vector3(.055f,.064f,.025f), brass);
        foreach (float x in new[] { -.125f, .125f })
            Piece(shell, "Carry handle mount", PrimitiveType.Cube, new Vector3(x,.997f,-.09f),
                new Vector3(.045f,.105f,.08f), webbing);
        Piece(shell, "Carry handle", PrimitiveType.Cube, new Vector3(0,1.051f,-.09f),
            new Vector3(.29f,.038f,.08f), webbing);
        foreach (float x in new[] { -.29f, .29f })
            Piece(shell, "Shoulder strap", PrimitiveType.Cube, new Vector3(x,.54f,-.49f),
                new Vector3(.105f,.71f,.08f), webbing);
        Piece(shell, "Stitched tag", PrimitiveType.Cube, new Vector3(-.177f,.192f,.622f),
            new Vector3(.16f,.10f,.02f), brass);
    }

    static Bounds LocalBounds(Transform root, MeshRenderer[] renderers)
    {
        var bounds = new Bounds();
        bool hasVertex = false;
        foreach (var renderer in renderers)
        {
            var mesh = renderer.GetComponent<MeshFilter>();
            if (!mesh || !mesh.sharedMesh) continue;
            var box = mesh.sharedMesh.bounds;
            foreach (float x in new[] { box.min.x, box.max.x })
            foreach (float y in new[] { box.min.y, box.max.y })
            foreach (float z in new[] { box.min.z, box.max.z })
            {
                var point = root.InverseTransformPoint(mesh.transform.TransformPoint(new Vector3(x,y,z)));
                if (hasVertex) bounds.Encapsulate(point);
                else { bounds = new Bounds(point, Vector3.zero); hasVertex = true; }
            }
        }
        if (!hasVertex) throw new InvalidOperationException("The backpack has no mesh bounds.");
        return bounds;
    }

    static void AddOldOutlet(Transform walls, Material example)
    {
        if (walls.Find("Painted-over outlet") != null) return;
        var plastic = Paint(example, "Outlet yellowed plastic", new Color(.78f,.72f,.57f));
        var slots = Paint(example, "Outlet dark slots", new Color(.29f,.24f,.28f));
        var group = Group(walls, "Painted-over outlet", new Vector3(3.25f,-4.22f,-.055f), Quaternion.identity, Vector3.one);
        Piece(group, "Ivory outlet plate", PrimitiveType.Cube, Vector3.zero, new Vector3(.23f,.35f,.037f), plastic);
        foreach (float y in new[] { -.072f, .072f })
        foreach (float x in new[] { -.032f, .032f })
            Piece(group, "Outlet slot", PrimitiveType.Cube, new Vector3(x,y,-.023f),
                new Vector3(.023f,.052f,.012f), slots);
    }

    static Transform Attach(Transform parent, string name, Vector3 position, Mesh mesh, Material material)
    {
        var item = Group(parent, name, position, Quaternion.identity, Vector3.one);
        item.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        item.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
        return item;
    }

    static Mesh MeshAsset(string name, Func<Mesh> make)
    {
        string path = Art + name + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh) return mesh;
        mesh = make();
        mesh.name = name;
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    // Each ring is (axial X, radius). Connect the rings as a faceted surface of revolution.
    static Mesh RoundBody(Vector2[] profile, int sides, bool close = false)
    {
        var vertices = new List<Vector3>();
        foreach (var ring in profile)
        for (int i = 0; i < sides; i++)
        {
            float angle = i * 2 * Mathf.PI / sides;
            vertices.Add(new Vector3(ring.x, Mathf.Cos(angle) * ring.y, Mathf.Sin(angle) * ring.y));
        }
        return JoinRings(vertices, sides, profile.Length, close, false);
    }

    // Each row is (height, width, depth). The chamfered cross-section keeps the model chunky.
    static Mesh Loft(Vector3[] profile)
    {
        Vector2[] corners =
        {
            new Vector2(-.37f,-.5f), new Vector2(-.5f,-.34f), new Vector2(-.5f,.34f), new Vector2(-.37f,.5f),
            new Vector2(.37f,.5f), new Vector2(.5f,.34f), new Vector2(.5f,-.34f), new Vector2(.37f,-.5f)
        };
        var vertices = new List<Vector3>();
        foreach (var ring in profile)
        foreach (var corner in corners)
            vertices.Add(new Vector3(corner.x * ring.y, ring.x, corner.y * ring.z));
        return JoinRings(vertices, corners.Length, profile.Length, false, true);
    }

    static Mesh JoinRings(List<Vector3> vertices, int sides, int rings, bool close, bool cap)
    {
        var indices = new List<int>();
        for (int row = 0; row < (close ? rings : rings - 1); row++)
        for (int i = 0; i < sides; i++)
        {
            int next = (i + 1) % sides;
            int lower = row * sides, upper = ((row + 1) % rings) * sides;
            // Loft and circular revolution use opposite loop orientations.
            if (cap) indices.AddRange(new[] { lower+i, lower+next, upper+i, lower+next, upper+next, upper+i });
            else indices.AddRange(new[] { lower+i, lower+next, upper+i, lower+next, upper+next, upper+i });
        }
        if (cap)
        {
            int upper = (rings - 1) * sides;
            for (int i = 1; i < sides - 1; i++)
            {
                indices.AddRange(new[] { 0, i+1, i, upper, upper+i, upper+i+1 });
            }
        }
        return Faceted(vertices, indices);
    }

    static Mesh MakeBlades(Vector2[] shape = null)
    {
        Vector2[] blade = shape ?? new[]
        {
            new Vector2(.11f,-.04f), new Vector2(.20f,-.11f), new Vector2(.43f,-.09f),
            new Vector2(.50f,.10f), new Vector2(.40f,.23f), new Vector2(.23f,.15f)
        };
        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (int i = 0; i < 3; i++)
        {
            var angle = Quaternion.Euler(i * 120, 0, 0);
            int offset = verts.Count;
            foreach (var point in blade)
                verts.Add(angle * new Vector3(.04f + point.y * .22f, point.x, point.y));
            foreach (var point in blade)
                verts.Add(angle * new Vector3(.006f + point.y * .22f, point.x, point.y));
            for (int k = 1; k < blade.Length - 1; k++)
                tris.AddRange(new[] { offset, offset+k, offset+k+1, offset+blade.Length,
                    offset+blade.Length+k+1, offset+blade.Length+k });
            for (int k = 0; k < blade.Length; k++)
            {
                int next = (k + 1) % blade.Length;
                tris.AddRange(new[] { offset+k, offset+k+blade.Length, offset+next,
                    offset+next, offset+k+blade.Length, offset+next+blade.Length });
            }
        }
        return Faceted(verts, tris);
    }

    static Mesh Faceted(List<Vector3> vertices, List<int> triangles)
    {
        var mesh = new Mesh();
        // Splitting triangle vertices keeps bevels crisp under the pixel lighting.
        mesh.SetVertices(triangles.Select(index => vertices[index]).ToArray());
        mesh.SetTriangles(Enumerable.Range(0, triangles.Count).ToArray(),0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // The fan cage is an open ring, so from some angles you look at its back faces, which the shader culls,
    // and the cage looked see-through from inside. Add a reversed copy of every triangle.
    static Mesh DoubleSided(Mesh mesh)
    {
        var vertices = mesh.vertices;
        var normals = mesh.normals;
        int count = vertices.Length;
        var triangles = mesh.triangles;
        var flipped = new int[triangles.Length];
        for (int i = 0; i < triangles.Length; i += 3)
        {
            flipped[i] = triangles[i] + count;
            flipped[i+1] = triangles[i+2] + count;
            flipped[i+2] = triangles[i+1] + count;
        }
        mesh.SetVertices(vertices.Concat(vertices).ToArray());
        mesh.SetNormals(normals.Concat(normals.Select(n => -n)).ToArray());
        mesh.SetTriangles(triangles.Concat(flipped).ToArray(), 0);
        mesh.RecalculateBounds();
        return mesh;
    }
}

