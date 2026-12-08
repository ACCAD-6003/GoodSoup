using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Replaces the flat camera clear colour behind each room with an animated pixel-art backdrop
/// (Resources/Shaders/PixelBackground.shader). It needs no scene setup: it boots itself, works out
/// which room is loaded, and parents a screen-filling quad to that room's camera, just inside its far plane.
/// The palette changes per room and leans slightly towards Amber's dominant mood.
/// Set <see cref="Enabled"/> to false to get the old flat colour back.
/// </summary>
public class PixelBackground : MonoBehaviour
{
    public static bool Enabled = true;

    private class Look
    {
        public Color a, b, c, d, mote;
        public float flowSpeed = 1f, moteSpeed = 5f, moteDensity = 0.003f, seed = 0f;
    }

    private static Color Rgb(float r, float g, float b) => new Color(r, g, b, 1f);

    // Dark -> light bands, kept close together so the backdrop never competes with the room.
    private static readonly Dictionary<string, Look> Looks = new Dictionary<string, Look>()
    {
        // Dusky violet with slow dust.
        { "Bedroom", new Look { a = Rgb(0.16f, 0.13f, 0.24f), b = Rgb(0.22f, 0.18f, 0.31f), c = Rgb(0.29f, 0.23f, 0.38f), d = Rgb(0.37f, 0.29f, 0.45f),
            mote = Rgb(0.85f, 0.78f, 1.00f), flowSpeed = 1.0f, moteSpeed = 4f, moteDensity = 0.0030f, seed = 0f } },
        // Cool teal, quicker rising "steam".
        { "Bathroom", new Look { a = Rgb(0.11f, 0.19f, 0.25f), b = Rgb(0.15f, 0.26f, 0.32f), c = Rgb(0.20f, 0.33f, 0.39f), d = Rgb(0.27f, 0.42f, 0.46f),
            mote = Rgb(0.80f, 0.95f, 1.00f), flowSpeed = 1.6f, moteSpeed = 9f, moteDensity = 0.0045f, seed = 13f } },
        // Warm plum / terracotta with ember-coloured motes.
        { "Kitchen", new Look { a = Rgb(0.22f, 0.13f, 0.17f), b = Rgb(0.30f, 0.18f, 0.20f), c = Rgb(0.38f, 0.24f, 0.23f), d = Rgb(0.47f, 0.31f, 0.26f),
            mote = Rgb(1.00f, 0.85f, 0.60f), flowSpeed = 1.2f, moteSpeed = 6f, moteDensity = 0.0030f, seed = 29f } },
        // Muted indigo, calm.
        { "Hallway", new Look { a = Rgb(0.13f, 0.14f, 0.22f), b = Rgb(0.18f, 0.19f, 0.29f), c = Rgb(0.23f, 0.25f, 0.36f), d = Rgb(0.30f, 0.32f, 0.43f),
            mote = Rgb(0.80f, 0.85f, 1.00f), flowSpeed = 0.8f, moteSpeed = 3f, moteDensity = 0.0020f, seed = 41f } },
        // Washed-out grey-blue while Amber is away.
        { "AtSchool", new Look { a = Rgb(0.20f, 0.21f, 0.24f), b = Rgb(0.26f, 0.27f, 0.31f), c = Rgb(0.32f, 0.34f, 0.38f), d = Rgb(0.39f, 0.41f, 0.46f),
            mote = Rgb(0.95f, 0.95f, 1.00f), flowSpeed = 0.6f, moteSpeed = 2f, moteDensity = 0.0015f, seed = 57f } },
        // Studio splash: near-black navy, like the flat image it replaces, with pale drifting motes.
        { "SplashScreen", new Look { a = Rgb(0.03f, 0.04f, 0.07f), b = Rgb(0.05f, 0.07f, 0.11f), c = Rgb(0.07f, 0.10f, 0.15f), d = Rgb(0.10f, 0.14f, 0.20f),
            mote = Rgb(0.75f, 0.95f, 1.00f), flowSpeed = 0.9f, moteSpeed = 4f, moteDensity = 0.0030f, seed = 71f } },
        // Title screen: soft pinks around the old flat pink, with pale motes drifting behind the logo.
        { "Title Screen", new Look { a = Rgb(0.72f, 0.54f, 0.72f), b = Rgb(0.78f, 0.61f, 0.78f), c = Rgb(0.84f, 0.68f, 0.83f), d = Rgb(0.91f, 0.76f, 0.87f),
            mote = Rgb(1.00f, 0.95f, 1.00f), flowSpeed = 1.0f, moteSpeed = 5f, moteDensity = 0.0040f, seed = 83f } },
    };

