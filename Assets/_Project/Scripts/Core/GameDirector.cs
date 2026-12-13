using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace HorrorGame.Core
{
    /// <summary>
    /// 严格线性流程阶段枚举（覆盖序幕风车镇、黑暗之家 1~7 阶段与双结局）。
    /// </summary>
    public enum StoryStage
    {
        None = -1,
        Prologue_Windmill = 0,
        Stage01_WakeUp = 1,
        Stage02_MonitorSpotDiff = 2,
        Stage03_DoorCrackShadow = 3,
        Stage04_ClosetHide = 4,
        Stage05_FakeJumpscareAndStatue = 5,
        Stage06_PTLoopCorridor = 6,
        Stage07_Finale = 7,
        Ending_Bad_Windmill = 10,
        Ending_Good_Light = 11
    }

    /// <summary>
    /// 终局分支结局类型。
    /// </summary>
    public enum GameEndingType
    {
        None = 0,
        Bad_ReturnToWindmill = 1,
        Good_Restraint = 2
    }

    /// <summary>
    /// 玩家输入锁掩码，供演出、躲衣柜、阅读线索与暂停系统独立叠加锁定。
    /// </summary>
    [Flags]
    public enum PlayerInputLock
    {
        None = 0,
        Movement = 1 << 0,
        Look = 1 << 1,
        Interact = 1 << 2,
        Phone = 1 << 3,
        All = Movement | Look | Interact | Phone
    }

    /// <summary>
    /// Inspector 可配置的阶段进入/退出 UnityEvent 绑定。
    /// </summary>
    [Serializable]
    public class StageEventBinding
    {
        public StoryStage stage = StoryStage.None;
        public UnityEvent onEnter;
        public UnityEvent onExit;
    }

    /// <summary>
    /// 全局线性导演单例：维护 StoryStage 状态机、Token 化输入/光标锁、线索收集记录、独白事件总线与终局 15 秒倒计时。
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameDirector : MonoBehaviour
    {
        private const string PauseOwnerKey = "Pause";
        public const float MinReadingClarity = 0.15f;
        public const float MaxReadingClarity = 1.0f;

        private static readonly StoryStage[] LinearStageOrder =
        {
            StoryStage.Prologue_Windmill,
            StoryStage.Stage01_WakeUp,
            StoryStage.Stage02_MonitorSpotDiff,
            StoryStage.Stage03_DoorCrackShadow,
            StoryStage.Stage04_ClosetHide,
            StoryStage.Stage05_FakeJumpscareAndStatue,
            StoryStage.Stage06_PTLoopCorridor,
            StoryStage.Stage07_Finale
        };

        public static GameDirector Instance { get; private set; }

        [Header("Lifecycle & Stage Flow")]
        [SerializeField] private bool _persistAcrossScenes = true;
        [SerializeField] private StoryStage _initialStage = StoryStage.Prologue_Windmill;
        [SerializeField] private bool _autoStartInitialStage = true;
        [SerializeField] private List<StageEventBinding> _stageBindings = new List<StageEventBinding>();

        [Header("Finale Settings")]
        [SerializeField, Min(1f)] private float _finaleCountdownDuration = 15f;

        [Header("Cognitive Clarity (Dyslexia Decoding)")]
        [SerializeField, Range(0.15f, 1.0f)] private float _initialReadingClarity = 0.20f;
        [SerializeField, Range(0.01f, 0.30f)] private float _clarityGainPerStage = 0.06f;
        [SerializeField, Range(0.01f, 0.30f)] private float _clarityGainPerClue = 0.08f;

        [Header("Diagnostics & Editor Debug")]
        [SerializeField] private bool _enableDebugLogs = true;
#pragma warning disable 0414
        [Tooltip("仅在 Unity Editor 中生效：按主键盘数字键 0（序幕）或 1~7 快速跳转对应 StoryStage。")]
        [SerializeField] private bool _enableEditorDebugHotkeys = true;
        [Tooltip("仅在 Unity Editor 中生效：按 [-]/[[] 或 [=]/[]] 键快速增减 ReadingClarity 的步进值。")]
        [SerializeField, Range(0.01f, 0.25f)] private float _debugClarityStep = 0.10f;
#pragma warning restore 0414

        [Header("Player Caught Reset System (v4)")]
        [Tooltip("被抓惊恐过载后玩家在二楼客卧床上苏醒的重生锚点。")]
        [SerializeField] private Transform _bedroomRespawnAnchor = null;
        [Tooltip("可选：手动指定玩家根节点；留空时自动按 Player 标签查找。")]
        [SerializeField] private Transform _playerTransformOverride = null;
        [SerializeField, Min(1f)] private float _caughtBlackoutDuration = 3.0f;
        [SerializeField, Range(0f, 0.20f)] private float _caughtClarityBonus = 0.05f;
        [Tooltip("可选：苏醒时在床头柜刷出的真实白开水杯（主相机可见）。")]
        [SerializeField] private GameObject _respawnWaterCupRealObject = null;
        [Tooltip("可选：苏醒时在玩具手机视角中渲染的沸腾黑泥物体（置于 HallucinationOnly 层）。")]
        [SerializeField] private GameObject _respawnWaterCupHallucinationObject = null;
        [SerializeField] private AudioSource _caughtAudioSource = null;
        [SerializeField] private AudioClip _tinnitusAndHeartbeatClip = null;
        [SerializeField] private AudioClip _distortedWhisperClip = null;
        [SerializeField] private AudioClip _footstepsAndDoorLockClip = null;
        [SerializeField] private bool _useProceduralCaughtAudioFallback = true;
        [TextArea(2, 4)]
        [SerializeField] private string _wakeUpAfterCaughtMonologue = string.Empty;
        [SerializeField] private UnityEvent _onPlayerCaughtStarted = null;
        [SerializeField] private UnityEvent _onPlayerRespawnedInBedroom = null;

        private readonly Dictionary<string, PlayerInputLock> _inputLocksByOwner = new Dictionary<string, PlayerInputLock>();
        private readonly HashSet<string> _cursorUnlockOwners = new HashSet<string>();
        private readonly HashSet<string> _collectedClueIds = new HashSet<string>();
        private readonly List<ClueDataSO> _collectedClues = new List<ClueDataSO>();
        private int _highestReachedStageIndex = -1;
        private Coroutine _caughtCoroutine;
        private AudioClip _procTinnitusClip;
        private AudioClip _procWhisperClip;
        private AudioClip _procLockClip;

        public StoryStage CurrentStage { get; private set; } = StoryStage.None;
        public GameEndingType ResolvedEnding { get; private set; } = GameEndingType.None;
        public bool IsFinaleCountdownActive { get; private set; }
        public float FinaleCountdownRemaining { get; private set; }
        public float FinaleCountdownDuration => _finaleCountdownDuration;
        public bool IsPaused { get; private set; }
        public PlayerInputLock ActiveInputLocks { get; private set; } = PlayerInputLock.None;
        public bool IsCursorUnlocked => _cursorUnlockOwners.Count > 0;
        public int CollectedClueCount => _collectedClueIds.Count;
        public IReadOnlyCollection<string> CollectedClueIds => _collectedClueIds;
        public IReadOnlyList<ClueDataSO> CollectedClues => _collectedClues;
        public float ReadingClarity { get; private set; } = 0.20f;
        public int ReadingClarityPercent => Mathf.RoundToInt(Mathf.Clamp(ReadingClarity, MinReadingClarity, MaxReadingClarity) * 100f);
        public bool IsPlayerCaughtSequenceRunning { get; private set; }
        public float CaughtBlackoutAlpha { get; private set; }
        public float CaughtStaticNoiseAlpha { get; private set; }

        /// <summary>阶段变化事件：(previousStage, newStage)</summary>
        public event Action<StoryStage, StoryStage> OnStageChanged;

        /// <summary>输入锁变化事件：(activeLocks)</summary>
        public event Action<PlayerInputLock> OnInputLocksChanged;

        /// <summary>核心线索收集事件：(clueId, totalCollectedCount)</summary>
        public event Action<string, int> OnClueCollected;

        /// <summary>主角阅读障碍认知清晰度变化事件：(clarity 0.15~1.0)</summary>
        public event Action<float> OnReadingClarityChanged;

        /// <summary>主角被家庭成员撞见进入 3 秒感官过载昏厥事件</summary>
        public event Action OnPlayerCaughtStarted;

        /// <summary>感官过载噪点强度变化事件：(intensity 0~1)</summary>
        public event Action<float> OnSensoryOverloadChanged;

        /// <summary>主角在二楼客卧床上重新苏醒事件</summary>
        public event Action OnPlayerRespawned;

        /// <summary>内心独白广播事件：(message, displayDuration)</summary>
        public event Action<string, float> OnMonologueRequested;

        /// <summary>终局倒计时帧更新事件：(remainingSeconds, normalizedRemaining 0..1)</summary>
        public event Action<float, float> OnFinaleCountdownTick;

        /// <summary>终局触发事件：(endingType)</summary>
        public event Action<GameEndingType> OnEndingTriggered;

        /// <summary>全局暂停状态变化事件：(isPaused)</summary>
        public event Action<bool> OnPauseChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            ReadingClarity = Mathf.Clamp(_initialReadingClarity, MinReadingClarity, MaxReadingClarity);
            _highestReachedStageIndex = -1;

            if (_persistAcrossScenes)
            {
                DontDestroyOnLoad(gameObject);
            }
        }

        private void Start()
        {
            if (_autoStartInitialStage && CurrentStage == StoryStage.None && _initialStage != StoryStage.None)
            {
                TransitionToStage(_initialStage, true);
            }
        }

        private void Update()
        {
#if UNITY_EDITOR
            if (_enableEditorDebugHotkeys)
            {
                PollEditorDebugHotkeys();
            }
#endif

            if (!IsFinaleCountdownActive || IsPaused)
            {
                return;
            }

            FinaleCountdownRemaining = Mathf.Max(0f, FinaleCountdownRemaining - Time.deltaTime);
            float normalized = _finaleCountdownDuration > 0f
                ? Mathf.Clamp01(FinaleCountdownRemaining / _finaleCountdownDuration)
                : 0f;

            OnFinaleCountdownTick?.Invoke(FinaleCountdownRemaining, normalized);

            if (FinaleCountdownRemaining <= 0f)
            {
                ResolveEnding(GameEndingType.Good_Restraint);
            }
        }

        private void OnDestroy()
        {
            if (_caughtCoroutine != null)
            {
                StopCoroutine(_caughtCoroutine);
                _caughtCoroutine = null;
            }

            if (_procTinnitusClip != null) Destroy(_procTinnitusClip);
            if (_procWhisperClip != null) Destroy(_procWhisperClip);
            if (_procLockClip != null) Destroy(_procLockClip);

            if (Instance == this)
            {
                Time.timeScale = 1f;
                Instance = null;
            }
        }

        /// <summary>
        /// 切换到指定剧情阶段并触发对应进入/退出事件。
        /// </summary>
        public void TransitionToStage(StoryStage nextStage, bool force = false)
        {
            if (nextStage == CurrentStage && !force)
            {
                return;
            }

            StoryStage previousStage = CurrentStage;
            if (previousStage != StoryStage.None)
            {
                InvokeStageBindings(previousStage, isEntering: false);
            }

            CurrentStage = nextStage;
            UpdateReadingClarityForStage(nextStage);

            if (_enableDebugLogs)
            {
                Debug.Log($"[GameDirector] StoryStage transitioned: {previousStage} -> {nextStage}", this);
            }

            if (nextStage != StoryStage.None)
            {
                InvokeStageBindings(nextStage, isEntering: true);
            }

            OnStageChanged?.Invoke(previousStage, nextStage);
        }

        /// <summary>
        /// 按线性主线顺序推进到下一阶段（不包含分支结局）。
        /// </summary>
        public void AdvanceToNextStage()
        {
            if (CurrentStage == StoryStage.None)
            {
                TransitionToStage(LinearStageOrder[0]);
                return;
            }

            int currentIndex = Array.IndexOf(LinearStageOrder, CurrentStage);
            if (currentIndex < 0)
            {
                if (_enableDebugLogs)
                {
                    Debug.LogWarning($"[GameDirector] Cannot auto-advance from stage {CurrentStage}.", this);
                }
                return;
            }

            if (currentIndex + 1 < LinearStageOrder.Length)
            {
                TransitionToStage(LinearStageOrder[currentIndex + 1]);
            }
            else if (CurrentStage == StoryStage.Stage07_Finale && !IsFinaleCountdownActive)
            {
                StartFinaleCountdown();
            }
        }

        /// <summary>
        /// 供调试工具或快捷键直接跳转到指定阶段，必要时同步清理倒计时状态。
        /// </summary>
        public void DebugJumpToStage(StoryStage targetStage)
        {
            if (targetStage != StoryStage.Stage07_Finale)
            {
                CancelFinaleCountdown();
            }

            ResolvedEnding = GameEndingType.None;
            TransitionToStage(targetStage, force: true);
        }

        /// <summary>
        /// 以唯一所有者 Key 申请输入锁定，避免多系统互相覆盖解锁状态。
        /// </summary>
        public void AcquireInputLock(string ownerKey, PlayerInputLock lockMask)
        {
            if (string.IsNullOrWhiteSpace(ownerKey))
            {
                return;
            }

            if (lockMask == PlayerInputLock.None)
            {
                ReleaseInputLock(ownerKey);
                return;
            }

            _inputLocksByOwner[ownerKey] = lockMask;
            RecomputeInputLocks();
        }

        /// <summary>
        /// 释放指定所有者 Key 持有的输入锁定。
        /// </summary>
        public void ReleaseInputLock(string ownerKey)
        {
            if (string.IsNullOrWhiteSpace(ownerKey))
            {
                return;
            }

            if (_inputLocksByOwner.Remove(ownerKey))
            {
                RecomputeInputLocks();
            }
        }

        /// <summary>
        /// 清空所有来源的输入锁。
        /// </summary>
        public void ClearAllInputLocks()
        {
            if (_inputLocksByOwner.Count == 0 && ActiveInputLocks == PlayerInputLock.None)
            {
                return;
            }

            _inputLocksByOwner.Clear();
            RecomputeInputLocks();
        }

        /// <summary>
        /// 检查某一类玩家输入当前是否被锁定。
        /// </summary>
        public bool IsInputLocked(PlayerInputLock flag)
        {
            return (ActiveInputLocks & flag) != PlayerInputLock.None;
        }

        /// <summary>
        /// 按所有者 Key 请求解锁或恢复锁定鼠标光标（任意所有者持有时保持解锁）。
        /// </summary>
        public void SetCursorUnlocked(string ownerKey, bool unlocked)
        {
            if (string.IsNullOrWhiteSpace(ownerKey))
            {
                return;
            }

            if (unlocked)
            {
                _cursorUnlockOwners.Add(ownerKey);
            }
            else
            {
                _cursorUnlockOwners.Remove(ownerKey);
            }

            ApplyCursorState();
        }

        /// <summary>
        /// 记录一条已收集的核心线索 ID，重复收集返回 false。
        /// </summary>
        public bool RegisterClueCollected(string clueId)
        {
            if (string.IsNullOrWhiteSpace(clueId))
            {
                return false;
            }

            if (!_collectedClueIds.Add(clueId))
            {
                return false;
            }

            if (_enableDebugLogs)
            {
                Debug.Log($"[GameDirector] Clue collected: '{clueId}' (Total: {_collectedClueIds.Count})", this);
            }

            AddReadingClarity(_clarityGainPerClue);
            OnClueCollected?.Invoke(clueId, _collectedClueIds.Count);
            return true;
        }

        /// <summary>
        /// 注册收集一条 ClueDataSO 线索资产，存入已收集清单供按 Tab 重读并按配置提升认知清晰度。
        /// </summary>
        public bool RegisterClueCollected(ClueDataSO clueData)
        {
            if (clueData == null)
            {
                return false;
            }

            bool addedToList = false;
            string targetId = clueData.ClueId;
            bool existsInList = false;
            for (int i = 0; i < _collectedClues.Count; i++)
            {
                ClueDataSO item = _collectedClues[i];
                if (item != null && string.Equals(item.ClueId, targetId, StringComparison.Ordinal))
                {
                    existsInList = true;
                    break;
                }
            }

            if (!existsInList)
            {
                _collectedClues.Add(clueData);
                addedToList = true;
            }

            if (clueData.CountsAsCoreClue)
            {
                return RegisterClueCollected(targetId);
            }

            if (addedToList)
            {
                AddReadingClarity(_clarityGainPerClue);
                return true;
            }

            return false;
        }

        /// <summary>
        /// 设置主角当前阅读障碍认知清晰度（限制在 0.15 ~ 1.0）。
        /// </summary>
        public void SetReadingClarity(float value)
        {
            float clamped = Mathf.Clamp(value, MinReadingClarity, MaxReadingClarity);
            if (Mathf.Approximately(clamped, ReadingClarity))
            {
                return;
            }

            ReadingClarity = clamped;

            if (_enableDebugLogs)
            {
                Debug.Log($"[GameDirector] ReadingClarity updated: {ReadingClarityPercent}% ({ReadingClarity:F2})", this);
            }

            OnReadingClarityChanged?.Invoke(ReadingClarity);
        }

        /// <summary>
        /// 增加主角阅读障碍认知清晰度增量。
        /// </summary>
        public void AddReadingClarity(float delta)
        {
            if (Mathf.Approximately(delta, 0f))
            {
                return;
            }

            SetReadingClarity(ReadingClarity + delta);
        }

        /// <summary>
        /// 触发无血腥、零剧透的 3 秒惊恐感官过载昏厥与二楼卧室床边苏醒重置。
        /// </summary>
        public void TriggerPlayerCaught()
        {
            if (IsPlayerCaughtSequenceRunning || ResolvedEnding != GameEndingType.None)
            {
                return;
            }

            if (_caughtCoroutine != null)
            {
                StopCoroutine(_caughtCoroutine);
            }

            _caughtCoroutine = StartCoroutine(OnPlayerCaught());
        }

        /// <summary>
        /// 被抓重置协程：噪点拉满黑屏 3s -> 耳鸣心跳/倒放失真低语/关门落锁 -> 传送回客卧重生（保留道具与线索）-> 清晰度 +5%。
        /// </summary>
        public IEnumerator OnPlayerCaught()
        {
            const string caughtLockKey = "PlayerCaught";

            IsPlayerCaughtSequenceRunning = true;
            AcquireInputLock(caughtLockKey, PlayerInputLock.All);
            OnPlayerCaughtStarted?.Invoke();
            _onPlayerCaughtStarted?.Invoke();
            OnSensoryOverloadChanged?.Invoke(1f);

            EnsureCaughtAudioReady();

            float totalBlackout = Mathf.Max(1.2f, _caughtBlackoutDuration);
            float surgeDuration = Mathf.Min(0.45f, totalBlackout * 0.18f);
            float lockPhaseDuration = Mathf.Min(0.90f, totalBlackout * 0.30f);
            float whisperDuration = Mathf.Max(0.25f, totalBlackout - surgeDuration - lockPhaseDuration);

            // 1. 感官过载：噪点瞬间拉满并收缩至纯黑，同时播放高频耳鸣与急促心跳
            AudioClip tinnitus = _tinnitusAndHeartbeatClip != null ? _tinnitusAndHeartbeatClip : _procTinnitusClip;
            PlayCaughtClip(tinnitus, 0.9f);

            float elapsed = 0f;
            while (elapsed < surgeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / surgeDuration);
                CaughtStaticNoiseAlpha = Mathf.Clamp01(t * 2.2f);
                CaughtBlackoutAlpha = Mathf.Clamp01(t);
                yield return null;
            }

            CaughtStaticNoiseAlpha = 1f;
            CaughtBlackoutAlpha = 1f;

            // 2. 纯黑屏阶段 A：播放倒放/降调失真含糊低语（零剧透）
            AudioClip whisper = _distortedWhisperClip != null ? _distortedWhisperClip : _procWhisperClip;
            PlayCaughtClip(whisper, 0.85f);
            yield return new WaitForSecondsRealtime(whisperDuration);

            // 3. 纯黑屏阶段 B：播放沉重脚步、木门合上与落锁 Click；黑屏中瞬移至二楼客卧并提升 +5% 清晰度
            AudioClip lockAudio = _footstepsAndDoorLockClip != null ? _footstepsAndDoorLockClip : _procLockClip;
            PlayCaughtClip(lockAudio, 0.95f);

            TeleportPlayerToBedroomRespawn();
            AddReadingClarity(_caughtClarityBonus);

            if (_respawnWaterCupRealObject != null)
            {
                _respawnWaterCupRealObject.SetActive(true);
            }

            if (_respawnWaterCupHallucinationObject != null)
            {
                _respawnWaterCupHallucinationObject.SetActive(true);
            }

            yield return new WaitForSecondsRealtime(lockPhaseDuration);

            // 4. 在客卧床上重新睁眼（保留全部钥匙与线索进度）
            OnSensoryOverloadChanged?.Invoke(0f);

            const float wakeFadeDuration = 0.55f;
            elapsed = 0f;
            while (elapsed < wakeFadeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float inv = 1f - Mathf.Clamp01(elapsed / wakeFadeDuration);
                CaughtBlackoutAlpha = inv;
                CaughtStaticNoiseAlpha = inv * 0.65f;
                yield return null;
            }

            CaughtBlackoutAlpha = 0f;
            CaughtStaticNoiseAlpha = 0f;
            ReleaseInputLock(caughtLockKey);
            IsPlayerCaughtSequenceRunning = false;
            _caughtCoroutine = null;

            OnPlayerRespawned?.Invoke();
            _onPlayerRespawnedInBedroom?.Invoke();

            if (!string.IsNullOrWhiteSpace(_wakeUpAfterCaughtMonologue))
            {
                RequestMonologue(_wakeUpAfterCaughtMonologue, 4.5f);
            }
        }

        /// <summary>
        /// 查询指定线索是否已收集。
        /// </summary>
        public bool HasClue(string clueId)
        {
            return !string.IsNullOrWhiteSpace(clueId) && _collectedClueIds.Contains(clueId);
        }

        /// <summary>
        /// 广播一句主角内心独白字幕请求，供 UI 模块订阅展示（文本来源于外部 SO 配置）。
        /// </summary>
        public void RequestMonologue(string message, float duration = 4f)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            OnMonologueRequested?.Invoke(message, Mathf.Max(0.5f, duration));
        }

        /// <summary>
        /// 开启终局 15 秒撞门倒计时；倒计时归零且未推倒衣柜则进入好结局。
        /// </summary>
        public void StartFinaleCountdown(float? customDuration = null)
        {
            float duration = customDuration.HasValue
                ? Mathf.Max(1f, customDuration.Value)
                : Mathf.Max(1f, _finaleCountdownDuration);

            _finaleCountdownDuration = duration;
            FinaleCountdownRemaining = duration;
            ResolvedEnding = GameEndingType.None;
            IsFinaleCountdownActive = true;

            TransitionToStage(StoryStage.Stage07_Finale);

            if (_enableDebugLogs)
            {
                Debug.Log($"[GameDirector] Finale countdown started ({duration:F1}s).", this);
            }

            OnFinaleCountdownTick?.Invoke(FinaleCountdownRemaining, 1f);
        }

        /// <summary>
        /// 玩家在终局倒计时内按下 E 推倒衣柜时调用，立即触发坏结局（重回风车镇）。
        /// </summary>
        public void TriggerFinaleWardrobePush()
        {
            if (!IsFinaleCountdownActive)
            {
                return;
            }

            ResolveEnding(GameEndingType.Bad_ReturnToWindmill);
        }

        /// <summary>
        /// 中止终局倒计时且不触发结局。
        /// </summary>
        public void CancelFinaleCountdown()
        {
            IsFinaleCountdownActive = false;
            FinaleCountdownRemaining = 0f;
        }

        /// <summary>
        /// 切换全局暂停状态，同步管理 Time.timeScale、输入锁与光标。
        /// </summary>
        public void SetPaused(bool paused)
        {
            if (IsPaused == paused)
            {
                return;
            }

            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;

            if (paused)
            {
                AcquireInputLock(PauseOwnerKey, PlayerInputLock.All);
                SetCursorUnlocked(PauseOwnerKey, true);
            }
            else
            {
                ReleaseInputLock(PauseOwnerKey);
                SetCursorUnlocked(PauseOwnerKey, false);
            }

            OnPauseChanged?.Invoke(IsPaused);
        }

        /// <summary>
        /// 重置导演运行时状态并回到初始阶段。
        /// </summary>
        public void ResetDirectorState()
        {
            IsPaused = false;
            Time.timeScale = 1f;
            IsFinaleCountdownActive = false;
            FinaleCountdownRemaining = 0f;
            ResolvedEnding = GameEndingType.None;

            _collectedClueIds.Clear();
            _collectedClues.Clear();
            _inputLocksByOwner.Clear();
            _cursorUnlockOwners.Clear();
            _highestReachedStageIndex = -1;

            RecomputeInputLocks();
            ApplyCursorState();
            SetReadingClarity(_initialReadingClarity);

            TransitionToStage(_initialStage, true);
        }

        private void UpdateReadingClarityForStage(StoryStage nextStage)
        {
            if (nextStage == StoryStage.Ending_Good_Light)
            {
                SetReadingClarity(MaxReadingClarity);
                return;
            }

            int nextIndex = Array.IndexOf(LinearStageOrder, nextStage);
            if (nextIndex < 0)
            {
                return;
            }

            if (_highestReachedStageIndex < 0)
            {
                _highestReachedStageIndex = nextIndex;
                return;
            }

            if (nextIndex > _highestReachedStageIndex)
            {
                int steps = nextIndex - _highestReachedStageIndex;
                _highestReachedStageIndex = nextIndex;
                AddReadingClarity(steps * _clarityGainPerStage);
            }
        }

        private void ResolveEnding(GameEndingType ending)
        {
            IsFinaleCountdownActive = false;
            ResolvedEnding = ending;

            StoryStage endingStage = ending == GameEndingType.Bad_ReturnToWindmill
                ? StoryStage.Ending_Bad_Windmill
                : StoryStage.Ending_Good_Light;

            if (_enableDebugLogs)
            {
                Debug.Log($"[GameDirector] Ending resolved: {ending}", this);
            }

            TransitionToStage(endingStage);
            OnEndingTriggered?.Invoke(ending);
        }

        private void RecomputeInputLocks()
        {
            PlayerInputLock combined = PlayerInputLock.None;
            foreach (PlayerInputLock lockMask in _inputLocksByOwner.Values)
            {
                combined |= lockMask;
            }

            if (combined == ActiveInputLocks)
            {
                return;
            }

            ActiveInputLocks = combined;
            OnInputLocksChanged?.Invoke(ActiveInputLocks);
        }

        private void ApplyCursorState()
        {
            bool unlock = IsCursorUnlocked;
            Cursor.lockState = unlock ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = unlock;
        }

        private void InvokeStageBindings(StoryStage stage, bool isEntering)
        {
            for (int i = 0; i < _stageBindings.Count; i++)
            {
                StageEventBinding binding = _stageBindings[i];
                if (binding == null || binding.stage != stage)
                {
                    continue;
                }

                if (isEntering)
                {
                    binding.onEnter?.Invoke();
                }
                else
                {
                    binding.onExit?.Invoke();
                }
            }
        }

