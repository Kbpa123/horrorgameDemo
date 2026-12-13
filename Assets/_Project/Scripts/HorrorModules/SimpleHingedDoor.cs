using System.Collections;
using UnityEngine;
using HorrorGame.Core;
using HorrorGame.Player;

namespace HorrorGame.HorrorModules
{
    /// <summary>
    /// 通用铰链开关门组件（房间门、入户门、医药柜门等）：
    /// 按 E 在关闭角与开启角之间平滑旋转，支持音效与 Gizmos 门轴预览。
    /// </summary>
    public class SimpleHingedDoor : MonoBehaviour, IInteractable
    {
        [Header("Door Pivot & Swing")]
        [Tooltip("绕其旋转的门轴节点；留空则使用当前挂载节点。")]
        [SerializeField] private Transform _doorPivot = null;
        [SerializeField] private Vector3 _closedLocalEuler = Vector3.zero;
        [SerializeField] private Vector3 _openLocalEuler = new Vector3(0f, 90f, 0f);
        [SerializeField, Min(0.05f)] private float _swingDuration = 0.45f;
        [SerializeField] private bool _startsOpen = false;
        [Tooltip("启用后，开门时始终朝远离主角的一侧推开（主角永远在推门）。")]
        [SerializeField] private bool _alwaysPushAwayFromPlayer = true;

        [Header("Interaction Prompt (Configured in Inspector)")]
        [SerializeField] private string _openPromptText = "[E] Open Door";
        [SerializeField] private string _closePromptText = "[E] Close Door";

        [Header("Audio")]
        [SerializeField] private AudioSource _audioSource = null;
        [SerializeField] private AudioClip _openClip = null;
        [SerializeField] private AudioClip _closeClip = null;

        [Header("Debug")]
        [SerializeField] private Color _gizmoColor = new Color(0.25f, 0.85f, 0.95f, 0.45f);

        private bool _isOpen;
        private Vector3 _leafLocalCenterOffset;
        private Coroutine _swingCoroutine;

        public bool IsOpen => _isOpen;
        public bool IsAnimating => _swingCoroutine != null;

        private void Awake()
        {
            if (_doorPivot == null)
            {
                _doorPivot = transform;
            }

            _leafLocalCenterOffset = ComputeLeafLocalCenterOffset(_doorPivot, transform);
            SetOpen(_startsOpen, instant: true);
        }

        public string GetPromptText()
        {
            return _isOpen ? _closePromptText : _openPromptText;
        }

        public void OnInteract(PlayerInteraction interactor)
        {
            Transform interactorTransform = interactor != null ? interactor.transform : null;
            SetOpen(!_isOpen, instant: false, interactorTransform);
        }

        /// <summary>
        /// 切换当前门扇的开合状态。
        /// </summary>
        public void Toggle()
        {
            SetOpen(!_isOpen, instant: false, null);
        }

        /// <summary>
        /// 设置门扇开合状态。
        /// </summary>
        public void SetOpen(bool open, bool instant = false, Transform interactorTransform = null)
        {
            if (_doorPivot == null)
            {
                _doorPivot = transform;
            }

            _isOpen = open;
            Quaternion targetRot = _isOpen
                ? ResolveOpenRotation(interactorTransform)
                : Quaternion.Euler(_closedLocalEuler);

            if (instant)
            {
                if (_swingCoroutine != null)
                {
                    StopCoroutine(_swingCoroutine);
                    _swingCoroutine = null;
                }

                _doorPivot.localRotation = targetRot;
                return;
            }

            PlayDoorClip(_isOpen ? _openClip : _closeClip);

            if (_swingCoroutine != null)
            {
                StopCoroutine(_swingCoroutine);
            }

            _swingCoroutine = StartCoroutine(SwingRoutine(targetRot));
        }

        private Quaternion ResolveOpenRotation(Transform interactorTransform)
        {
            if (!_alwaysPushAwayFromPlayer || interactorTransform == null)
            {
                return Quaternion.Euler(_openLocalEuler);
            }

            return ComputePushAwayYRotation(_doorPivot, _closedLocalEuler, _openLocalEuler, _leafLocalCenterOffset, interactorTransform);
        }

