using UnityEngine;
using UnityEngine.EventSystems;

namespace FlameFighter.UI
{
    /// <summary>
    /// Animates a UI button on pointer hover: moves slightly upward and fades to 50% transparency,
    /// then smoothly returns to its original position and full opacity on pointer exit.
    /// </summary>
    [RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
    public class MenuButtonHoverEffect : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [Header("Hover Motion & Opacity")]
        [SerializeField] private float hoverOffsetY = 12f;
        [SerializeField, Range(0f, 1f)] private float hoverAlpha = 0.5f;
        [SerializeField, Range(0f, 1f)] private float normalAlpha = 1f;
        [SerializeField] private float transitionSpeed = 12f;

        private RectTransform rectTransform;
        private CanvasGroup canvasGroup;
        private Vector2 baseAnchoredPosition;
        private bool hasCapturedBasePosition;
        private bool isHovered;

        private void Awake()
        {
            CacheComponents();
            CaptureBasePosition();
        }

        private void OnEnable()
        {
            CacheComponents();
            CaptureBasePosition();
            ResetVisualState();
        }

        private void OnDisable()
        {
            ResetVisualState();
        }

        private void Update()
        {
            Vector2 targetPos = isHovered
                ? baseAnchoredPosition + new Vector2(0f, hoverOffsetY)
                : baseAnchoredPosition;
            float targetAlpha = isHovered ? hoverAlpha : normalAlpha;

            float t = 1f - Mathf.Exp(-transitionSpeed * Time.unscaledDeltaTime);
            rectTransform.anchoredPosition = Vector2.Lerp(rectTransform.anchoredPosition, targetPos, t);
            canvasGroup.alpha = Mathf.Lerp(canvasGroup.alpha, targetAlpha, t);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            isHovered = true;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            isHovered = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            // Keep hover state active while pressed over the button
            isHovered = true;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData != null && eventData.pointerCurrentRaycast.gameObject == null)
            {
                isHovered = false;
            }
        }

        private void CacheComponents()
        {
            if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        }

        private void CaptureBasePosition()
        {
            if (hasCapturedBasePosition || rectTransform == null) return;
            baseAnchoredPosition = rectTransform.anchoredPosition;
            hasCapturedBasePosition = true;
        }

        private void ResetVisualState()
        {
            isHovered = false;
            if (hasCapturedBasePosition && rectTransform != null)
            {
                rectTransform.anchoredPosition = baseAnchoredPosition;
            }
            if (canvasGroup != null)
            {
                canvasGroup.alpha = normalAlpha;
            }
        }
    }
}
