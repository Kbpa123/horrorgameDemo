using System.Collections.Generic;
using TMPro;
using UnityEngine;
using HorrorGame.Core;

namespace HorrorGame.UI
{
    /// <summary>
    /// 主角内心独白字幕显示器：
    /// 订阅 GameDirector.OnMonologueRequested，支持淡入淡出、可选消息排队与逐字打字机效果。
    /// </summary>
    public class SubtitlesUI : MonoBehaviour
    {
        private enum SubtitleState
        {
            Idle = 0,
            FadingIn = 1,
            Holding = 2,
            FadingOut = 3
        }

        private readonly struct SubtitleEntry
        {
            public readonly string Text;
            public readonly float Duration;

            public SubtitleEntry(string text, float duration)
            {
                Text = text;
                Duration = duration;
            }
        }

        public static SubtitlesUI Instance { get; private set; }

        [Header("UI References")]
        [SerializeField] private CanvasGroup _canvasGroup = null;
        [SerializeField] private TMP_Text _subtitleText = null;
        [SerializeField] private GameObject _backgroundRoot = null;

        [Header("Display & Typewriter Settings")]
        [SerializeField, Min(0f)] private float _fadeInDuration = 0.25f;
        [SerializeField, Min(0f)] private float _fadeOutDuration = 0.45f;
        [SerializeField] private bool _queueMessages = false;
        [SerializeField] private bool _enableTypewriter = false;
        [SerializeField, Min(1f)] private float _charactersPerSecond = 32f;

        private readonly Queue<SubtitleEntry> _pendingQueue = new Queue<SubtitleEntry>();
        private SubtitleState _state = SubtitleState.Idle;
        private float _stateTimer;
        private float _holdDuration;
        private int _totalCharacters;
        private float _revealedCharsFloat;
        private bool _isSubscribed;

        public bool IsDisplaying => _state != SubtitleState.Idle;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            ClearSubtitle();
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
        }

        private void OnDestroy()
        {
            UnsubscribeDirector();

            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (_state == SubtitleState.Idle)
            {
                return;
            }

            UpdateTypewriter();

            switch (_state)
            {
                case SubtitleState.FadingIn:
                    UpdateFadeIn();
                    break;

                case SubtitleState.Holding:
                    UpdateHold();
                    break;

                case SubtitleState.FadingOut:
                    UpdateFadeOut();
                    break;
            }
        }

        /// <summary>
        /// 主动显示一条字幕文本（时长单位：秒）。
        /// </summary>
        public void ShowSubtitle(string message, float duration = 4f)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            float clampedDuration = Mathf.Max(0.5f, duration);
            if (_queueMessages && _state != SubtitleState.Idle)
            {
                _pendingQueue.Enqueue(new SubtitleEntry(message, clampedDuration));
                return;
            }

            BeginDisplay(message, clampedDuration);
        }

        /// <summary>
        /// 立即清空字幕并重置透明度和队列。
        /// </summary>
        public void ClearSubtitle()
        {
            _pendingQueue.Clear();
            _state = SubtitleState.Idle;
            _stateTimer = 0f;

            if (_subtitleText != null)
            {
                _subtitleText.text = string.Empty;
                _subtitleText.maxVisibleCharacters = int.MaxValue;
            }

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 0f;
            }

            if (_backgroundRoot != null)
            {
                _backgroundRoot.SetActive(false);
            }
        }

        private void BeginDisplay(string message, float duration)
        {
            _holdDuration = duration;
            _stateTimer = 0f;

            // 先激活背景与文本节点，避免 TextMeshPro 在非激活层级下 ForceMeshUpdate 得到 characterCount = 0
            if (_backgroundRoot != null)
            {
                _backgroundRoot.SetActive(true);
            }

            if (_subtitleText != null)
            {
                if (!_subtitleText.gameObject.activeSelf)
                {
                    _subtitleText.gameObject.SetActive(true);
                }

                _subtitleText.text = message;
                if (_enableTypewriter)
                {
                    _subtitleText.ForceMeshUpdate(true);
                    _totalCharacters = _subtitleText.textInfo.characterCount > 0
                        ? _subtitleText.textInfo.characterCount
                        : message.Length;
                    _revealedCharsFloat = 1f;
                    _subtitleText.maxVisibleCharacters = Mathf.Min(_totalCharacters, 1);
                }
                else
                {
                    _subtitleText.maxVisibleCharacters = int.MaxValue;
                }
            }

            if (_fadeInDuration > 0.001f && _canvasGroup != null)
            {
                _canvasGroup.alpha = 0f;
                _state = SubtitleState.FadingIn;
            }
            else
            {
                if (_canvasGroup != null)
                {
                    _canvasGroup.alpha = 1f;
                }
                _state = SubtitleState.Holding;
            }
        }

        private void UpdateTypewriter()
        {
            if (!_enableTypewriter || _subtitleText == null || _subtitleText.maxVisibleCharacters >= _totalCharacters)
            {
                return;
            }

            _revealedCharsFloat += Time.deltaTime * _charactersPerSecond;
            _subtitleText.maxVisibleCharacters = Mathf.Min(_totalCharacters, Mathf.FloorToInt(_revealedCharsFloat));
        }

        private void UpdateFadeIn()
        {
            _stateTimer += Time.deltaTime;
            float t = Mathf.Clamp01(_stateTimer / _fadeInDuration);

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = t;
            }

            if (t >= 1f)
            {
                _stateTimer = 0f;
                _state = SubtitleState.Holding;
            }
        }

        private void UpdateHold()
        {
            _stateTimer += Time.deltaTime;
            if (_stateTimer < _holdDuration)
            {
                return;
            }

            _stateTimer = 0f;
            if (_fadeOutDuration > 0.001f && _canvasGroup != null)
            {
                _state = SubtitleState.FadingOut;
            }
            else
            {
                FinishCurrentSubtitle();
            }
        }

        private void UpdateFadeOut()
        {
            _stateTimer += Time.deltaTime;
            float t = Mathf.Clamp01(_stateTimer / _fadeOutDuration);

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 1f - t;
            }

            if (t >= 1f)
            {
                FinishCurrentSubtitle();
            }
        }

        private void FinishCurrentSubtitle()
        {
            if (_pendingQueue.Count > 0)
            {
                SubtitleEntry next = _pendingQueue.Dequeue();
                BeginDisplay(next.Text, next.Duration);
                return;
            }

            ClearSubtitle();
        }

        private void TrySubscribeDirector()
        {
            if (_isSubscribed || GameDirector.Instance == null)
            {
                return;
            }

            GameDirector.Instance.OnMonologueRequested += ShowSubtitle;
            _isSubscribed = true;
        }

        private void UnsubscribeDirector()
        {
            if (!_isSubscribed)
            {
                return;
            }

            if (GameDirector.Instance != null)
            {
                GameDirector.Instance.OnMonologueRequested -= ShowSubtitle;
            }
            _isSubscribed = false;
        }
    }
}
