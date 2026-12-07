using UnityEngine;
using UnityEngine.EventSystems;

namespace FlameFighter.UI
{
    /// <summary>
    /// Ensures mouse cursor visibility, unlock state, and UI pointer input readiness in the Main Menu scene.
    /// </summary>
    public class MainMenuMouseController : MonoBehaviour
    {
        [Header("Cursor Settings")]
        [SerializeField] private bool unlockAndShowCursor = true;
        [SerializeField] private bool resetTimeScaleOnStart = true;

        private void Awake()
        {
            if (resetTimeScaleOnStart)
            {
                Time.timeScale = 1f;
            }

            ApplyCursorState();
            EnsureEventSystemReady();
        }

        private void OnEnable()
        {
            ApplyCursorState();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus)
            {
                ApplyCursorState();
            }
        }

        private void ApplyCursorState()
        {
            if (!unlockAndShowCursor) return;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void EnsureEventSystemReady()
        {
            if (EventSystem.current != null) return;

            EventSystem existing = FindFirstObjectByType<EventSystem>();
            if (existing != null && !existing.enabled)
            {
                existing.enabled = true;
            }
        }
    }
}
