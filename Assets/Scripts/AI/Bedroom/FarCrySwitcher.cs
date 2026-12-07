using UnityEngine;
using UnityEngine.SceneManagement;

namespace Assets.Scripts.AI.Bedroom
{
    public class FarCrySwitcher : MonoBehaviour
    {
        private float time = 0f;
        private void Update()
        {
            if (time > 60 * 2f)
            {
                if (StoryDatastore.Instance != null) StoryDatastore.Instance.ChosenEnding.Value = Ending.FAR_CRY;
                SceneManager.LoadScene("Endings");
            }
            time += Time.deltaTime;
        }
        public void Stop() {
            Destroy(gameObject);
        }
    }
}
