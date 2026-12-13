using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using HorrorGame.Core;
using HorrorGame.Player;

namespace HorrorGame.HorrorModules
{
    /// <summary>
    /// 生活化锁门/工具/通电/诱饵机关类型。
    /// </summary>
    public enum LockInteractionType
    {
        KeyUnlock = 0,
        ToolPryOrUnscrew = 1,
        FusePowerRestore = 2,
        BaitDistraction = 3
    }

    /// <summary>
    /// 带锁门/机关交互组件（实现 IInteractable）：
    /// 支持钥匙开锁、螺丝刀拆锁、保险丝通电与食物诱饵调虎离山（无 NavMesh，纯路径点插值驱动目标移开）。
    /// </summary>
    public class LockedDoorOrGate : MonoBehaviour, IInteractable
    {
        [Header("Lock & Required Item")]
        [SerializeField] private LockInteractionType _interactionType = LockInteractionType.KeyUnlock;
        [Tooltip("所需道具 ID（与 CollectibleKeyItem._itemId 一致；留空则可直接触发）。")]
        [SerializeField] private string _requiredItemId = "Key_KidsRoom";
        [SerializeField] private bool _consumeItemOnUse = true;

        [Header("Prompts & Monologues (Configured in Inspector)")]
        [SerializeField] private string _lockedPromptText = "[E] Locked";
        [SerializeField] private string _unlockWithItemPromptText = "[E] Unlock";
        [TextArea(2, 4)]
        [SerializeField] private string _missingItemMonologue = string.Empty;
        [TextArea(2, 4)]
        [SerializeField] private string _unlockedMonologue = string.Empty;
        [SerializeField, Min(0.5f)] private float _monologueDuration = 4.2f;

        [Header("Door Pivot / Toggle Targets")]
        [SerializeField] private Transform _doorPivot = null;
        [SerializeField] private Vector3 _openLocalEuler = new Vector3(0f, -85f, 0f);
        [SerializeField, Min(0.1f)] private float _openDuration = 0.7f;
        [Tooltip("启用后，纯水平旋转的门扇解锁时始终朝远离主角方向推开；箱盖类（含 X/Z 轴旋转）自动保持原方向。")]
        [SerializeField] private bool _alwaysPushAwayFromPlayer = true;
        [SerializeField] private GameObject[] _objectsToDisableOnUnlock = null;
        [SerializeField] private GameObject[] _objectsToEnableOnUnlock = null;
        [SerializeField] private Light[] _lightsToEnableOnUnlock = null;

        [Header("Bait Distraction Waypoints (No NavMesh)")]
        [SerializeField] private Transform _distractedTarget = null;
        [SerializeField] private Transform[] _distractionWaypoints = null;
        [SerializeField, Min(0.2f)] private float _distractionMoveSpeed = 2.4f;

        [Header("Audio & Events")]
        [SerializeField] private AudioSource _audioSource = null;
        [SerializeField] private AudioClip _lockedClip = null;
        [SerializeField] private AudioClip _unlockSuccessClip = null;
        [SerializeField, Range(0f, 1f)] private float _audioVolume = 0.85f;
        [SerializeField] private UnityEvent _onLockedAttempt = null;
        [SerializeField] private UnityEvent _onUnlocked = null;

        private bool _isUnlocked;
        private Vector3 _closedLocalEuler;
        private Vector3 _leafLocalCenterOffset;
        private Coroutine _doorCoroutine;
        private Coroutine _distractCoroutine;

        public LockInteractionType InteractionType => _interactionType;
        public bool IsUnlocked => _isUnlocked;

        /// <summary>成功解锁/通电/引开目标事件</summary>
        public event Action OnUnlocked;

        private void Awake()
        {
            if (_doorPivot != null)
            {
                _closedLocalEuler = _doorPivot.localEulerAngles;
                _leafLocalCenterOffset = SimpleHingedDoor.ComputeLeafLocalCenterOffset(_doorPivot, transform);
            }
        }