        /// <summary>
        /// 计算门扇中心相对门轴节点的本地偏移量。
        /// </summary>
        public static Vector3 ComputeLeafLocalCenterOffset(Transform doorPivot, Transform ownerTransform)
        {
            if (doorPivot == null)
            {
                return Vector3.zero;
            }

            if (ownerTransform != null && ownerTransform != doorPivot)
            {
                BoxCollider col = ownerTransform.GetComponent<BoxCollider>();
                Vector3 worldCenter = col != null ? ownerTransform.TransformPoint(col.center) : ownerTransform.position;
                return doorPivot.InverseTransformPoint(worldCenter);
            }

            Renderer r = doorPivot.GetComponentInChildren<Renderer>();
            if (r != null)
            {
                return doorPivot.InverseTransformPoint(r.bounds.center);
            }

            BoxCollider pivotCol = doorPivot.GetComponent<BoxCollider>();
            return pivotCol != null ? pivotCol.center : new Vector3(0.5f, 1f, 0f);
        }

        /// <summary>
        /// 在正/负 Y 轴开门方向中，选择使门扇中心离交互者水平距离更远（推开方向）的旋转。
        /// </summary>
        public static Quaternion ComputePushAwayYRotation(
            Transform doorPivot,
            Vector3 closedLocalEuler,
            Vector3 openLocalEuler,
            Vector3 leafLocalCenterOffset,
            Transform interactorTransform)
        {
            if (doorPivot == null || interactorTransform == null)
            {
                return Quaternion.Euler(openLocalEuler);
            }

            float openAngle = Mathf.Abs(Mathf.DeltaAngle(closedLocalEuler.y, openLocalEuler.y));
            if (openAngle < 1f)
            {
                openAngle = 88f;
            }

            Quaternion posRot = Quaternion.Euler(closedLocalEuler.x, closedLocalEuler.y + openAngle, closedLocalEuler.z);
            Quaternion negRot = Quaternion.Euler(closedLocalEuler.x, closedLocalEuler.y - openAngle, closedLocalEuler.z);

            Vector3 scaledOffset = Vector3.Scale(leafLocalCenterOffset, doorPivot.localScale);
            Transform parent = doorPivot.parent;
            Vector3 posWorld = parent != null
                ? parent.TransformPoint(doorPivot.localPosition + posRot * scaledOffset)
                : doorPivot.localPosition + posRot * scaledOffset;
            Vector3 negWorld = parent != null
                ? parent.TransformPoint(doorPivot.localPosition + negRot * scaledOffset)
                : doorPivot.localPosition + negRot * scaledOffset;

            Vector2 playerXZ = new Vector2(interactorTransform.position.x, interactorTransform.position.z);
            float distPosSq = (new Vector2(posWorld.x, posWorld.z) - playerXZ).sqrMagnitude;
            float distNegSq = (new Vector2(negWorld.x, negWorld.z) - playerXZ).sqrMagnitude;

            return distPosSq >= distNegSq ? posRot : negRot;
        }

        private IEnumerator SwingRoutine(Quaternion targetRot)
        {
            Quaternion startRot = _doorPivot.localRotation;
            float elapsed = 0f;
            float duration = Mathf.Max(0.05f, _swingDuration);

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                _doorPivot.localRotation = Quaternion.Slerp(startRot, targetRot, t);
                yield return null;
            }

            _doorPivot.localRotation = targetRot;
            _swingCoroutine = null;
        }

        private void PlayDoorClip(AudioClip clip)
        {
            if (_audioSource != null && clip != null)
            {
                _audioSource.PlayOneShot(clip);
            }
        }

        private void OnDrawGizmos()
        {
            Transform pivot = _doorPivot != null ? _doorPivot : transform;
            Gizmos.color = _gizmoColor;

            Vector3 pivotPos = pivot.position;
            Gizmos.DrawWireSphere(pivotPos, 0.08f);
            Gizmos.DrawLine(pivotPos, pivotPos + pivot.up * 2.1f);

            BoxCollider col = GetComponent<BoxCollider>();
            if (col != null)
            {
                Matrix4x4 prev = Gizmos.matrix;
                Gizmos.matrix = transform.localToWorldMatrix;
                Gizmos.DrawWireCube(col.center, col.size);
                Gizmos.matrix = prev;
            }
        }
    }
}
