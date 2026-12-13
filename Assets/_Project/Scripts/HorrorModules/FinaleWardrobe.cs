using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using HorrorGame.Core;
using HorrorGame.Player;
using HorrorGame.Rendering;
using HorrorGame.UI;

namespace HorrorGame.HorrorModules
{
    /// <summary>
    /// 终局大衣柜博弈机关（实现 IInteractable）：
    /// 终局开启 15f 秒撞门倒计时、渐强撞门音效与镜头震动；
    /// 倒计时内按 E 推倒衣柜砸向房门并切回暖黄滤镜进入坏结局；克制不推倒计时归零后滤镜归零进入真结局。
    /// </summary>
    public class FinaleWardrobe : MonoBehaviour, IInteractable
    {
        [Header("Finale Countdown & Prompt")]
        [SerializeField, Min(1f)] private float _countdownDuration = 15f;
        [SerializeField] private bool _autoStartOnStage07 = true;
        [SerializeField] private string _pushPromptText = "[E] Push Wardrobe Against Door";

        [Header("Wardrobe Physics (Bad Ending Impulse)")]
        [SerializeField] private Rigidbody _wardrobeRigidbody = null;
        [Tooltip("推倒方向参考（沿该 Transform.forward 施加冲量，留空则使用本物体 forward）。")]
        [SerializeField] private Transform _pushDirectionReference = null;
        [SerializeField, Min(0.5f)] private float _pushImpulse = 14f;
        [SerializeField] private Vector3 _toppleTorque = new Vector3(4f, 0f, 0f);

        [Header("Escalating Door Banging Audio")]
        [SerializeField] private AudioSource _doorAudioSource = null;
        [SerializeField] private AudioClip _doorBangClip = null;
        [SerializeField] private AudioClip _wardrobePushClip = null;
        [SerializeField, Min(0.1f)] private float _initialBangInterval = 1.15f;
        [SerializeField, Min(0.08f)] private float _finalBangInterval = 0.28f;
        [SerializeField, Range(0f, 1f)] private float _minBangVolume = 0.35f;
        [SerializeField, Range(0f, 1f)] private float _maxBangVolume = 1.0f;

        [Header("Camera Shake")]
        [Tooltip("建议指向 Main Camera（CameraPivot 子物体），避免与角色控制器 HeadBob 冲突。")]
        [SerializeField] private Transform _cameraShakeTarget = null;
        [SerializeField, Min(0f)] private float _initialShakeAmplitude = 0.008f;
        [SerializeField, Min(0f)] private float _finalShakeAmplitude = 0.045f;
        [SerializeField, Min(1f)] private float _shakeFrequency = 28f;

        [Header("Ending Settlement Coupling")]
        [SerializeField] private SanityVolumeController _sanityVolumeController = null;
        [SerializeField] private EndingPanelUI _endingPanelUI = null;
        [SerializeField, Min(0f)] private float _endingPanelDelay = 1.6f;

        [Header("Events")]
        [SerializeField] private UnityEvent _onFinaleStarted = null;
        [SerializeField] private UnityEvent _onWardrobePushedBadEnding = null;
        [SerializeField] private UnityEvent _onRestraintGoodEnding = null;

        private bool _isSequenceRunning;
        private bool _hasPushedWardrobe;
        private bool _isSubscribedToDirector;
        private float _bangTimer;
        private Vector3 _appliedShakeOffset;
        private Coroutine _endingPanelCoroutine;

        public bool IsSequenceRunning => _isSequenceRunning;

        private void Awake()
        {
            if (_wardrobeRigidbody == null)
            {
                _wardrobeRigidbody = GetComponent<Rigidbody>();
            }

            if (_wardrobeRigidbody != null)
            {
                _wardrobeRigidbody.isKinematic = true;
            }

            if (_cameraShakeTarget == null && Camera.main != null)
            {
                _cameraShakeTarget = Camera.main.transform;
            }
        }

        private void OnEnable()
        {
            TrySubscribeDirector();
        }

        private void Start()
        {
            TrySubscribeDirector();

            if (_autoStartOnStage07 && GameDirector.Instance != null && GameDirector.Instance.CurrentStage == StoryStage.Stage07_Finale)
            {
                BeginFinaleSequence();
            }
        }

        private void OnDisable()
        {
            UnsubscribeDirector();
            ResetCameraShake();

            if (_endingPanelCoroutine != null)
            {
                StopCoroutine(_endingPanelCoroutine);
                _endingPanelCoroutine = null;
            }
        }

