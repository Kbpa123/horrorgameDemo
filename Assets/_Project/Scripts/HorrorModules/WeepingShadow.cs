using System;
using UnityEngine;
using UnityEngine.Events;
using HorrorGame.Core;

namespace HorrorGame.HorrorModules
{
    /// <summary>
    /// “一二三木头人”黑影追击机关（无 NavMesh，纯路径点插值驱动）：
    /// 通过主摄像机前向夹角点积 + 遮挡射线 + 手电筒开关状态判定是否被玩家注视；
    /// 未被注视或手电筒关闭时沿预设 Transform[] 路径点平滑逼近，被注视时立即僵直静止。
    /// </summary>
    public class WeepingShadow : MonoBehaviour
    {
        private readonly RaycastHit[] _occlusionHits = new RaycastHit[8];

        [Header("Activation & Stage Sync")]
        [SerializeField] private bool _activeOnStart = false;
        [SerializeField] private bool _autoActivateOnStage = true;
        [SerializeField] private StoryStage _activationStage = StoryStage.Stage05_FakeJumpscareAndStatue;

        [Header("Vision & Flashlight Detection")]
        [SerializeField] private Camera _playerCamera = null;
        [Tooltip("可选：玩家手电筒光源；若已赋值且处于关闭状态，则视为未被看到，黑影可继续移动。")]
        [SerializeField] private Light _playerFlashlight = null;
        [SerializeField] private bool _requireFlashlightOnToFreeze = true;
        [SerializeField, Range(5f, 89f)] private float _viewHalfAngleDegrees = 42f;
        [SerializeField, Min(1f)] private float _maxDetectionDistance = 28f;
        [SerializeField] private LayerMask _occlusionMask = ~0;
        [SerializeField] private Vector3 _visibilityCheckOffset = new Vector3(0f, 1.3f, 0f);

        [Header("Waypoint Movement (No NavMesh)")]
        [SerializeField] private Transform[] _waypoints = null;
        [SerializeField] private Transform _playerTarget = null;
        [SerializeField] private bool _chasePlayerAfterWaypoints = true;
        [SerializeField, Min(0.1f)] private float _moveSpeed = 3.2f;
        [SerializeField, Min(10f)] private float _rotationSpeedDegPerSec = 360f;
        [SerializeField, Min(0.02f)] private float _waypointReachThreshold = 0.15f;
        [SerializeField] private bool _keepVerticalPosition = true;
        [SerializeField, Min(0.2f)] private float _catchDistance = 1.15f;

        [Header("Audio & Events")]
        [SerializeField] private bool _triggerDirectorOnPlayerCaught = true;
        [SerializeField] private AudioSource _movementAudio = null;
        [SerializeField] private UnityEvent _onFrozen = null;
        [SerializeField] private UnityEvent _onResumedMove = null;
        [SerializeField] private UnityEvent _onCaughtPlayer = null;

        private int _currentWaypointIndex;
        private bool _isActive;
        private bool _hasCaughtPlayer;
        private bool _isSubscribedToDirector;
        private Vector3 _initialPosition;
        private Quaternion _initialRotation;

        public bool IsActive => _isActive;
        public bool IsObserved { get; private set; }
        public bool IsFrozen { get; private set; }
        public int CurrentWaypointIndex => _currentWaypointIndex;

        /// <summary>注视僵直状态变化事件：(isFrozen)</summary>
        public event Action<bool> OnFreezeStateChanged;

        /// <summary>黑影追上玩家事件</summary>
        public event Action OnPlayerCaught;

        private void Awake()
        {
            _initialPosition = transform.position;
            _initialRotation = transform.rotation;

            if (_playerCamera == null)
            {
                _playerCamera = Camera.main;
            }

            if (_playerTarget == null && _playerCamera != null)
            {
                _playerTarget = _playerCamera.transform.root;
            }

            _isActive = _activeOnStart;
        }

        private void OnEnable()
        {
            TrySubscribeDirector();
        }

        private void Start()
        {
            TrySubscribeDirector();

            if (_autoActivateOnStage
                && GameDirector.Instance != null
                && GameDirector.Instance.CurrentStage == _activationStage)
            {
                ActivateShadow();
            }
        }

