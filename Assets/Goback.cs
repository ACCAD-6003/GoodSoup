using UnityEngine;
using static MainSceneLoading;
public class Goback : MonoBehaviour
{
    // Nothing else in the school scene ever sends Amber home, so come back automatically too.
    [SerializeField] float autoReturnAfter = 20f;
    bool goingBack = false;
    float elapsed = 0f;
    private void Update()
    {
        if (goingBack || PauseScreen.Paused) return;
        elapsed += Time.unscaledDeltaTime;
        // Space only: a mouse click must not skip the scene.
        if (Input.GetKeyDown(KeyCode.Space) || elapsed >= autoReturnAfter) {
			goingBack = true;
			MainSceneLoading.Instance.SwitchAmberRooms(AmberRoom.HALLWAY);
        }
    }
}
