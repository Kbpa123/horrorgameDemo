using System;
using System.Collections;
using UnityEngine;
using HorrorGame.Core;
using HorrorGame.Player;

namespace HorrorGame.HorrorModules
{
    /// <summary>
    /// 全流程线性演出桥接器（串联 序幕风车镇 -> 第一幕卧室 -> 第二幕客厅木头人 -> 第三幕 P.T. 循环走廊 -> 终幕 15 秒双结局）：
    /// 严禁硬编码中文台词，所有独白均由 Inspector 配置，并兼顾编辑器数字键跨区调试传送与占位音效触发。
    /// </summary>
    public class FullGameDirectorBridge : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private FirstPersonController _playerController = null;
        [SerializeField] private Act1BedroomSequence _act1Sequence = null;
        [SerializeField] private WeepingShadow _weepingShadow = null;
        [SerializeField] private LoopCorridorPortal _loopPortal = null;
        [SerializeField] private FinaleWardrobe _finaleWardrobe = null;
        [SerializeField] private FakeJumpscareTrigger _fakeJumpscare = null;

        [Header("Zone 0 — Prologue Windmill")]
        [SerializeField] private Transform _windmillBlades = null;
        [SerializeField] private float _windmillSpinSpeed = 28f;
        [SerializeField] private StageTriggerZone _prologueHijackTrigger = null;
        [SerializeField] private GameObject _prologueHijackShadow = null;
        [SerializeField, Min(0.1f)] private float _prologueHijackDuration = 0.7f;
        [SerializeField] private Transform _bedroomWakeUpSpawn = null;
        [TextArea(2, 4)]
        [SerializeField] private string _prologueStartMonologue = string.Empty;
        [TextArea(2, 4)]
        [SerializeField] private string _prologueHijackMonologue = string.Empty;
        [TextArea(2, 4)]
        [SerializeField] private string _afterHijackWakeUpMonologue = string.Empty;

        [Header("Zone 1 -> 2 — Act 1 Door & Living Room")]
        [SerializeField] private Transform _act1BedroomDoorPivot = null;
        [SerializeField] private Vector3 _act1DoorOpenEuler = new Vector3(0f, -84f, 0f);
        [SerializeField, Min(0.1f)] private float _act1DoorSwingDuration = 0.75f;
        [SerializeField] private Transform _livingRoomSafeResetAnchor = null;
        [SerializeField] private StageTriggerZone _enterPtCorridorTrigger = null;
        [SerializeField] private GameObject _ptEntrySealDoor = null;
        [TextArea(2, 4)]
        [SerializeField] private string _act2DoorUnlockedMonologue = string.Empty;
        [TextArea(2, 4)]
        [SerializeField] private string _weepingCaughtMonologue = string.Empty;
        [TextArea(2, 4)]
        [SerializeField] private string _ptEnterMonologue = string.Empty;

        [Header("Zone 3 — P.T. Loop Corridor")]
        [SerializeField] private string[] _loopMonologues = null;
        [TextArea(2, 4)]
        [SerializeField] private string _ptUnlockedMonologue = string.Empty;

        [Header("Zone 4 — Finale Bedroom & Good Ending")]
        [SerializeField] private StageTriggerZone _finaleEnterTrigger = null;
        [SerializeField] private GameObject _finaleClosedDoor = null;
        [SerializeField] private GameObject _finaleBrotherShadow = null;
        [SerializeField] private Light _goodEndingWarmSunLight = null;
        [TextArea(2, 4)]
        [SerializeField] private string _finaleEnterMonologue = string.Empty;

        [Header("Editor Stage Jump Anchors")]
        [SerializeField] private Transform _prologueSpawnAnchor = null;
        [SerializeField] private Transform _livingRoomSpawnAnchor = null;
        [SerializeField] private Transform _ptCorridorSpawnAnchor = null;
        [SerializeField] private Transform _finaleSpawnAnchor = null;
#pragma warning disable 0414
        [SerializeField] private bool _autoTeleportOnRemoteStageJump = true;
#pragma warning restore 0414

        [Header("Optional Procedural Placeholder Audio")]
        [SerializeField] private bool _enablePlaceholderAudio = true;
        [SerializeField] private AudioSource _sfxSource = null;

        private AudioClip _procScareClip;
        private AudioClip _procLoopThumpClip;
        private AudioClip _procDoorUnlockClip;
        private AudioClip _procDoorBangClip;
        private AudioClip _procWardrobeCrashClip;

