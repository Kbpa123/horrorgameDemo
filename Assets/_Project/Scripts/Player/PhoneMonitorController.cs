using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using HorrorGame.Core;

namespace HorrorGame.Player
{
    /// <summary>
    /// 单个监控摄像机频道配置（默认禁用自动每帧渲染，由脚本按固定间隔手动 Render）。
    /// </summary>
    [Serializable]
    public class SecurityCameraFeed
    {
        public string cameraId = "CAM_01";
        public string displayName = string.Empty;
        public Camera feedCamera;
        [Tooltip("可选：挂载在监控摄像机上的低帧率 SecurityCameraFeed 组件。")]
        public HorrorGame.Rendering.SecurityCameraFeed feedComponent;
        public bool isUnlocked = true;
        public bool hasSignal = true;
    }

    /// <summary>
    /// 实体 3D 手机监控控制器：
    /// 右键（Mouse1）平滑插值举起/放下，Q/E 切换监控机位，R 触发 0.3s 雪花噪点并强制刷新 RenderTexture。
    /// </summary>
    public class PhoneMonitorController : MonoBehaviour
    {
        private const string LockOwnerKey = "PhoneMonitor";
        private const string FallbackMainTexProperty = "_MainTex";
        private const string EmissionMapProperty = "_EmissionMap";

        [Header("3D Phone Model & Pose Anchors")]
        [SerializeField] private Transform _phoneModelRoot = null;
        [Tooltip("可选：放下时的本地锚点 Transform（若指定则优先使用其位置与旋转）。")]
        [SerializeField] private Transform _loweredAnchor = null;
        [Tooltip("可选：举起时的本地锚点 Transform（若指定则优先使用其位置与旋转）。")]
        [SerializeField] private Transform _raisedAnchor = null;
        [SerializeField] private Vector3 _loweredLocalPosition = new Vector3(0.28f, -0.45f, 0.35f);
        [SerializeField] private Vector3 _loweredLocalEuler = new Vector3(55f, -15f, 10f);
        [SerializeField] private Vector3 _raisedLocalPosition = new Vector3(0f, -0.06f, 0.36f);
        [SerializeField] private Vector3 _raisedLocalEuler = Vector3.zero;
        [SerializeField, Min(1f)] private float _poseLerpSpeed = 12f;
        [SerializeField] private bool _hideModelWhenLowered = true;
        [SerializeField] private Light _phoneScreenLight = null;

        [Header("RenderTexture & Low-FPS Rendering")]
        [SerializeField] private RenderTexture _monitorRenderTexture = null;
        [SerializeField] private Renderer _phoneScreenRenderer = null;
        [SerializeField, Min(0)] private int _screenMaterialIndex = 0;
        [SerializeField] private string _screenTextureProperty = "_BaseMap";
        [Tooltip("若材质包含 _EmissionMap（如 URP Lit 自发光屏幕），同时绑定输出贴图以保证黑暗中可见。")]
        [SerializeField] private bool _alsoBindEmissionMap = true;
        [Tooltip("固定抓帧间隔（秒），默认 0.08s（约 12.5 FPS），还原老式监控卡顿质感并节省 GPU 开销。")]
        [SerializeField, Min(0.01f)] private float _renderInterval = 0.08f;

        [Header("Static Noise & No-Signal Mask")]
        [SerializeField] private Texture _noSignalFallbackTexture = null;
        [SerializeField] private Texture _staticNoiseTexture = null;
        [Tooltip("可选：按 R 刷新或无信号时叠加显示的雪花噪点遮罩节点。")]
        [SerializeField] private GameObject _staticNoiseOverlay = null;
        [SerializeField, Min(0.05f)] private float _staticNoiseDuration = 0.3f;

        [Header("Security Camera Feeds")]
        [SerializeField] private List<SecurityCameraFeed> _cameraFeeds = new List<SecurityCameraFeed>();
        [SerializeField, Min(0)] private int _defaultCameraIndex = 0;

        [Header("Behavior & Player Coupling")]
        [SerializeField] private bool _phoneUsable = true;
        [SerializeField] private bool _lockMovementWhileRaised = false;
        [SerializeField] private bool _lockLookWhileRaised = false;
        [SerializeField] private FirstPersonController _playerController = null;
        [SerializeField, Range(0f, 1f)] private float _movementSpeedMultiplierWhileRaised = 0.65f;

