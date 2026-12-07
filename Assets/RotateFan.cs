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
