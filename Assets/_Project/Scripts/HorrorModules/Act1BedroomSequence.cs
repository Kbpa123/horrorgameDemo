using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using HorrorGame.Core;
using HorrorGame.Player;
using HorrorGame.UI;

namespace HorrorGame.HorrorModules
{
    /// <summary>
    /// 第一幕（卧室惊魂：阶段 01~03）线性剧情编排器：
    /// 1. 阶段 01：靠近卧室门触发门外黑影与门缝阴影，进入阶段 02；
    /// 2. 阶段 02：按 R 刷新手机监控信号后黑影消失，门缝下刷出 Clue02_Receipt；
    /// 3. 阶段 03：读完小票触发 10 秒躲衣柜危机，躲入后黑影推门进屋在床头放下 Clue03_LunchBox 并离开，拾取饭盒完成第一幕。
    /// </summary>
    public class Act1BedroomSequence : MonoBehaviour
    {
        [Header("Core References")]
        [SerializeField] private PhoneMonitorController _phoneMonitor = null;
        [SerializeField] private ClueReaderUI _clueReaderUI = null;
        [SerializeField] private ClosetHideSpot _closetHideSpot = null;
        [SerializeField] private StageTriggerZone _doorApproachTrigger = null;

        [Header("Clue Ids & Scene Props")]
        [SerializeField] private string _clue02Id = "Clue02_Receipt";
        [SerializeField] private string _clue03Id = "Clue03_LunchBox";
        [SerializeField] private GameObject _clue01PillBottleObject = null;
        [SerializeField] private GameObject _clue02ReceiptObject = null;
        [SerializeField] private GameObject _clue03LunchBoxObject = null;

        [Header("Stage 01-02 Door & Hallway Shadow")]
        [SerializeField] private GameObject _hallwayShadow = null;
        [SerializeField] private GameObject _doorCrackShadow = null;
        [SerializeField] private Transform _bedroomDoorPivot = null;
        [SerializeField] private Vector3 _doorClosedLocalEuler = Vector3.zero;
        [SerializeField] private Vector3 _doorOpenLocalEuler = new Vector3(0f, -82f, 0f);
        [SerializeField, Min(0.1f)] private float _doorSwingDuration = 0.65f;

        [Header("Stage 03 Crisis & Shadow Waypoints (No NavMesh)")]
        [SerializeField, Min(2f)] private float _hideCountdownDuration = 10f;
        [SerializeField, Min(0.5f)] private float _minWaitAfterHiding = 2.0f;
        [SerializeField] private GameObject _shadowWithLunchbox = null;
        [SerializeField] private GameObject _shadowHeldLunchboxVisual = null;
        [SerializeField] private Transform _hallwayApproachStartAnchor = null;
        [SerializeField] private Transform _hallwayDoorStopAnchor = null;
        [SerializeField] private Transform[] _enterBedroomWaypoints = null;
        [SerializeField] private Transform[] _exitBedroomWaypoints = null;
        [SerializeField, Min(0.3f)] private float _shadowWalkSpeed = 1.65f;
        [SerializeField, Min(0.2f)] private float _dropOffPause = 1.1f;

        [Header("Monologue Texts (Configured in Inspector)")]
        [TextArea(2, 4)]
        [SerializeField] private string _wakeUpMonologue = string.Empty;
        [SerializeField, Min(0f)] private float _wakeUpMonologueDelay = 0.4f;
        [TextArea(2, 4)]
        [SerializeField] private string _stage01DoorMonologue = string.Empty;
        [TextArea(2, 4)]
        [SerializeField] private string _stage02ReceiptMonologue = string.Empty;
        [TextArea(2, 4)]
        [SerializeField] private string _stage03WarningMonologue = string.Empty;
        [TextArea(2, 4)]
        [SerializeField] private string _notHiddenRetryMonologue = string.Empty;
        [TextArea(2, 4)]
        [SerializeField] private string _shadowLeftMonologue = string.Empty;
        [TextArea(2, 4)]
        [SerializeField] private string _act1CompleteMonologue = string.Empty;
        [SerializeField, Min(1f)] private float _monologueDuration = 4.5f;

        [Header("Audio & Events")]
        [SerializeField] private AudioSource _audioSource = null;
        [SerializeField] private AudioClip _doorApproachClip = null;
        [SerializeField] private AudioClip _paperSlideClip = null;
        [SerializeField] private AudioClip _doorCreakClip = null;
        [SerializeField] private AudioClip _notHiddenStingClip = null;
        [SerializeField] private UnityEvent _onAct1Completed = null;

        private bool _doorApproachTriggered;
        private bool _receiptSpawned;
        private bool _stage03CrisisStarted;
        private bool _isSubscribed;
        private Coroutine _crisisCoroutine;
        private Coroutine _wakeUpCoroutine;

