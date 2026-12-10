using Assets.Scripts.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine.SceneManagement;

namespace Assets.Scripts.Objects.Interactions
{
    internal class AmberCheckEmail : Interaction
    {
        public override void LoadData(StoryDatastore data)
        {

        }

        public override void SaveData(StoryDatastore data)
        {

        }

        public override void DoAction()
        {
            var email = StoryDatastore.Instance.EmailState.Value;
            if (email == StoryDatastore.Instance.EmailStateAmberReactedTo)
            {
                EndAction();
                return;
            }
            StoryDatastore.Instance.EmailStateAmberReactedTo = email;
            switch (StoryDatastore.Instance.EmailState.Value) {
                case ComputerHUD.EmailState.MEAN_EMAIL:
                case ComputerHUD.EmailState.NICE_EMAIL:
                    UIManager.Instance.DisplaySimpleBubbleTilInterrupted(UIElements.BubbleIcon.PARANOID);
                    StoryDatastore.Instance.Paranoia.Value += 3f;
                    break;
                case ComputerHUD.EmailState.MEAN_EMAIL_CONFIRMED:
                    UIManager.Instance.DisplaySimpleBubbleTilInterrupted(UIElements.BubbleIcon.ANNOYANCE);
                    StoryDatastore.Instance.Annoyance.Value += 5f;
                    StoryDatastore.Instance.ChosenEnding.Value = Ending.KICKED_OUT_OF_COLLEGE;
                    ScreenFader.LoadScene("Endings");
                    break;
                case ComputerHUD.EmailState.NICE_EMAIL_CONFIRMED:
                    // Change this to relief
                    UIManager.Instance.DisplaySimpleBubbleTilInterrupted(UIElements.BubbleIcon.HAPPY);
                    StoryDatastore.Instance.Happiness.Value += 5f;
                    StoryDatastore.Instance.EmailHappiness += 5f;
                    break;
            }
            EndAction();
        }
    }
}
