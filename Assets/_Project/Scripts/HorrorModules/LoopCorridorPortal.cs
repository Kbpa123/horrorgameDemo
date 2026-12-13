using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using HorrorGame.Core;
using HorrorGame.Player;

namespace HorrorGame.HorrorModules
{
    /// <summary>
    /// 单次循环阶段的环境异变配置（在指定循环次数时切换诡异物件或替换材质）。
    /// </summary>
    [Serializable]
    public class LoopStageVariant
    {
        [Min(1)] public int triggerAtLoopCount = 1;
        public GameObject[] objectsToEnable;
        public GameObject[] objectsToDisable;
        public Renderer targetRenderer;
        [Min(0)] public int materialIndex = 0;
        public Material replacementMaterial;
        public UnityEvent onVariantApplied;
    }

    /// <summary>
    /// P.T. 无限循环走廊传送门：
    /// 玩家进入走廊尽头触发器时，先禁用 CharacterController 再计算相对偏移量无缝传回走廊起点；
    /// 每次循环累加计数并触发环境异变，达到目标循环次数后自动解锁通往卧室的门。
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class LoopCorridorPortal : MonoBehaviour
    {
        [Header("Loop Teleport Anchors")]
        [Tooltip("走廊起点锚点（必填，玩家将被无缝传送到此锚点对应位置）。")]
        [SerializeField] private Transform _corridorStartAnchor = null;
        [Tooltip("走廊尽头参考锚点（留空则使用本物体自身 Transform 计算相对偏移）。")]
        [SerializeField] private Transform _portalEntryAnchor = null;
        [SerializeField] private bool _preserveLateralOffset = true;
        [Tooltip("关闭时强制对齐起点锚点高度，防止因触发盒挂在半空导致玩家传送到地板下方。")]
        [SerializeField] private bool _preserveVerticalOffset = false;
        [SerializeField, Min(0.05f)] private float _retriggerCooldown = 0.5f;

        [Header("Loop Progression & Door Unlock")]
        [SerializeField, Min(1)] private int _requiredLoopCount = 3;
        [SerializeField] private bool _stopLoopingAfterUnlock = true;
        [SerializeField] private GameObject _lockedDoorBlocker = null;
        [SerializeField] private GameObject _unlockedDoorObject = null;
        [SerializeField] private List<LoopStageVariant> _loopVariants = new List<LoopStageVariant>();

        [Header("Stage Sync & Player Filter")]
        [SerializeField] private bool _requireSpecificStage = false;
        [SerializeField] private StoryStage _requiredStage = StoryStage.Stage06_PTLoopCorridor;
        [SerializeField] private bool _advanceStageOnUnlock = false;
        [SerializeField] private StoryStage _unlockTargetStage = StoryStage.Stage07_Finale;
        [SerializeField] private string _playerTag = "Player";
        [SerializeField] private bool _alsoMatchCharacterController = true;

        [Header("Events & Gizmos")]
        [SerializeField] private UnityEvent _onEachLoop = null;
        [SerializeField] private UnityEvent _onCorridorUnlocked = null;
        [SerializeField] private Color _gizmoColor = new Color(0.68f, 0.25f, 0.95f, 0.28f);

        private Collider _triggerCollider;
        private float _nextAllowedTriggerTime;

        public int CurrentLoopCount { get; private set; }
        public int RequiredLoopCount => _requiredLoopCount;
        public bool IsUnlocked { get; private set; }

        /// <summary>完成一次走廊循环事件：(currentLoopCount, requiredLoopCount)</summary>
        public event Action<int, int> OnLoopCompleted;

        /// <summary>达到目标循环次数并解锁房门事件</summary>
        public event Action OnCorridorUnlocked;

        private void Reset()
        {
            Collider col = GetComponent<Collider>();
            if (col != null)
            {
                col.isTrigger = true;
            }
        }

        private void Awake()
        {
            _triggerCollider = GetComponent<Collider>();
            if (_triggerCollider != null && !_triggerCollider.isTrigger)
            {
                _triggerCollider.isTrigger = true;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (IsUnlocked && _stopLoopingAfterUnlock)
            {
                return;
            }

            if (Time.time < _nextAllowedTriggerTime || !IsPlayerCollider(other))
            {
                return;
            }

            if (_requireSpecificStage
                && GameDirector.Instance != null
                && GameDirector.Instance.CurrentStage != _requiredStage)
            {
                return;
            }

            if (_corridorStartAnchor == null)
            {
                Debug.LogWarning("[LoopCorridorPortal] _corridorStartAnchor is not assigned.", this);
                return;
            }

            _nextAllowedTriggerTime = Time.time + _retriggerCooldown;

            TeleportPlayerToCorridorStart(other);

            CurrentLoopCount++;
            ApplyVariantsForLoop(CurrentLoopCount);

            OnLoopCompleted?.Invoke(CurrentLoopCount, _requiredLoopCount);
            _onEachLoop?.Invoke();

            if (!IsUnlocked && CurrentLoopCount >= _requiredLoopCount)
            {
                UnlockExitDoor();
            }
        }

        /// <summary>
        /// 重置循环计数与解锁状态（用于重玩）。
        /// </summary>
        public void ResetLoopState()
        {
            CurrentLoopCount = 0;
            IsUnlocked = false;
            _nextAllowedTriggerTime = 0f;

            if (_lockedDoorBlocker != null)
            {
                _lockedDoorBlocker.SetActive(true);
            }

            if (_unlockedDoorObject != null)
            {
                _unlockedDoorObject.SetActive(false);
            }
        }

        private void TeleportPlayerToCorridorStart(Collider playerCollider)
        {
            Transform playerTransform = playerCollider.transform;
            Transform entryAnchor = _portalEntryAnchor != null ? _portalEntryAnchor : transform;

            Vector3 worldOffset;
            float yawDelta;

            if (_preserveLateralOffset)
            {
                Vector3 localInEntry = entryAnchor.InverseTransformPoint(playerTransform.position);
                if (!_preserveVerticalOffset)
                {
                    localInEntry.y = 0f;
                }
                Vector3 targetWorldPos = _corridorStartAnchor.TransformPoint(localInEntry);
                worldOffset = targetWorldPos - playerTransform.position;
                yawDelta = Mathf.DeltaAngle(entryAnchor.eulerAngles.y, _corridorStartAnchor.eulerAngles.y);
            }
            else
            {
                worldOffset = _corridorStartAnchor.position - playerTransform.position;
                yawDelta = Mathf.DeltaAngle(playerTransform.eulerAngles.y, _corridorStartAnchor.eulerAngles.y);
            }

            FirstPersonController fpc = playerCollider.GetComponent<FirstPersonController>();
            if (fpc != null)
            {
                fpc.TeleportRelative(worldOffset, yawDelta);
                return;
            }

            CharacterController cc = playerCollider.GetComponent<CharacterController>();
            if (cc != null)
            {
                bool wasEnabled = cc.enabled;
                cc.enabled = false;
                playerTransform.position += worldOffset;
                if (!Mathf.Approximately(yawDelta, 0f))
                {
                    playerTransform.Rotate(Vector3.up, yawDelta, Space.World);
                }
                cc.enabled = wasEnabled;
            }
            else
            {
                playerTransform.position += worldOffset;
                if (!Mathf.Approximately(yawDelta, 0f))
                {
                    playerTransform.Rotate(Vector3.up, yawDelta, Space.World);
                }
            }
        }

        private void ApplyVariantsForLoop(int loopCount)
        {
            for (int i = 0; i < _loopVariants.Count; i++)
            {
                LoopStageVariant variant = _loopVariants[i];
                if (variant == null || variant.triggerAtLoopCount != loopCount)
                {
                    continue;
                }

                if (variant.objectsToEnable != null)
                {
                    for (int j = 0; j < variant.objectsToEnable.Length; j++)
                    {
                        if (variant.objectsToEnable[j] != null)
                        {
                            variant.objectsToEnable[j].SetActive(true);
                        }
                    }
                }

                if (variant.objectsToDisable != null)
                {
                    for (int j = 0; j < variant.objectsToDisable.Length; j++)
                    {
                        if (variant.objectsToDisable[j] != null)
                        {
                            variant.objectsToDisable[j].SetActive(false);
                        }
                    }
                }

                if (variant.targetRenderer != null && variant.replacementMaterial != null)
                {
                    Material[] mats = variant.targetRenderer.materials;
                    if (variant.materialIndex >= 0 && variant.materialIndex < mats.Length)
                    {
                        mats[variant.materialIndex] = variant.replacementMaterial;
                        variant.targetRenderer.materials = mats;
                    }
                }

                variant.onVariantApplied?.Invoke();
            }
        }

        private void UnlockExitDoor()
        {
            IsUnlocked = true;

            if (_lockedDoorBlocker != null)
            {
                _lockedDoorBlocker.SetActive(false);
            }

            if (_unlockedDoorObject != null)
            {
                _unlockedDoorObject.SetActive(true);
            }

            if (_advanceStageOnUnlock && GameDirector.Instance != null)
            {
                GameDirector.Instance.TransitionToStage(_unlockTargetStage);
            }

            OnCorridorUnlocked?.Invoke();
            _onCorridorUnlocked?.Invoke();
        }

        private bool IsPlayerCollider(Collider other)
        {
            if (other == null)
            {
                return false;
            }

            if (!string.IsNullOrEmpty(_playerTag) && other.CompareTag(_playerTag))
            {
                return true;
            }

            return _alsoMatchCharacterController && other.GetComponent<CharacterController>() != null;
        }

        private void OnDrawGizmos()
        {
            Collider col = _triggerCollider != null ? _triggerCollider : GetComponent<Collider>();
            Matrix4x4 previousMatrix = Gizmos.matrix;
            Color previousColor = Gizmos.color;

            if (col != null)
            {
                Color wireColor = new Color(_gizmoColor.r, _gizmoColor.g, _gizmoColor.b, 0.95f);
                Gizmos.matrix = transform.localToWorldMatrix;

                if (col is BoxCollider box)
                {
                    Gizmos.color = _gizmoColor;
                    Gizmos.DrawCube(box.center, box.size);
                    Gizmos.color = wireColor;
                    Gizmos.DrawWireCube(box.center, box.size);
                }
                else if (col is SphereCollider sphere)
                {
                    Gizmos.color = _gizmoColor;
                    Gizmos.DrawSphere(sphere.center, sphere.radius);
                    Gizmos.color = wireColor;
                    Gizmos.DrawWireSphere(sphere.center, sphere.radius);
                }
                else
                {
                    Gizmos.color = wireColor;
                    Gizmos.DrawWireCube(Vector3.zero, Vector3.one);
                }
            }

            Gizmos.matrix = previousMatrix;

            Transform entry = _portalEntryAnchor != null ? _portalEntryAnchor : transform;
            if (_corridorStartAnchor != null)
            {
                Gizmos.color = Color.magenta;
                Gizmos.DrawLine(entry.position, _corridorStartAnchor.position);
                Gizmos.color = Color.green;
                Gizmos.DrawWireSphere(_corridorStartAnchor.position, 0.35f);
                Gizmos.DrawRay(_corridorStartAnchor.position + Vector3.up * 1.2f, _corridorStartAnchor.forward * 1.4f);
            }

#if UNITY_EDITOR
            UnityEditor.Handles.Label(
                transform.position + Vector3.up * 0.8f,
                $"{name}\n[Loop: {CurrentLoopCount}/{_requiredLoopCount} | Unlocked: {IsUnlocked}]");
#endif

            Gizmos.color = previousColor;
        }
    }
}