        public bool IsHideCountdownActive { get; private set; }
        public float HideCountdownRemaining { get; private set; }
        public bool IsShadowInBedroom { get; private set; }
        public bool IsAct1Completed { get; private set; }

        /// <summary>第一幕验收完成事件</summary>
        public event Action OnAct1Completed;

        private void Awake()
        {
            ResolveReferences();
            InitializeInitialState();
        }

        private void OnEnable()
        {
            TrySubscribeEvents();
        }

        private void Start()
        {
            TrySubscribeEvents();

            if (!string.IsNullOrWhiteSpace(_wakeUpMonologue))
            {
                _wakeUpCoroutine = StartCoroutine(WakeUpMonologueRoutine());
            }
        }

        private void OnDisable()
        {
            UnsubscribeEvents();

            if (_wakeUpCoroutine != null)
            {
                StopCoroutine(_wakeUpCoroutine);
                _wakeUpCoroutine = null;
            }

            if (_crisisCoroutine != null)
            {
                StopCoroutine(_crisisCoroutine);
                _crisisCoroutine = null;
            }
        }

        private IEnumerator WakeUpMonologueRoutine()
        {
            if (_wakeUpMonologueDelay > 0f)
            {
                yield return new WaitForSeconds(_wakeUpMonologueDelay);
            }

            if (GameDirector.Instance != null && GameDirector.Instance.CurrentStage == StoryStage.Stage01_WakeUp)
            {
                GameDirector.Instance.RequestMonologue(_wakeUpMonologue, _monologueDuration);
            }

            _wakeUpCoroutine = null;
        }

        /// <summary>
        /// 阶段 01 触发器回调：玩家靠近卧室门时在门外刷出黑影与门缝阴影，进入阶段 02。
        /// </summary>
        public void TriggerDoorApproach()
        {
            if (_doorApproachTriggered)
            {
                return;
            }

            GameDirector director = GameDirector.Instance;
            if (director != null && director.CurrentStage != StoryStage.Stage01_WakeUp)
            {
                return;
            }

            _doorApproachTriggered = true;

            if (_hallwayShadow != null)
            {
                _hallwayShadow.SetActive(true);
            }

            if (_doorCrackShadow != null)
            {
                _doorCrackShadow.SetActive(true);
            }

            PlayOneShot(_doorApproachClip, 0.85f);

            if (director != null)
            {
                if (!string.IsNullOrWhiteSpace(_stage01DoorMonologue))
                {
                    director.RequestMonologue(_stage01DoorMonologue, _monologueDuration);
                }
                director.TransitionToStage(StoryStage.Stage02_MonitorSpotDiff);
            }
        }

        private void HandlePhoneSignalRefreshed(string cameraId)
        {
            if (_receiptSpawned)
            {
                return;
            }

            GameDirector director = GameDirector.Instance;
            if (director == null || director.CurrentStage != StoryStage.Stage02_MonitorSpotDiff)
            {
                return;
            }

            _receiptSpawned = true;

            if (_hallwayShadow != null)
            {
                _hallwayShadow.SetActive(false);
            }

            if (_doorCrackShadow != null)
            {
                _doorCrackShadow.SetActive(false);
            }

            if (_clue02ReceiptObject != null)
            {
                _clue02ReceiptObject.SetActive(true);
            }

            PlayOneShot(_paperSlideClip, 0.85f);

            if (!string.IsNullOrWhiteSpace(_stage02ReceiptMonologue))
            {
                director.RequestMonologue(_stage02ReceiptMonologue, _monologueDuration);
            }
        }

        private void HandleClueClosed(ClueDataSO closedClue)
        {
            if (closedClue == null)
            {
                return;
            }

            if (!_stage03CrisisStarted && string.Equals(closedClue.ClueId, _clue02Id, StringComparison.Ordinal))
            {
                BeginStage03ClosetCrisis();
                return;
            }

            if (!IsAct1Completed && string.Equals(closedClue.ClueId, _clue03Id, StringComparison.Ordinal))
            {
                IsAct1Completed = true;
                if (GameDirector.Instance != null && !string.IsNullOrWhiteSpace(_act1CompleteMonologue))
                {
                    GameDirector.Instance.RequestMonologue(_act1CompleteMonologue, _monologueDuration + 1f);
                }

                OnAct1Completed?.Invoke();
                _onAct1Completed?.Invoke();
            }
        }

        private void BeginStage03ClosetCrisis()
        {
            _stage03CrisisStarted = true;

            if (GameDirector.Instance != null)
            {
                GameDirector.Instance.TransitionToStage(StoryStage.Stage03_DoorCrackShadow);
                if (!string.IsNullOrWhiteSpace(_stage03WarningMonologue))
                {
                    GameDirector.Instance.RequestMonologue(_stage03WarningMonologue, _monologueDuration);
                }
            }

            if (_crisisCoroutine != null)
            {
                StopCoroutine(_crisisCoroutine);
            }
            _crisisCoroutine = StartCoroutine(Stage03CrisisRoutine());
        }