        private void OnDisable()
        {
            if (_doorCoroutine != null)
            {
                StopCoroutine(_doorCoroutine);
                _doorCoroutine = null;
            }

            if (_distractCoroutine != null)
            {
                StopCoroutine(_distractCoroutine);
                _distractCoroutine = null;
            }
        }

        /// <summary>
        /// 根据玩家是否拥有目标道具返回对应准星提示文本；已解锁则返回 null。
        /// </summary>
        public string GetPromptText()
        {
            if (_isUnlocked)
            {
                return null;
            }

            return HasRequiredItem() ? _unlockWithItemPromptText : _lockedPromptText;
        }

        /// <summary>
        /// 玩家按交互键时检查道具，缺道具播报提示，持有所需道具则执行对应机关逻辑。
        /// </summary>
        public void OnInteract(PlayerInteraction interactor)
        {
            if (_isUnlocked)
            {
                return;
            }

            if (!HasRequiredItem())
            {
                PlayClip(_lockedClip);
                if (GameDirector.Instance != null && !string.IsNullOrWhiteSpace(_missingItemMonologue))
                {
                    GameDirector.Instance.RequestMonologue(_missingItemMonologue, _monologueDuration);
                }
                _onLockedAttempt?.Invoke();
                return;
            }

            if (_consumeItemOnUse && !string.IsNullOrWhiteSpace(_requiredItemId))
            {
                ResolveInventory()?.ConsumeItem(_requiredItemId);
            }

            _isUnlocked = true;
            PlayClip(_unlockSuccessClip);
            ApplyUnlockVisuals();

            if (_doorPivot != null)
            {
                Quaternion endRot = ResolveUnlockRotation(interactor != null ? interactor.transform : null);
                _doorCoroutine = StartCoroutine(SwingDoorRoutine(endRot));
            }

            if (_distractedTarget != null && _distractionWaypoints != null && _distractionWaypoints.Length > 0)
            {
                _distractCoroutine = StartCoroutine(MoveTargetAlongWaypointsRoutine());
            }

            if (GameDirector.Instance != null && !string.IsNullOrWhiteSpace(_unlockedMonologue))
            {
                GameDirector.Instance.RequestMonologue(_unlockedMonologue, _monologueDuration);
            }

            OnUnlocked?.Invoke();
            _onUnlocked?.Invoke();
        }

        private bool HasRequiredItem()
        {
            if (string.IsNullOrWhiteSpace(_requiredItemId))
            {
                return true;
            }

            SimpleInventory inventory = ResolveInventory();
            return inventory != null && inventory.HasItem(_requiredItemId);
        }

        private SimpleInventory ResolveInventory()
        {
            if (SimpleInventory.Instance != null)
            {
                return SimpleInventory.Instance;
            }

            return FindFirstObjectByType<SimpleInventory>();
        }

        private void ApplyUnlockVisuals()
        {
            if (_objectsToDisableOnUnlock != null)
            {
                for (int i = 0; i < _objectsToDisableOnUnlock.Length; i++)
                {
                    if (_objectsToDisableOnUnlock[i] != null)
                    {
                        _objectsToDisableOnUnlock[i].SetActive(false);
                    }
                }
            }

            if (_objectsToEnableOnUnlock != null)
            {
                for (int i = 0; i < _objectsToEnableOnUnlock.Length; i++)
                {
                    if (_objectsToEnableOnUnlock[i] != null)
                    {
                        _objectsToEnableOnUnlock[i].SetActive(true);
                    }
                }
            }

            if (_lightsToEnableOnUnlock != null)
            {
                for (int i = 0; i < _lightsToEnableOnUnlock.Length; i++)
                {
                    if (_lightsToEnableOnUnlock[i] != null)
                    {
                        _lightsToEnableOnUnlock[i].enabled = true;
                    }
                }
            }
        }