        private void Update()
        {
            if (!_isSequenceRunning)
            {
                return;
            }

            GameDirector director = GameDirector.Instance;
            if (director == null || director.IsPaused || !director.IsFinaleCountdownActive)
            {
                return;
            }

            UpdateDoorBanging(director);
        }

        private void LateUpdate()
        {
            ResetCameraShake();

            if (!_isSequenceRunning)
            {
                return;
            }

            GameDirector director = GameDirector.Instance;
            if (director == null || director.IsPaused || !director.IsFinaleCountdownActive || _cameraShakeTarget == null)
            {
                return;
            }

            float progress = GetCountdownProgress(director);
            float amplitude = Mathf.Lerp(_initialShakeAmplitude, _finalShakeAmplitude, progress);

            float t = Time.time * _shakeFrequency;
            float x = (Mathf.PerlinNoise(t, 13.7f) * 2f - 1f) * amplitude;
            float y = (Mathf.PerlinNoise(41.3f, t) * 2f - 1f) * amplitude;

            _appliedShakeOffset = new Vector3(x, y, 0f);
            _cameraShakeTarget.localPosition += _appliedShakeOffset;
        }

        /// <summary>
        /// 返回准星悬停提示；仅在终局 15 秒倒计时进行且尚未推倒时显示。
        /// </summary>
        public string GetPromptText()
        {
            if (_hasPushedWardrobe || GameDirector.Instance == null || !GameDirector.Instance.IsFinaleCountdownActive)
            {
                return null;
            }

            return _pushPromptText;
        }

        /// <summary>
        /// 玩家在 15 秒倒计时内按 E 推倒衣柜：施加前向冲量并立即触发坏结局。
        /// </summary>
        public void OnInteract(PlayerInteraction interactor)
        {
            if (_hasPushedWardrobe || GameDirector.Instance == null || !GameDirector.Instance.IsFinaleCountdownActive)
            {
                return;
            }

            _hasPushedWardrobe = true;
            ApplyWardrobePushPhysics();
            PlayOneShotClip(_wardrobePushClip, 1f);
            GameDirector.Instance.TriggerFinaleWardrobePush();
        }

        /// <summary>
        /// 启动终局 15 秒撞门倒计时、镜头震动与音效演出。
        /// </summary>
        public void BeginFinaleSequence()
        {
            if (GameDirector.Instance == null)
            {
                Debug.LogWarning("[FinaleWardrobe] GameDirector.Instance is null.", this);
                return;
            }

            _hasPushedWardrobe = false;
            if (!GameDirector.Instance.IsFinaleCountdownActive)
            {
                GameDirector.Instance.StartFinaleCountdown(_countdownDuration);
            }

            StartFinaleVisualsAndAudio();
        }

        private void StartFinaleVisualsAndAudio()
        {
            if (_isSequenceRunning)
            {
                return;
            }

            _isSequenceRunning = true;
            _bangTimer = 0f;
            _onFinaleStarted?.Invoke();
        }

        private void UpdateDoorBanging(GameDirector director)
        {
            _bangTimer -= Time.deltaTime;
            if (_bangTimer > 0f)
            {
                return;
            }

            float progress = GetCountdownProgress(director);
            _bangTimer = Mathf.Lerp(_initialBangInterval, _finalBangInterval, progress);

            float volume = Mathf.Lerp(_minBangVolume, _maxBangVolume, progress);
            PlayOneShotClip(_doorBangClip, volume);
        }

        private void ApplyWardrobePushPhysics()
        {
            if (_wardrobeRigidbody == null)
            {
                return;
            }

            Transform dirRef = _pushDirectionReference != null ? _pushDirectionReference : transform;
            Vector3 pushDirection = dirRef.forward.normalized;

            _wardrobeRigidbody.isKinematic = false;
            _wardrobeRigidbody.useGravity = true;
            _wardrobeRigidbody.AddForce(pushDirection * _pushImpulse, ForceMode.Impulse);

            if (_toppleTorque.sqrMagnitude > 0.0001f)
            {
                Vector3 worldTorque = dirRef.TransformDirection(_toppleTorque);
                _wardrobeRigidbody.AddTorque(worldTorque, ForceMode.Impulse);
            }
        }

        private void HandleDirectorStageChanged(StoryStage previousStage, StoryStage newStage)
        {
            if (_autoStartOnStage07 && newStage == StoryStage.Stage07_Finale)
            {
                BeginFinaleSequence();
            }
        }