        private IEnumerator Stage03CrisisRoutine()
        {
            // 循环直到玩家成功躲入衣柜，避免未躲避时出现死锁
            while (true)
            {
                IsHideCountdownActive = true;
                HideCountdownRemaining = _hideCountdownDuration;

                if (_shadowWithLunchbox != null)
                {
                    if (_hallwayApproachStartAnchor != null)
                    {
                        _shadowWithLunchbox.transform.SetPositionAndRotation(
                            _hallwayApproachStartAnchor.position,
                            _hallwayApproachStartAnchor.rotation);
                    }
                    if (_shadowHeldLunchboxVisual != null)
                    {
                        _shadowHeldLunchboxVisual.SetActive(true);
                    }
                    _shadowWithLunchbox.SetActive(true);
                }

                float hideBufferElapsed = 0f;
                while (HideCountdownRemaining > 0f)
                {
                    if (GameDirector.Instance == null || !GameDirector.Instance.IsPaused)
                    {
                        HideCountdownRemaining = Mathf.Max(0f, HideCountdownRemaining - Time.deltaTime);

                        if (_shadowWithLunchbox != null
                            && _hallwayApproachStartAnchor != null
                            && _hallwayDoorStopAnchor != null)
                        {
                            float t = 1f - (HideCountdownRemaining / _hideCountdownDuration);
                            _shadowWithLunchbox.transform.position = Vector3.Lerp(
                                _hallwayApproachStartAnchor.position,
                                _hallwayDoorStopAnchor.position,
                                t);
                        }

                        if (_closetHideSpot != null && _closetHideSpot.IsPlayerHiding)
                        {
                            hideBufferElapsed += Time.deltaTime;
                            if (hideBufferElapsed >= _minWaitAfterHiding)
                            {
                                break;
                            }
                        }
                        else
                        {
                            hideBufferElapsed = 0f;
                        }
                    }

                    yield return null;
                }

                IsHideCountdownActive = false;
                HideCountdownRemaining = 0f;

                if (_closetHideSpot != null && _closetHideSpot.IsPlayerHiding)
                {
                    break;
                }

                PlayOneShot(_notHiddenStingClip, 0.9f);
                if (GameDirector.Instance != null && !string.IsNullOrWhiteSpace(_notHiddenRetryMonologue))
                {
                    GameDirector.Instance.RequestMonologue(_notHiddenRetryMonologue, 3.5f);
                }

                yield return new WaitForSeconds(0.8f);
            }

            // 玩家已躲在衣柜内：进入阶段 04 演出（推门 -> 放铁盒 -> 离开关门）
            if (GameDirector.Instance != null)
            {
                GameDirector.Instance.TransitionToStage(StoryStage.Stage04_ClosetHide);
            }

            IsShadowInBedroom = true;
            PlayOneShot(_doorCreakClip, 0.85f);
            yield return SwingDoorRoutine(_doorOpenLocalEuler);

            if (_shadowWithLunchbox != null && _enterBedroomWaypoints != null)
            {
                yield return WalkWaypointsRoutine(_shadowWithLunchbox.transform, _enterBedroomWaypoints);
            }

            yield return new WaitForSeconds(_dropOffPause);

            if (_shadowHeldLunchboxVisual != null)
            {
                _shadowHeldLunchboxVisual.SetActive(false);
            }
            if (_clue03LunchBoxObject != null)
            {
                _clue03LunchBoxObject.SetActive(true);
            }

            if (_shadowWithLunchbox != null && _exitBedroomWaypoints != null)
            {
                yield return WalkWaypointsRoutine(_shadowWithLunchbox.transform, _exitBedroomWaypoints);
            }

            if (_shadowWithLunchbox != null)
            {
                _shadowWithLunchbox.SetActive(false);
            }

            IsShadowInBedroom = false;
            yield return SwingDoorRoutine(_doorClosedLocalEuler);

            if (GameDirector.Instance != null && !string.IsNullOrWhiteSpace(_shadowLeftMonologue))
            {
                GameDirector.Instance.RequestMonologue(_shadowLeftMonologue, _monologueDuration);
            }

            _crisisCoroutine = null;
        }