    // Mood tints (only the hue matters; they are applied subtly).
    private static readonly Color HappyTint = new Color(1.00f, 0.80f, 0.45f);
    private static readonly Color AnnoyedTint = new Color(1.00f, 0.35f, 0.35f);
    private static readonly Color ParanoidTint = new Color(0.45f, 0.95f, 0.60f);
    private const float MaxMoodStrength = 0.10f;
    private const float StatForFullMood = 10f;

    private static readonly int ColA = Shader.PropertyToID("_ColA");
    private static readonly int ColB = Shader.PropertyToID("_ColB");
    private static readonly int ColC = Shader.PropertyToID("_ColC");
    private static readonly int ColD = Shader.PropertyToID("_ColD");
    private static readonly int MoteColor = Shader.PropertyToID("_MoteColor");
    private static readonly int FlowSpeed = Shader.PropertyToID("_FlowSpeed");
    private static readonly int MoteSpeed = Shader.PropertyToID("_MoteSpeed");
    private static readonly int MoteDensity = Shader.PropertyToID("_MoteDensity");
    private static readonly int Seed = Shader.PropertyToID("_Seed");

    private static PixelBackground _instance;

    // A layer the bedroom mirror camera does not render, so the backdrop never shows up in the mirror.
    private const int BackdropLayer = 3;

