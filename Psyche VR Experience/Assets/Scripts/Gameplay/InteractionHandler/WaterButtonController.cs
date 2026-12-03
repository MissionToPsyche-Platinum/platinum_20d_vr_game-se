using UnityEngine;

namespace PsycheVR.Gameplay
{
    public class WaterButtonController : MonoBehaviour
    {
        [SerializeField] private ParticleSystem waterStream;
        [SerializeField] private ParticleSystem steam;
        [SerializeField] private Transform hotButton;
        [SerializeField] private Transform coldButton;
        [SerializeField] private Vector3 pressOffset = new Vector3(0, 0, -0.005f);

        private Vector3 hotOriginalPosition;
        private Vector3 coldOriginalPosition;

        private bool hotPressed;
        private bool coldPressed;

        public bool IsDispensing => hotPressed || coldPressed;

        private void Awake()
        {
            hotOriginalPosition = hotButton.localPosition;
            coldOriginalPosition = coldButton.localPosition;

            waterStream.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            steam.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        public void PressHot()
        {
            hotPressed = true;
            hotButton.localPosition = hotOriginalPosition + pressOffset;
            steam.Play(false);
            UpdateWater();
        }

        public void ReleaseHot()
        {
            hotPressed = false;
            hotButton.localPosition = hotOriginalPosition;
            steam.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            UpdateWater();
        }

        public void PressCold()
        {
            coldPressed = true;
            coldButton.localPosition = coldOriginalPosition + pressOffset;
            UpdateWater();
        }

        public void ReleaseCold()
        {
            coldPressed = false;
            coldButton.localPosition = coldOriginalPosition;
            UpdateWater();
        }

        private void UpdateWater()
        {
            if (IsDispensing)
            {
                if (!waterStream.isEmitting)
                    waterStream.Play(false);
            }
            else
            {
                waterStream.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }
        }
    }
}
