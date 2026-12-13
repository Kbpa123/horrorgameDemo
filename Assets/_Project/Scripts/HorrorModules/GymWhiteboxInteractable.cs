using UnityEngine;
using UnityEngine.InputSystem;
using HorrorGame.Core;
using HorrorGame.Player;

namespace HorrorGame.HorrorModules
{
    /// <summary>
    /// 白模测试用交互动作类型。
    /// </summary>
    public enum GymInteractAction
    {
        ToggleLightAndClue = 0,
        ClosetPeekTest = 1,
        RelativeLoopTeleport = 2
    }

    /// <summary>
    /// 白模测试可交互道具组件（实现 IInteractable）：
    /// 用于在 Gym_Test 场景验证射线交互、线索收集、衣柜 [-15, +15] 视角限制与 P.T. 相对传送。
    /// </summary>
    public class GymWhiteboxInteractable : MonoBehaviour, IInteractable
    {
        private const string ClosetLockOwnerKey = "GymClosetTest";

        [Header("Interaction Mode & Prompts")]
        [SerializeField] private GymInteractAction _actionType = GymInteractAction.ToggleLightAndClue;
        [SerializeField] private string _promptText = "[E] Interact";
        [SerializeField] private string _activePromptText = "[E] Toggle Off";

        [Header("Toggle Light & Clue Settings")]
        [SerializeField] private Light _targetLight = null;
        [SerializeField] private GameObject _toggleObject = null;
        [SerializeField] private string _clueId = string.Empty;

        [Header("Closet Peek Settings")]
        [SerializeField] private Transform _closetStandPoint = null;
        [SerializeField] private float _closetMinYaw = -15f;
        [SerializeField] private float _closetMaxYaw = 15f;
        [SerializeField] private Key _closetExitKey = Key.E;

        [Header("Relative Loop Teleport Settings")]
        [SerializeField] private Vector3 _teleportOffset = new Vector3(0f, 0f, -8f);
        [SerializeField] private float _teleportYawOffset = 0f;

        private bool _isToggledOn;
        private bool _isPlayerInsideCloset;
        private int _closetEnterFrame = -1;
        private FirstPersonController _cachedController;
        private Vector3 _savedExitPosition;
        private Quaternion _savedExitRotation;

        private void OnDisable()
        {
            if (_isPlayerInsideCloset)
            {
                ExitCloset();
            }
        }

        private void Update()
        {
            if (!_isPlayerInsideCloset || Time.frameCount == _closetEnterFrame)
            {
                return;
            }

            if (Keyboard.current != null && Keyboard.current[_closetExitKey].wasPressedThisFrame)
            {
                ExitCloset();
            }
        }

        /// <summary>
        /// 返回准星悬停提示文本；躲在衣柜内时返回 null 以避免重复触发。
        /// </summary>
        public string GetPromptText()
        {
            if (_actionType == GymInteractAction.ClosetPeekTest && _isPlayerInsideCloset)
            {
                return null;
            }

            if (_actionType == GymInteractAction.ToggleLightAndClue && _isToggledOn && !string.IsNullOrEmpty(_activePromptText))
            {
                return _activePromptText;
            }

            return _promptText;
        }

        /// <summary>
        /// 响应玩家交互请求。
        /// </summary>
        public void OnInteract(PlayerInteraction interactor)
        {
            FirstPersonController controller = interactor != null
                ? interactor.GetComponentInParent<FirstPersonController>()
                : null;

            switch (_actionType)
            {
                case GymInteractAction.ToggleLightAndClue:
                    ExecuteToggleLightAndClue();
                    break;

                case GymInteractAction.ClosetPeekTest:
                    EnterCloset(controller);
                    break;

                case GymInteractAction.RelativeLoopTeleport:
                    if (controller != null)
                    {
                        controller.TeleportRelative(_teleportOffset, _teleportYawOffset);
                    }
                    break;
            }
        }

        private void ExecuteToggleLightAndClue()
        {
            _isToggledOn = !_isToggledOn;

            if (_targetLight != null)
            {
                _targetLight.enabled = !_targetLight.enabled;
            }

            if (_toggleObject != null)
            {
                _toggleObject.SetActive(!_toggleObject.activeSelf);
            }

            if (!string.IsNullOrWhiteSpace(_clueId) && GameDirector.Instance != null)
            {
                GameDirector.Instance.RegisterClueCollected(_clueId);
            }
        }

        private void EnterCloset(FirstPersonController controller)
        {
            if (_isPlayerInsideCloset || controller == null || _closetStandPoint == null)
            {
                return;
            }

            _cachedController = controller;
            _savedExitPosition = controller.transform.position;
            _savedExitRotation = controller.transform.rotation;

            _isPlayerInsideCloset = true;
            _closetEnterFrame = Time.frameCount;

            controller.TeleportTo(_closetStandPoint.position, _closetStandPoint.rotation, preserveVelocity: false);
            controller.SetYawClamp(_closetStandPoint.eulerAngles.y, _closetMinYaw, _closetMaxYaw);

            if (GameDirector.Instance != null)
            {
                GameDirector.Instance.AcquireInputLock(
                    ClosetLockOwnerKey,
                    PlayerInputLock.Movement | PlayerInputLock.Interact);
            }
        }

        private void ExitCloset()
        {
            _isPlayerInsideCloset = false;

            if (_cachedController != null)
            {
                _cachedController.ClearYawClamp();
                _cachedController.TeleportTo(_savedExitPosition, _savedExitRotation, preserveVelocity: false);
                _cachedController = null;
            }

            if (GameDirector.Instance != null)
            {
                GameDirector.Instance.ReleaseInputLock(ClosetLockOwnerKey);
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.78f, 0.2f, 0.9f);
            Gizmos.DrawWireCube(transform.position, Vector3.one * 0.5f);

            if (_actionType == GymInteractAction.ClosetPeekTest && _closetStandPoint != null)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(_closetStandPoint.position, 0.25f);
                Gizmos.DrawRay(_closetStandPoint.position + Vector3.up * 1.4f, _closetStandPoint.forward * 1.2f);
            }
            else if (_actionType == GymInteractAction.RelativeLoopTeleport)
            {
                Gizmos.color = Color.magenta;
                Vector3 targetPos = transform.position + _teleportOffset;
                Gizmos.DrawLine(transform.position, targetPos);
                Gizmos.DrawWireSphere(targetPos, 0.3f);
            }
        }
    }
}
