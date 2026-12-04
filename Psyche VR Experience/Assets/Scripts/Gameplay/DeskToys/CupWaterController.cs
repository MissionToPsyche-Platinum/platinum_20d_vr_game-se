using UnityEngine;

namespace PsycheVR.Gameplay
{
    public class CupWaterController : MonoBehaviour
    {
        [SerializeField] private Transform waterPivot;
        [SerializeField] private GameObject waterMesh;
        [SerializeField] private float fillTime = 3f;
        [SerializeField] private float emptyTime = 1f;
        [SerializeField] private float pourAngle = 60f;

        private float fillLevel;

        public bool IsUpright =>
            Vector3.Angle(transform.up, Vector3.up) < 20f;

        private void Awake()
        {
            UpdateWater();
        }

        private void Update()
        {
            float tilt = Vector3.Angle(transform.up, Vector3.up);

            if (tilt > pourAngle && fillLevel > 0f)
            {
                fillLevel = Mathf.Clamp01(
                    fillLevel - Time.deltaTime / emptyTime);

                UpdateWater();
            }
        }

        public void Fill(float deltaTime)
        {
            if (!IsUpright)
                return;

            fillLevel = Mathf.Clamp01(
                fillLevel + deltaTime / fillTime);

            UpdateWater();
        }

        private void UpdateWater()
        {
            waterMesh.SetActive(fillLevel > 0f);

            waterPivot.localScale =
                new Vector3(1f, fillLevel, 1f);
        }
    }
}
