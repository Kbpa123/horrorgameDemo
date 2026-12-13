using System;
using UnityEngine;
using UnityEngine.InputSystem;
using HorrorGame.Core;

namespace HorrorGame.Player
{
    /// <summary>
    /// 第一人称角色控制器（基于 CharacterController 与 New Input System）。
    /// 支持平滑移动、冲刺、头顶碰撞检测蹲伏、头部晃动、脚步事件、木头人运动检测、衣柜 Yaw 限位与 P.T. 循环走廊无痕传送。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        private readonly RaycastHit[] _ceilingHits = new RaycastHit[4];

        [Header("References")]
        [Tooltip("摄像机挂载节点（留空则自动查找子物体中的 Camera）。")]
        [SerializeField] private Transform _cameraPivot = null;

        [Header("Input Actions (Optional - Falls back to Keyboard/Mouse if unset)")]
        [SerializeField] private InputActionReference _moveAction = null;
        [SerializeField] private InputActionReference _lookAction = null;
        [SerializeField] private InputActionReference _sprintAction = null;
        [SerializeField] private InputActionReference _crouchAction = null;

        [Header("Fallback Keyboard Bindings")]
        [SerializeField] private Key _sprintKey = Key.LeftShift;
        [SerializeField] private Key _crouchKey = Key.C;
        [SerializeField] private bool _allowLeftCtrlCrouch = true;

        [Header("Movement")]
        [SerializeField, Min(0.1f)] private float _walkSpeed = 2.6f;
        [SerializeField, Min(0.1f)] private float _sprintSpeed = 4.2f;
        [SerializeField, Min(0.1f)] private float _crouchSpeed = 1.4f;
        [SerializeField] private bool _allowSprint = true;
        [SerializeField] private bool _allowCrouch = true;
        [SerializeField] private bool _toggleCrouch = false;
        [SerializeField, Min(1f)] private float _acceleration = 12f;
        [SerializeField] private float _gravity = -19.62f;
        [SerializeField] private float _groundedStickVelocity = -2f;

        [Header("Crouch & Ceiling Check")]
        [SerializeField, Min(0.5f)] private float _standingHeight = 1.8f;
        [SerializeField, Min(0.4f)] private float _crouchingHeight = 1.1f;
        [SerializeField, Min(0.2f)] private float _standingCameraY = 1.6f;
        [SerializeField, Min(0.2f)] private float _crouchingCameraY = 0.95f;
        [SerializeField, Min(1f)] private float _crouchTransitionSpeed = 8f;
        [SerializeField] private LayerMask _ceilingCheckMask = ~0;

        [Header("Look")]
        [SerializeField, Min(0.01f)] private float _mouseSensitivity = 0.15f;
        [SerializeField, Min(1f)] private float _gamepadLookSensitivity = 120f;
        [SerializeField, Range(-89f, 0f)] private float _minPitch = -80f;
        [SerializeField, Range(0f, 89f)] private float _maxPitch = 80f;
        [SerializeField] private bool _invertY = false;
        [SerializeField] private bool _lockCursorOnStart = true;

        [Header("Head Bob & Footsteps")]
        [SerializeField] private bool _enableHeadBob = true;
        [SerializeField, Min(0.1f)] private float _walkBobFrequency = 8f;
        [SerializeField, Min(0f)] private float _walkBobAmplitude = 0.035f;
        [SerializeField, Min(0.1f)] private float _sprintBobFrequency = 11.5f;
        [SerializeField, Min(0f)] private float _sprintBobAmplitude = 0.055f;
        [SerializeField, Min(1f)] private float _bobResetSpeed = 8f;
        [SerializeField, Min(0.2f)] private float _footstepStrideDistance = 1.4f;

        private CharacterController _characterController;
        private float _pitch;
        private Vector3 _planarVelocity;
        private float _verticalVelocity;
        private float _currentCameraBaseY;
        private float _headBobTimer;
        private float _currentBobOffsetY;
        private float _strideAccumulator;
        private Vector3 _cameraDefaultLocalPos;
        private bool _crouchToggledOn;

        private bool _isYawClamped;
        private float _yawClampCenter;
        private float _minRelativeYaw;
        private float _maxRelativeYaw;
        private float _currentRelativeYaw;

