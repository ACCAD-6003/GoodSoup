using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Assets.Scripts.Objects.Interactions
{
    internal class StopShowering : Interaction
    {
        private AmberUseShower _shower;
        private void Awake()
        {
            _shower = GetComponent<AmberUseShower>();
        }
        private void Update()
        {
            // Only clickable while the shower is actually running. Clicking it beforehand used to
            // end Amber's shower the instant it started and made the mirror prank impossible.
            if (_shower != null)
            {
                usedUp = _shower._showerState == AmberUseShower.ShowerState.NOT_USING;
            }
        }
        public override void DoAction()
        {
            StoryDatastore.Instance.PlayerTurnedShowerOff.Value = true;
            EndAction();
            Destroy(this);
        }

        public override void LoadData(StoryDatastore data)
        {

        }

        public override void SaveData(StoryDatastore data)
        {

        }
    }
}
