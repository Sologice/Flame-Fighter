using UnityEngine;
using UnityEngine.UI;

namespace FlameFighter.UI
{
    /// <summary>
    /// Drives unscaled time for the UI Heat Wave shader and adds a subtle rising heat float to the icon.
    /// </summary>
    [RequireComponent(typeof(RectTransform), typeof(Image))]
    public class IconHeatWaveEffect : MonoBehaviour
    {
        private static readonly int HeatTimeId = Shader.PropertyToID("_HeatTime");
        private static readonly int UseExternalTimeId = Shader.PropertyToID("_UseExternalTime");

        [Header("Subtle Heat Float")]
        [SerializeField] private bool enableSubtleFloat = true;
        [SerializeField] private float floatAmplitudeY = 3.5f;
        [SerializeField] private float floatSpeed = 1.6f;

        private RectTransform rectTransform;
        private Image targetImage;
        private Material runtimeMaterial;
        private Vector2 baseAnchoredPosition;
        private bool hasCapturedBase;

        private void Awake()
        {
            rectTransform = GetComponent<RectTransform>();
            targetImage = GetComponent<Image>();
            CaptureBasePosition();
            InitializeMaterialInstance();
        }

        private void OnEnable()
        {
            CaptureBasePosition();
            if (runtimeMaterial != null)
            {
                runtimeMaterial.SetFloat(UseExternalTimeId, 1f);
            }
        }

        private void OnDisable()
        {
            if (hasCapturedBase && rectTransform != null)
            {
                rectTransform.anchoredPosition = baseAnchoredPosition;
            }
        }

        private void OnDestroy()
        {
            if (runtimeMaterial != null)
            {
                Destroy(runtimeMaterial);
                runtimeMaterial = null;
            }
        }

        private void Update()
        {
            float t = Time.unscaledTime;

            if (runtimeMaterial != null)
            {
                runtimeMaterial.SetFloat(HeatTimeId, t);
            }

            if (enableSubtleFloat && hasCapturedBase && rectTransform != null)
            {
                float offsetY = Mathf.Sin(t * floatSpeed) * floatAmplitudeY;
                rectTransform.anchoredPosition = baseAnchoredPosition + new Vector2(0f, offsetY);
            }
        }

        private void CaptureBasePosition()
        {
            if (hasCapturedBase || rectTransform == null) return;
            baseAnchoredPosition = rectTransform.anchoredPosition;
            hasCapturedBase = true;
        }

        private void InitializeMaterialInstance()
        {
            if (targetImage == null || targetImage.material == null) return;

            runtimeMaterial = new Material(targetImage.material);
            runtimeMaterial.name = targetImage.material.name + " (Instance)";
            runtimeMaterial.SetFloat(UseExternalTimeId, 1f);
            targetImage.material = runtimeMaterial;
        }
    }
}