        private bool _isSubscribed;
        private bool _hijackRunning;
        private float _finaleBangTimer;
        private Coroutine _prologueCoroutine;
        private Coroutine _doorCoroutine;

        private void Awake()
        {
            ResolveReferences();

            if (_prologueHijackShadow != null) _prologueHijackShadow.SetActive(false);
            if (_ptEntrySealDoor != null) _ptEntrySealDoor.SetActive(false);
            if (_finaleEnterTrigger != null)
            {
                if (_finaleClosedDoor != null) _finaleClosedDoor.SetActive(false);
                if (_finaleBrotherShadow != null) _finaleBrotherShadow.SetActive(false);
            }
            if (_goodEndingWarmSunLight != null) _goodEndingWarmSunLight.enabled = false;

            if (_enablePlaceholderAudio)
            {
                SetupPlaceholderAudio();
            }
        }

        private void OnEnable()
        {
            TrySubscribe();
        }

        private void Start()
        {
            TrySubscribe();

            if (GameDirector.Instance != null
                && GameDirector.Instance.CurrentStage == StoryStage.Prologue_Windmill
                && !string.IsNullOrWhiteSpace(_prologueStartMonologue))
            {
                _prologueCoroutine = StartCoroutine(DelayedMonologueRoutine(_prologueStartMonologue, 0.35f, 5f));
            }
        }

        private void OnDisable()
        {
            Unsubscribe();

            if (_prologueCoroutine != null)
            {
                StopCoroutine(_prologueCoroutine);
                _prologueCoroutine = null;
            }

            if (_doorCoroutine != null)
            {
                StopCoroutine(_doorCoroutine);
                _doorCoroutine = null;
            }
        }

        private void OnDestroy()
        {
            if (_procScareClip != null) Destroy(_procScareClip);
            if (_procLoopThumpClip != null) Destroy(_procLoopThumpClip);
            if (_procDoorUnlockClip != null) Destroy(_procDoorUnlockClip);
            if (_procDoorBangClip != null) Destroy(_procDoorBangClip);
            if (_procWardrobeCrashClip != null) Destroy(_procWardrobeCrashClip);
        }

        private void Update()
        {
            if (_windmillBlades != null)
            {
                _windmillBlades.Rotate(0f, 0f, _windmillSpinSpeed * Time.deltaTime, Space.Self);
            }

            UpdateFinalePlaceholderBangs();
        }

        private void HandlePrologueHijack()
        {
            if (_hijackRunning)
            {
                return;
            }

            _hijackRunning = true;
            _prologueCoroutine = StartCoroutine(PrologueHijackRoutine());
        }

        private IEnumerator PrologueHijackRoutine()
        {
            if (_prologueHijackShadow != null)
            {
                _prologueHijackShadow.SetActive(true);
            }

            PlaySfx(_procScareClip, 0.9f);
            if (GameDirector.Instance != null && !string.IsNullOrWhiteSpace(_prologueHijackMonologue))
            {
                GameDirector.Instance.RequestMonologue(_prologueHijackMonologue, 3.0f);
            }

            if (_playerController != null)
            {
                GameDirector.Instance?.AcquireInputLock("PrologueHijack", PlayerInputLock.Movement);
            }

            yield return new WaitForSeconds(_prologueHijackDuration);

            if (_prologueHijackShadow != null)
            {
                _prologueHijackShadow.SetActive(false);
            }

            if (_playerController != null && _bedroomWakeUpSpawn != null)
            {
                _playerController.TeleportTo(_bedroomWakeUpSpawn.position, _bedroomWakeUpSpawn.rotation);
            }

            GameDirector.Instance?.ReleaseInputLock("PrologueHijack");

            if (_bedroomWakeUpSpawn != null && GameDirector.Instance != null)
            {
                GameDirector.Instance.TransitionToStage(StoryStage.Stage01_WakeUp);
                if (!string.IsNullOrWhiteSpace(_afterHijackWakeUpMonologue))
                {
                    GameDirector.Instance.RequestMonologue(_afterHijackWakeUpMonologue, 5.0f);
                }
            }

            _hijackRunning = false;
            _prologueCoroutine = null;
        }

        private void HandleAct1Completed()
        {
            if (_act1BedroomDoorPivot != null)
            {
                if (_doorCoroutine != null)
                {
                    StopCoroutine(_doorCoroutine);
                }
                _doorCoroutine = StartCoroutine(SwingTransformRoutine(_act1BedroomDoorPivot, _act1DoorOpenEuler, _act1DoorSwingDuration));
            }

            PlaySfx(_procDoorUnlockClip, 0.85f);

            if (GameDirector.Instance != null && !string.IsNullOrWhiteSpace(_act2DoorUnlockedMonologue))
            {
                GameDirector.Instance.RequestMonologue(_act2DoorUnlockedMonologue, 5.2f);
            }
        }