        [Header("Input (New Input System)")]
        [SerializeField] private InputActionReference _togglePhoneAction = null;
        [SerializeField] private InputActionReference _previousCameraAction = null;
        [SerializeField] private InputActionReference _nextCameraAction = null;
        [SerializeField] private InputActionReference _refreshCameraAction = null;
        [SerializeField] private bool _allowRightClickToggle = true;
        [SerializeField] private Key _fallbackToggleKey = Key.None;
        [SerializeField] private Key _previousCameraKey = Key.Q;
        [SerializeField] private Key _nextCameraKey = Key.E;
        [SerializeField] private Key _refreshCameraKey = Key.R;
        [SerializeField] private bool _allowScrollWheelSwitch = false;

        private Material _screenMaterial;
        private string _resolvedTextureProperty;
        private int _activeFeedIndex = -1;
        private float _manualRenderTimer;
        private float _staticNoiseRemaining;

        private bool _ownsToggleEnable;
        private bool _ownsPrevEnable;
        private bool _ownsNextEnable;
        private bool _ownsRefreshEnable;
        private bool _isSubscribedToDirector;

        public bool IsPhoneRaised { get; private set; }
        public bool IsPhoneUsable => _phoneUsable;
        public bool IsTransitioning { get; private set; }
        public bool IsStaticNoiseActive { get; private set; }
        public float RaiseProgress { get; private set; }
        public int CurrentCameraIndex => _activeFeedIndex;
        public SecurityCameraFeed CurrentCameraFeed =>
            (_activeFeedIndex >= 0 && _activeFeedIndex < _cameraFeeds.Count) ? _cameraFeeds[_activeFeedIndex] : null;
        public IReadOnlyList<SecurityCameraFeed> CameraFeeds => _cameraFeeds;

        /// <summary>举起/放下状态变化事件：(isRaised)</summary>
        public event Action<bool> OnPhoneStateChanged;

        /// <summary>监控机位切换事件：(cameraIndex, feed)</summary>
        public event Action<int, SecurityCameraFeed> OnCameraChannelChanged;

        /// <summary>某路监控信号变化事件：(cameraId, hasSignal)</summary>
        public event Action<string, bool> OnCameraSignalChanged;

        /// <summary>雪花噪点遮罩开启/结束事件：(isActive)</summary>
        public event Action<bool> OnStaticNoiseChanged;

        /// <summary>按 R 触发信号刷新时广播事件：(activeCameraId)</summary>
        public event Action<string> OnSignalRefreshed;

        private void Awake()
        {
            if (_playerController == null)
            {
                _playerController = GetComponentInParent<FirstPersonController>();
            }

            SyncFeedComponentReferences();

            DisableAllFeedCameras();
            InitializeScreenMaterial();

            _activeFeedIndex = FindInitialCameraIndex();
            RaiseProgress = 0f;
            IsPhoneRaised = false;
            IsTransitioning = false;
            IsStaticNoiseActive = false;

            SnapToPose(raised: false);
            ApplyVisibilityAndLight(false);
            SetStaticOverlayActive(false);
            ApplyScreenTexture(_monitorRenderTexture);
        }

        private void OnEnable()
        {
            _ownsToggleEnable = EnableActionIfNeeded(_togglePhoneAction);
            _ownsPrevEnable = EnableActionIfNeeded(_previousCameraAction);
            _ownsNextEnable = EnableActionIfNeeded(_nextCameraAction);
            _ownsRefreshEnable = EnableActionIfNeeded(_refreshCameraAction);
            TrySubscribeDirector();
        }

        private void Start()
        {
            TrySubscribeDirector();
        }

        private void OnDisable()
        {
            UnsubscribeDirector();
            DisableActionIfOwned(_togglePhoneAction, ref _ownsToggleEnable);
            DisableActionIfOwned(_previousCameraAction, ref _ownsPrevEnable);
            DisableActionIfOwned(_nextCameraAction, ref _ownsNextEnable);
            DisableActionIfOwned(_refreshCameraAction, ref _ownsRefreshEnable);

            CleanupActiveState();
        }

        private void TrySubscribeDirector()
        {
            if (_isSubscribedToDirector || GameDirector.Instance == null)
            {
                return;
            }

            GameDirector.Instance.OnPlayerCaughtStarted += ForceLowerPhone;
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
                GameDirector.Instance.OnPlayerCaughtStarted -= ForceLowerPhone;
            }
            _isSubscribedToDirector = false;
        }

