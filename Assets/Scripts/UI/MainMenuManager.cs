using System;
using UnityEngine;

namespace FlameFighter.Fire
{
    public class MainMenuManager : MonoBehaviour
    {
        public static MainMenuManager Instance { get; private set; }

        [Header("UI References")]
        [Tooltip("Panel utama Main Menu yang berisi tombol Play dan Exit.")]
        [SerializeField] private GameObject mainMenuPanel;

        [Header("Cursor Settings")]
        [Tooltip("Jika true, kursor dikunci & disembunyikan saat masuk Gameplay (cocok untuk FPS/TPS).")]
        [SerializeField] private bool lockCursorInGameplay = true;

        [Header("Mode Status (Read-Only)")]
        [Tooltip("false = Main Menu aktif & gameplay pause | true = Gameplay berjalan & Main Menu mati.")]
        [SerializeField] private bool playMode = false;

        public event Action<bool> OnPlayModeChanged;
        public static bool SkipMainMenuOnNextLoad = false;

        /// <summary>
        /// false = di Main Menu (gameplay pause), true = di Gameplay (Main Menu mati).
        /// </summary>
        public bool PlayMode => playMode;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            if (SkipMainMenuOnNextLoad)
            {
                SkipMainMenuOnNextLoad = false;
                SetPlayMode(true);
            }
            else
            {
                SetPlayMode(false);
            }
        }

        /// <summary>
        /// Hubungkan ke event OnClick() tombol Play.
        /// </summary>
        public void OnPlayButtonClicked()
        {
            SetPlayMode(true);
        }

        /// <summary>
        /// Hubungkan ke event OnClick() tombol Exit.
        /// </summary>
        public void OnExitButtonClicked()
        {
            Application.Quit();
        }

        public void SetPlayMode(bool isPlaying)
        {
            playMode = isPlaying;

            if (mainMenuPanel != null)
            {
                mainMenuPanel.SetActive(!playMode);
            }

            if (playMode)
            {
                Time.timeScale = 1f;

                if (lockCursorInGameplay)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }

                // Mulai memunculkan api awal setelah player masuk ke gameplay
                if (FireGridSpawner.Instance != null)
                {
                    FireGridSpawner.Instance.StartSpawningGameplayFires();
                }
            }
            else
            {
                Time.timeScale = 0f;

                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            OnPlayModeChanged?.Invoke(playMode);
        }
    }
}