        private Quaternion ResolveUnlockRotation(Transform interactorTransform)
        {
            bool isPureHorizontalDoor = Mathf.Abs(_openLocalEuler.y) > 1f
                && Mathf.Abs(_openLocalEuler.x) < 1f
                && Mathf.Abs(_openLocalEuler.z) < 1f;

            if (_alwaysPushAwayFromPlayer && isPureHorizontalDoor && interactorTransform != null)
            {
                return SimpleHingedDoor.ComputePushAwayYRotation(
                    _doorPivot,
                    _closedLocalEuler,
                    _openLocalEuler,
                    _leafLocalCenterOffset,
                    interactorTransform);
            }

            return Quaternion.Euler(_openLocalEuler);
        }

        private IEnumerator SwingDoorRoutine(Quaternion endRot)
        {
            Quaternion startRot = _doorPivot.localRotation;
            float elapsed = 0f;

            while (elapsed < _openDuration)
            {
                if (GameDirector.Instance == null || !GameDirector.Instance.IsPaused)
                {
                    elapsed += Time.deltaTime;
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / _openDuration));
                    _doorPivot.localRotation = Quaternion.Slerp(startRot, endRot, t);
                }
                yield return null;
            }

            _doorPivot.localRotation = endRot;
            _doorCoroutine = null;
        }

        private IEnumerator MoveTargetAlongWaypointsRoutine()
        {
            for (int i = 0; i < _distractionWaypoints.Length; i++)
            {
                Transform wp = _distractionWaypoints[i];
                if (wp == null)
                {
                    continue;
                }

                while (Vector3.Distance(_distractedTarget.position, wp.position) > 0.06f)
                {
                    if (GameDirector.Instance == null || !GameDirector.Instance.IsPaused)
                    {
                        Vector3 dir = wp.position - _distractedTarget.position;
                        dir.y = 0f;
                        if (dir.sqrMagnitude > 0.0001f)
                        {
                            Quaternion lookRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
                            _distractedTarget.rotation = Quaternion.RotateTowards(_distractedTarget.rotation, lookRot, 360f * Time.deltaTime);
                        }

                        _distractedTarget.position = Vector3.MoveTowards(
                            _distractedTarget.position,
                            wp.position,
                            _distractionMoveSpeed * Time.deltaTime);
                    }
                    yield return null;
                }
            }

            _distractCoroutine = null;
        }

        private void PlayClip(AudioClip clip)
        {
            if (clip == null)
            {
                return;
            }

            if (_audioSource != null)
            {
                _audioSource.PlayOneShot(clip, _audioVolume);
            }
            else
            {
                AudioSource.PlayClipAtPoint(clip, transform.position, _audioVolume);
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = _isUnlocked
                ? new Color(0.25f, 0.95f, 0.45f, 0.9f)
                : new Color(1f, 0.32f, 0.25f, 0.9f);
            Gizmos.DrawWireCube(transform.position, new Vector3(0.45f, 0.45f, 0.45f));

            if (_distractionWaypoints != null && _distractionWaypoints.Length > 0)
            {
                Gizmos.color = new Color(1f, 0.78f, 0.2f, 0.9f);
                Vector3 prev = _distractedTarget != null ? _distractedTarget.position : transform.position;
                for (int i = 0; i < _distractionWaypoints.Length; i++)
                {
                    Transform wp = _distractionWaypoints[i];
                    if (wp == null)
                    {
                        continue;
                    }

                    Gizmos.DrawLine(prev, wp.position);
                    Gizmos.DrawWireSphere(wp.position, 0.16f);
                    prev = wp.position;
                }
            }

#if UNITY_EDITOR
            UnityEditor.Handles.Label(
                transform.position + Vector3.up * 0.4f,
                $"{name}\n[{_interactionType} | Need: {_requiredItemId}]");
#endif
        }
    }
}
