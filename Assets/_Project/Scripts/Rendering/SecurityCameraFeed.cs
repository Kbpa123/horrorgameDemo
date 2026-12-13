using UnityEngine;

namespace HorrorGame.Rendering
{
    /// <summary>
    /// 低帧率监控摄像机组件（符合 AGENTS.md 3.5）：
    /// 默认禁用自动每帧渲染（camera.enabled = false），激活时按固定间隔（默认 0.08s，约 12.5 FPS）
    /// 手动调用 camera.Render() 输出到 RenderTexture，兼顾 GPU 性能与复古监控卡顿质感。
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class SecurityCameraFeed : MonoBehaviour
    {
        [Header("Channel Identity")]
        [SerializeField] private string _cameraId = "CAM_01";
        [SerializeField] private string _displayName = string.Empty;

        [Header("Low-FPS Render Settings")]
        [SerializeField] private RenderTexture _targetRenderTexture = null;
        [SerializeField, Min(0.01f)] private float _renderInterval = 0.08f;
        [SerializeField] private bool _isUnlocked = true;
        [SerializeField] private bool _hasSignal = true;
        [SerializeField] private bool _renderWhenActive = true;

        [Header("Optional Night-Vision Infrared Light")]
        [Tooltip("可选：仅在每次手动 Render 抓帧瞬间点亮的红外补光灯，不影响玩家肉眼看到的场景亮度。")]
        [SerializeField] private Light _nightVisionLight = null;

        [Header("Hallucination Layer Isolation (Toy Phone)")]
        [SerializeField] private bool _enforceHallucinationLayerIsolation = true;
        [Tooltip("仅玩具手机相机可见的幻觉层（如扭曲怪物、沸腾黑泥），主摄像机自动剔除该层。")]
        [SerializeField] private string _hallucinationLayerName = "HallucinationOnly";
        [Tooltip("仅主摄像机可见的现实物体层，玩具手机屏幕自动剔除该层。")]
        [SerializeField] private string _realityOnlyLayerName = "RealityOnly";

        private Camera _camera;
        private float _renderTimer;
        private RenderTexture _activeTargetOverride;

        public Camera FeedCamera => _camera != null ? _camera : GetComponent<Camera>();
        public string CameraId => _cameraId;
        public string DisplayName => _displayName;
        public bool IsUnlocked => _isUnlocked;
        public bool HasSignal => _hasSignal;
        public bool IsFeedActive { get; private set; }
        public float RenderInterval => _renderInterval;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            if (_camera != null)
            {
                _camera.enabled = false;
            }

            if (_nightVisionLight != null)
            {
                _nightVisionLight.enabled = false;
            }

            ApplyHallucinationLayerIsolation();
        }

        private void Start()
        {
            ApplyHallucinationLayerIsolation();
        }

        private void OnDisable()
        {
            IsFeedActive = false;
            if (_camera != null)
            {
                _camera.enabled = false;
            }

            if (_nightVisionLight != null)
            {
                _nightVisionLight.enabled = false;
            }
        }

        private void Update()
        {
            if (!IsFeedActive || !_renderWhenActive || !_isUnlocked || !_hasSignal)
            {
                return;
            }

            _renderTimer += Time.deltaTime;
            if (_renderTimer >= _renderInterval)
            {
                _renderTimer -= _renderInterval;
                ForceRenderNow(_activeTargetOverride);
            }
        }

        /// <summary>
        /// 启用或停用当前监控摄像机的低帧率定时抓帧。
        /// </summary>
        public void SetFeedActive(bool active, RenderTexture overrideTarget = null)
        {
            IsFeedActive = active;
            _activeTargetOverride = overrideTarget;
            _renderTimer = 0f;

            if (_camera == null)
            {
                _camera = GetComponent<Camera>();
            }

            if (_camera == null)
            {
                return;
            }

            _camera.enabled = false;
            RenderTexture rt = overrideTarget != null ? overrideTarget : _targetRenderTexture;

            if (active && _isUnlocked && _hasSignal && rt != null)
            {
                RenderCameraFrame(rt);
            }
            else if (!active)
            {
                _camera.targetTexture = null;
            }
        }

        /// <summary>
        /// 立即手动抓取一帧画面到目标 RenderTexture（保持 camera.enabled = false）。
        /// </summary>
        public void ForceRenderNow(RenderTexture overrideTarget = null)
        {
            if (_camera == null)
            {
                _camera = GetComponent<Camera>();
            }

            RenderTexture rt = overrideTarget != null
                ? overrideTarget
                : (_activeTargetOverride != null ? _activeTargetOverride : _targetRenderTexture);

            if (_camera == null || rt == null || !_isUnlocked || !_hasSignal)
            {
                return;
            }

            RenderCameraFrame(rt);
        }

        private void RenderCameraFrame(RenderTexture rt)
        {
            bool toggleIr = _nightVisionLight != null;
            if (toggleIr)
            {
                _nightVisionLight.enabled = true;
            }

            try
            {
                _camera.enabled = false;
                _camera.targetTexture = rt;
                _camera.Render();
            }
            finally
            {
                if (toggleIr)
                {
                    _nightVisionLight.enabled = false;
                }
            }
        }

        /// <summary>
        /// 动态设置信号状态。
        /// </summary>
        public void SetSignal(bool hasSignal)
        {
            _hasSignal = hasSignal;
        }

        /// <summary>
        /// 动态解锁或锁定该监控机位。
        /// </summary>
        public void SetUnlocked(bool unlocked)
        {
            _isUnlocked = unlocked;
        }

        /// <summary>
        /// 配置玩具手机幻觉渲染隔离：
        /// 手机相机保留 HallucinationOnly 并剔除 RealityOnly；主摄像机剔除 HallucinationOnly 并保留 RealityOnly。
        /// </summary>
        public void ApplyHallucinationLayerIsolation(Camera mainCameraOverride = null)
        {
            if (!_enforceHallucinationLayerIsolation)
            {
                return;
            }

            if (_camera == null)
            {
                _camera = GetComponent<Camera>();
            }

            int hallucinationLayer = !string.IsNullOrWhiteSpace(_hallucinationLayerName)
                ? LayerMask.NameToLayer(_hallucinationLayerName)
                : -1;
            int realityOnlyLayer = !string.IsNullOrWhiteSpace(_realityOnlyLayerName)
                ? LayerMask.NameToLayer(_realityOnlyLayerName)
                : -1;

            if (_camera != null)
            {
                if (hallucinationLayer >= 0)
                {
                    _camera.cullingMask |= 1 << hallucinationLayer;
                }

                if (realityOnlyLayer >= 0)
                {
                    _camera.cullingMask &= ~(1 << realityOnlyLayer);
                }
            }

            Camera mainCam = mainCameraOverride != null ? mainCameraOverride : Camera.main;
            if (mainCam != null && mainCam != _camera)
            {
                if (hallucinationLayer >= 0)
                {
                    mainCam.cullingMask &= ~(1 << hallucinationLayer);
                }

                if (realityOnlyLayer >= 0)
                {
                    mainCam.cullingMask |= 1 << realityOnlyLayer;
                }
            }
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = IsFeedActive ? Color.green : (_isUnlocked ? Color.cyan : Color.gray);
            Gizmos.DrawWireSphere(transform.position, 0.18f);
            Gizmos.DrawRay(transform.position, transform.forward * 1.4f);

#if UNITY_EDITOR
            UnityEditor.Handles.Label(
                transform.position + Vector3.up * 0.35f,
                $"{_cameraId} ({_renderInterval:F2}s)");
#endif
        }
    }
}
