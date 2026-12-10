using Sirenix.Serialization;
using System.Collections;
using System.Collections.Generic;

using UnityEngine;

public class RotateFan : Interaction
{
    [SerializeReference] IFanAction action;
    [SerializeField] public int orientationIndex;
    [SerializeField] int numberOfOrientations;
    [SerializeField] int orientationToDoFanAction;
    [SerializeField] float offset;
    float rotationAmount = 0f;
    bool fanAligned = false;
    private void Awake()
    {
        rotationAmount = (360 / numberOfOrientations);
    }
    bool _bouncing = false;

    [Header("Breeze")]
    [Tooltip("If the fan ends up blowing on Amber she shivers (a cold bubble, no mood change).")]
    [SerializeField] bool amberFeelsTheBreeze = false;
    [SerializeField] float breezeRange = 7f;
    [SerializeField] float breezeHalfAngle = 25f;
    // Turning the fan never spooks her; whatever it blows over has its own reaction.
    public override CloseCallRule CloseCall => CloseCallRule.Never;
    string SaveKey => gameObject.scene.name + "/" + name;
    void ApplyRotation()
    {
        transform.rotation = Quaternion.identity;
        transform.Rotate((orientationIndex * new Vector3(0, rotationAmount, 0)) + new Vector3(0, offset,0));
    }
    protected override void Start()
    {
        ApplyRotation();
        // Runs LoadData and sets up the click sound.
        base.Start();
    }
    public override void DoAction()
    {
        // Released early by a book landing; the bounce in flight will finish the action itself.
        if (_bouncing) return;
        PutInProgress();
        StartCoroutine(Bounce());
    }
    IEnumerator Bounce()
    {
        _bouncing = true;
        Vector3 initialPosition = transform.position;
        float impulseVelocity = 2f;
        float g = Physics.gravity.y;

        float endTime = impulseVelocity / -g;

        for (float t = 0; t <= endTime; t += Time.deltaTime)
        {
            transform.position = initialPosition
                + Vector3.up * (impulseVelocity * t + g * t * t);
            yield return new WaitForEndOfFrame();
        }

        transform.position = initialPosition;
        transform.Rotate(new Vector3(0, rotationAmount, 0));

        if (++orientationIndex >= numberOfOrientations) {
            orientationIndex = 0;
        }
        _bouncing = false;
        if (StoryDatastore.Instance != null) SaveData(StoryDatastore.Instance);
        BlowOnAmber();

        if (orientationIndex == orientationToDoFanAction)
        {
            fanAligned = true;
            if (action != null)
            {
                action.FanAligned();
            }
            else {
                EndAction();
            }

        }
        else if (fanAligned)
        {
            fanAligned = false;
            if (action != null) {
                action.FanUnaligned();
            }

            EndAction();
        }
        else {
            EndAction();
        }
    }

    /// <summary>The fan blows along its local +X. If that's at Amber, she feels it.</summary>
    void BlowOnAmber()
    {
        if (!amberFeelsTheBreeze || Assets.Scripts.UI.UIManager.Instance == null) return;
        var oi = FindObjectOfType<ObjectInteraction>();
        if (oi == null || oi.Amber == null || !oi.Amber.gameObject.activeInHierarchy) return;
        Vector3 toAmber = oi.Amber.position - transform.position; toAmber.y = 0f;
        Vector3 blow = transform.right; blow.y = 0f;
        if (toAmber.magnitude > breezeRange || Vector3.Angle(blow, toAmber) > breezeHalfAngle) return;
        Assets.Scripts.UI.UIManager.Instance.DisplayQuickReaction(Assets.Scripts.UI.UIElements.BubbleIcon.COLD, 1.2f, ReactionAccents.Get("fan"));
    }

    public override void LoadData(StoryDatastore data)
    {
        if (data != null && data.FanOrientations.TryGetValue(SaveKey, out int saved))
        {
            orientationIndex = saved;
            fanAligned = orientationIndex == orientationToDoFanAction;
            ApplyRotation();
        }
    }

    public override void SaveData(StoryDatastore data)
    {
        data.FanOrientations[SaveKey] = orientationIndex;
    }
}