        private bool _enabledMoveAction;
        private bool _enabledLookAction;
        private bool _enabledSprintAction;
        private bool _enabledCrouchAction;

        public CharacterController Controller => _characterController;
        public Transform CameraTransform => _cameraPivot;
        public bool IsMoving { get; private set; }
        public bool IsSprinting { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool IsGrounded => _characterController != null && _characterController.isGrounded;
        public float CurrentPlanarSpeed => _planarVelocity.magnitude;
        public Vector2 CurrentLookDelta { get; private set; }
        public float ExternalSpeedMultiplier { get; private set; } = 1f;
        public bool IsYawClamped => _isYawClamped;

        public bool CanMove { get; set; } = true;
        public bool CanLook { get; set; } = true;

        /// <summary>脚步触发事件，参数：isSprinting。</summary>
        public event Action<bool> OnFootstep;

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();

            if (_cameraPivot == null)
            {
                Camera childCam = GetComponentInChildren<Camera>();
                if (childCam != null)
                {
                    _cameraPivot = childCam.transform;
                }
            }

            if (_cameraPivot != null)
            {
                _cameraDefaultLocalPos = _cameraPivot.localPosition;
                _pitch = NormalizePitch(_cameraPivot.localEulerAngles.x);
            }

            _currentCameraBaseY = _standingCameraY;
            ApplyControllerHeight(_standingHeight);
        }