#if UNITY_EDITOR
        private void PollEditorDebugHotkeys()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.digit0Key.wasPressedThisFrame)
            {
                DebugJumpToStage(StoryStage.Prologue_Windmill);
                return;
            }

            for (int i = 1; i <= 7; i++)
            {
                Key digitKey = Key.Digit1 + (i - 1);
                if (keyboard[digitKey].wasPressedThisFrame)
                {
                    DebugJumpToStage((StoryStage)i);
                    return;
                }
            }

            if (keyboard.minusKey.wasPressedThisFrame || keyboard.leftBracketKey.wasPressedThisFrame)
            {
                AddReadingClarity(-_debugClarityStep);
                return;
            }

            if (keyboard.equalsKey.wasPressedThisFrame || keyboard.rightBracketKey.wasPressedThisFrame)
            {
                AddReadingClarity(_debugClarityStep);
                return;
            }

            if (keyboard.kKey.wasPressedThisFrame)
            {
                TriggerPlayerCaught();
            }
        }
#endif

        private void TeleportPlayerToBedroomRespawn()
        {
            if (_bedroomRespawnAnchor == null)
            {
                return;
            }

            Transform player = _playerTransformOverride;
            if (player == null)
            {
                GameObject tagged = GameObject.FindGameObjectWithTag("Player");
                if (tagged != null)
                {
                    player = tagged.transform;
                }
            }

            if (player == null)
            {
                return;
            }

            CharacterController cc = player.GetComponent<CharacterController>();
            if (cc != null)
            {
                bool wasEnabled = cc.enabled;
                cc.enabled = false;
                player.SetPositionAndRotation(_bedroomRespawnAnchor.position, _bedroomRespawnAnchor.rotation);
                cc.enabled = wasEnabled;
            }
            else
            {
                player.SetPositionAndRotation(_bedroomRespawnAnchor.position, _bedroomRespawnAnchor.rotation);
            }
        }

        private void EnsureCaughtAudioReady()
        {
            if (!_useProceduralCaughtAudioFallback)
            {
                return;
            }

            if (_caughtAudioSource == null)
            {
                _caughtAudioSource = GetComponent<AudioSource>();
                if (_caughtAudioSource == null)
                {
                    _caughtAudioSource = gameObject.AddComponent<AudioSource>();
                    _caughtAudioSource.playOnAwake = false;
                    _caughtAudioSource.spatialBlend = 0f;
                }
            }

            if (_tinnitusAndHeartbeatClip == null && _procTinnitusClip == null)
            {
                _procTinnitusClip = CreateProceduralTinnitusClip();
            }

            if (_distortedWhisperClip == null && _procWhisperClip == null)
            {
                _procWhisperClip = CreateProceduralDistortedWhisperClip();
            }

            if (_footstepsAndDoorLockClip == null && _procLockClip == null)
            {
                _procLockClip = CreateProceduralLockAudioClip();
            }
        }

        private void PlayCaughtClip(AudioClip clip, float volume)
        {
            if (clip == null)
            {
                return;
            }

            if (_caughtAudioSource != null)
            {
                _caughtAudioSource.PlayOneShot(clip, volume);
            }
            else
            {
                AudioSource.PlayClipAtPoint(clip, transform.position, volume);
            }
        }

        private static AudioClip CreateProceduralTinnitusClip()
        {
            const int sr = 22050;
            int samples = Mathf.RoundToInt(sr * 1.4f);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-t * 1.6f);
                float ring = Mathf.Sin(2f * Mathf.PI * 3650f * t) * 0.22f;
                float beatCycle = (t * 2.2f) % 1f;
                float beat = beatCycle < 0.12f ? Mathf.Exp(-beatCycle * 26f) * Mathf.Sin(2f * Mathf.PI * 58f * beatCycle) * 0.75f : 0f;
                data[i] = (ring + beat) * env;
            }
            AudioClip clip = AudioClip.Create("GD_ProcTinnitus", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateProceduralDistortedWhisperClip()
        {
            const int sr = 22050;
            int samples = Mathf.RoundToInt(sr * 1.3f);
            float[] data = new float[samples];
            System.Random rng = new System.Random(2026);
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sr;
                // 倒放/降调包络模拟含糊不可辨识的低沉喉音
                float burst = Mathf.Pow(Mathf.Abs(Mathf.Sin(t * 4.2f)), 2.5f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, noise, 0.06f);
                float sub = Mathf.Sin(2f * Mathf.PI * (82f + Mathf.Sin(t * 9f) * 18f) * t);
                data[i] = (lp * 0.45f + sub * 0.35f) * burst * 0.65f;
            }
            AudioClip clip = AudioClip.Create("GD_ProcDistortedWhisper", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateProceduralLockAudioClip()
        {
            const int sr = 22050;
            int samples = Mathf.RoundToInt(sr * 0.9f);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sr;
                float thud1 = (t >= 0.05f && t < 0.18f) ? Mathf.Exp(-(t - 0.05f) * 24f) * Mathf.Sin(2f * Mathf.PI * 72f * (t - 0.05f)) * 0.7f : 0f;
                float doorSlam = (t >= 0.38f && t < 0.56f) ? Mathf.Exp(-(t - 0.38f) * 22f) * Mathf.Sin(2f * Mathf.PI * 95f * (t - 0.38f)) * 0.85f : 0f;
                float lockClick = (t >= 0.68f && t < 0.74f) ? Mathf.Exp(-(t - 0.68f) * 90f) * Mathf.Sin(2f * Mathf.PI * 1950f * (t - 0.68f)) * 0.9f : 0f;
                data[i] = thud1 + doorSlam + lockClick;
            }
            AudioClip clip = AudioClip.Create("GD_ProcDoorLock", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void OnDrawGizmos()
        {
            if (_bedroomRespawnAnchor == null)
            {
                return;
            }

            Gizmos.color = new Color(0.25f, 0.95f, 0.75f, 0.95f);
            Vector3 p = _bedroomRespawnAnchor.position + Vector3.up * 0.35f;
            Gizmos.DrawWireSphere(p, 0.32f);
            Gizmos.DrawRay(p, _bedroomRespawnAnchor.forward * 1.1f);

#if UNITY_EDITOR
            UnityEditor.Handles.Label(p + Vector3.up * 0.45f, "Respawn_BedroomBed");
#endif
        }

        [ContextMenu("Debug/Trigger Player Caught (3s Reset)")]
        private void Debug_TriggerPlayerCaught()
        {
            TriggerPlayerCaught();
        }

        [ContextMenu("Debug/Advance To Next Stage")]
        private void Debug_AdvanceStage()
        {
            AdvanceToNextStage();
        }

        [ContextMenu("Debug/Increase Reading Clarity (+10%)")]
        private void Debug_IncreaseReadingClarity()
        {
            AddReadingClarity(0.10f);
        }

        [ContextMenu("Debug/Decrease Reading Clarity (-10%)")]
        private void Debug_DecreaseReadingClarity()
        {
            AddReadingClarity(-0.10f);
        }

        [ContextMenu("Debug/Start Finale 15s Countdown")]
        private void Debug_StartFinaleCountdown()
        {
            StartFinaleCountdown();
        }

        [ContextMenu("Debug/Trigger Finale Wardrobe Push (Bad Ending)")]
        private void Debug_TriggerWardrobePush()
        {
            TriggerFinaleWardrobePush();
        }
    }
}
