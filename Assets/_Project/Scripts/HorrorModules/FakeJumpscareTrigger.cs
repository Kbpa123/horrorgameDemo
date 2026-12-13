using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using HorrorGame.Core;

namespace HorrorGame.HorrorModules
{
    /// <summary>
    /// 假贴脸惊吓触发器：
    /// 玩家进入碰撞体后，在指定锚点瞬间激活黑影并播放短促音效，持续 0.15f 秒后自动隐藏销毁以制造残影惊吓。
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class FakeJumpscareTrigger : MonoBehaviour
    {
        [Header("Shadow Flash Settings")]
        [SerializeField] private GameObject _shadowObject = null;
        [SerializeField] private Transform _spawnAnchor = null;
        [SerializeField] private bool _facePlayerCameraOnSpawn = true;
        [SerializeField] private bool _hideShadowOnAwake = true;
        [SerializeField, Min(0.03f)] private float _flashDuration = 0.15f;
        [SerializeField] private bool _destroyShadowAfterFlash = true;

        [Header("Audio")]
        [SerializeField] private AudioSource _audioSource = null;
        [SerializeField] private AudioClip _scareClip = null;
        [SerializeField, Range(0f, 1f)] private float _scareVolume = 0.9f;

        [Header("Trigger Rules & Player Filter")]
        [SerializeField] private bool _triggerOnce = true;
        [SerializeField] private bool _requireSpecificStage = false;
        [SerializeField] private StoryStage _requiredStage = StoryStage.Stage05_FakeJumpscareAndStatue;
        [SerializeField] private string _playerTag = "Player";
        [SerializeField] private bool _alsoMatchCharacterController = true;

        [Header("Events & Gizmos")]
        [SerializeField] private UnityEvent _onJumpscareStart = null;
        [SerializeField] private UnityEvent _onJumpscareEnd = null;
        [SerializeField] private Color _gizmoColor = new Color(1f, 0.18f, 0.18f, 0.28f);

        private Collider _triggerCollider;
        private bool _hasTriggered;
        private Coroutine _flashCoroutine;

        public bool HasTriggered => _hasTriggered;

        /// <summary>假贴脸触发事件</summary>
        public event Action OnTriggered;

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

            if (_hideShadowOnAwake && _shadowObject != null)
            {
                _shadowObject.SetActive(false);
            }
        }

        private void OnDisable()
        {
            if (_flashCoroutine != null)
            {
                StopCoroutine(_flashCoroutine);
                _flashCoroutine = null;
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

            if (_requireSpecificStage
                && GameDirector.Instance != null
                && GameDirector.Instance.CurrentStage != _requiredStage)
            {
                return;
            }

            TriggerJumpscare(other.transform);
        }

        /// <summary>
        /// 主动触发一次假贴脸闪现。
        /// </summary>
        public void TriggerJumpscare(Transform playerTransform = null)
        {
            _hasTriggered = true;

            if (_shadowObject != null)
            {
                if (_spawnAnchor != null)
                {
                    _shadowObject.transform.SetPositionAndRotation(_spawnAnchor.position, _spawnAnchor.rotation);
                }

                if (_facePlayerCameraOnSpawn)
                {
                    Vector3 targetPos = Camera.main != null
                        ? Camera.main.transform.position
                        : (playerTransform != null ? playerTransform.position : _shadowObject.transform.position + _shadowObject.transform.forward);
                    Vector3 flatDir = targetPos - _shadowObject.transform.position;
                    flatDir.y = 0f;
                    if (flatDir.sqrMagnitude > 0.0001f)
                    {
                        _shadowObject.transform.rotation = Quaternion.LookRotation(flatDir.normalized, Vector3.up);
                    }
                }

                _shadowObject.SetActive(true);
            }

            PlayScareAudio();

            OnTriggered?.Invoke();
            _onJumpscareStart?.Invoke();

            if (_flashCoroutine != null)
            {
                StopCoroutine(_flashCoroutine);
            }
            _flashCoroutine = StartCoroutine(HideAndCleanupRoutine());
        }

        private IEnumerator HideAndCleanupRoutine()
        {
            yield return new WaitForSeconds(_flashDuration);

            if (_shadowObject != null)
            {
                _shadowObject.SetActive(false);
                if (_destroyShadowAfterFlash)
                {
                    Destroy(_shadowObject);
                    _shadowObject = null;
                }
            }

            _flashCoroutine = null;
            _onJumpscareEnd?.Invoke();
        }

        private void PlayScareAudio()
        {
            if (_scareClip == null)
            {
                return;
            }

            if (_audioSource != null)
            {
                _audioSource.PlayOneShot(_scareClip, _scareVolume);
            }
            else
            {
                Vector3 pos = _spawnAnchor != null ? _spawnAnchor.position : transform.position;
                AudioSource.PlayClipAtPoint(_scareClip, pos, _scareVolume);
            }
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

            if (_spawnAnchor != null)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawLine(transform.position, _spawnAnchor.position);
                Gizmos.DrawWireSphere(_spawnAnchor.position, 0.3f);
            }

#if UNITY_EDITOR
            UnityEditor.Handles.Label(
                transform.position + Vector3.up * 0.7f,
                $"{name}\n[FakeJumpscare {_flashDuration:F2}s]");
#endif

            Gizmos.color = previousColor;
        }
    }
}
