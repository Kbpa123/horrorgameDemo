using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using HorrorGame.Core;

namespace HorrorGame.UI
{
    /// <summary>
    /// 终局双结局结算面板：
    /// 展示好结局（门外的光）或坏结局（重回风车镇）标题、结语、本局已读核心线索数（X / 6）及重玩按钮。
    /// </summary>
    public class EndingPanelUI : MonoBehaviour
    {
        private const string LockOwnerKey = "EndingPanelUI";

        public static EndingPanelUI Instance { get; private set; }

        [Header("UI References")]
        [SerializeField] private GameObject _panelRoot = null;
        [SerializeField] private CanvasGroup _canvasGroup = null;
        [SerializeField] private TMP_Text _endingTitleText = null;
        [SerializeField] private TMP_Text _endingDescriptionText = null;
        [SerializeField] private TMP_Text _clueProgressText = null;
        [SerializeField] private Button _replayButton = null;
        [SerializeField] private Button _quitButton = null;

        [Header("Ending Copy (Configurable in Inspector)")]
        [SerializeField] private string _badEndingTitle = "BAD ENDING";
        [TextArea(2, 5)]
        [SerializeField] private string _badEndingDescription = string.Empty;
        [SerializeField] private string _goodEndingTitle = "TRUE ENDING";
        [TextArea(2, 5)]
        [SerializeField] private string _goodEndingDescription = string.Empty;

        [Header("Clue Counter Format")]
        [SerializeField, Min(1)] private int _totalCoreClues = 6;
        [SerializeField] private string _clueProgressFormat = "Clues Discovered: {0} / {1}";

        [Header("Replay & Fade")]
        [Tooltip("留空则重新加载当前激活场景。")]
        [SerializeField] private string _replaySceneName = string.Empty;
        [SerializeField, Min(0.5f)] private float _fadeSpeed = 4f;
        [SerializeField] private bool _autoShowOnDirectorEnding = false;

        private float _targetAlpha;
        private bool _isSubscribedToDirector;

        public bool IsOpen { get; private set; }

        /// <summary>结局结算面板展示事件：(endingType)</summary>
        public event Action<GameEndingType> OnEndingShown;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (_replayButton != null)
            {
                _replayButton.onClick.AddListener(ReplayGame);
            }

            if (_quitButton != null)
            {
                _quitButton.onClick.AddListener(QuitGame);
            }

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 0f;
                _canvasGroup.interactable = false;
                _canvasGroup.blocksRaycasts = false;
            }

            if (_panelRoot != null)
            {
                _panelRoot.SetActive(false);
            }
        }

        private void OnEnable()
        {
            TrySubscribeDirector();
        }

        private void Start()
        {
            TrySubscribeDirector();
        }

        private void OnDisable()
        {
            UnsubscribeDirector();
            ReleaseDirectorLocks();
        }

        private void OnDestroy()
        {
            if (_replayButton != null)
            {
                _replayButton.onClick.RemoveListener(ReplayGame);
            }

            if (_quitButton != null)
            {
                _quitButton.onClick.RemoveListener(QuitGame);
            }

            UnsubscribeDirector();
            ReleaseDirectorLocks();

            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (_canvasGroup == null || Mathf.Approximately(_canvasGroup.alpha, _targetAlpha))
            {
                return;
            }

            _canvasGroup.alpha = Mathf.MoveTowards(
                _canvasGroup.alpha,
                _targetAlpha,
                Time.unscaledDeltaTime * _fadeSpeed);
        }

        /// <summary>
        /// 显示对应结局结算面板并统计已读核心线索数。
        /// </summary>
        public void ShowEnding(GameEndingType endingType, int collectedClues)
        {
            if (endingType == GameEndingType.None)
            {
                return;
            }

            IsOpen = true;
            _targetAlpha = 1f;

            if (GameDirector.Instance != null)
            {
                GameDirector.Instance.AcquireInputLock(LockOwnerKey, PlayerInputLock.All);
                GameDirector.Instance.SetCursorUnlocked(LockOwnerKey, true);
            }

            bool isGood = endingType == GameEndingType.Good_Restraint;
            if (_endingTitleText != null)
            {
                _endingTitleText.text = isGood ? _goodEndingTitle : _badEndingTitle;
            }

            if (_endingDescriptionText != null)
            {
                _endingDescriptionText.text = isGood ? _goodEndingDescription : _badEndingDescription;
            }

            if (_clueProgressText != null)
            {
                int clampedCount = Mathf.Clamp(collectedClues, 0, _totalCoreClues);
                _clueProgressText.text = string.Format(_clueProgressFormat, clampedCount, _totalCoreClues);
            }

            if (_panelRoot != null)
            {
                _panelRoot.SetActive(true);
            }

            if (_canvasGroup != null)
            {
                _canvasGroup.interactable = true;
                _canvasGroup.blocksRaycasts = true;
            }

            OnEndingShown?.Invoke(endingType);
        }

        /// <summary>
        /// 重置游戏导演状态并重新加载关卡以重玩。
        /// </summary>
        public void ReplayGame()
        {
            IsOpen = false;
            _targetAlpha = 0f;
            Time.timeScale = 1f;
            ReleaseDirectorLocks();

            if (GameDirector.Instance != null)
            {
                GameDirector.Instance.ResetDirectorState();
            }

            string targetScene = string.IsNullOrWhiteSpace(_replaySceneName)
                ? SceneManager.GetActiveScene().name
                : _replaySceneName;

            if (!string.IsNullOrEmpty(targetScene))
            {
                SceneManager.LoadScene(targetScene);
            }
        }

        /// <summary>
        /// 退出游戏进程。
        /// </summary>
        public void QuitGame()
        {
            Application.Quit();
        }

        private void HandleDirectorEndingTriggered(GameEndingType endingType)
        {
            if (!_autoShowOnDirectorEnding || IsOpen)
            {
                return;
            }

            int clues = GameDirector.Instance != null ? GameDirector.Instance.CollectedClueCount : 0;
            ShowEnding(endingType, clues);
        }

        private void TrySubscribeDirector()
        {
            if (_isSubscribedToDirector || GameDirector.Instance == null)
            {
                return;
            }

            GameDirector.Instance.OnEndingTriggered += HandleDirectorEndingTriggered;
            _isSubscribedToDirector = true;
        }

        private void UnsubscribeDirector()
        {
            if (!_isSubscribedToDirector)
            {
                return;
            }

            if (GameDirector.Instance != null)
            {
                GameDirector.Instance.OnEndingTriggered -= HandleDirectorEndingTriggered;
            }
            _isSubscribedToDirector = false;
        }

        private static void ReleaseDirectorLocks()
        {
            if (GameDirector.Instance == null)
            {
                return;
            }

            GameDirector.Instance.ReleaseInputLock(LockOwnerKey);
            GameDirector.Instance.SetCursorUnlocked(LockOwnerKey, false);
        }
    }
}
