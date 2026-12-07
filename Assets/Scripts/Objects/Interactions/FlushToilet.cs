using System;
using System.Collections.Generic;

using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace Assets.Scripts.Objects.Interactions
{
    public class FlushToilet : Interaction
    {
        public AmberUseShower shower;
        private StoryData<float> _temperature;
        public Animator _combspin;
        bool _flushed = false;
        public override void LoadData(StoryDatastore data)
        {
            _temperature = data.ShowerTemperature;
        }

        public override void SaveData(StoryDatastore data)
        {

        }

        public override void DoAction()
        {
            if (shower._showerState == AmberUseShower.ShowerState.SHOWERING) {
				FindObjectOfType<CameraShake>().ShakeCamera();
                if (!_flushed) {
					StoryDatastore.Instance.Annoyance.Value += 1.5f;
					if (Assets.Scripts.UI.UIManager.Instance != null)
						Assets.Scripts.UI.UIManager.Instance.DisplaySimpleBubbleForSeconds(Assets.Scripts.UI.UIElements.BubbleIcon.ANNOYANCE, 2f);
					_flushed = true;
				}
			}
            _combspin.SetTrigger("Flush");

			_temperature.Value += Globals.FLUSH_SHOWER_TEMP_IMPACT;
            _temperature.Value = MathF.Max(0f, _temperature.Value);
            EndAction();
        }
    }
}
