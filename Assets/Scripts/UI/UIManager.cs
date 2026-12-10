using TMPro;
using UnityEngine;
using FlameFighter.Fire;

namespace FlameFighter.UI
{
    public class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }

        [Header("Score UI References")]
        [Tooltip("Panel atau container HUD Gameplay (akan disembunyikan saat Main Menu aktif).")]
        [SerializeField] private GameObject gameplayHudPanel;
        [Tooltip("Komponen TextMeshPro untuk menampilkan skor pemain.")]
        [SerializeField] private TextMeshProUGUI scoreText;

        [Header("Score Display Format")]
        [Tooltip("Jika true, menampilkan format 'Score: 0 / 100'. Jika false, hanya menampilkan angkanya '0'.")]
        [SerializeField] private bool showTargetInFormat = true;
        [Tooltip("Teks awalan sebelum angka skor (kosongkan jika hanya ingin angka).")]
        [SerializeField] private string scorePrefix = "Score: ";

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnEnable()
        {
            if (WinLoseManager.Instance != null)
            {
                WinLoseManager.Instance.OnPointsChanged += UpdateScoreUI;
            }

            if (MainMenuManager.Instance != null)
            {
                MainMenuManager.Instance.OnPlayModeChanged += HandlePlayModeChanged;
            }
        }

        private void Start()
        {
            // Pastikan subscription terpasang jika urutan Awake berbeda
            if (WinLoseManager.Instance != null)
            {
                WinLoseManager.Instance.OnPointsChanged -= UpdateScoreUI;
                WinLoseManager.Instance.OnPointsChanged += UpdateScoreUI;
                UpdateScoreUI(WinLoseManager.Instance.CurrentPoints, WinLoseManager.Instance.TargetWinPoints);
            }
            else
            {
                UpdateScoreUI(0, 100);
            }

            if (MainMenuManager.Instance != null)
            {
                MainMenuManager.Instance.OnPlayModeChanged -= HandlePlayModeChanged;
                MainMenuManager.Instance.OnPlayModeChanged += HandlePlayModeChanged;
                HandlePlayModeChanged(MainMenuManager.Instance.PlayMode);
            }
        }

        private void OnDisable()
        {
            if (WinLoseManager.Instance != null)
            {
                WinLoseManager.Instance.OnPointsChanged -= UpdateScoreUI;
            }

            if (MainMenuManager.Instance != null)
            {
                MainMenuManager.Instance.OnPlayModeChanged -= HandlePlayModeChanged;
            }
        }

        private void HandlePlayModeChanged(bool isPlaying)
        {
            if (gameplayHudPanel != null)
            {
                gameplayHudPanel.SetActive(isPlaying);
            }
        }

        public void UpdateScoreUI(int currentPoints, int targetPoints)
        {
            if (scoreText == null) return;

            scoreText.text = showTargetInFormat
                ? $"{scorePrefix}{currentPoints} / {targetPoints}"
                : $"{scorePrefix}{currentPoints}";
        }
    }
}