        private void OnDestroy()
        {
            CleanupActiveState();
        }

        private void Update()
        {
            HandleInput();
            UpdatePoseLerp();
            UpdateStaticNoiseTimer();
            UpdateLowFpsCameraRender();
        }

        /// <summary>
        /// 切换举起/放下手机。
        /// </summary>
        public void TogglePhone()
        {
            if (IsPhoneRaised)
            {
                LowerPhone();
            }
            else
            {
                RaisePhone();
            }
        }

        /// <summary>
        /// 举起手机并立即抓取当前机位的监控画面。
        /// </summary>
        public void RaisePhone()
        {
            if (IsPhoneRaised || !CanUsePhoneNow())
            {
                return;
            }

            IsPhoneRaised = true;
            IsTransitioning = true;

            if (_activeFeedIndex < 0 || !IsCameraIndexPlayable(_activeFeedIndex))
            {
                _activeFeedIndex = FindInitialCameraIndex();
            }

            ApplyVisibilityAndLight(true);
            ApplyPlayerCoupling(true);
            RefreshActiveCameraFeed(renderImmediately: true);

            OnPhoneStateChanged?.Invoke(true);
            if (_activeFeedIndex >= 0)
            {
                OnCameraChannelChanged?.Invoke(_activeFeedIndex, CurrentCameraFeed);
            }
        }

        /// <summary>
        /// 放下手机并停止监控相机手动渲染。
        /// </summary>
        public void LowerPhone()
        {
            if (!IsPhoneRaised)
            {
                return;
            }

            IsPhoneRaised = false;
            IsTransitioning = true;
            ClearStaticNoise();

            ApplyPlayerCoupling(false);
            OnPhoneStateChanged?.Invoke(false);
        }

        /// <summary>
        /// 强制立即放下手机（用于受击、剧情锁或禁用手机）。
        /// </summary>
        public void ForceLowerPhone()
        {
            bool wasRaised = IsPhoneRaised;
            IsPhoneRaised = false;
            IsTransitioning = false;
            RaiseProgress = 0f;
            ClearStaticNoise();

            DisableAllFeedCameras();
            SnapToPose(raised: false);
            ApplyVisibilityAndLight(false);
            ApplyPlayerCoupling(false);

            if (wasRaised)
            {
                OnPhoneStateChanged?.Invoke(false);
            }
        }

        /// <summary>
        /// 设置当前是否允许举起手机（如序幕禁用，进入黑暗之家后开启）。
        /// </summary>
        public void SetPhoneUsable(bool usable)
        {
            _phoneUsable = usable;
            if (!_phoneUsable && IsPhoneRaised)
            {
                ForceLowerPhone();
            }
        }

        /// <summary>
        /// 切换到下一个已解锁的监控机位。
        /// </summary>
        public void NextCamera()
        {
            CycleCamera(1);
        }

        /// <summary>
        /// 切换到上一个已解锁的监控机位。
        /// </summary>
        public void PreviousCamera()
        {
            CycleCamera(-1);
        }

        /// <summary>
        /// 按索引选择已解锁的监控机位。
        /// </summary>
        public bool SelectCamera(int index)
        {
            if (!IsCameraIndexPlayable(index))
            {
                return false;
            }

            if (_activeFeedIndex == index)
            {
                return true;
            }

            _activeFeedIndex = index;
            if (IsPhoneRaised || RaiseProgress > 0f)
            {
                RefreshActiveCameraFeed(renderImmediately: true);
            }

            OnCameraChannelChanged?.Invoke(_activeFeedIndex, CurrentCameraFeed);
            return true;
        }

        /// <summary>
        /// 按 cameraId 选择监控机位。
        /// </summary>
        public bool SelectCameraById(string cameraId)
        {
            int index = FindCameraIndexById(cameraId);
            return index >= 0 && SelectCamera(index);
        }

