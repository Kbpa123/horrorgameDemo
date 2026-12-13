using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using HorrorGame.Core;
using HorrorGame.Player;

namespace HorrorGame.HorrorModules
{
    /// <summary>
    /// 躲衣柜与屏息机制（实现 IInteractable）：
    /// 按 E 钻入衣柜，锁定移动并将水平视角限制在 [-15, +15] 度模拟门缝偷看；
    /// 长按空格屏息压低呼吸与心跳音量，超过屏息上限会强制喘息；再次按 E 离开衣柜。
    /// </summary>
    public class ClosetHideSpot : MonoBehaviour, IInteractable
    {
        private const string ClosetLockOwnerKey = "ClosetHideSpot";

        [Header("Interaction & Anchors")]
        [SerializeField] private string _enterPromptText = "[E] Hide In Closet";
        [SerializeField] private bool _canHide = true;
        [Tooltip("柜内观察锚点（位置与朝向决定玩家躲入后正对门缝的视角）。")]
        [SerializeField] private Transform _insidePeekAnchor = null;
        [Tooltip("离开衣柜后的站位锚点（留空则返回进入前的位置）。")]
        [SerializeField] private Transform _exitAnchor = null;

        [Header("Peek Yaw Clamp (Degrees)")]
        [SerializeField] private float _minRelativeYaw = -10f;
        [SerializeField] private float _maxRelativeYaw = 10f;

        [Header("Breath Hold & Audio")]
        [SerializeField] private Key _holdBreathKey = Key.Space;
        [SerializeField] private Key _exitKey = Key.E;
        [SerializeField, Min(0.5f)] private float _maxHoldBreathDuration = 5f;
        [SerializeField, Min(0.1f)] private float _breathRecoveryRate = 1.6f;
        [SerializeField, Min(0.2f)] private float _gaspCooldownDuration = 2f;
        [SerializeField] private AudioSource _breathingAudio = null;
        [SerializeField] private AudioSource _heartbeatAudio = null;
        [SerializeField] private AudioSource _gaspOneShotAudio = null;
        [SerializeField] private AudioClip _gaspClip = null;
        [SerializeField, Range(0f, 1f)] private float _normalBreathVolume = 0.55f;
        [SerializeField, Range(0f, 1f)] private float _heldBreathVolume = 0.05f;
        [SerializeField, Range(0f, 1f)] private float _gaspBreathVolume = 0.95f;
        [SerializeField, Range(0f, 1f)] private float _normalHeartbeatVolume = 0.65f;
        [SerializeField, Range(0f, 1f)] private float _heldHeartbeatVolume = 0.15f;
        [SerializeField, Min(1f)] private float _volumeLerpSpeed = 8f;

        [Header("Events")]
        [SerializeField] private UnityEvent _onEnterCloset = null;
        [SerializeField] private UnityEvent _onExitCloset = null;
        [SerializeField] private UnityEvent _onBreathGasp = null;

        private FirstPersonController _cachedPlayer;
        private PhoneMonitorController _cachedPhone;
        private Vector3 _savedPreEntryPosition;
        private Quaternion _savedPreEntryRotation;
        private int _enterFrame = -1;
        private float _breathRemaining;
        private float _gaspCooldownTimer;

        public bool IsPlayerHiding { get; private set; }
        public bool IsHoldingBreath { get; private set; }
        public bool IsGaspingCooldown => _gaspCooldownTimer > 0f;
        public float BreathRemainingNormalized =>
            _maxHoldBreathDuration > 0f ? Mathf.Clamp01(_breathRemaining / _maxHoldBreathDuration) : 0f;

        /// <summary>躲藏状态变化事件：(isHiding)</summary>
        public event Action<bool> OnHideStateChanged;

        /// <summary>屏息余量变化事件：(normalized0To1, isHoldingBreath)</summary>
        public event Action<float, bool> OnBreathChanged;

        /// <summary>屏息超时触发喘息事件</summary>
        public event Action OnGaspTriggered;

        private void Awake()
        {
            _breathRemaining = _maxHoldBreathDuration;
        }

        private void OnDisable()
        {
            if (IsPlayerHiding)
            {
                ExitCloset(restorePosition: true);
            }
        }

        private void OnDestroy()
        {
            if (IsPlayerHiding)
            {
                ExitCloset(restorePosition: false);
            }
        }

