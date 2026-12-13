using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using HorrorGame.Core;
using HorrorGame.Player;

namespace HorrorGame.UI
{
    /// <summary>
    /// 双面线索阅读器 UI（半透明黑底白字面板）：
    /// 支持展示正面第一印象文本与翻面/详情真相文本，期间锁定玩家移动/视角并解锁光标。
    /// </summary>
    public class ClueReaderUI : MonoBehaviour
    {
        private const string LockOwnerKey = "ClueReaderUI";

        public static ClueReaderUI Instance { get; private set; }

        [Header("UI Panel & Text Elements")]
        [SerializeField] private GameObject _panelRoot = null;
        [SerializeField] private CanvasGroup _canvasGroup = null;
        [SerializeField] private TMP_Text _titleText = null;
        [SerializeField] private TMP_Text _bodyText = null;
        [SerializeField] private TMP_Text _sideIndicatorText = null;
        [SerializeField] private TMP_Text _flipButtonLabel = null;
        [SerializeField] private Button _flipButton = null;
        [SerializeField] private Button _closeButton = null;

        [Header("UI Labels (Configurable in Inspector)")]
        [SerializeField] private string _frontSideLabel = "FRONT";
        [SerializeField] private string _backSideLabel = "BACK";
        [SerializeField] private string _flipToBackLabel = "[F] Flip";
        [SerializeField] private string _flipToFrontLabel = "[F] Front";

        [Header("Cognitive Clarity & Archive UI")]
        [SerializeField] private TMP_Text _clarityText = null;
        [SerializeField] private GameObject _archivePanelRoot = null;
        [SerializeField] private TMP_Text _archiveHeaderText = null;
        [SerializeField] private Transform _clueListContainer = null;
        [SerializeField] private Button _clueListItemTemplate = null;
        [SerializeField] private Color _selectedListItemColor = new Color(0.24f, 0.34f, 0.42f, 1f);
        [SerializeField] private Color _normalListItemColor = new Color(0.11f, 0.13f, 0.16f, 0.92f);
        [SerializeField] private string _clarityFormat = "[Clarity: {0}%]";
        [SerializeField] private string _archiveHeaderFormat = "CLUES ({0})";
        [SerializeField] private string _emptyArchiveTitle = "NO CLUES";
        [SerializeField] private string _emptyArchiveBody = "No clues collected yet.";
        [SerializeField] private bool _enableDynamicGlitchDecoding = true;
        [SerializeField] private string[] _extraPreservedKeywords = null;

        [Header("Archive Toggle Key")]
        [SerializeField] private bool _allowTabArchiveToggle = true;
        [SerializeField] private Key _archiveToggleKey = Key.Tab;

        [Header("Input & Animation")]
        [SerializeField] private Key _flipKey = Key.F;
        [SerializeField] private Key _closeKey = Key.Escape;
        [SerializeField] private bool _allowInteractKeyToClose = true;
        [SerializeField] private Key _interactCloseKey = Key.E;
        [SerializeField, Min(1f)] private float _fadeSpeed = 12f;

        [Header("Optional Coupling")]
        [SerializeField] private PhoneMonitorController _phoneMonitor = null;

        private readonly HashSet<string> _triggeredMonologueIds = new HashSet<string>();
        private readonly List<Button> _spawnedListItems = new List<Button>();
        private readonly List<ClueDataSO> _displayedClues = new List<ClueDataSO>();
        private ClueDataSO _lastViewedClue;
        private int _openedFrame = -1;
        private float _targetAlpha;
        private bool _isSubscribedToDirector;

        public bool IsOpen { get; private set; }
        public bool IsShowingBack { get; private set; }
        public ClueDataSO CurrentClue { get; private set; }

        /// <summary>打开线索面板事件：(clueData)</summary>
        public event Action<ClueDataSO> OnClueOpened;

        /// <summary>翻面切换事件：(isShowingBack)</summary>
        public event Action<bool> OnSideFlipped;

        /// <summary>关闭线索面板事件：(clueData)</summary>
        public event Action<ClueDataSO> OnClueClosed;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (_phoneMonitor == null)
            {
                _phoneMonitor = FindFirstObjectByType<PhoneMonitorController>();
            }

            if (_flipButton != null)
            {
                _flipButton.onClick.AddListener(ToggleFlipSide);
            }

            if (_closeButton != null)
            {
                _closeButton.onClick.AddListener(CloseClue);
            }