        private void HandleFakeJumpscareTriggered()
        {
            PlaySfx(_procScareClip, 0.95f);
        }

        private void HandleWeepingShadowCaught()
        {
            if (GameDirector.Instance != null && GameDirector.Instance.IsPlayerCaughtSequenceRunning)
            {
                return;
            }

            PlaySfx(_procScareClip, 0.95f);

            if (_playerController != null && _livingRoomSafeResetAnchor != null)
            {
                _playerController.TeleportTo(_livingRoomSafeResetAnchor.position, _livingRoomSafeResetAnchor.rotation);
            }

            if (_weepingShadow != null)
            {
                _weepingShadow.ResetToStart();
            }

            if (GameDirector.Instance != null && !string.IsNullOrWhiteSpace(_weepingCaughtMonologue))
            {
                GameDirector.Instance.RequestMonologue(_weepingCaughtMonologue, 4.5f);
            }
        }

        private void HandleEnteredPtCorridor()
        {
            if (_weepingShadow != null)
            {
                _weepingShadow.DeactivateShadow();
            }

            if (_ptEntrySealDoor != null)
            {
                _ptEntrySealDoor.SetActive(true);
            }

            PlaySfx(_procLoopThumpClip, 0.8f);

            if (GameDirector.Instance != null && !string.IsNullOrWhiteSpace(_ptEnterMonologue))
            {
                GameDirector.Instance.RequestMonologue(_ptEnterMonologue, 4.8f);
            }
        }

        private void HandleLoopCompleted(int loopCount, int requiredLoopCount)
        {
            PlaySfx(_procLoopThumpClip, 0.8f);

            int msgIdx = loopCount - 1;
            if (_loopMonologues != null
                && msgIdx >= 0
                && msgIdx < _loopMonologues.Length
                && !string.IsNullOrWhiteSpace(_loopMonologues[msgIdx])
                && GameDirector.Instance != null)
            {
                GameDirector.Instance.RequestMonologue(_loopMonologues[msgIdx], 4.5f);
            }
        }

        private void HandleCorridorUnlocked()
        {
            PlaySfx(_procDoorUnlockClip, 0.9f);

            if (GameDirector.Instance != null && !string.IsNullOrWhiteSpace(_ptUnlockedMonologue))
            {
                GameDirector.Instance.RequestMonologue(_ptUnlockedMonologue, 5.0f);
            }
        }

        private void HandleEnteredFinale()
        {
            if (_finaleClosedDoor != null) _finaleClosedDoor.SetActive(true);
            if (_finaleBrotherShadow != null) _finaleBrotherShadow.SetActive(true);
            _finaleBangTimer = 0f;

            if (GameDirector.Instance != null && !string.IsNullOrWhiteSpace(_finaleEnterMonologue))
            {
                GameDirector.Instance.RequestMonologue(_finaleEnterMonologue, 5.5f);
            }

            if (_finaleWardrobe != null && !_finaleWardrobe.IsSequenceRunning)
            {
                _finaleWardrobe.BeginFinaleSequence();
            }
        }

        private void HandleDirectorEndingTriggered(GameEndingType endingType)
        {
            if (endingType == GameEndingType.Bad_ReturnToWindmill)
            {
                PlaySfx(_procWardrobeCrashClip, 1.0f);
            }
            else if (endingType == GameEndingType.Good_Restraint)
            {
                if (_finaleClosedDoor != null) _finaleClosedDoor.SetActive(false);
                if (_goodEndingWarmSunLight != null) _goodEndingWarmSunLight.enabled = true;
                PlaySfx(_procDoorUnlockClip, 0.85f);
            }
        }

        private void HandleDirectorStageChanged(StoryStage previousStage, StoryStage nextStage)
        {
            if (nextStage != StoryStage.Stage05_FakeJumpscareAndStatue && _weepingShadow != null && _weepingShadow.IsActive)
            {
                _weepingShadow.DeactivateShadow();
            }

            if (nextStage == StoryStage.Stage07_Finale)
            {
                if (_finaleClosedDoor != null) _finaleClosedDoor.SetActive(true);
                if (_finaleBrotherShadow != null) _finaleBrotherShadow.SetActive(true);
                _finaleBangTimer = 0f;
            }

#if UNITY_EDITOR
            if (_autoTeleportOnRemoteStageJump && _playerController != null)
            {
                Transform targetAnchor = ResolveAnchorForStage(nextStage);
                if (targetAnchor != null && Vector3.Distance(_playerController.transform.position, targetAnchor.position) > 8f)
                {
                    _playerController.TeleportTo(targetAnchor.position, targetAnchor.rotation);
                }
            }
#endif
        }

