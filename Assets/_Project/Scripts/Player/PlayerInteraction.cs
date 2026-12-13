using System;
using UnityEngine;
using UnityEngine.InputSystem;
using HorrorGame.Core;

namespace HorrorGame.Player
{
    /// <summary>
    /// 玩家主摄像机中心 Raycast 交互系统：检测 Interactable 层目标并调用 IInteractable.GetPromptText / OnInteract。
    /// </summary>
    public class PlayerInteraction : MonoBehaviour
    {
        [Header("Raycast Settings")]
        [Tooltip("用于发射交互射线的摄像机（留空则自动查找子物体或 Camera.main）。")]
        [SerializeField] private Camera _raycastCamera = null;
        [SerializeField, Min(0.3f)] private float _interactionDistance = 2.5f;
        [Tooltip("留空（Nothing）时将在 Awake 自动解析下方的默认 Interactable 图层名。")]
        [SerializeField] private LayerMask _interactionLayerMask = 0;
        [SerializeField] private string _defaultInteractableLayerName = "Interactable";
        [SerializeField] private QueryTriggerInteraction _triggerInteraction = QueryTriggerInteraction.Collide;

        [Header("Input (New Input System)")]
        [SerializeField] private InputActionReference _interactAction = null;
        [SerializeField] private Key _interactKey = Key.E;

        [Header("Phone Coupling")]
        [Tooltip("举起手机时默认屏蔽常规场景交互，防止按 E 切换监控机位时误触物体。")]
        [SerializeField] private PhoneMonitorController _phoneMonitor = null;
        [SerializeField] private bool _disableWhilePhoneRaised = true;

        private bool _ownsInteractEnable;
        private Vector3 _lastDebugHitPoint;
        private bool _hasDebugHit;

        public IInteractable CurrentTarget { get; private set; }
        public string CurrentPrompt { get; private set; } = string.Empty;
        public bool HasValidTarget => IsTargetAlive(CurrentTarget) && _currentTargetInteractable;

        private bool _currentTargetInteractable;

        /// <summary>准星聚焦目标或提示文本变化时触发：(target, prompt)</summary>
        public event Action<IInteractable, string> OnFocusChanged;

        /// <summary>玩家成功执行一次交互时触发：(interactedTarget)</summary>
        public event Action<IInteractable> OnInteracted;

        private void Awake()
        {
            if (_raycastCamera == null)
            {
                _raycastCamera = GetComponentInChildren<Camera>();
                if (_raycastCamera == null)
                {
                    _raycastCamera = Camera.main;
                }
            }

            if (_phoneMonitor == null)
            {
                _phoneMonitor = GetComponentInChildren<PhoneMonitorController>();
            }

            if (_interactionLayerMask.value == 0)
            {
                int interactableMask = LayerMask.GetMask(_defaultInteractableLayerName);
                if (interactableMask != 0)
                {
                    _interactionLayerMask = interactableMask;
                }
                else
                {
                    Debug.LogWarning(
                        $"[PlayerInteraction] Layer '{_defaultInteractableLayerName}' not found; falling back to DefaultRaycastLayers.",
                        this);
                    _interactionLayerMask = Physics.DefaultRaycastLayers;
                }
            }
        }

        private void OnEnable()
        {
            if (_interactAction != null && _interactAction.action != null && !_interactAction.action.enabled)
            {
                _interactAction.action.Enable();
                _ownsInteractEnable = true;
            }
        }

        private void OnDisable()
        {
            if (_ownsInteractEnable && _interactAction != null && _interactAction.action != null)
            {
                _interactAction.action.Disable();
            }
            _ownsInteractEnable = false;

            ClearCurrentFocus();
        }

        private void Update()
        {
            if (!CanAttemptInteraction())
            {
                ClearCurrentFocus();
                return;
            }

            UpdateFocusTarget();

            if (HasValidTarget && ReadInteractPressedThisFrame())
            {
                IInteractable targetToInteract = CurrentTarget;
                targetToInteract.OnInteract(this);
                OnInteracted?.Invoke(targetToInteract);

                if (!IsTargetAlive(CurrentTarget))
                {
                    ClearCurrentFocus();
                }
                else
                {
                    string nextPrompt = CurrentTarget.GetPromptText();
                    if (nextPrompt == null)
                    {
                        ClearCurrentFocus();
                    }
                    else if (!string.Equals(CurrentPrompt, nextPrompt, StringComparison.Ordinal))
                    {
                        CurrentPrompt = nextPrompt;
                        OnFocusChanged?.Invoke(CurrentTarget, CurrentPrompt);
                    }
                }
            }
        }