        private void OnDisable()
        {
            UnsubscribeDirector();
            PauseMovementAudio();
        }

        private void Update()
        {
            if (!_isActive || _hasCaughtPlayer)
            {
                return;
            }

            if (GameDirector.Instance != null && GameDirector.Instance.IsPaused)
            {
                PauseMovementAudio();
                return;
            }

            bool observed = IsObservedByPlayer();
            IsObserved = observed;

            if (observed)
            {
                SetFrozenState(true);
                return;
            }

            SetFrozenState(false);
            AdvanceAlongPath();
            CheckCatchPlayer();
        }

        /// <summary>
        /// 激活黑影木头人追击。
        /// </summary>
        public void ActivateShadow()
        {
            _isActive = true;
            _hasCaughtPlayer = false;
        }

        /// <summary>
        /// 停用黑影并暂停移动音效。
        /// </summary>
        public void DeactivateShadow()
        {
            _isActive = false;
            SetFrozenState(false);
            PauseMovementAudio();
        }

        /// <summary>
        /// 重置黑影至初始位置与第 0 个路径点。
        /// </summary>
        public void ResetToStart()
        {
            _currentWaypointIndex = 0;
            _hasCaughtPlayer = false;
            IsObserved = false;
            IsFrozen = false;
            transform.SetPositionAndRotation(_initialPosition, _initialRotation);
            PauseMovementAudio();
        }

        /// <summary>
        /// 判断当前黑影是否处于玩家有效注视视野内（含手电筒、Dot 夹角与墙体遮挡检测）。
        /// </summary>
        public bool IsObservedByPlayer()
        {
            if (_playerCamera == null)
            {
                return false;
            }

            if (_requireFlashlightOnToFreeze && _playerFlashlight != null)
            {
                bool lightOn = _playerFlashlight.gameObject.activeInHierarchy
                    && _playerFlashlight.enabled
                    && _playerFlashlight.intensity > 0.01f;
                if (!lightOn)
                {
                    return false;
                }
            }

            Vector3 camPos = _playerCamera.transform.position;
            Vector3 targetCheckPos = transform.position + _visibilityCheckOffset;
            Vector3 toShadow = targetCheckPos - camPos;
            float distance = toShadow.magnitude;

            if (distance > _maxDetectionDistance)
            {
                return false;
            }

            if (distance <= 0.001f)
            {
                return true;
            }

            Vector3 dirToShadow = toShadow / distance;
            float cosThreshold = Mathf.Cos(_viewHalfAngleDegrees * Mathf.Deg2Rad);
            if (Vector3.Dot(_playerCamera.transform.forward, dirToShadow) < cosThreshold)
            {
                return false;
            }

            int hitCount = Physics.RaycastNonAlloc(
                camPos,
                dirToShadow,
                _occlusionHits,
                distance,
                _occlusionMask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hitCount; i++)
            {
                Collider hitCol = _occlusionHits[i].collider;
                if (hitCol == null)
                {
                    continue;
                }

                // 忽略黑影自身碰撞体及玩家自身碰撞体
                if (hitCol.transform.IsChildOf(transform))
                {
                    continue;
                }

                if (_playerTarget != null && hitCol.transform.IsChildOf(_playerTarget))
                {
                    continue;
                }

                if (_occlusionHits[i].distance < distance - 0.05f)
                {
                    return false;
                }
            }

            return true;
        }

        private void AdvanceAlongPath()
        {
            if (!TryGetNextDestination(out Vector3 destination))
            {
                PauseMovementAudio();
                return;
            }

            if (_keepVerticalPosition)
            {
                destination.y = transform.position.y;
            }

            Vector3 toDest = destination - transform.position;
            float dist = toDest.magnitude;

            if (dist > 0.001f)
            {
                Vector3 nextPos = Vector3.MoveTowards(transform.position, destination, _moveSpeed * Time.deltaTime);
                transform.position = nextPos;

                Vector3 lookDir = new Vector3(toDest.x, 0f, toDest.z);
                if (lookDir.sqrMagnitude > 0.0001f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
                    transform.rotation = Quaternion.RotateTowards(
                        transform.rotation,
                        targetRot,
                        _rotationSpeedDegPerSec * Time.deltaTime);
                }

                ResumeMovementAudio();
            }

            if (_waypoints != null
                && _currentWaypointIndex < _waypoints.Length
                && Vector3.Distance(transform.position, destination) <= _waypointReachThreshold)
            {
                _currentWaypointIndex++;
            }
        }