        private Transform ResolveAnchorForStage(StoryStage stage)
        {
            switch (stage)
            {
                case StoryStage.Prologue_Windmill:
                    return _prologueSpawnAnchor;
                case StoryStage.Stage01_WakeUp:
                case StoryStage.Stage02_MonitorSpotDiff:
                case StoryStage.Stage03_DoorCrackShadow:
                case StoryStage.Stage04_ClosetHide:
                    return _bedroomWakeUpSpawn;
                case StoryStage.Stage05_FakeJumpscareAndStatue:
                    return _livingRoomSpawnAnchor;
                case StoryStage.Stage06_PTLoopCorridor:
                    return _ptCorridorSpawnAnchor;
                case StoryStage.Stage07_Finale:
                    return _finaleSpawnAnchor;
                default:
                    return null;
            }
        }

        private void UpdateFinalePlaceholderBangs()
        {
            if (!_enablePlaceholderAudio || _procDoorBangClip == null)
            {
                return;
            }

            GameDirector director = GameDirector.Instance;
            if (director == null || director.IsPaused || !director.IsFinaleCountdownActive)
            {
                return;
            }

            _finaleBangTimer -= Time.deltaTime;
            if (_finaleBangTimer > 0f)
            {
                return;
            }

            float total = Mathf.Max(0.01f, director.FinaleCountdownDuration);
            float progress = Mathf.Clamp01(1f - (director.FinaleCountdownRemaining / total));
            _finaleBangTimer = Mathf.Lerp(1.15f, 0.28f, progress);
            float volume = Mathf.Lerp(0.35f, 1.0f, progress);
            PlaySfx(_procDoorBangClip, volume);
        }

        private IEnumerator DelayedMonologueRoutine(string message, float delay, float duration)
        {
            if (delay > 0f)
            {
                yield return new WaitForSeconds(delay);
            }

            GameDirector.Instance?.RequestMonologue(message, duration);
            _prologueCoroutine = null;
        }

        private IEnumerator SwingTransformRoutine(Transform target, Vector3 targetLocalEuler, float duration)
        {
            Quaternion start = target.localRotation;
            Quaternion end = Quaternion.Euler(targetLocalEuler);
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                target.localRotation = Quaternion.Slerp(start, end, t);
                yield return null;
            }