            if (_clueListItemTemplate != null)
            {
                _clueListItemTemplate.gameObject.SetActive(false);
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
            UnsubscribeDirector();

            if (_flipButton != null)
            {
                _flipButton.onClick.RemoveListener(ToggleFlipSide);
            }

            if (_closeButton != null)
            {
                _closeButton.onClick.RemoveListener(CloseClue);
            }

            ClearSpawnedListItems();
            ReleaseDirectorLocks();

            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            UpdateFade();

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (!IsOpen)
            {
                if (_allowTabArchiveToggle
                    && _archiveToggleKey != Key.None
                    && keyboard[_archiveToggleKey].wasPressedThisFrame
                    && CanOpenArchive())
                {
                    OpenArchive();
                }
                return;
            }

            if (Time.frameCount == _openedFrame)
            {
                return;
            }

            if (_allowTabArchiveToggle && _archiveToggleKey != Key.None && keyboard[_archiveToggleKey].wasPressedThisFrame)
            {
                CloseClue();
                return;
            }

            if (_displayedClues.Count > 1)
            {
                if (keyboard.upArrowKey.wasPressedThisFrame)
                {
                    StepSelectedClue(-1);
                    return;
                }

                if (keyboard.downArrowKey.wasPressedThisFrame)
                {
                    StepSelectedClue(1);
                    return;
                }
            }

            if (_flipKey != Key.None && keyboard[_flipKey].wasPressedThisFrame)
            {
                ToggleFlipSide();
                return;
            }

            bool closePressed = (_closeKey != Key.None && keyboard[_closeKey].wasPressedThisFrame)
                || (_allowInteractKeyToClose && _interactCloseKey != Key.None && keyboard[_interactCloseKey].wasPressedThisFrame);

            if (closePressed)
            {
                CloseClue();
            }
        }

        /// <summary>
        /// 打开指定线索数据并默认显示正面文本，同时锁定玩家输入。
        /// </summary>
        public void OpenClue(ClueDataSO clueData)
        {
            if (clueData == null)
            {
                return;
            }

            if (GameDirector.Instance != null)
            {
                GameDirector.Instance.RegisterClueCollected(clueData);
            }

            OpenArchive(clueData);
        }

        /// <summary>
        /// 按 Tab 随时打开已收集线索列表重读旧纸条，并按当前最新 ReadingClarity 动态解码文本。
        /// </summary>
        public void OpenArchive(ClueDataSO preferredClue = null)
        {
            ClueDataSO selected = ResolveInitialArchiveSelection(preferredClue);
            CurrentClue = selected;
            if (selected != null)
            {
                _lastViewedClue = selected;
            }

            IsShowingBack = false;
            IsOpen = true;
            _openedFrame = Time.frameCount;
            _targetAlpha = 1f;

            if (_phoneMonitor != null && _phoneMonitor.IsPhoneRaised)
            {
                _phoneMonitor.ForceLowerPhone();
            }

            if (GameDirector.Instance != null)
            {
                GameDirector.Instance.AcquireInputLock(LockOwnerKey, PlayerInputLock.All);
                GameDirector.Instance.SetCursorUnlocked(LockOwnerKey, true);
            }

            if (_panelRoot != null)
            {
                _panelRoot.SetActive(true);
            }

            if (_archivePanelRoot != null)
            {
                _archivePanelRoot.SetActive(true);
            }

            if (_canvasGroup != null)
            {
                _canvasGroup.interactable = true;
                _canvasGroup.blocksRaycasts = true;
            }

            RebuildArchiveList();
            RefreshDisplayedTexts();
            if (CurrentClue != null)
            {
                OnClueOpened?.Invoke(CurrentClue);
            }
        }

        /// <summary>
        /// 在左侧已收集线索列表中切换选中条目并重渲染解码文本。
        /// </summary>
        public void SelectClue(ClueDataSO clueData)
        {
            if (clueData == null)
            {
                return;
            }

            CurrentClue = clueData;
            _lastViewedClue = clueData;
            IsShowingBack = false;
            UpdateArchiveListSelectionVisuals();
            RefreshDisplayedTexts();
        }

        /// <summary>
        /// 在正面恐怖印象文本与背面详情真相文本之间切换。
        /// </summary>
        public void ToggleFlipSide()
        {
            if (!IsOpen || CurrentClue == null || !CurrentClue.HasBackTruthText)
            {
                return;
            }

            IsShowingBack = !IsShowingBack;
            RefreshDisplayedTexts();
            OnSideFlipped?.Invoke(IsShowingBack);
        }