        private IEnumerator SwingDoorRoutine(Vector3 targetLocalEuler)
        {
            if (_bedroomDoorPivot == null)
            {
                yield break;
            }

            Quaternion startRot = _bedroomDoorPivot.localRotation;
            Quaternion endRot = Quaternion.Euler(targetLocalEuler);
            float elapsed = 0f;

            while (elapsed < _doorSwingDuration)
            {
                if (GameDirector.Instance == null || !GameDirector.Instance.IsPaused)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / _doorSwingDuration));
                    _bedroomDoorPivot.localRotation = Quaternion.Slerp(startRot, endRot, t);
                }
                yield return null;
            }

            _bedroomDoorPivot.localRotation = endRot;
        }

        private IEnumerator WalkWaypointsRoutine(Transform mover, Transform[] waypoints)
        {
            for (int i = 0; i < waypoints.Length; i++)
            {
                Transform wp = waypoints[i];
                if (wp == null)
                {
                    continue;
                }

                while (Vector3.Distance(mover.position, wp.position) > 0.05f)
                {
                    if (GameDirector.Instance == null || !GameDirector.Instance.IsPaused)
                    {
                        Vector3 dir = wp.position - mover.position;
                        dir.y = 0f;
                        if (dir.sqrMagnitude > 0.0001f)
                        {
                            Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
                            mover.rotation = Quaternion.RotateTowards(mover.rotation, targetRot, 360f * Time.deltaTime);
                        }

                        mover.position = Vector3.MoveTowards(mover.position, wp.position, _shadowWalkSpeed * Time.deltaTime);
                    }
                    yield return null;
                }
            }
        }

        private void InitializeInitialState()
        {
            if (_clue01PillBottleObject != null) _clue01PillBottleObject.SetActive(true);
            if (_clue02ReceiptObject != null) _clue02ReceiptObject.SetActive(false);
            if (_clue03LunchBoxObject != null) _clue03LunchBoxObject.SetActive(false);
            if (_hallwayShadow != null) _hallwayShadow.SetActive(false);
            if (_doorCrackShadow != null) _doorCrackShadow.SetActive(false);
            if (_shadowWithLunchbox != null) _shadowWithLunchbox.SetActive(false);
            if (_shadowHeldLunchboxVisual != null) _shadowHeldLunchboxVisual.SetActive(true);
            if (_bedroomDoorPivot != null) _bedroomDoorPivot.localRotation = Quaternion.Euler(_doorClosedLocalEuler);
        }

        private void ResolveReferences()
        {
            if (_phoneMonitor == null) _phoneMonitor = FindFirstObjectByType<PhoneMonitorController>();
            if (_clueReaderUI == null) _clueReaderUI = ClueReaderUI.Instance != null ? ClueReaderUI.Instance : FindFirstObjectByType<ClueReaderUI>();
            if (_closetHideSpot == null) _closetHideSpot = FindFirstObjectByType<ClosetHideSpot>();
        }

        private void TrySubscribeEvents()
        {
            if (_isSubscribed)
            {
                return;
            }

            if (_phoneMonitor != null)
            {
                _phoneMonitor.OnSignalRefreshed += HandlePhoneSignalRefreshed;
            }

            if (_clueReaderUI != null)
            {
                _clueReaderUI.OnClueClosed += HandleClueClosed;
            }

            if (_doorApproachTrigger != null)
            {
                _doorApproachTrigger.OnZoneTriggered += TriggerDoorApproach;
            }

            _isSubscribed = true;
        }

        private void UnsubscribeEvents()
        {
            if (!_isSubscribed)
            {
                return;
            }

            if (_phoneMonitor != null)
            {
                _phoneMonitor.OnSignalRefreshed -= HandlePhoneSignalRefreshed;
            }

            if (_clueReaderUI != null)
            {
                _clueReaderUI.OnClueClosed -= HandleClueClosed;
            }

            if (_doorApproachTrigger != null)
            {
                _doorApproachTrigger.OnZoneTriggered -= TriggerDoorApproach;
            }

            _isSubscribed = false;
        }

        private void PlayOneShot(AudioClip clip, float volume)
        {
            if (clip == null)
            {
                return;
            }

            if (_audioSource != null)
            {
                _audioSource.PlayOneShot(clip, volume);
            }
            else
            {
                AudioSource.PlayClipAtPoint(clip, transform.position, volume);
            }
        }

        private void OnDrawGizmos()
        {
            DrawWaypointChain(_enterBedroomWaypoints, new Color(1f, 0.35f, 0.2f, 0.9f));
            DrawWaypointChain(_exitBedroomWaypoints, new Color(0.25f, 0.85f, 1f, 0.9f));
        }

        private static void DrawWaypointChain(Transform[] waypoints, Color color)
        {
            if (waypoints == null || waypoints.Length == 0)
            {
                return;
            }

            Gizmos.color = color;
            Transform prev = null;
            for (int i = 0; i < waypoints.Length; i++)
            {
                Transform wp = waypoints[i];
                if (wp == null)
                {
                    continue;
                }

                Gizmos.DrawSphere(wp.position, 0.12f);
                if (prev != null)
                {
                    Gizmos.DrawLine(prev.position, wp.position);
                }
                prev = wp;
            }
        }
    }
}