            target.localRotation = end;
            _doorCoroutine = null;
        }

        private void ResolveReferences()
        {
            if (_playerController == null) _playerController = FindFirstObjectByType<FirstPersonController>();
            if (_act1Sequence == null) _act1Sequence = FindFirstObjectByType<Act1BedroomSequence>();
            if (_weepingShadow == null) _weepingShadow = FindFirstObjectByType<WeepingShadow>();
            if (_loopPortal == null) _loopPortal = FindFirstObjectByType<LoopCorridorPortal>();
            if (_finaleWardrobe == null) _finaleWardrobe = FindFirstObjectByType<FinaleWardrobe>();
            if (_fakeJumpscare == null) _fakeJumpscare = FindFirstObjectByType<FakeJumpscareTrigger>();
        }

        private void TrySubscribe()
        {
            if (_isSubscribed)
            {
                return;
            }

            if (_prologueHijackTrigger != null) _prologueHijackTrigger.OnZoneTriggered += HandlePrologueHijack;
            if (_act1Sequence != null) _act1Sequence.OnAct1Completed += HandleAct1Completed;
            if (_fakeJumpscare != null) _fakeJumpscare.OnTriggered += HandleFakeJumpscareTriggered;
            if (_weepingShadow != null) _weepingShadow.OnPlayerCaught += HandleWeepingShadowCaught;
            if (_enterPtCorridorTrigger != null) _enterPtCorridorTrigger.OnZoneTriggered += HandleEnteredPtCorridor;
            if (_loopPortal != null)
            {
                _loopPortal.OnLoopCompleted += HandleLoopCompleted;
                _loopPortal.OnCorridorUnlocked += HandleCorridorUnlocked;
            }
            if (_finaleEnterTrigger != null) _finaleEnterTrigger.OnZoneTriggered += HandleEnteredFinale;

            if (GameDirector.Instance != null)
            {
                GameDirector.Instance.OnStageChanged += HandleDirectorStageChanged;
                GameDirector.Instance.OnEndingTriggered += HandleDirectorEndingTriggered;
            }

            _isSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_isSubscribed)
            {
                return;
            }

            if (_prologueHijackTrigger != null) _prologueHijackTrigger.OnZoneTriggered -= HandlePrologueHijack;
            if (_act1Sequence != null) _act1Sequence.OnAct1Completed -= HandleAct1Completed;
            if (_fakeJumpscare != null) _fakeJumpscare.OnTriggered -= HandleFakeJumpscareTriggered;
            if (_weepingShadow != null) _weepingShadow.OnPlayerCaught -= HandleWeepingShadowCaught;
            if (_enterPtCorridorTrigger != null) _enterPtCorridorTrigger.OnZoneTriggered -= HandleEnteredPtCorridor;
            if (_loopPortal != null)
            {
                _loopPortal.OnLoopCompleted -= HandleLoopCompleted;
                _loopPortal.OnCorridorUnlocked -= HandleCorridorUnlocked;
            }
            if (_finaleEnterTrigger != null) _finaleEnterTrigger.OnZoneTriggered -= HandleEnteredFinale;

            if (GameDirector.Instance != null)
            {
                GameDirector.Instance.OnStageChanged -= HandleDirectorStageChanged;
                GameDirector.Instance.OnEndingTriggered -= HandleDirectorEndingTriggered;
            }

            _isSubscribed = false;
        }

        private void SetupPlaceholderAudio()
        {
            if (_sfxSource == null)
            {
                _sfxSource = gameObject.AddComponent<AudioSource>();
                _sfxSource.playOnAwake = false;
                _sfxSource.spatialBlend = 0f;
            }

            _procScareClip = CreateNoiseBurstClip("Full_ProcScare", 0.35f, 10f);
            _procLoopThumpClip = CreateLowThumpClip("Full_ProcLoopThump", 0.32f, 65f);
            _procDoorUnlockClip = CreateLowThumpClip("Full_ProcUnlock", 0.25f, 180f);
            _procDoorBangClip = CreateLowThumpClip("Full_ProcDoorBang", 0.22f, 75f);
            _procWardrobeCrashClip = CreateNoiseBurstClip("Full_ProcCrash", 0.55f, 6f);
        }

        private void PlaySfx(AudioClip clip, float volume)
        {
            if (_sfxSource != null && clip != null)
            {
                _sfxSource.PlayOneShot(clip, volume);
            }
        }

        private static AudioClip CreateNoiseBurstClip(string name, float duration, float decay)
        {
            const int sr = 22050;
            int samples = Mathf.Max(256, Mathf.RoundToInt(sr * duration));
            float[] data = new float[samples];
            System.Random rng = new System.Random(name.GetHashCode());

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-t * decay);
                float tone = Mathf.Sin(2f * Mathf.PI * 190f * t) * 0.4f;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.6f;
                data[i] = (tone + noise) * env * 0.6f;
            }

            AudioClip clip = AudioClip.Create(name, samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateLowThumpClip(string name, float duration, float freq)
        {
            const int sr = 22050;
            int samples = Mathf.Max(256, Mathf.RoundToInt(sr * duration));
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-t * 14f);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.75f;
            }

            AudioClip clip = AudioClip.Create(name, samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void OnDrawGizmos()
        {
            DrawAnchorGizmo(_prologueSpawnAnchor, Color.yellow);
            DrawAnchorGizmo(_bedroomWakeUpSpawn, Color.cyan);
            DrawAnchorGizmo(_livingRoomSpawnAnchor, Color.red);
            DrawAnchorGizmo(_ptCorridorSpawnAnchor, Color.magenta);
            DrawAnchorGizmo(_finaleSpawnAnchor, Color.white);

            if (_prologueHijackTrigger != null && _bedroomWakeUpSpawn != null)
            {
                Gizmos.color = new Color(1f, 0.85f, 0.25f, 0.85f);
                Gizmos.DrawLine(_prologueHijackTrigger.transform.position, _bedroomWakeUpSpawn.position);
            }
        }

        private static void DrawAnchorGizmo(Transform anchor, Color color)
        {
            if (anchor == null)
            {
                return;
            }

            Gizmos.color = color;
            Gizmos.DrawWireSphere(anchor.position + Vector3.up * 0.3f, 0.3f);
            Gizmos.DrawRay(anchor.position + Vector3.up * 0.3f, anchor.forward * 1.1f);
        }
    }
}