        private void Update()
        {
            if (!IsPlayerHiding)
            {
                return;
            }

            if (Time.frameCount != _enterFrame
                && Keyboard.current != null
                && Keyboard.current[_exitKey].wasPressedThisFrame
                && (GameDirector.Instance == null || !GameDirector.Instance.IsPaused))
            {
                ExitCloset(restorePosition: true);
                return;
            }

            UpdateBreathAndAudio();
        }

        /// <summary>
        /// 返回准星聚焦提示文本；躲在柜内或禁用时返回 null。
        /// </summary>
        public string GetPromptText()
        {
            if (!_canHide || IsPlayerHiding)
            {
                return null;
            }

            return _enterPromptText;
        }

        /// <summary>
        /// 玩家按 E 交互钻入衣柜。
        /// </summary>
        public void OnInteract(PlayerInteraction interactor)
        {
            if (!_canHide || IsPlayerHiding || interactor == null)
            {
                return;
            }

            FirstPersonController controller = interactor.GetComponentInParent<FirstPersonController>();
            if (controller == null)
            {
                Debug.LogWarning("[ClosetHideSpot] FirstPersonController not found on interactor.", this);
                return;
            }

            EnterCloset(controller, interactor.GetComponentInChildren<PhoneMonitorController>());
        }

        /// <summary>
        /// 允许外部脚本动态开关该衣柜是否可躲入。
        /// </summary>
        public void SetCanHide(bool canHide)
        {
            _canHide = canHide;
        }

        /// <summary>
        /// 强制让玩家退出当前衣柜（例如被剧情中断）。
        /// </summary>
        public void ForceExitCloset()
        {
            if (IsPlayerHiding)
            {
                ExitCloset(restorePosition: true);
            }
        }

        private void EnterCloset(FirstPersonController controller, PhoneMonitorController phone)
        {
            _cachedPlayer = controller;
            _cachedPhone = phone != null ? phone : controller.GetComponentInChildren<PhoneMonitorController>();
            _savedPreEntryPosition = controller.transform.position;
            _savedPreEntryRotation = controller.transform.rotation;

            IsPlayerHiding = true;
            IsHoldingBreath = false;
            _enterFrame = Time.frameCount;
            _breathRemaining = _maxHoldBreathDuration;
            _gaspCooldownTimer = 0f;

            if (_cachedPhone != null && _cachedPhone.IsPhoneRaised)
            {
                _cachedPhone.ForceLowerPhone();
            }

            if (GameDirector.Instance != null)
            {
                GameDirector.Instance.AcquireInputLock(
                    ClosetLockOwnerKey,
                    PlayerInputLock.Movement | PlayerInputLock.Interact | PlayerInputLock.Phone);
            }

            Transform peekTarget = _insidePeekAnchor != null ? _insidePeekAnchor : transform;
            controller.TeleportTo(peekTarget.position, peekTarget.rotation, preserveVelocity: false);
            controller.SetYawClamp(peekTarget.eulerAngles.y, _minRelativeYaw, _maxRelativeYaw);

            StartHidingAudio();

            OnHideStateChanged?.Invoke(true);
            OnBreathChanged?.Invoke(BreathRemainingNormalized, false);
            _onEnterCloset?.Invoke();
        }

        private void ExitCloset(bool restorePosition)
        {
            IsPlayerHiding = false;
            IsHoldingBreath = false;
            _gaspCooldownTimer = 0f;

            StopHidingAudio();

            if (_cachedPlayer != null)
            {
                _cachedPlayer.ClearYawClamp();

                if (restorePosition)
                {
                    Vector3 targetPos = _exitAnchor != null ? _exitAnchor.position : _savedPreEntryPosition;
                    Quaternion targetRot = _exitAnchor != null ? _exitAnchor.rotation : _savedPreEntryRotation;
                    _cachedPlayer.TeleportTo(targetPos, targetRot, preserveVelocity: false);
                }
            }

            if (GameDirector.Instance != null)
            {
                GameDirector.Instance.ReleaseInputLock(ClosetLockOwnerKey);
            }

            _cachedPlayer = null;
            _cachedPhone = null;

            OnHideStateChanged?.Invoke(false);
            _onExitCloset?.Invoke();
        }

