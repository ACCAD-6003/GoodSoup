using Assets.Scripts.Objects.Interactions;
using UnityEngine;
public class SwitchCurtains : Interaction
{
    [SerializeField] InteractionObjectState stateOne, stateTwo;
    private void Awake()
    {
    }
    private void RefreshState() {
        stateOne.SetState(StoryDatastore.Instance.CurtainsOpen.Value);
        stateTwo.SetState(!StoryDatastore.Instance.CurtainsOpen.Value);
    }

    // By day it's an instant swap: it only counts if the curtains change right where she's looking. After
    // school (evening) a change in the light is obvious, so she also notices them having changed shortly after.
    public override CloseCallRule CloseCall
    {
        get
        {
            var data = StoryDatastore.Instance;
            bool evening = data != null && (data.CurrentGamePhase.Value == GamePhase.AMBER_BACK || data.CurrentGamePhase.Value == GamePhase.SLEEP_TIME);
            return evening ? CloseCallRule.SeenChanged : CloseCallRule.AppearsInSight;
        }
    }

    public override void DoAction()
    {
        StoryDatastore.Instance.CurtainsOpen.Value = !StoryDatastore.Instance.CurtainsOpen.Value;
        Debug.Log("Curtains OPen: "  + StoryDatastore.Instance.CurtainsOpen.Value);
        RefreshState();
        EndAction();
    }

    public override void LoadData(StoryDatastore data)
    {
        RefreshState();
    }

    public override void SaveData(StoryDatastore data)
    {

    }
}