        /// <summary>
        /// 触发 0.3s 雪花噪点遮罩并立即强制刷新当前监控相机。
        /// </summary>
        public void TriggerStaticRefresh()
        {
            if (!IsPhoneRaised || !CanUsePhoneNow())
            {
                return;
            }

            _staticNoiseRemaining = _staticNoiseDuration;
            _manualRenderTimer = 0f;

            if (!IsStaticNoiseActive)
            {
                IsStaticNoiseActive = true;
                SetStaticOverlayActive(true);
                OnStaticNoiseChanged?.Invoke(true);
            }

            if (_staticNoiseTexture != null)
            {
                ApplyScreenTexture(_staticNoiseTexture);
            }

            ForceRenderCurrentFeed();
            SecurityCameraFeed activeFeed = CurrentCameraFeed;
            OnSignalRefreshed?.Invoke(activeFeed != null ? activeFeed.cameraId : string.Empty);
        }

        /// <summary>
        /// 解锁或锁定指定 cameraId 机位。
        /// </summary>
        public void SetCameraUnlocked(string cameraId, bool unlocked)
        {
            int index = FindCameraIndexById(cameraId);
            if (index < 0)
            {
                return;
            }

            SecurityCameraFeed feed = _cameraFeeds[index];
            feed.isUnlocked = unlocked;

            if (!unlocked && _activeFeedIndex == index)
            {
                _activeFeedIndex = FindFirstUnlockedCameraIndex();

                if (IsPhoneRaised || RaiseProgress > 0f)
                {
                    RefreshActiveCameraFeed(renderImmediately: true);
                }

                OnCameraChannelChanged?.Invoke(_activeFeedIndex, CurrentCameraFeed);
            }
        }

        /// <summary>
        /// 设置指定机位信号状态（断信号时暂停抓取并显示无信号贴图）。
        /// </summary>
        public void SetCameraSignal(string cameraId, bool hasSignal)
        {
            int index = FindCameraIndexById(cameraId);
            if (index < 0)
            {
                return;
            }

            SecurityCameraFeed feed = _cameraFeeds[index];
            if (feed.hasSignal == hasSignal)
            {
                return;
            }

            feed.hasSignal = hasSignal;
            if (_activeFeedIndex == index && (IsPhoneRaised || RaiseProgress > 0f))
            {
                RefreshActiveCameraFeed(renderImmediately: true);
            }

            OnCameraSignalChanged?.Invoke(cameraId, hasSignal);
        }

        private void HandleInput()
        {
            if (GameDirector.Instance != null && GameDirector.Instance.IsPaused)
            {
                return;
            }

            if (ReadTogglePressedThisFrame())
            {
                TogglePhone();
                return;
            }

            if (!IsPhoneRaised || !CanUsePhoneNow())
            {
                return;
            }

            if (ReadRefreshPressedThisFrame())
            {
                TriggerStaticRefresh();
                return;
            }

            if (ReadPreviousCameraPressedThisFrame())
            {
                PreviousCamera();
                return;
            }

            if (ReadNextCameraPressedThisFrame())
            {
                NextCamera();
                return;
            }

            if (_allowScrollWheelSwitch && Mouse.current != null)
            {
                float scrollY = Mouse.current.scroll.ReadValue().y;
                if (scrollY > 0.01f)
                {
                    PreviousCamera();
                }
                else if (scrollY < -0.01f)
                {
                    NextCamera();
                }
            }
        }

        private void UpdatePoseLerp()
        {
            if (!IsTransitioning)
            {
                return;
            }

            Vector3 loweredPos = GetTargetLocalPosition(false);
            Vector3 raisedPos = GetTargetLocalPosition(true);
            Vector3 targetPos = IsPhoneRaised ? raisedPos : loweredPos;
            Quaternion targetRot = GetTargetLocalRotation(IsPhoneRaised);

            if (_phoneModelRoot != null)
            {
                float t = Mathf.Clamp01(Time.deltaTime * _poseLerpSpeed);
                _phoneModelRoot.localPosition = Vector3.Lerp(_phoneModelRoot.localPosition, targetPos, t);
                _phoneModelRoot.localRotation = Quaternion.Slerp(_phoneModelRoot.localRotation, targetRot, t);

                float totalSpan = Vector3.Distance(loweredPos, raisedPos);
                if (totalSpan > 0.0001f)
                {
                    float distFromLowered = Vector3.Distance(loweredPos, _phoneModelRoot.localPosition);
                    RaiseProgress = Mathf.Clamp01(distFromLowered / totalSpan);
                }
                else
                {
                    RaiseProgress = IsPhoneRaised ? 1f : 0f;
                }

                if ((targetPos - _phoneModelRoot.localPosition).sqrMagnitude <= 0.000004f)
                {
                    FinishPoseTransition();
                }
            }
            else
            {
                RaiseProgress = IsPhoneRaised ? 1f : 0f;
                FinishPoseTransition();
            }
        }

