using UnityEngine;

namespace PsycheVR.Gameplay
{
    public class WaterFillZone : MonoBehaviour
    {
        [SerializeField] private WaterButtonController dispenser;

        private void OnTriggerStay(Collider other)
        {
            if (!dispenser.IsDispensing)
                return;

            CupWaterController cup =
                other.GetComponentInParent<CupWaterController>();

            if (cup != null)
                cup.Fill(Time.fixedDeltaTime);
        }
    }
}
