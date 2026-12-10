using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Amber's view cone. Stretches the cone to the wall she is looking at and draws it with
/// Resources/Shaders/ViewCone.shader: a faint dithered tint that is cut off at the room's walls
/// and ceiling instead of poking out of the room.
/// The room box is worked out from the invisible "Walls" layer colliders that surround each room.
/// </summary>
public class FuckedUpLightCone : MonoBehaviour
{
    [Header("Look")]
    [Tooltip("Off = keep whatever material is on the cone in the prefab.")]
    [SerializeField] bool useSubtleCone = true;
    [SerializeField] Color color = new Color(1f, 0.95f, 0.6f, 1f);
    [Tooltip("How strongly the lit pixels tint what is behind them.")]
    [SerializeField, Range(0f, 1f)] float opacity = 0.19f;
    [Tooltip("Fraction of pixels lit near Amber.")]
    [SerializeField, Range(0f, 1f)] float coverage = 0.42f;
    [Tooltip("Fraction of pixels lit at the far end of the cone.")]
    [SerializeField, Range(0f, 1f)] float endCoverage = 0.105f;
    [Tooltip("Size of the dither blocks in screen pixels (the room art uses 3).")]
    [SerializeField] float ditherPixelSize = 3f;

    [Header("Room clipping")]
    [Tooltip("Cone is cut off this far above the floor when the room has no ceiling collider.")]
    [SerializeField] float roomHeight = 6f;
    [Tooltip("Pull the cut-off this far inside the walls.")]
    [SerializeField] float wallInset = 0.05f;
    [Tooltip("How far the cone sits above the floor, used when Amber has no GridCharacter to measure from.")]
    [SerializeField] float eyeHeight = 2.4f;

    const int ConeHitLayer = 29; // "Walls"
    const float ScalePerUnit = 0.0265f;
    const float Huge = 100000f;

    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int OpacityId = Shader.PropertyToID("_Opacity");
    static readonly int CoverageId = Shader.PropertyToID("_Coverage");
    static readonly int EndCoverageId = Shader.PropertyToID("_EndCoverage");
    static readonly int PixelSizeId = Shader.PropertyToID("_PixelSize");
    static readonly int ClipMinId = Shader.PropertyToID("_ClipMin");
    static readonly int ClipMaxId = Shader.PropertyToID("_ClipMax");
    static readonly int ConeOriginId = Shader.PropertyToID("_ConeOrigin");
    static readonly int ConeLengthId = Shader.PropertyToID("_ConeLength");

    Material _material;
    Transform _floorReference;
    Vector3 _clipMin = -Vector3.one * Huge, _clipMax = Vector3.one * Huge;
    float _ceilingY = Huge;
    bool _boundsDirty = true;
    float _length = 1f;

    void Awake()
    {
        var character = GetComponentInParent<GridCharacter>();
        // Some rooms' Amber (the kitchen's) isn't under a GridCharacter, and her scene root sits far below the
        // floor; measuring from that put the cut-off under the floor and hid the whole cone. Without a
        // character, measure from the cone itself instead.
        _floorReference = character != null ? character.transform : null;

        if (useSubtleCone)
        {
            var shader = Resources.Load<Shader>("Shaders/ViewCone");
            var meshRenderer = GetComponent<MeshRenderer>();
            if (meshRenderer == null) meshRenderer = GetComponentInChildren<MeshRenderer>();
            if (shader != null && shader.isSupported && meshRenderer != null)
            {
                _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                meshRenderer.sharedMaterial = _material;
                meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                meshRenderer.receiveShadows = false;
            }
        }

        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        if (_material != null) Destroy(_material);
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode) => _boundsDirty = true;
    void OnSceneUnloaded(Scene scene) => _boundsDirty = true;