        private bool TryGetNextDestination(out Vector3 destination)
        {
            if (_waypoints != null)
            {
                while (_currentWaypointIndex < _waypoints.Length && _waypoints[_currentWaypointIndex] == null)
                {
                    _currentWaypointIndex++;
                }

                if (_currentWaypointIndex < _waypoints.Length)
                {
                    destination = _waypoints[_currentWaypointIndex].position;
                    return true;
                }
            }

            if (_chasePlayerAfterWaypoints && _playerTarget != null)
            {
                destination = _playerTarget.position;
                return true;
            }

            destination = transform.position;
            return false;
        }

        private void CheckCatchPlayer()
        {
            if (_playerTarget == null)
            {
                return;
            }

            Vector3 a = transform.position;
            Vector3 b = _playerTarget.position;
            if (_keepVerticalPosition)
            {
                b.y = a.y;
            }

            if (Vector3.Distance(a, b) <= _catchDistance)
            {
                _hasCaughtPlayer = true;
                PauseMovementAudio();

                if (_triggerDirectorOnPlayerCaught && GameDirector.Instance != null)
                {
                    GameDirector.Instance.TriggerPlayerCaught();
                }

                OnPlayerCaught?.Invoke();
                _onCaughtPlayer?.Invoke();
            }
        }

        private void SetFrozenState(bool frozen)
        {
            if (IsFrozen == frozen)
            {
                return;
            }

            IsFrozen = frozen;
            if (frozen)
            {
                PauseMovementAudio();
                _onFrozen?.Invoke();
            }
            else
            {
                _onResumedMove?.Invoke();
            }

            OnFreezeStateChanged?.Invoke(frozen);
        }

        private void ResumeMovementAudio()
        {
            if (_movementAudio != null && !_movementAudio.isPlaying)
            {
                _movementAudio.Play();
            }
        }

        private void PauseMovementAudio()
        {
            if (_movementAudio != null && _movementAudio.isPlaying)
            {
                _movementAudio.Pause();
            }
        }

        private void HandleDirectorStageChanged(StoryStage previousStage, StoryStage newStage)
        {
            if (!_autoActivateOnStage)
            {
                return;
            }

            if (newStage == _activationStage)
            {
                ActivateShadow();
            }
            else if (_isActive)
            {
                DeactivateShadow();
            }
        }

        private void TrySubscribeDirector()
        {
            if (_isSubscribedToDirector || GameDirector.Instance == null)
            {
                return;
            }

            GameDirector.Instance.OnStageChanged += HandleDirectorStageChanged;
            GameDirector.Instance.OnPlayerRespawned += ResetToStart;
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
                GameDirector.Instance.OnPlayerRespawned -= ResetToStart;
            }
            _isSubscribedToDirector = false;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = IsFrozen ? Color.cyan : new Color(0.95f, 0.18f, 0.22f, 0.9f);
            Gizmos.DrawWireSphere(transform.position + _visibilityCheckOffset, 0.35f);
            Gizmos.DrawWireSphere(transform.position, _catchDistance);

            if (_waypoints != null && _waypoints.Length > 0)
            {
                Gizmos.color = new Color(1f, 0.35f, 0.25f, 0.9f);
                Vector3 prev = transform.position;

                for (int i = 0; i < _waypoints.Length; i++)
                {
                    if (_waypoints[i] == null)
                    {
                        continue;
                    }

                    Vector3 wpPos = _waypoints[i].position;
                    Gizmos.DrawLine(prev, wpPos);
                    Gizmos.DrawSphere(wpPos, 0.16f);

#if UNITY_EDITOR
                    UnityEditor.Handles.Label(wpPos + Vector3.up * 0.35f, $"WP {i}");
#endif
                    prev = wpPos;
                }
            }

#if UNITY_EDITOR
            UnityEditor.Handles.Label(
                transform.position + _visibilityCheckOffset + Vector3.up * 0.55f,
                $"{name}\n[Angle: {_viewHalfAngleDegrees:F0}° | Frozen: {IsFrozen}]");
#endif
        }
    }
}
