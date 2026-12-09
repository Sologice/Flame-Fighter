using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace FlameFighter.Fire
{
    public class WinLoseManager : MonoBehaviour
    {
        public static WinLoseManager Instance { get; private set; }

        [Header("Win Condition (Points System)")]
        [Tooltip("Poin yang didapat setiap kali berhasil memadamkan 1 titik api.")]
        [SerializeField] private int pointsPerExtinguish = 5;
        [Tooltip("Total poin yang dibutuhkan untuk menang (100 poin = 20 titik api).")]
        [SerializeField] private int targetWinPoints = 100;

        [Header("Lose Condition (Stress Level)")]
        [Tooltip("Batas maksimal stress. Jika tercapai, pemain kalah.")]
        [SerializeField] private float maxStressLevel = 2200f;
        [Tooltip("Ambang batas stress untuk menjeda spawner sementara & mulai memunculkan Vignette.")]
        [SerializeField] private float pauseStressThreshold = 1700f;
        [Tooltip("Durasi jeda spawner (dalam detik) setelah menyentuh Pause Stress Threshold.")]
        [SerializeField] private float spawnerPauseDelay = 5f;
        [Tooltip("Jeda waktu (detik) sebelum otomatis kembali ke Main Menu saat kalah.")]
        [SerializeField] private float returnToMainMenuDelay = 1.5f;
        [Tooltip("Jika true, scene di-reload agar hutan, terrain, dan poin ter-reset bersih saat kembali ke Main Menu.")]
        [SerializeField] private bool reloadSceneOnLose = true;

        [Header("Stress Rate Settings")]
        [Tooltip("Penambahan stress per detik untuk setiap 1 titik api yang sedang menyala.")]
        [SerializeField] private float stressIncreasePerBurningTilePerSec = 0.15f;
        [Tooltip("Pengurangan stress setiap kali pemain berhasil memadamkan 1 titik api.")]
        [SerializeField] private float stressDecreaseOnExtinguish = 15f;

        [Header("Stress Vignette Settings (URP Volume)")]
        [Tooltip("Masukkan Global Volume dari scene yang sudah memiliki override Vignette.")]
        [SerializeField] private Volume globalVolume;
        [Tooltip("Batas maksimal kepekatan Vignette saat menyentuh Max Stress (dibatasi agar layar tetap jelas).")]
        [Range(0f, 0.6f)]
        [SerializeField] private float maxVignetteIntensity = 0.38f;
        [Tooltip("Kecepatan transisi halus perubahan Vignette.")]
        [SerializeField] private float vignetteSmoothSpeed = 5f;

        [Header("Runtime Status (Read-Only)")]
        [SerializeField] private int currentPoints = 0;
        [SerializeField] private float currentStressLevel = 0f;
        [SerializeField] private bool isSpawnerAllowedToRun = true;
        [SerializeField] private bool isGameOver = false;
        [SerializeField] private bool isVictory = false;

        public event Action<int, int> OnPointsChanged;
        public event Action<float, float> OnStressChanged;
        public event Action OnGameWon;
        public event Action OnGameLost;

        private float pauseDelayTimer = 0f;
        private bool hasTriggeredPauseThreshold = false;
        private Vignette vignetteOverride;
        private float currentVignetteIntensity = 0f;

        public int CurrentPoints => currentPoints;
        public int TargetWinPoints => targetWinPoints;
        public float CurrentStressLevel => currentStressLevel;
        public float MaxStressLevel => maxStressLevel;
        public bool IsSpawnerAllowedToRun => isSpawnerAllowedToRun && !isGameOver;
        public bool IsGameOver => isGameOver;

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
            InitializeVignette();
            OnPointsChanged?.Invoke(currentPoints, targetWinPoints);
            OnStressChanged?.Invoke(currentStressLevel, maxStressLevel);
        }

        private void Update()
        {
            if (isGameOver) return;
            if (MainMenuManager.Instance != null && !MainMenuManager.Instance.PlayMode) return;

            UpdateSpawnerPauseTimer();
            UpdateStressProgression();
            UpdateStressVignette();
        }

        private void InitializeVignette()
        {
            if (globalVolume == null) return;

            if (globalVolume.profile != null && globalVolume.profile.TryGet(out Vignette vig))
            {
                vignetteOverride = vig;
                vignetteOverride.intensity.overrideState = true;
                vignetteOverride.intensity.value = 0f;
            }
            else
            {
                Debug.LogWarning("[WinLoseManager] Override 'Vignette' belum ditambahkan pada Global Volume Profile.");
            }
        }

        private void UpdateStressVignette()
        {
            if (vignetteOverride == null) return;

            float normalizedStressDanger = Mathf.InverseLerp(pauseStressThreshold, maxStressLevel, currentStressLevel);
            float targetIntensity = normalizedStressDanger * maxVignetteIntensity;

            currentVignetteIntensity = Mathf.Lerp(currentVignetteIntensity, targetIntensity, vignetteSmoothSpeed * Time.deltaTime);
            vignetteOverride.intensity.value = currentVignetteIntensity;
        }

        private void UpdateSpawnerPauseTimer()
        {
            if (!isSpawnerAllowedToRun)
            {
                pauseDelayTimer -= Time.deltaTime;
                if (pauseDelayTimer <= 0f)
                {
                    pauseDelayTimer = 0f;
                    isSpawnerAllowedToRun = true;
                }
            }
        }

        private void UpdateStressProgression()
        {
            int activeFires = FireGridSpawner.Instance != null
                ? FireGridSpawner.Instance.ActiveBurningCount
                : 0;

            if (activeFires > 0)
            {
                currentStressLevel += activeFires * stressIncreasePerBurningTilePerSec * Time.deltaTime;
                currentStressLevel = Mathf.Clamp(currentStressLevel, 0f, maxStressLevel);
                OnStressChanged?.Invoke(currentStressLevel, maxStressLevel);
            }

            if (currentStressLevel < pauseStressThreshold)
            {
                hasTriggeredPauseThreshold = false;
            }
            else if (!hasTriggeredPauseThreshold && currentStressLevel < maxStressLevel)
            {
                hasTriggeredPauseThreshold = true;
                isSpawnerAllowedToRun = false;
                pauseDelayTimer = spawnerPauseDelay;
            }

            if (currentStressLevel >= maxStressLevel)
            {
                TriggerLose();
            }
        }

        public void RegisterFireExtinguished()
        {
            if (isGameOver) return;

            currentPoints += pointsPerExtinguish;
            OnPointsChanged?.Invoke(currentPoints, targetWinPoints);

            currentStressLevel = Mathf.Max(0f, currentStressLevel - stressDecreaseOnExtinguish);
            OnStressChanged?.Invoke(currentStressLevel, maxStressLevel);

            if (currentPoints >= targetWinPoints)
            {
                TriggerWin();
            }
        }

        private void TriggerWin()
        {
            if (isGameOver) return;
            isGameOver = true;
            isVictory = true;
            isSpawnerAllowedToRun = false;

            Debug.Log("[WinLoseManager] VICTORY! Target 100 Poin tercapai.");
            OnGameWon?.Invoke();
        }

        private void TriggerLose()
        {
            if (isGameOver) return;
            isGameOver = true;
            isVictory = false;
            isSpawnerAllowedToRun = false;

            Debug.Log("[WinLoseManager] GAME OVER! Stress Level mencapai batas maksimal.");
            OnGameLost?.Invoke();

            StartCoroutine(ReturnToMainMenuRoutine());
        }

        private IEnumerator ReturnToMainMenuRoutine()
        {
            if (returnToMainMenuDelay > 0f)
            {
                yield return new WaitForSecondsRealtime(returnToMainMenuDelay);
            }

            if (reloadSceneOnLose)
            {
                // OnDestroy di BurnedOutManager otomatis mengembalikan alphamap terrain,
                // dan MainMenuManager.Start() di scene baru akan langsung membuka Main Menu (PlayMode = false).
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
            else if (MainMenuManager.Instance != null)
            {
                MainMenuManager.Instance.SetPlayMode(false);
            }
        }
    }
}