        private void FinishPoseTransition()
        {
            SnapToPose(IsPhoneRaised);
            RaiseProgress = IsPhoneRaised ? 1f : 0f;
            IsTransitioning = false;

            if (!IsPhoneRaised)
            {
                DisableAllFeedCameras();
                ApplyVisibilityAndLight(false);
            }
        }

        private void UpdateStaticNoiseTimer()
        {
            if (!IsStaticNoiseActive)
            {
                return;
            }

            _staticNoiseRemaining -= Time.deltaTime;
            if (_staticNoiseRemaining > 0f)
            {
                return;
            }

            ClearStaticNoise();
            RefreshActiveCameraFeed(renderImmediately: true);
        }

        private void UpdateLowFpsCameraRender()
        {
            if ((!IsPhoneRaised && RaiseProgress <= 0f) || IsStaticNoiseActive)
            {
                return;
            }

            SecurityCameraFeed activeFeed = CurrentCameraFeed;
            if (activeFeed == null || !activeFeed.isUnlocked || !activeFeed.hasSignal)
            {
                return;
            }

            // 若挂载了独立的 SecurityCameraFeed 组件，则由该组件自己负责 0.08s 定时手动渲染
            if (activeFeed.feedComponent != null)
            {
                return;
            }

            if (activeFeed.feedCamera == null)
            {
                return;
            }

            _manualRenderTimer += Time.deltaTime;
            if (_manualRenderTimer >= _renderInterval)
            {
                _manualRenderTimer -= _renderInterval;
                RenderFeedCameraOnce(activeFeed.feedCamera);
            }
        }

        private void CycleCamera(int direction)
        {
            int count = _cameraFeeds.Count;
            if (count == 0)
            {
                return;
            }

            int startIndex = _activeFeedIndex >= 0 ? _activeFeedIndex : 0;
            for (int step = 1; step <= count; step++)
            {
                int candidate = ((startIndex + direction * step) % count + count) % count;
                if (IsCameraIndexPlayable(candidate))
                {
                    SelectCamera(candidate);
                    return;
                }
            }
        }

        private void RefreshActiveCameraFeed(bool renderImmediately)
        {
            DisableAllFeedCameras();
            _manualRenderTimer = 0f;

            SecurityCameraFeed feed = CurrentCameraFeed;
            bool hasSource = feed != null && (feed.feedComponent != null || feed.feedCamera != null);
            if (feed == null || !feed.isUnlocked || !feed.hasSignal || !hasSource || _monitorRenderTexture == null)
            {
                if (!IsStaticNoiseActive)
                {
                    ApplyScreenTexture(_noSignalFallbackTexture != null ? _noSignalFallbackTexture : _monitorRenderTexture);
                }
                return;
            }

            if (!IsStaticNoiseActive)
            {
                ApplyScreenTexture(_monitorRenderTexture);
            }

            if (feed.feedComponent != null)
            {
                feed.feedComponent.SetFeedActive(true, _monitorRenderTexture);
                return;
            }

            feed.feedCamera.enabled = false;
            feed.feedCamera.targetTexture = _monitorRenderTexture;

            if (renderImmediately)
            {
                RenderFeedCameraOnce(feed.feedCamera);
            }
        }

        private void ForceRenderCurrentFeed()
        {
            SecurityCameraFeed feed = CurrentCameraFeed;
            if (feed == null || !feed.isUnlocked || !feed.hasSignal || _monitorRenderTexture == null)
            {
                return;
            }

            if (feed.feedComponent != null)
            {
                feed.feedComponent.ForceRenderNow(_monitorRenderTexture);
                return;
            }

            if (feed.feedCamera == null)
            {
                return;
            }

            feed.feedCamera.enabled = false;
            RenderFeedCameraOnce(feed.feedCamera);
        }

        private void RenderFeedCameraOnce(Camera cam)
        {
            if (cam == null || _monitorRenderTexture == null)
            {
                return;
            }

            cam.enabled = false;
            cam.targetTexture = _monitorRenderTexture;
            cam.Render();
        }

