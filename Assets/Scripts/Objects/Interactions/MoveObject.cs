using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MoveObject : Interaction
{
    enum SpecialObject { NONE, SALT, PEPPER }
    [SerializeField] GameObject beforeMoved, afterMoved;
    [SerializeField] SpecialObject specialObject = SpecialObject.NONE;
    public StoryData<bool> _moved;
    // The moved / unmoved versions are often separate objects, so the state isn't visible on this one.
    // An instant swap: only counts if something pops in or out right where she's looking.
    public override CloseCallRule CloseCall => CloseCallRule.AppearsInSight;
    public override string HiddenState => _moved != null && _moved.Value ? "moved" : "unmoved";
    public AudioSource _optionalSrc;
    public AudioClip _optionalSoundForBeforeMovedToAfter;
    public bool putBackAfterTime = false;
    public override void LoadData(StoryDatastore data)
    {
        if (data.MoveObjects.ContainsKey(interactionId))
        {
            _moved = data.MoveObjects[interactionId];
        }
        else 
        {
            _moved = new StoryData<bool>(false);
            data.MoveObjects.Add(interactionId, _moved);
        }
        RefreshObjects();
    }

    public override void SaveData(StoryDatastore data)
    {
        data.MoveObjects[interactionId] = _moved;
    }
    void RefreshObjects() {
        if (beforeMoved) beforeMoved.SetActive(!_moved.Value);
        if (afterMoved) afterMoved.SetActive(_moved.Value);
    }
    public override void DoAction()
    {
        _moved.Value = !_moved.Value;
        if (_optionalSrc != null && _moved.Value) {
            _optionalSrc.PlayOneShot(_optionalSoundForBeforeMovedToAfter);
        }
        StoryDatastore.Instance.MoveObjects[interactionId].Value = _moved.Value;
        RefreshObjects();
        if (!putBackAfterTime) {
            EndAction();
            return;
        }
        StartCoroutine(PutBack());
    }
    IEnumerator PutBack() {
        yield return new WaitForSeconds(0.5f);
        _moved.Value = !_moved.Value;
        StoryDatastore.Instance.MoveObjects[interactionId].Value = _moved.Value;
        RefreshObjects();
        EndAction();
    }

}