        private void UpdateBreathAndAudio()
        {
            if (GameDirector.Instance != null && GameDirector.Instance.IsPaused)
            {
                return;
            }

            if (_gaspCooldownTimer > 0f)
            {
                _gaspCooldownTimer = Mathf.Max(0f, _gaspCooldownTimer - Time.deltaTime);
            }

            bool wantsHold = _gaspCooldownTimer <= 0f
                && Keyboard.current != null
                && Keyboard.current[_holdBreathKey].isPressed;

            IsHoldingBreath = wantsHold;

            if (IsHoldingBreath)
            {
                _breathRemaining = Mathf.Max(0f, _breathRemaining - Time.deltaTime);
                if (_breathRemaining <= 0f)
                {
                    TriggerBreathExhaustionGasp();
                }
            }
            else
            {
                _breathRemaining = Mathf.Min(
                    _maxHoldBreathDuration,
                    _breathRemaining + _breathRecoveryRate * Time.deltaTime);
            }

            float targetBreathVol = IsHoldingBreath
                ? _heldBreathVolume
                : (IsGaspingCooldown ? _gaspBreathVolume : _normalBreathVolume);
            float targetHeartVol = IsHoldingBreath ? _heldHeartbeatVolume : _normalHeartbeatVolume;

            if (_breathingAudio != null)
            {
                _breathingAudio.volume = Mathf.Lerp(_breathingAudio.volume, targetBreathVol, Time.deltaTime * _volumeLerpSpeed);
            }

            if (_heartbeatAudio != null)
            {
                _heartbeatAudio.volume = Mathf.Lerp(_heartbeatAudio.volume, targetHeartVol, Time.deltaTime * _volumeLerpSpeed);
            }

            OnBreathChanged?.Invoke(BreathRemainingNormalized, IsHoldingBreath);
        }

        private void TriggerBreathExhaustionGasp()
        {
            IsHoldingBreath = false;
            _gaspCooldownTimer = _gaspCooldownDuration;

            if (_gaspClip != null)
            {
                AudioSource source = _gaspOneShotAudio != null ? _gaspOneShotAudio : _breathingAudio;
                if (source != null)
                {
                    source.PlayOneShot(_gaspClip, _gaspBreathVolume);
                }
                else
                {
                    AudioSource.PlayClipAtPoint(_gaspClip, transform.position, _gaspBreathVolume);
                }
            }

            OnGaspTriggered?.Invoke();
            _onBreathGasp?.Invoke();
        }

        private void StartHidingAudio()
        {
            if (_breathingAudio != null)
            {
                _breathingAudio.volume = _normalBreathVolume;
                if (!_breathingAudio.isPlaying)
                {
                    _breathingAudio.Play();
                }
            }

            if (_heartbeatAudio != null)
            {
                _heartbeatAudio.volume = _normalHeartbeatVolume;
                if (!_heartbeatAudio.isPlaying)
                {
                    _heartbeatAudio.Play();
                }
            }
        }

        private void StopHidingAudio()
        {
            if (_breathingAudio != null && _breathingAudio.isPlaying)
            {
                _breathingAudio.Stop();
            }

            if (_heartbeatAudio != null && _heartbeatAudio.isPlaying)
            {
                _heartbeatAudio.Stop();
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.95f, 0.72f, 0.20f, 0.9f);
            Gizmos.DrawWireCube(transform.position, new Vector3(0.9f, 2.0f, 0.9f));

            Transform peek = _insidePeekAnchor != null ? _insidePeekAnchor : transform;
            Vector3 eyePos = peek.position + Vector3.up * 1.5f;

            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(peek.position, 0.22f);
            Vector3 leftRay = Quaternion.Euler(0f, _minRelativeYaw, 0f) * peek.forward * 1.8f;
            Vector3 rightRay = Quaternion.Euler(0f, _maxRelativeYaw, 0f) * peek.forward * 1.8f;
            Gizmos.DrawRay(eyePos, leftRay);
            Gizmos.DrawRay(eyePos, rightRay);
            Gizmos.DrawLine(eyePos + leftRay, eyePos + rightRay);

            if (_exitAnchor != null)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawWireSphere(_exitAnchor.position, 0.22f);
                Gizmos.DrawLine(peek.position, _exitAnchor.position);
            }

#if UNITY_EDITOR
            UnityEditor.Handles.Label(
                transform.position + Vector3.up * 1.3f,
                $"{name}\n[Closet: Yaw {_minRelativeYaw:F0}°..+{_maxRelativeYaw:F0}°]");
#endif
        }
    }
}