        /// <summary>
        /// 强制清除当前聚焦目标并通知 UI 隐藏提示。
        /// </summary>
        public void ClearCurrentFocus()
        {
            _hasDebugHit = false;

            bool hadState = CurrentTarget != null || !string.IsNullOrEmpty(CurrentPrompt) || _currentTargetInteractable;
            CurrentTarget = null;
            CurrentPrompt = string.Empty;
            _currentTargetInteractable = false;

            if (hadState)
            {
                OnFocusChanged?.Invoke(null, string.Empty);
            }
        }

        private bool CanAttemptInteraction()
        {
            if (_raycastCamera == null)
            {
                return false;
            }

            if (GameDirector.Instance != null)
            {
                if (GameDirector.Instance.IsPaused || GameDirector.Instance.IsInputLocked(PlayerInputLock.Interact))
                {
                    return false;
                }
            }

            if (_disableWhilePhoneRaised && _phoneMonitor != null && _phoneMonitor.IsPhoneRaised)
            {
                return false;
            }

            return true;
        }

        private void UpdateFocusTarget()
        {
            Ray ray = new Ray(_raycastCamera.transform.position, _raycastCamera.transform.forward);
            bool hitAnything = Physics.Raycast(ray, out RaycastHit hit, _interactionDistance, _interactionLayerMask, _triggerInteraction);

            IInteractable nextTarget = null;
            string nextPrompt = null;

            if (hitAnything && hit.collider != null)
            {
                _hasDebugHit = true;
                _lastDebugHitPoint = hit.point;

                IInteractable candidate = ResolveInteractable(hit.collider);
                if (IsTargetAlive(candidate))
                {
                    nextPrompt = candidate.GetPromptText();
                    if (nextPrompt != null)
                    {
                        nextTarget = candidate;
                    }
                }
            }
            else
            {
                _hasDebugHit = false;
            }

            if (!ReferenceEquals(CurrentTarget, nextTarget))
            {
                CurrentTarget = nextTarget;
                _currentTargetInteractable = nextTarget != null;
                CurrentPrompt = nextPrompt ?? string.Empty;
                OnFocusChanged?.Invoke(CurrentTarget, CurrentPrompt);
            }
            else if (nextTarget != null && !string.Equals(CurrentPrompt, nextPrompt, StringComparison.Ordinal))
            {
                CurrentPrompt = nextPrompt;
                OnFocusChanged?.Invoke(CurrentTarget, CurrentPrompt);
            }
            else if (CurrentTarget != null && !IsTargetAlive(CurrentTarget))
            {
                ClearCurrentFocus();
            }
        }

        private bool ReadInteractPressedThisFrame()
        {
            if (_interactAction != null && _interactAction.action != null)
            {
                return _interactAction.action.WasPressedThisFrame();
            }

            Keyboard keyboard = Keyboard.current;
            return keyboard != null && keyboard[_interactKey].wasPressedThisFrame;
        }

        private static IInteractable ResolveInteractable(Collider hitCollider)
        {
            IInteractable direct = hitCollider.GetComponent<IInteractable>();
            if (direct != null)
            {
                return direct;
            }

            return hitCollider.GetComponentInParent<IInteractable>();
        }

        private static bool IsTargetAlive(IInteractable target)
        {
            if (target == null)
            {
                return false;
            }

            if (target is UnityEngine.Object unityObj)
            {
                return unityObj != null;
            }

            return true;
        }

        private void OnDrawGizmosSelected()
        {
            if (_raycastCamera == null)
            {
                return;
            }

            Vector3 origin = _raycastCamera.transform.position;
            Vector3 direction = _raycastCamera.transform.forward;

            Gizmos.color = HasValidTarget ? Color.green : Color.cyan;
            Gizmos.DrawRay(origin, direction * _interactionDistance);

            if (_hasDebugHit)
            {
                Gizmos.DrawWireSphere(_lastDebugHitPoint, 0.04f);
            }
        }
    }
}