        private void DisableAllFeedCameras()
        {
            for (int i = 0; i < _cameraFeeds.Count; i++)
            {
                SecurityCameraFeed feed = _cameraFeeds[i];
                if (feed == null)
                {
                    continue;
                }

                if (feed.feedComponent != null)
                {
                    feed.feedComponent.SetFeedActive(false);
                }

                if (feed.feedCamera != null)
                {
                    feed.feedCamera.enabled = false;
                    if (feed.feedCamera.targetTexture == _monitorRenderTexture)
                    {
                        feed.feedCamera.targetTexture = null;
                    }
                }
            }
        }

        private void SyncFeedComponentReferences()
        {
            for (int i = 0; i < _cameraFeeds.Count; i++)
            {
                SecurityCameraFeed feed = _cameraFeeds[i];
                if (feed == null || feed.feedComponent == null)
                {
                    continue;
                }

                if (feed.feedCamera == null)
                {
                    feed.feedCamera = feed.feedComponent.FeedCamera;
                }

                if (string.IsNullOrEmpty(feed.cameraId) && !string.IsNullOrEmpty(feed.feedComponent.CameraId))
                {
                    feed.cameraId = feed.feedComponent.CameraId;
                }

                if (string.IsNullOrEmpty(feed.displayName) && !string.IsNullOrEmpty(feed.feedComponent.DisplayName))
                {
                    feed.displayName = feed.feedComponent.DisplayName;
                }
            }
        }

        private void InitializeScreenMaterial()
        {
            if (_phoneScreenRenderer == null)
            {
                return;
            }

            Material[] materials = _phoneScreenRenderer.materials;
            if (_screenMaterialIndex < 0 || _screenMaterialIndex >= materials.Length)
            {
                Debug.LogWarning($"[PhoneMonitorController] _screenMaterialIndex ({_screenMaterialIndex}) is out of range.", this);
                return;
            }

            _screenMaterial = materials[_screenMaterialIndex];
            if (_screenMaterial == null)
            {
                return;
            }

            if (!string.IsNullOrEmpty(_screenTextureProperty) && _screenMaterial.HasProperty(_screenTextureProperty))
            {
                _resolvedTextureProperty = _screenTextureProperty;
            }
            else if (_screenMaterial.HasProperty(FallbackMainTexProperty))
            {
                _resolvedTextureProperty = FallbackMainTexProperty;
            }
        }

        private void ApplyScreenTexture(Texture texture)
        {
            if (_screenMaterial == null)
            {
                return;
            }

            if (!string.IsNullOrEmpty(_resolvedTextureProperty))
            {
                _screenMaterial.SetTexture(_resolvedTextureProperty, texture);
            }

            if (_alsoBindEmissionMap && _screenMaterial.HasProperty(EmissionMapProperty))
            {
                _screenMaterial.SetTexture(EmissionMapProperty, texture);
            }
        }

        private void SnapToPose(bool raised)
        {
            if (_phoneModelRoot == null)
            {
                return;
            }

            _phoneModelRoot.localPosition = GetTargetLocalPosition(raised);
            _phoneModelRoot.localRotation = GetTargetLocalRotation(raised);
        }

        private Vector3 GetTargetLocalPosition(bool raised)
        {
            Transform anchor = raised ? _raisedAnchor : _loweredAnchor;
            if (anchor != null)
            {
                return anchor.localPosition;
            }

            return raised ? _raisedLocalPosition : _loweredLocalPosition;
        }

        private Quaternion GetTargetLocalRotation(bool raised)
        {
            Transform anchor = raised ? _raisedAnchor : _loweredAnchor;
            if (anchor != null)
            {
                return anchor.localRotation;
            }

            return Quaternion.Euler(raised ? _raisedLocalEuler : _loweredLocalEuler);
        }

        private void ApplyVisibilityAndLight(bool visible)
        {
            if (_phoneModelRoot != null && _hideModelWhenLowered)
            {
                _phoneModelRoot.gameObject.SetActive(visible);
            }

            if (_phoneScreenLight != null)
            {
                _phoneScreenLight.enabled = visible;
            }
        }

        private void SetStaticOverlayActive(bool active)
        {
            if (_staticNoiseOverlay != null)
            {
                _staticNoiseOverlay.SetActive(active);
            }
        }

        private void ClearStaticNoise()
        {
            bool wasActive = IsStaticNoiseActive;
            IsStaticNoiseActive = false;
            _staticNoiseRemaining = 0f;
            SetStaticOverlayActive(false);

            if (wasActive)
            {
                OnStaticNoiseChanged?.Invoke(false);
            }
        }