    private Material _material;
    private Mesh _quad;
    private GameObject _backdrop;
    // A full-screen UI image that would cover the backdrop (the splash screen's flat background).
    private UnityEngine.UI.Graphic _coveredImage;
    private static readonly string[] CoveringSpritePrefixes = { "Cozy_Canopy_Splash_Screen_Solid", "bg2" };
    private Look _look;
    private Camera _camera;
    private Color _a, _b, _c, _d, _mote;
    private bool _hasColours;
    private bool _dirty = true;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (_instance != null) return;
        var go = new GameObject("PixelBackground (runtime)");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<PixelBackground>();
    }

    private void Awake()
    {
        var shader = Resources.Load<Shader>("Shaders/PixelBackground");
        if (shader == null || !shader.isSupported)
        {
            Debug.LogWarning("PixelBackground shader missing or unsupported; keeping flat backgrounds.");
            enabled = false;
            return;
        }
        _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };

        _quad = new Mesh { name = "PixelBackgroundQuad", hideFlags = HideFlags.HideAndDontSave };
        _quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) };
        _quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
        _quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        _quad.RecalculateBounds();

        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        if (_backdrop != null) Destroy(_backdrop);
        if (_material != null) Destroy(_material);
        if (_quad != null) Destroy(_quad);
        if (_instance == this) _instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => _dirty = true;
    private void OnSceneUnloaded(Scene scene) => _dirty = true;

    private void Refresh()
    {
        _dirty = false;
        _look = null;
        _camera = null;
        if (_backdrop != null) Destroy(_backdrop);
        _backdrop = null;
        if (_coveredImage != null) _coveredImage.enabled = true;
        _coveredImage = null;

        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded || !Looks.TryGetValue(scene.name, out Look look)) continue;
            _look = look;

            // The room camera is the one carrying CameraShake (the RoomCamera prefab).
            foreach (var root in scene.GetRootGameObjects())
            {
                var shake = root.GetComponentInChildren<CameraShake>(false);
                if (shake != null && shake.TryGetComponent(out Camera cam))
                {
                    _camera = cam;
                    break;
                }
            }
            if (_camera == null)
            {
                // Not a room (e.g. the splash screen): use the scene's own camera, and find the flat
                // full-screen image that would otherwise sit on top of the backdrop.
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (_camera == null) _camera = root.GetComponentInChildren<Camera>(false);
                    foreach (var image in root.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                    {
                        if (image.sprite == null) continue;
                        foreach (string prefix in CoveringSpritePrefixes)
                        {
                            if (image.sprite.name.StartsWith(prefix)) _coveredImage = image;
                        }
                    }
                }
            }
            break;
        }

        if (_camera != null)
        {
            _backdrop = new GameObject("PixelBackground Quad") { layer = BackdropLayer, hideFlags = HideFlags.DontSave };
            _backdrop.transform.SetParent(_camera.transform, false);
            _backdrop.AddComponent<MeshFilter>().sharedMesh = _quad;
            var quadRenderer = _backdrop.AddComponent<MeshRenderer>();
            quadRenderer.sharedMaterial = _material;
            quadRenderer.shadowCastingMode = ShadowCastingMode.Off;
            quadRenderer.receiveShadows = false;
            quadRenderer.lightProbeUsage = LightProbeUsage.Off;
            quadRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            Debug.Log($"PixelBackground: backdrop attached to '{_camera.name}' in {_camera.gameObject.scene.name} (orthographic={_camera.orthographic}, far={_camera.farClipPlane}).");
        }

        if (_look != null && !_hasColours)
        {
            // First room: start on its palette instead of fading in from black.
            _a = _look.a; _b = _look.b; _c = _look.c; _d = _look.d; _mote = _look.mote;
            _hasColours = true;
        }
    }

    private static Color ApplyMood(Color colour, Color tint, float strength)
    {
        if (strength <= 0f) return colour;
        // Shift the hue towards the tint while keeping the band's brightness.
        float brightness = colour.maxColorComponent;
        Color tinted = tint * brightness;
        tinted.a = 1f;
        return Color.Lerp(colour, tinted, strength);
    }

    private void LateUpdate()
    {
        if (_dirty) Refresh();
        if (_backdrop != null) _backdrop.SetActive(Enabled);
        if (_coveredImage != null) _coveredImage.enabled = !(Enabled && _backdrop != null);
        if (!Enabled || _look == null || _material == null) return;

        if (_camera == null || _backdrop == null)
        {
            // Camera not found yet (or it was destroyed with its room); try again next frame.
            _dirty = true;
            return;
        }

        // Fill the view just inside the far plane.
        float distance = _camera.farClipPlane * 0.95f;
        if (_coveredImage != null && _coveredImage.canvas != null && _coveredImage.canvas.renderMode == RenderMode.WorldSpace)
        {
            // Take the place of the world-space image being replaced, so anything drawn in front of it stays in front.
            float imageDepth = Vector3.Dot(_coveredImage.transform.position - _camera.transform.position, _camera.transform.forward);
            if (imageDepth > _camera.nearClipPlane) distance = Mathf.Min(distance, imageDepth);
        }
        float height = _camera.orthographic
            ? _camera.orthographicSize * 2f
            : 2f * distance * Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
        _backdrop.transform.localPosition = new Vector3(0f, 0f, distance);
        _backdrop.transform.localRotation = Quaternion.identity;
        _backdrop.transform.localScale = new Vector3(height * _camera.aspect * 1.02f, height * 1.02f, 1f);

        // Lean the palette towards Amber's dominant mood.
        Color tint = Color.white;
        float strength = 0f;
        var data = StoryDatastore.Instance;
        if (data != null)
        {
            float happy = Mathf.Max(0f, data.Happiness.Value);
            float annoyed = Mathf.Max(0f, data.Annoyance.Value);
            float paranoid = Mathf.Max(0f, data.Paranoia.Value);
            float total = happy + annoyed + paranoid;
            if (total > 0.01f)
            {
                tint = (HappyTint * happy + AnnoyedTint * annoyed + ParanoidTint * paranoid) / total;
                float dominant = Mathf.Max(happy, Mathf.Max(annoyed, paranoid));
                strength = Mathf.Clamp01(dominant / StatForFullMood) * MaxMoodStrength;
            }
        }

        // Ease towards the target so room changes and mood swings blend instead of popping.
        float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 2.5f);
        _a = Color.Lerp(_a, ApplyMood(_look.a, tint, strength), k);
        _b = Color.Lerp(_b, ApplyMood(_look.b, tint, strength), k);
        _c = Color.Lerp(_c, ApplyMood(_look.c, tint, strength), k);
        _d = Color.Lerp(_d, ApplyMood(_look.d, tint, strength), k);
        _mote = Color.Lerp(_mote, _look.mote, k);

        _material.SetColor(ColA, _a);
        _material.SetColor(ColB, _b);
        _material.SetColor(ColC, _c);
        _material.SetColor(ColD, _d);
        _material.SetColor(MoteColor, _mote);
        _material.SetFloat(FlowSpeed, _look.flowSpeed);
        _material.SetFloat(MoteSpeed, _look.moteSpeed);
        _material.SetFloat(MoteDensity, _look.moteDensity);
        _material.SetFloat(Seed, _look.seed);
    }
}