        private void Start()
        {
            if (_lockCursorOnStart && (GameDirector.Instance == null || !GameDirector.Instance.IsCursorUnlocked))
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void OnEnable()
        {
            _enabledMoveAction = EnableActionIfNeeded(_moveAction);
            _enabledLookAction = EnableActionIfNeeded(_lookAction);
            _enabledSprintAction = EnableActionIfNeeded(_sprintAction);
            _enabledCrouchAction = EnableActionIfNeeded(_crouchAction);
        }

        private void OnDisable()
        {
            DisableActionIfOwned(_moveAction, ref _enabledMoveAction);
            DisableActionIfOwned(_lookAction, ref _enabledLookAction);
            DisableActionIfOwned(_sprintAction, ref _enabledSprintAction);
            DisableActionIfOwned(_crouchAction, ref _enabledCrouchAction);

            _planarVelocity = Vector3.zero;
            CurrentLookDelta = Vector2.zero;
            IsMoving = false;
            IsSprinting = false;
        }

        private void Update()
        {
            if (GameDirector.Instance != null && GameDirector.Instance.IsPaused)
            {
                CurrentLookDelta = Vector2.zero;
                return;
            }

            HandleLook();
            HandleCrouch();
            HandleMovement();
            HandleHeadBobAndFootsteps();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus || !_lockCursorOnStart)
            {
                return;
            }

            if (GameDirector.Instance != null && GameDirector.Instance.IsCursorUnlocked)
            {
                return;
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        /// <summary>
        /// 检测本帧是否发生移动或视角转动（供“一二三木头人”判定玩家是否静止）。
        /// </summary>
        public bool HasMovedOrTurnedThisFrame(float speedThreshold = 0.05f, float lookThreshold = 0.05f)
        {
            return CurrentPlanarSpeed > speedThreshold
                || CurrentLookDelta.sqrMagnitude > lookThreshold * lookThreshold;
        }

        /// <summary>
        /// 设置外部移动速度倍率（如举手机监控时降速），默认 1.0。
        /// </summary>
        public void SetSpeedMultiplier(float multiplier)
        {
            ExternalSpeedMultiplier = Mathf.Max(0f, multiplier);
        }

        /// <summary>
        /// 限制水平视角旋转范围（供 ClosetHideSpot 在柜内实现 [-15, +15] 度门缝偷看限位）。
        /// </summary>
        public void SetYawClamp(float centerYawDegrees, float minRelativeYaw = -15f, float maxRelativeYaw = 15f)
        {
            _isYawClamped = true;
            _yawClampCenter = centerYawDegrees;
            _minRelativeYaw = Mathf.Min(minRelativeYaw, maxRelativeYaw);
            _maxRelativeYaw = Mathf.Max(minRelativeYaw, maxRelativeYaw);
            _currentRelativeYaw = 0f;

            transform.rotation = Quaternion.Euler(0f, _yawClampCenter, 0f);
        }

        /// <summary>
        /// 解除水平视角旋转限制，恢复自由转向。
        /// </summary>
        public void ClearYawClamp()
        {
            _isYawClamped = false;
            _currentRelativeYaw = 0f;
        }

        /// <summary>
        /// 安全传送到指定世界坐标与朝向（传送前临时禁用 CharacterController 防止位置回弹）。
        /// </summary>
        public void TeleportTo(Vector3 worldPosition, Quaternion? worldRotation = null, bool preserveVelocity = false)
        {
            bool wasEnabled = _characterController.enabled;
            _characterController.enabled = false;

            transform.position = worldPosition;
            if (worldRotation.HasValue)
            {
                Vector3 euler = worldRotation.Value.eulerAngles;
                transform.rotation = Quaternion.Euler(0f, euler.y, 0f);
                _pitch = Mathf.Clamp(NormalizePitch(euler.x), _minPitch, _maxPitch);
                if (_cameraPivot != null)
                {
                    _cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
                }
            }

            if (!preserveVelocity)
            {
                _planarVelocity = Vector3.zero;
                _verticalVelocity = 0f;
            }

            _characterController.enabled = wasEnabled;
        }

        /// <summary>
        /// 相对位移与偏航角旋转传送（专用于 P.T. 循环走廊无缝衔接）。
        /// </summary>
        public void TeleportRelative(Vector3 worldPositionOffset, float yawOffsetDegrees = 0f)
        {
            bool wasEnabled = _characterController.enabled;
            _characterController.enabled = false;

            transform.position += worldPositionOffset;
            if (!Mathf.Approximately(yawOffsetDegrees, 0f))
            {
                transform.Rotate(Vector3.up, yawOffsetDegrees, Space.World);
                _planarVelocity = Quaternion.Euler(0f, yawOffsetDegrees, 0f) * _planarVelocity;
            }

            _characterController.enabled = wasEnabled;
        }

        /// <summary>
        /// 直接设置玩家水平偏航角与摄像机俯仰角。
        /// </summary>
        public void SetLookRotation(float yawDegrees, float pitchDegrees)
        {
            transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
            _pitch = Mathf.Clamp(pitchDegrees, _minPitch, _maxPitch);

            if (_cameraPivot != null)
            {
                _cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
        }

        private void HandleLook()
        {
            if (!IsLookAllowed())
            {
                CurrentLookDelta = Vector2.zero;
                return;
            }

            Vector2 lookDelta = ReadLookInput(out bool isPointerInput);
            if (lookDelta.sqrMagnitude < 0.000001f)
            {
                CurrentLookDelta = Vector2.zero;
                return;
            }

            float scale = isPointerInput ? _mouseSensitivity : _gamepadLookSensitivity * Time.deltaTime;
            float rawYawDelta = lookDelta.x * scale;
            float rawPitchDelta = lookDelta.y * scale * (_invertY ? 1f : -1f);

            float appliedYawDelta;
            if (_isYawClamped)
            {
                float nextRelativeYaw = Mathf.Clamp(_currentRelativeYaw + rawYawDelta, _minRelativeYaw, _maxRelativeYaw);
                appliedYawDelta = nextRelativeYaw - _currentRelativeYaw;
                _currentRelativeYaw = nextRelativeYaw;
                transform.rotation = Quaternion.Euler(0f, _yawClampCenter + _currentRelativeYaw, 0f);
            }
            else
            {
                appliedYawDelta = rawYawDelta;
                transform.Rotate(Vector3.up, appliedYawDelta, Space.Self);
            }

            float nextPitch = Mathf.Clamp(_pitch + rawPitchDelta, _minPitch, _maxPitch);
            float appliedPitchDelta = nextPitch - _pitch;
            _pitch = nextPitch;

            if (_cameraPivot != null)
            {
                _cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }

            CurrentLookDelta = new Vector2(appliedYawDelta, appliedPitchDelta);
        }

        private void HandleCrouch()
        {
            bool wantsCrouch = false;

            if (_allowCrouch && IsMovementAllowed())
            {
                if (_toggleCrouch)
                {
                    if (ReadCrouchPressedThisFrame())
                    {
                        _crouchToggledOn = !_crouchToggledOn;
                    }
                    wantsCrouch = _crouchToggledOn;
                }
                else
                {
                    wantsCrouch = ReadCrouchHeld();
                }
            }
            else if (!_allowCrouch)
            {
                _crouchToggledOn = false;
            }

            if (IsCrouching && !wantsCrouch && HasCeilingObstruction())
            {
                wantsCrouch = true;
            }

            IsCrouching = wantsCrouch;

            float targetHeight = IsCrouching ? _crouchingHeight : _standingHeight;
            float nextHeight = Mathf.Lerp(_characterController.height, targetHeight, Time.deltaTime * _crouchTransitionSpeed);
            ApplyControllerHeight(nextHeight);

            float targetCamY = IsCrouching ? _crouchingCameraY : _standingCameraY;
            _currentCameraBaseY = Mathf.Lerp(_currentCameraBaseY, targetCamY, Time.deltaTime * _crouchTransitionSpeed);
        }

        private void HandleMovement()
        {
            bool movementAllowed = IsMovementAllowed();
            Vector2 moveInput = movementAllowed ? ReadMoveInput() : Vector2.zero;
            if (moveInput.sqrMagnitude > 1f)
            {
                moveInput.Normalize();
            }

            bool wantsSprint = _allowSprint && movementAllowed && !IsCrouching && moveInput.y > 0.1f && ReadSprintHeld();
            IsSprinting = wantsSprint;

            float targetSpeed = 0f;
            if (moveInput.sqrMagnitude > 0.001f)
            {
                float baseSpeed = IsCrouching ? _crouchSpeed : (IsSprinting ? _sprintSpeed : _walkSpeed);
                targetSpeed = baseSpeed * ExternalSpeedMultiplier;
            }

            Vector3 moveDir = (transform.right * moveInput.x) + (transform.forward * moveInput.y);
            Vector3 targetPlanarVelocity = moveDir * targetSpeed;

            _planarVelocity = Vector3.Lerp(_planarVelocity, targetPlanarVelocity, Time.deltaTime * _acceleration);
            if (moveInput.sqrMagnitude <= 0.001f && _planarVelocity.sqrMagnitude < 0.0004f)
            {
                _planarVelocity = Vector3.zero;
            }

            if (_characterController.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = _groundedStickVelocity;
            }
            else
            {
                _verticalVelocity += _gravity * Time.deltaTime;
            }

            Vector3 motion = (_planarVelocity + Vector3.up * _verticalVelocity) * Time.deltaTime;
            _characterController.Move(motion);

            IsMoving = _planarVelocity.sqrMagnitude > 0.01f;
        }

        private void HandleHeadBobAndFootsteps()
        {
            float planarSpeed = CurrentPlanarSpeed;
            bool stepActive = _characterController.isGrounded && planarSpeed > 0.1f;

            if (_enableHeadBob)
            {
                if (stepActive)
                {
                    float frequency = IsSprinting
                        ? _sprintBobFrequency
                        : (IsCrouching ? _walkBobFrequency * 0.75f : _walkBobFrequency);
                    float amplitude = IsSprinting
                        ? _sprintBobAmplitude
                        : (IsCrouching ? _walkBobAmplitude * 0.5f : _walkBobAmplitude);

                    float prevSin = Mathf.Sin(_headBobTimer);
                    _headBobTimer += Time.deltaTime * frequency;
                    float currSin = Mathf.Sin(_headBobTimer);

                    _currentBobOffsetY = currSin * amplitude;

                    if (prevSin >= 0f && currSin < 0f)
                    {
                        OnFootstep?.Invoke(IsSprinting);
                    }
                }
                else
                {
                    _headBobTimer = 0f;
                    _currentBobOffsetY = Mathf.Lerp(_currentBobOffsetY, 0f, Time.deltaTime * _bobResetSpeed);
                }
            }
            else
            {
                _currentBobOffsetY = 0f;
                if (stepActive)
                {
                    _strideAccumulator += planarSpeed * Time.deltaTime;
                    if (_strideAccumulator >= _footstepStrideDistance)
                    {
                        _strideAccumulator -= _footstepStrideDistance;
                        OnFootstep?.Invoke(IsSprinting);
                    }
                }
                else
                {
                    _strideAccumulator = 0f;
                }
            }

            if (_cameraPivot != null)
            {
                _cameraPivot.localPosition = new Vector3(
                    _cameraDefaultLocalPos.x,
                    _currentCameraBaseY + _currentBobOffsetY,
                    _cameraDefaultLocalPos.z);
            }
        }

        private bool IsMovementAllowed()
        {
            if (!CanMove)
            {
                return false;
            }

            return GameDirector.Instance == null || !GameDirector.Instance.IsInputLocked(PlayerInputLock.Movement);
        }

        private bool IsLookAllowed()
        {
            if (!CanLook)
            {
                return false;
            }

            return GameDirector.Instance == null || !GameDirector.Instance.IsInputLocked(PlayerInputLock.Look);
        }

        private Vector2 ReadMoveInput()
        {
            if (_moveAction != null && _moveAction.action != null)
            {
                return _moveAction.action.ReadValue<Vector2>();
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return Vector2.zero;
            }

            float x = 0f;
            float y = 0f;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) x -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) x += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) y -= 1f;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) y += 1f;