    /// <summary>Works out the inside of the room from the big invisible boxes on the Walls layer.</summary>
    void RefreshRoomBounds()
    {
        _boundsDirty = false;
        _clipMin = -Vector3.one * Huge;
        _clipMax = Vector3.one * Huge;
        _ceilingY = Huge;

        var walls = new System.Collections.Generic.List<Bounds>();
        foreach (var wall in FindObjectsOfType<Collider>())
        {
            if (wall.gameObject.layer != ConeHitLayer || !wall.enabled || !wall.gameObject.activeInHierarchy) continue;
            walls.Add(wall.bounds);
        }
        if (walls.Count == 0)
        {
            // Room not loaded yet; look again next frame.
            _boundsDirty = true;
            return;
        }

        // The walls surround the room, so the middle of them is somewhere inside it. Median rather than
        // average, so one stray box (the kitchen has a huge one off to the side) can't drag the middle
        // out of the room and clip the whole cone away.
        Vector3 centre = new Vector3(
            Median(walls.ConvertAll(b => b.center.x)),
            FloorY() + 0.5f,
            Median(walls.ConvertAll(b => b.center.z)));

        foreach (var bounds in walls)
        {
            // Which side of the room is this box on? Use the axis it is furthest away along.
            float sepX = Mathf.Max(bounds.min.x - centre.x, centre.x - bounds.max.x);
            float sepY = Mathf.Max(bounds.min.y - centre.y, centre.y - bounds.max.y);
            float sepZ = Mathf.Max(bounds.min.z - centre.z, centre.z - bounds.max.z);
            if (sepX <= 0f && sepY <= 0f && sepZ <= 0f) continue; // surrounds the centre; not a wall

            if (sepY >= sepX && sepY >= sepZ)
            {
                if (bounds.min.y > centre.y) _ceilingY = Mathf.Min(_ceilingY, bounds.min.y);
            }
            else if (sepX >= sepZ)
            {
                if (bounds.min.x > centre.x) _clipMax.x = Mathf.Min(_clipMax.x, bounds.min.x - wallInset);
                else _clipMin.x = Mathf.Max(_clipMin.x, bounds.max.x + wallInset);
            }
            else
            {
                if (bounds.min.z > centre.z) _clipMax.z = Mathf.Min(_clipMax.z, bounds.min.z - wallInset);
                else _clipMin.z = Mathf.Max(_clipMin.z, bounds.max.z + wallInset);
            }
        }
    }

    /// <summary>Height of the floor Amber is standing on.</summary>
    float FloorY() => _floorReference != null ? _floorReference.position.y : transform.position.y - eyeHeight;

    static float Median(System.Collections.Generic.List<float> values)
    {
        values.Sort();
        int mid = values.Count / 2;
        return values.Count % 2 == 1 ? values[mid] : 0.5f * (values[mid - 1] + values[mid]);
    }

    void Update()
    {
        bool didHit = Physics.Raycast(transform.position, -transform.forward, out RaycastHit hit, 999, 1 << ConeHitLayer);
        if (didHit)
        {
            _length = (hit.point - transform.position).magnitude;
            transform.localScale = ScalePerUnit * _length * Vector3.one;
        }
    }

    MeshRenderer _renderer;
    bool _hiddenWhileAsleep;

    void LateUpdate()
    {
        // No cone while she's asleep at the start: she isn't looking at anything.
        if (_renderer == null) { _renderer = GetComponent<MeshRenderer>(); if (_renderer == null) _renderer = GetComponentInChildren<MeshRenderer>(); }
        if (_renderer != null)
        {
            bool asleep = ObjectInteraction.AmberAsleepInBed;
            if (asleep && _renderer.enabled) { _renderer.enabled = false; _hiddenWhileAsleep = true; }
            else if (!asleep && _hiddenWhileAsleep) { _renderer.enabled = true; _hiddenWhileAsleep = false; }
        }
        if (_material == null) return;
        if (_boundsDirty) RefreshRoomBounds();

        // Height is relative to the floor Amber is standing on, so it follows her between rooms.
        Vector3 clipMax = _clipMax;
        clipMax.y = Mathf.Min(_ceilingY, FloorY() + roomHeight);

        _material.SetColor(ColorId, color);
        _material.SetFloat(OpacityId, opacity);
        _material.SetFloat(CoverageId, coverage);
        _material.SetFloat(EndCoverageId, endCoverage);
        _material.SetFloat(PixelSizeId, ditherPixelSize);
        _material.SetVector(ClipMinId, _clipMin);
        _material.SetVector(ClipMaxId, clipMax);
        _material.SetVector(ConeOriginId, transform.position);
        _material.SetFloat(ConeLengthId, _length);
    }
}
