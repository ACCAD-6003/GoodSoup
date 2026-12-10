using UnityEngine;
using static StoryDatastore;

public class SkipIfStoryDatastoreState : ISkipCondition
{
    public StoryDataType _storyData;
    public string _necessaryValueToSkip;
    public bool _skipIfDNE = false;
    [UnityEngine.Tooltip("Also skip once she's home from school (evening and bedtime): for morning-only steps.")]
    public bool _alsoSkipAfterSchool = false;
    public override bool ShouldSkip() {
        if (_alsoSkipAfterSchool && Instance != null &&
            (Instance.CurrentGamePhase.Value == GamePhase.AMBER_BACK || Instance.CurrentGamePhase.Value == GamePhase.SLEEP_TIME))
            return true;
        if (Instance == null) {
            Debug.LogError("Instance is null in skipifstorydatastorestate.cs");
        }
        dynamic storyDataValue = Instance.GetStoryDataValue(_storyData);
        dynamic necessaryDataValue = Instance.DeserializeStoryDataValue(_storyData, _necessaryValueToSkip);
        return _skipIfDNE ? !storyDataValue.Equals(necessaryDataValue) : storyDataValue.Equals(necessaryDataValue);
    }
}