            return new Vector2(x, y);
        }

        private Vector2 ReadLookInput(out bool isPointerInput)
        {
            if (_lookAction != null && _lookAction.action != null)
            {
                InputControl activeControl = _lookAction.action.activeControl;
                isPointerInput = activeControl == null || activeControl.device is Pointer;
                return _lookAction.action.ReadValue<Vector2>();
            }

            isPointerInput = true;
            Mouse mouse = Mouse.current;
            return mouse != null ? mouse.delta.ReadValue() : Vector2.zero;
        }

        private bool ReadSprintHeld()
        {
            if (_sprintAction != null && _sprintAction.action != null)
            {
                return _sprintAction.action.IsPressed();
            }

            Keyboard keyboard = Keyboard.current;
            return keyboard != null && keyboard[_sprintKey].isPressed;
        }

        private bool ReadCrouchHeld()
        {
            if (_crouchAction != null && _crouchAction.action != null)
            {
                return _crouchAction.action.IsPressed();
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return false;
            }

            return keyboard[_crouchKey].isPressed || (_allowLeftCtrlCrouch && keyboard.leftCtrlKey.isPressed);
        }

        private bool ReadCrouchPressedThisFrame()
        {
            if (_crouchAction != null && _crouchAction.action != null)
            {
                return _crouchAction.action.WasPressedThisFrame();
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return false;
            }

            return keyboard[_crouchKey].wasPressedThisFrame
                || (_allowLeftCtrlCrouch && keyboard.leftCtrlKey.wasPressedThisFrame);
        }

        private bool HasCeilingObstruction()
        {
            float currentHeight = _characterController.height;
            float neededRise = _standingHeight - currentHeight;
            if (neededRise <= 0.01f)
            {
                return false;
            }

            float radius = Mathf.Max(0.05f, _characterController.radius - 0.02f);
            Vector3 origin = transform.position + Vector3.up * Mathf.Max(radius, currentHeight - radius - 0.05f);
            float castDistance = neededRise + 0.07f;

            int hitCount = Physics.SphereCastNonAlloc(
                origin,
                radius,
                Vector3.up,
                _ceilingHits,
                castDistance,
                _ceilingCheckMask,
                QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hitCount; i++)
            {
                Collider hitCollider = _ceilingHits[i].collider;
                if (hitCollider != null && hitCollider != _characterController && !hitCollider.transform.IsChildOf(transform))
                {
                    return true;
                }
            }

            return false;
        }

        private void ApplyControllerHeight(float height)
        {
            _characterController.height = height;
            _characterController.center = new Vector3(0f, height * 0.5f, 0f);
        }

        private static float NormalizePitch(float rawEulerX)
        {
            return rawEulerX > 180f ? rawEulerX - 360f : rawEulerX;
        }

        private static bool EnableActionIfNeeded(InputActionReference actionRef)
        {
            if (actionRef == null || actionRef.action == null || actionRef.action.enabled)
            {
                return false;
            }

            actionRef.action.Enable();
            return true;
        }

        private static void DisableActionIfOwned(InputActionReference actionRef, ref bool ownsEnable)
        {
            if (!ownsEnable)
            {
                return;
            }

            ownsEnable = false;
            if (actionRef != null && actionRef.action != null)
            {
                actionRef.action.Disable();
            }
        }
    }
}
