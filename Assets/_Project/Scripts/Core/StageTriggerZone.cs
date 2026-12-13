using System;
using UnityEngine;
using UnityEngine.Events;

namespace HorrorGame.Core
{
    /// <summary>
    /// 线性阶段碰撞触发器：
    /// 玩家进入后校验当前 StoryStage，广播配置的独白台词并推进到下一阶段（附带完整 Gizmos 可视化）。
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class StageTriggerZone : MonoBehaviour
    {
        [Header("Stage Validation & Transition")]
        [SerializeField] private bool _requireSpecificStage = true;
        [SerializeField] private StoryStage _requiredStage = StoryStage.Stage01_WakeUp;
        [SerializeField] private bool _advanceStageOnTrigger = true;
        [Tooltip("勾选后跳转到下方指定 _targetStage；不勾选则按 GameDirector 线性顺序自动推进。")]
        [SerializeField] private bool _useExplicitTargetStage = false;
        [SerializeField] private StoryStage _targetStage = StoryStage.Stage02_MonitorSpotDiff;
        [Tooltip("推进到 Stage07_Finale 时是否自动开启 15 秒撞门倒计时。")]
        [SerializeField] private bool _startFinaleCountdownOnStage07 = true;
        [SerializeField] private bool _triggerOnce = true;

        [Header("Player Detection")]
        [SerializeField] private string _playerTag = "Player";
        [SerializeField] private bool _alsoMatchCharacterController = true;

        [Header("Inner Monologue (Configured in Inspector)")]
        [TextArea(2, 4)]
        [SerializeField] private string _monologueText = string.Empty;
        [SerializeField, Min(0.5f)] private float _monologueDuration = 4f;

        [Header("Events & Scene Gizmos")]
        [SerializeField] private UnityEvent _onTriggered = null;
        [SerializeField] private Color _gizmoColor = new Color(0.15f, 0.85f, 1f, 0.28f);

        private Collider _triggerCollider;
        private bool _hasTriggered;

        public bool HasTriggered => _hasTriggered;

        /// <summary>触发区域被有效激活时广播 C# 事件</summary>
        public event Action OnZoneTriggered;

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
            if (_triggerOnce && _hasTriggered)
            {
                return;
            }

            if (!IsPlayerCollider(other))
            {
                return;
            }

            GameDirector director = GameDirector.Instance;
            if (director == null)
            {
                Debug.LogWarning("[StageTriggerZone] GameDirector.Instance is null.", this);
                return;
            }

            if (_requireSpecificStage && director.CurrentStage != _requiredStage)
            {
                return;
            }

            _hasTriggered = true;

            if (!string.IsNullOrWhiteSpace(_monologueText))
            {
                director.RequestMonologue(_monologueText, _monologueDuration);
            }

            if (_advanceStageOnTrigger)
            {
                if (_useExplicitTargetStage)
                {
                    if (_targetStage == StoryStage.Stage07_Finale && _startFinaleCountdownOnStage07)
                    {
                        director.StartFinaleCountdown();
                    }
                    else
                    {
                        director.TransitionToStage(_targetStage);
                    }
                }
                else
                {
                    director.AdvanceToNextStage();
                    if (_startFinaleCountdownOnStage07
                        && director.CurrentStage == StoryStage.Stage07_Finale
                        && !director.IsFinaleCountdownActive)
                    {
                        director.StartFinaleCountdown();
                    }
                }
            }

            OnZoneTriggered?.Invoke();
            _onTriggered?.Invoke();
        }

        /// <summary>
        /// 重置触发状态，供循环走廊或重新游玩时复用。
        /// </summary>
        public void ResetTrigger()
        {
            _hasTriggered = false;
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
            if (col == null)
            {
                return;
            }

            Matrix4x4 previousMatrix = Gizmos.matrix;
            Color previousColor = Gizmos.color;

            Color fillColor = _hasTriggered ? new Color(0.45f, 0.45f, 0.45f, 0.16f) : _gizmoColor;
            Color wireColor = new Color(fillColor.r, fillColor.g, fillColor.b, 0.95f);

            Gizmos.matrix = transform.localToWorldMatrix;

            if (col is BoxCollider box)
            {
                Gizmos.color = fillColor;
                Gizmos.DrawCube(box.center, box.size);
                Gizmos.color = wireColor;
                Gizmos.DrawWireCube(box.center, box.size);
            }
            else if (col is SphereCollider sphere)
            {
                Gizmos.color = fillColor;
                Gizmos.DrawSphere(sphere.center, sphere.radius);
                Gizmos.color = wireColor;
                Gizmos.DrawWireSphere(sphere.center, sphere.radius);
            }
            else if (col is CapsuleCollider capsule)
            {
                Vector3 size = new Vector3(capsule.radius * 2f, capsule.height, capsule.radius * 2f);
                Gizmos.color = fillColor;
                Gizmos.DrawCube(capsule.center, size);
                Gizmos.color = wireColor;
                Gizmos.DrawWireCube(capsule.center, size);
            }
            else
            {
                Gizmos.color = wireColor;
                Gizmos.DrawWireCube(Vector3.zero, Vector3.one);
            }

            Gizmos.matrix = previousMatrix;

            // 绘制触发器朝向指示箭头
            Gizmos.color = wireColor;
            Vector3 start = transform.position;
            Vector3 end = start + transform.forward * 1.2f;
            Gizmos.DrawLine(start, end);
            Gizmos.DrawSphere(end, 0.06f);

#if UNITY_EDITOR
            string stageHeader = _requireSpecificStage ? $"Req: {_requiredStage}" : "Req: Any";
            string targetHeader = _advanceStageOnTrigger
                ? (_useExplicitTargetStage ? $" -> {_targetStage}" : " -> Next")
                : string.Empty;
            UnityEditor.Handles.Label(transform.position + Vector3.up * 0.6f, $"{name}\n[{stageHeader}{targetHeader}]");
#endif

            Gizmos.color = previousColor;
        }
    }
}