        private void HandleDirectorEndingTriggered(GameEndingType endingType)
        {
            _isSequenceRunning = false;
            ResetCameraShake();

            SanityVolumeController sanity = ResolveSanityController();
            if (endingType == GameEndingType.Bad_ReturnToWindmill)
            {
                if (sanity != null)
                {
                    sanity.TransitionToPreset(VisualPreset.Prologue_Windmill);
                }
                _onWardrobePushedBadEnding?.Invoke();
            }
            else if (endingType == GameEndingType.Good_Restraint)
            {
                if (sanity != null)
                {
                    sanity.TransitionToPreset(VisualPreset.GoodEnding_ClearLight);
                }
                _onRestraintGoodEnding?.Invoke();
            }

            if (_endingPanelCoroutine != null)
            {
                StopCoroutine(_endingPanelCoroutine);
            }
            _endingPanelCoroutine = StartCoroutine(ShowEndingPanelDelayedRoutine(endingType));
        }

        private IEnumerator ShowEndingPanelDelayedRoutine(GameEndingType endingType)
        {
            if (_endingPanelDelay > 0f)
            {
                yield return new WaitForSeconds(_endingPanelDelay);
            }

            EndingPanelUI panel = ResolveEndingPanelUI();
            if (panel != null)
            {
                int clues = GameDirector.Instance != null ? GameDirector.Instance.CollectedClueCount : 0;
                panel.ShowEnding(endingType, clues);
            }
            else
            {
                Debug.LogWarning("[FinaleWardrobe] EndingPanelUI not found in scene.", this);
            }

            _endingPanelCoroutine = null;
        }

        private float GetCountdownProgress(GameDirector director)
        {
            float total = Mathf.Max(0.01f, director.FinaleCountdownDuration);
            return Mathf.Clamp01(1f - (director.FinaleCountdownRemaining / total));
        }

        private void ResetCameraShake()
        {
            if (_cameraShakeTarget != null && _appliedShakeOffset.sqrMagnitude > 0f)
            {
                _cameraShakeTarget.localPosition -= _appliedShakeOffset;
            }
            _appliedShakeOffset = Vector3.zero;
        }

        private void PlayOneShotClip(AudioClip clip, float volume)
        {
            if (clip == null)
            {
                return;
            }

            if (_doorAudioSource != null)
            {
                _doorAudioSource.PlayOneShot(clip, volume);
            }
            else
            {
                Vector3 pos = _pushDirectionReference != null ? _pushDirectionReference.position : transform.position;
                AudioSource.PlayClipAtPoint(clip, pos, volume);
            }
        }

        private SanityVolumeController ResolveSanityController()
        {
            if (_sanityVolumeController != null)
            {
                return _sanityVolumeController;
            }

            _sanityVolumeController = SanityVolumeController.Instance != null
                ? SanityVolumeController.Instance
                : FindFirstObjectByType<SanityVolumeController>();
            return _sanityVolumeController;
        }

        private EndingPanelUI ResolveEndingPanelUI()
        {
            if (_endingPanelUI != null)
            {
                return _endingPanelUI;
            }

            _endingPanelUI = EndingPanelUI.Instance != null
                ? EndingPanelUI.Instance
                : FindFirstObjectByType<EndingPanelUI>();
            return _endingPanelUI;
        }

        private void TrySubscribeDirector()
        {
            if (_isSubscribedToDirector || GameDirector.Instance == null)
            {
                return;
            }

            GameDirector.Instance.OnStageChanged += HandleDirectorStageChanged;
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
                GameDirector.Instance.OnStageChanged -= HandleDirectorStageChanged;
                GameDirector.Instance.OnEndingTriggered -= HandleDirectorEndingTriggered;
            }
            _isSubscribedToDirector = false;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.55f, 0.12f, 0.9f);
            Gizmos.DrawWireCube(transform.position, new Vector3(1.1f, 2.1f, 0.7f));

            Transform dirRef = _pushDirectionReference != null ? _pushDirectionReference : transform;
            Vector3 start = transform.position + Vector3.up * 1.0f;
            Vector3 end = start + dirRef.forward * 2.2f;
            Gizmos.color = Color.red;
            Gizmos.DrawLine(start, end);
            Gizmos.DrawSphere(end, 0.1f);

#if UNITY_EDITOR
            UnityEditor.Handles.Label(
                transform.position + Vector3.up * 1.4f,
                $"{name}\n[Finale Wardrobe | {_countdownDuration:F0}s]");
#endif
        }
    }
}
