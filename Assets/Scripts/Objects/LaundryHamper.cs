using Assets.Scripts.UI;
using UnityEngine;

/// <summary>
/// The bedroom laundry basket. The laundry on the floor works like the bathroom shirts: each piece is a
/// MoveObject that swaps its on-floor copy for its in-basket copy. Once every piece is in, the next time
/// Amber (out of bed) looks at the basket she is pleased about it: a little happiness, once per run.
/// Sits next to the basket's own InteractableObject, so the basket still bounces when clicked.
/// </summary>
[RequireComponent(typeof(InteractableObject))]
public class LaundryHamper : MonoBehaviour
{
    [Tooltip("interactionIds of the laundry pieces' MoveObjects.")]
    [SerializeField] int[] laundryIds = new int[0];
    [Tooltip("StoryDatastore.MoveObjects key remembering that she has already been pleased.")]
    [SerializeField] int rewardId = 7300;
    [SerializeField] float happiness = 2f;
    [SerializeField] float bubbleSeconds = 2.5f;
    [Tooltip("How far either side of straight ahead (ignoring height) she notices the basket, in degrees.")]
    [SerializeField] float noticeAngle = 60f;
    [Tooltip("She has to be this close (across the floor) - about when she reaches the curtains.")]
    [SerializeField] float noticeDistance = 3.25f;

    StoryData<bool> _rewarded;
    ObjectInteraction _objectInteraction;

    void Start()
    {
        var data = StoryDatastore.Instance;
        if (data == null) return;
        if (!data.MoveObjects.TryGetValue(rewardId, out _rewarded))
        {
            _rewarded = new StoryData<bool>(false);
            data.MoveObjects.Add(rewardId, _rewarded);
        }
    }

    void Update() => TryNotice();

    /// <summary>Rewards her if all the laundry is away and she is looking at the basket. True if it just did.</summary>
    public bool TryNotice()
    {
        if (_rewarded == null || _rewarded.Value) return false;
        var moved = StoryDatastore.Instance?.MoveObjects;
        if (moved == null || laundryIds.Length == 0) return false;
        foreach (int id in laundryIds)
            if (!moved.TryGetValue(id, out var inBasket) || !inBasket.Value) return false;

        var data = StoryDatastore.Instance;
        if (data == null || !data.AmberOutOfBed.Value || !AmberCanSee()) return false;

        _rewarded.Value = true;
        data.Happiness.Value += happiness;
        if (UIManager.Instance != null)
            UIManager.Instance.DisplaySimpleBubbleForSeconds(UIElements.BubbleIcon.HAPPY_LAUNDRY, bubbleSeconds);
        Debug.Log($"Laundry put away and noticed: happiness +{happiness} (now {data.Happiness.Value})");
        return true;
    }

    // ObjectInteraction.IsInAmberSightlines measures the angle in 3D from her head, so something on the floor
    // nearby is "below" her view. A basket on the floor is noticed by where she is facing across the room.
    bool AmberCanSee()
    {
        if (_objectInteraction == null) _objectInteraction = FindAnyObjectByType<ObjectInteraction>();
        if (_objectInteraction == null || _objectInteraction.Amber == null) return false;
        var cone = _objectInteraction.Amber.GetComponentInChildren<FuckedUpLightCone>();
        if (cone == null) return false;
        Vector3 facing = -cone.transform.forward, toBasket = transform.position - cone.transform.position;
        facing.y = 0f; toBasket.y = 0f;
        if (facing.sqrMagnitude < 0.01f || toBasket.magnitude > noticeDistance) return false;
        return Vector3.Angle(facing, toBasket) < noticeAngle;
    }
}