        /// <summary>
        /// 关闭线索阅读器、恢复玩家控制，并在首次阅读后触发配置的独白台词。
        /// </summary>
        public void CloseClue()
        {
            if (!IsOpen)
            {
                return;
            }

            ClueDataSO closedClue = CurrentClue;
            IsOpen = false;
            _targetAlpha = 0f;

            if (_canvasGroup != null)
            {
                _canvasGroup.interactable = false;
                _canvasGroup.blocksRaycasts = false;
                if (_fadeSpeed <= 0f)
                {
                    _canvasGroup.alpha = 0f;
                }
            }
            else if (_panelRoot != null)
            {
                _panelRoot.SetActive(false);
            }

            ReleaseDirectorLocks();

            if (closedClue != null
                && !string.IsNullOrWhiteSpace(closedClue.OnReadMonologue)
                && _triggeredMonologueIds.Add(closedClue.ClueId)
                && GameDirector.Instance != null)
            {
                GameDirector.Instance.RequestMonologue(closedClue.OnReadMonologue, closedClue.OnReadMonologueDuration);
            }

            OnClueClosed?.Invoke(closedClue);
        }

        private void RefreshDisplayedTexts()
        {
            float clarity = GameDirector.Instance != null
                ? GameDirector.Instance.ReadingClarity
                : GameDirector.MaxReadingClarity;
            int clarityPercent = Mathf.RoundToInt(Mathf.Clamp01(clarity) * 100f);
            string clarityBanner = string.Format(_clarityFormat, clarityPercent);

            if (_clarityText != null)
            {
                _clarityText.text = clarityBanner;
            }

            if (CurrentClue == null)
            {
                if (_titleText != null)
                {
                    _titleText.text = _emptyArchiveTitle;
                }

                if (_bodyText != null)
                {
                    _bodyText.text = _emptyArchiveBody;
                }

                if (_sideIndicatorText != null)
                {
                    _sideIndicatorText.text = _clarityText == null ? clarityBanner : string.Empty;
                }

                if (_flipButton != null)
                {
                    _flipButton.gameObject.SetActive(false);
                }

                return;
            }

            if (_titleText != null)
            {
                _titleText.text = CurrentClue.ClueTitle;
            }

            if (_bodyText != null)
            {
                string rawBody = IsShowingBack && CurrentClue.HasBackTruthText
                    ? CurrentClue.BackTruthText
                    : CurrentClue.SurfaceHorrorText;

                if (_enableDynamicGlitchDecoding)
                {
                    string sideKey = IsShowingBack ? "back" : "front";
                    int seed = CurrentClue.GlitchSeed != 0
                        ? TextGlitchDecoder.ComputeStableSeed($"{CurrentClue.GlitchSeed}:{sideKey}")
                        : TextGlitchDecoder.ComputeStableSeed($"{CurrentClue.ClueId}:{sideKey}");
                    _bodyText.text = TextGlitchDecoder.Decode(rawBody, clarity, seed, _extraPreservedKeywords);
                }
                else
                {
                    _bodyText.text = rawBody;
                }
            }

            if (_sideIndicatorText != null)
            {
                string sideLabel = IsShowingBack ? _backSideLabel : _frontSideLabel;
                _sideIndicatorText.text = _clarityText == null ? $"{sideLabel}   {clarityBanner}" : sideLabel;
            }

            bool canFlip = CurrentClue.HasBackTruthText;
            if (_flipButton != null)
            {
                _flipButton.gameObject.SetActive(canFlip);
            }

            if (_flipButtonLabel != null)
            {
                _flipButtonLabel.text = IsShowingBack ? _flipToFrontLabel : _flipToBackLabel;
            }
        }

        private bool CanOpenArchive()
        {
            if (!_allowTabArchiveToggle || IsOpen)
            {
                return false;
            }

            if (GameDirector.Instance != null)
            {
                if (GameDirector.Instance.IsPaused
                    || GameDirector.Instance.IsInputLocked(PlayerInputLock.Interact)
                    || GameDirector.Instance.ResolvedEnding != GameEndingType.None)
                {
                    return false;
                }
            }

            if (_phoneMonitor != null && _phoneMonitor.IsPhoneRaised)
            {
                return false;
            }

            return true;
        }