/// <summary>
/// Gives the kitchen and hallway walls one flat colour, unaffected by lamps and shadows.
/// Those walls share their materials with other objects (pants, alarm clocks), so instead of editing the
/// material this overrides two properties on just the wall renderers when a room loads.
/// A very high ambient value pins the ProPixelizer lighting ramp at full brightness, so the wall renders
/// as exactly its base colour. (The bedroom and bathroom walls have their own materials, set up the same way.)
/// </summary>
public static class FlatRoomWalls
{
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int AmbientLight = Shader.PropertyToID("_AmbientLight");
    private static readonly Color FullAmbient = new Color(8f, 8f, 8f, 1f);
    // Flat walls lose their shading, so darken creases and corners slightly to keep the room's shape readable.
    // (ProPixelizer multiplies the surface colour by twice this colour along detected edges; alpha is the strength.)
    private static readonly int EdgeHighlightColor = Shader.PropertyToID("_EdgeHighlightColor");
    private static readonly Color FaintEdge = new Color(0.39f, 0.38f, 0.42f, 1f);

    // Shared material name -> flat wall colour.
    private static readonly Dictionary<string, Color> WallColours = new Dictionary<string, Color>()
    {
        { "mat_blue", new Color(0.72f, 0.71f, 0.85f, 1f) }, // Kitchen, AtSchool
        { "mat_pink", new Color(0.80f, 0.57f, 0.65f, 1f) }, // Hallway
    };

    private static bool _subscribed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (!_subscribed)
        {
            SceneManager.sceneLoaded += (scene, mode) => Apply(scene);
            _subscribed = true;
        }
        for (int i = 0; i < SceneManager.sceneCount; i++) Apply(SceneManager.GetSceneAt(i));
    }

    private static void Apply(Scene scene)
    {
        if (!scene.isLoaded) return;
        var block = new MaterialPropertyBlock();
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var wall in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!wall.name.StartsWith("Wall") || wall.sharedMaterial == null) continue;
                foreach (var entry in WallColours)
                {
                    if (!wall.sharedMaterial.name.StartsWith(entry.Key)) continue;
                    wall.GetPropertyBlock(block);
                    block.SetColor(BaseColor, entry.Value);
                    block.SetColor(AmbientLight, FullAmbient);
                    block.SetColor(EdgeHighlightColor, FaintEdge);
                    wall.SetPropertyBlock(block);
                    break;
                }
            }
        }
    }
}

/// <summary>
/// Stops the stock Unity sky / default blue from flashing up between scenes. Several cameras were left on
/// "clear to skybox", so for the moment between one scene unloading and the next one drawing (a room change,
/// or the first frame of a cutscene) that is what showed. Every camera is switched to clearing to a plain
/// black instead, which matches the fader.
/// </summary>
public static class NoSkyboxFlash
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.activeSceneChanged -= OnActiveSceneChanged;
        SceneManager.activeSceneChanged += OnActiveSceneChanged;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Apply();
    private static void OnActiveSceneChanged(Scene from, Scene to) => Apply();

    private static void Apply()
    {
        // No sky at all, so nothing can fall back to it.
        bool hadSky = RenderSettings.skybox != null;
        RenderSettings.skybox = null;
        foreach (Camera camera in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (camera.clearFlags != CameraClearFlags.Skybox) continue;
            // Cameras that draw into a texture (Amber's portrait and the like) rely on their own see-through
            // background, so they are left exactly as they are - unless the scene really had a sky, in which
            // case that sky was what flashed up (the cutscenes) and it becomes black like everything else.
            if (camera.targetTexture != null && !hadSky) continue;
            camera.clearFlags = CameraClearFlags.SolidColor;
            // Black, to match the fader: a gap between scenes then just looks like the fade holding.
            camera.backgroundColor = Color.black;
        }
    }
}