        private void ApplyPlayerCoupling(bool raised)
        {
            if (_playerController != null)
            {
                _playerController.SetSpeedMultiplier(raised ? _movementSpeedMultiplierWhileRaised : 1f);
            }

            if (GameDirector.Instance == null)
            {
                return;
            }

            if (raised)
            {
                PlayerInputLock lockMask = PlayerInputLock.None;
                if (_lockMovementWhileRaised) lockMask |= PlayerInputLock.Movement;
                if (_lockLookWhileRaised) lockMask |= PlayerInputLock.Look;

                if (lockMask != PlayerInputLock.None)
                {
                    GameDirector.Instance.AcquireInputLock(LockOwnerKey, lockMask);
                }
            }
            else
            {
                GameDirector.Instance.ReleaseInputLock(LockOwnerKey);
            }
        }

        private void CleanupActiveState()
        {
            DisableAllFeedCameras();
            ClearStaticNoise();
            IsPhoneRaised = false;
            IsTransitioning = false;
            RaiseProgress = 0f;

            if (_playerController != null)
            {
                _playerController.SetSpeedMultiplier(1f);
            }

            if (GameDirector.Instance != null)
            {
                GameDirector.Instance.ReleaseInputLock(LockOwnerKey);
            }
        }

        private bool CanUsePhoneNow()
        {
            if (!_phoneUsable)
            {
                return false;
            }

            if (GameDirector.Instance != null)
            {
                if (GameDirector.Instance.IsPaused || GameDirector.Instance.IsInputLocked(PlayerInputLock.Phone))
                {
                    return false;
                }
            }

            return true;
        }

        private bool ReadTogglePressedThisFrame()
        {
            if (_togglePhoneAction != null && _togglePhoneAction.action != null)
            {
                return _togglePhoneAction.action.WasPressedThisFrame();
            }

            if (_allowRightClickToggle && Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
            {
                bool cursorUnlocked = GameDirector.Instance != null && GameDirector.Instance.IsCursorUnlocked;
                if (!cursorUnlocked)
                {
                    return true;
                }
            }

            if (_fallbackToggleKey != Key.None && Keyboard.current != null && Keyboard.current[_fallbackToggleKey].wasPressedThisFrame)
            {
                return true;
            }

            return false;
        }

        private bool ReadPreviousCameraPressedThisFrame()
        {
            if (_previousCameraAction != null && _previousCameraAction.action != null)
            {
                return _previousCameraAction.action.WasPressedThisFrame();
            }

            return Keyboard.current != null && Keyboard.current[_previousCameraKey].wasPressedThisFrame;
        }

        private bool ReadNextCameraPressedThisFrame()
        {
            if (_nextCameraAction != null && _nextCameraAction.action != null)
            {
                return _nextCameraAction.action.WasPressedThisFrame();
            }

            return Keyboard.current != null && Keyboard.current[_nextCameraKey].wasPressedThisFrame;
        }

        private bool ReadRefreshPressedThisFrame()
        {
            if (_refreshCameraAction != null && _refreshCameraAction.action != null)
            {
                return _refreshCameraAction.action.WasPressedThisFrame();
            }

            return Keyboard.current != null && Keyboard.current[_refreshCameraKey].wasPressedThisFrame;
        }

        private int FindInitialCameraIndex()
        {
            if (IsCameraIndexPlayable(_defaultCameraIndex))
            {
                return _defaultCameraIndex;
            }

            return FindFirstUnlockedCameraIndex();
        }

        private int FindFirstUnlockedCameraIndex()
        {
            for (int i = 0; i < _cameraFeeds.Count; i++)
            {
                if (IsCameraIndexPlayable(i))
                {
                    return i;
                }
            }

            return -1;
        }

        private int FindCameraIndexById(string cameraId)
        {
            if (string.IsNullOrWhiteSpace(cameraId))
            {
                return -1;
            }

            for (int i = 0; i < _cameraFeeds.Count; i++)
            {
                if (_cameraFeeds[i] != null && string.Equals(_cameraFeeds[i].cameraId, cameraId, StringComparison.Ordinal))
                {
                    return i;
                }
            }

            return -1;
        }

        private bool IsCameraIndexPlayable(int index)
        {
            return index >= 0
                && index < _cameraFeeds.Count
                && _cameraFeeds[index] != null
                && _cameraFeeds[index].isUnlocked;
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