        private ClueDataSO ResolveInitialArchiveSelection(ClueDataSO preferredClue)
        {
            if (preferredClue != null)
            {
                return preferredClue;
            }

            if (GameDirector.Instance == null || GameDirector.Instance.CollectedClues.Count == 0)
            {
                return null;
            }

            IReadOnlyList<ClueDataSO> collected = GameDirector.Instance.CollectedClues;
            if (_lastViewedClue != null)
            {
                for (int i = 0; i < collected.Count; i++)
                {
                    if (collected[i] != null && string.Equals(collected[i].ClueId, _lastViewedClue.ClueId, StringComparison.Ordinal))
                    {
                        return collected[i];
                    }
                }
            }

            return collected[collected.Count - 1];
        }

        private void RebuildArchiveList()
        {
            ClearSpawnedListItems();

            IReadOnlyList<ClueDataSO> collected = GameDirector.Instance != null
                ? GameDirector.Instance.CollectedClues
                : null;

            int count = collected != null ? collected.Count : 0;
            if (_archiveHeaderText != null)
            {
                _archiveHeaderText.text = string.Format(_archiveHeaderFormat, count);
            }

            if (_clueListContainer == null || _clueListItemTemplate == null || collected == null)
            {
                return;
            }

            for (int i = 0; i < collected.Count; i++)
            {
                ClueDataSO clue = collected[i];
                if (clue == null)
                {
                    continue;
                }

                Button itemBtn = Instantiate(_clueListItemTemplate, _clueListContainer);
                itemBtn.gameObject.name = $"ClueEntry_{clue.ClueId}";
                itemBtn.gameObject.SetActive(true);

                TMP_Text label = itemBtn.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    label.text = clue.ClueTitle;
                }

                ClueDataSO capturedClue = clue;
                itemBtn.onClick.AddListener(() => SelectClue(capturedClue));

                _spawnedListItems.Add(itemBtn);
                _displayedClues.Add(clue);
            }

            UpdateArchiveListSelectionVisuals();
        }

        private void UpdateArchiveListSelectionVisuals()
        {
            for (int i = 0; i < _spawnedListItems.Count; i++)
            {
                Button btn = _spawnedListItems[i];
                if (btn == null)
                {
                    continue;
                }

                bool selected = i < _displayedClues.Count && ReferenceEquals(_displayedClues[i], CurrentClue);
                if (btn.targetGraphic is Image bgImage)
                {
                    bgImage.color = selected ? _selectedListItemColor : _normalListItemColor;
                }
            }
        }

        private void StepSelectedClue(int direction)
        {
            if (_displayedClues.Count == 0)
            {
                return;
            }

            int currentIndex = _displayedClues.IndexOf(CurrentClue);
            if (currentIndex < 0)
            {
                SelectClue(_displayedClues[0]);
                return;
            }

            int nextIndex = (currentIndex + direction + _displayedClues.Count) % _displayedClues.Count;
            SelectClue(_displayedClues[nextIndex]);
        }

        private void ClearSpawnedListItems()
        {
            for (int i = 0; i < _spawnedListItems.Count; i++)
            {
                if (_spawnedListItems[i] != null)
                {
                    _spawnedListItems[i].onClick.RemoveAllListeners();
                    Destroy(_spawnedListItems[i].gameObject);
                }
            }

            _spawnedListItems.Clear();
            _displayedClues.Clear();
        }

        private void TrySubscribeDirector()
        {
            if (_isSubscribedToDirector || GameDirector.Instance == null)
            {
                return;
            }

            GameDirector.Instance.OnReadingClarityChanged += HandleReadingClarityChanged;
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
                GameDirector.Instance.OnReadingClarityChanged -= HandleReadingClarityChanged;
            }

            _isSubscribedToDirector = false;
        }

        private void HandleReadingClarityChanged(float newClarity)
        {
            if (IsOpen)
            {
                RefreshDisplayedTexts();
            }
        }

        private void UpdateFade()
        {
            if (_canvasGroup == null)
            {
                return;
            }

            if (!Mathf.Approximately(_canvasGroup.alpha, _targetAlpha))
            {
                _canvasGroup.alpha = Mathf.MoveTowards(
                    _canvasGroup.alpha,
                    _targetAlpha,
                    Time.unscaledDeltaTime * _fadeSpeed);
            }

            if (!IsOpen && _canvasGroup.alpha <= 0.001f && _panelRoot != null && _panelRoot.activeSelf)
            {
                _panelRoot.SetActive(false);
            }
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
