using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using HorrorGame.Core;

namespace HorrorGame.Rendering
{
    /// <summary>
    /// 视觉滤镜预设枚举（对应序幕暖黄、正篇冷青、好结局清晰暖白）。
    /// </summary>
    public enum VisualPreset
    {
        Prologue_Windmill = 0,
        DarkHouse = 1,
        GoodEnding_ClearLight = 2
    }

    /// <summary>
    /// 单套视觉预设的 URP Volume、PS1 复古材质与场景雾效参数包。
    /// </summary>
    [Serializable]
    public struct VisualPresetProfile
    {
        [Header("PS1 Retro Shader Parameters")]
        [Range(0f, 1f)] public float retroIntensity;
        [Range(120f, 720f)] public float targetVerticalResolution;
        [Range(4f, 64f)] public float colorSteps;
        [Range(0f, 1f)] public float ditherStrength;
        [Range(0f, 0.6f)] public float scanlineIntensity;
        [Range(0f, 0.2f)] public float noiseIntensity;
        [Range(0f, 0.005f)] public float chromaticShift;
        [Range(0f, 1f)] public float retroVignetteIntensity;

        [Header("URP Volume - Color & Bloom")]
        public Color colorFilter;
        public float postExposure;
        [Range(-100f, 100f)] public float saturation;
        [Range(-100f, 100f)] public float contrast;
        [Min(0f)] public float bloomIntensity;
        [Min(0f)] public float bloomThreshold;

        [Header("URP Volume - Vignette & Film Grain")]
        public Color vignetteColor;
        [Range(0f, 1f)] public float vignetteIntensity;
        [Range(0.01f, 1f)] public float vignetteSmoothness;
        [Range(0f, 1f)] public float filmGrainIntensity;

        [Header("Scene Exponential Fog")]
        public Color fogColor;
        [Min(0f)] public float fogDensity;

        public static VisualPresetProfile CreatePrologueDefault()
        {
            return new VisualPresetProfile
            {
                retroIntensity = 0.72f,
                targetVerticalResolution = 270f,
                colorSteps = 16f,
                ditherStrength = 0.30f,
                scanlineIntensity = 0.06f,
                noiseIntensity = 0.02f,
                chromaticShift = 0.0004f,
                retroVignetteIntensity = 0.15f,
                colorFilter = new Color(1f, 0.835f, 0.420f, 1f), // #FFD56B
                postExposure = 0.15f,
                saturation = 22f,
                contrast = 8f,
                bloomIntensity = 1.6f,
                bloomThreshold = 0.78f,
                vignetteColor = new Color(0.22f, 0.14f, 0.05f, 1f),
                vignetteIntensity = 0.25f,
                vignetteSmoothness = 0.40f,
                filmGrainIntensity = 0.04f,
                fogColor = new Color(0.88f, 0.74f, 0.44f, 1f),
                fogDensity = 0.025f
            };
        }

        public static VisualPresetProfile CreateDarkHouseDefault()
        {
            return new VisualPresetProfile
            {
                retroIntensity = 1.0f,
                targetVerticalResolution = 240f,
                colorSteps = 12f,
                ditherStrength = 0.50f,
                scanlineIntensity = 0.14f,
                noiseIntensity = 0.04f,
                chromaticShift = 0.0006f,
                retroVignetteIntensity = 0.36f,
                colorFilter = new Color(0.64f, 0.78f, 0.92f, 1f),
                postExposure = -0.05f,
                saturation = -18f,
                contrast = 14f,
                bloomIntensity = 0.65f,
                bloomThreshold = 1.0f,
                vignetteColor = new Color(0.04f, 0.06f, 0.08f, 1f),
                vignetteIntensity = 0.44f,
                vignetteSmoothness = 0.42f,
                filmGrainIntensity = 0.06f,
                fogColor = new Color(0.02f, 0.028f, 0.04f, 1f),
                fogDensity = 0.068f
            };
        }

        public static VisualPresetProfile CreateGoodEndingDefault()
        {
            return new VisualPresetProfile
            {
                retroIntensity = 0f,
                targetVerticalResolution = 720f,
                colorSteps = 64f,
                ditherStrength = 0f,
                scanlineIntensity = 0f,
                noiseIntensity = 0f,
                chromaticShift = 0f,
                retroVignetteIntensity = 0f,
                colorFilter = new Color(1f, 0.97f, 0.92f, 1f),
                postExposure = 0.25f,
                saturation = 4f,
                contrast = 5f,
                bloomIntensity = 0.45f,
                bloomThreshold = 1.05f,
                vignetteColor = Color.black,
                vignetteIntensity = 0f,
                vignetteSmoothness = 0.35f,
                filmGrainIntensity = 0f,
                fogColor = new Color(0.95f, 0.94f, 0.90f, 1f),
                fogDensity = 0.004f
            };
        }

        public static VisualPresetProfile Lerp(VisualPresetProfile a, VisualPresetProfile b, float t)
        {
            float clamped = Mathf.Clamp01(t);
            return new VisualPresetProfile
            {
                retroIntensity = Mathf.Lerp(a.retroIntensity, b.retroIntensity, clamped),
                targetVerticalResolution = Mathf.Lerp(a.targetVerticalResolution, b.targetVerticalResolution, clamped),
                colorSteps = Mathf.Lerp(a.colorSteps, b.colorSteps, clamped),
                ditherStrength = Mathf.Lerp(a.ditherStrength, b.ditherStrength, clamped),
                scanlineIntensity = Mathf.Lerp(a.scanlineIntensity, b.scanlineIntensity, clamped),
                noiseIntensity = Mathf.Lerp(a.noiseIntensity, b.noiseIntensity, clamped),
                chromaticShift = Mathf.Lerp(a.chromaticShift, b.chromaticShift, clamped),
                retroVignetteIntensity = Mathf.Lerp(a.retroVignetteIntensity, b.retroVignetteIntensity, clamped),
                colorFilter = Color.Lerp(a.colorFilter, b.colorFilter, clamped),
                postExposure = Mathf.Lerp(a.postExposure, b.postExposure, clamped),
                saturation = Mathf.Lerp(a.saturation, b.saturation, clamped),
                contrast = Mathf.Lerp(a.contrast, b.contrast, clamped),
                bloomIntensity = Mathf.Lerp(a.bloomIntensity, b.bloomIntensity, clamped),
                bloomThreshold = Mathf.Lerp(a.bloomThreshold, b.bloomThreshold, clamped),
                vignetteColor = Color.Lerp(a.vignetteColor, b.vignetteColor, clamped),
                vignetteIntensity = Mathf.Lerp(a.vignetteIntensity, b.vignetteIntensity, clamped),
                vignetteSmoothness = Mathf.Lerp(a.vignetteSmoothness, b.vignetteSmoothness, clamped),
                filmGrainIntensity = Mathf.Lerp(a.filmGrainIntensity, b.filmGrainIntensity, clamped),
                fogColor = Color.Lerp(a.fogColor, b.fogColor, clamped),
                fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, clamped)
            };
        }
    }

    /// <summary>
    /// PS1 复古滤镜与三段式色调总控：
    /// 统一驱动 URP Global Volume、Full Screen Pass 复古材质与场景指数雾效，支持 TransitionToPreset 与 SetRetroIntensity。
    /// </summary>
    public class SanityVolumeController : MonoBehaviour
    {
        private static readonly int RetroIntensityId = Shader.PropertyToID("_RetroIntensity");
        private static readonly int TargetVerticalResId = Shader.PropertyToID("_TargetVerticalResolution");
        private static readonly int ColorStepsId = Shader.PropertyToID("_ColorSteps");
        private static readonly int DitherStrengthId = Shader.PropertyToID("_DitherStrength");
        private static readonly int ScanlineIntensityId = Shader.PropertyToID("_ScanlineIntensity");
        private static readonly int NoiseIntensityId = Shader.PropertyToID("_NoiseIntensity");
        private static readonly int ChromaticShiftId = Shader.PropertyToID("_ChromaticShift");
        private static readonly int RetroVignetteIntensityId = Shader.PropertyToID("_VignetteIntensity");

        public static SanityVolumeController Instance { get; private set; }

        [Header("Scene References")]
        [SerializeField] private Volume _globalVolume = null;
        [Tooltip("挂载在 URP Full Screen Pass Renderer Feature 上的 PS1 复古后处理材质。")]
        [SerializeField] private Material _retroFullScreenMaterial = null;

        [Header("Stage Sync, Fog & Transition Timing")]
        [SerializeField] private bool _autoSyncWithGameDirector = true;
        [SerializeField] private bool _controlSceneFog = true;
        [SerializeField] private VisualPreset _initialPreset = VisualPreset.Prologue_Windmill;
        [SerializeField, Min(0.05f)] private float _defaultTransitionDuration = 1.2f;
        [SerializeField, Min(0.05f)] private float _goodEndingTransitionDuration = 1.5f;

        [Header("Preset Profiles")]
        [SerializeField] private VisualPresetProfile _prologueProfile = VisualPresetProfile.CreatePrologueDefault();
        [SerializeField] private VisualPresetProfile _darkHouseProfile = VisualPresetProfile.CreateDarkHouseDefault();
        [SerializeField] private VisualPresetProfile _goodEndingProfile = VisualPresetProfile.CreateGoodEndingDefault();

        private VolumeProfile _runtimeProfile;
        private ColorAdjustments _colorAdjustments;
        private Bloom _bloom;
        private Vignette _vignette;
        private FilmGrain _filmGrain;

        private VisualPresetProfile _currentState;
        private VisualPresetProfile _fromState;
        private VisualPresetProfile _targetState;
        private float _transitionDuration;
        private float _transitionElapsed;
        private bool _isTransitioning;

        private bool _hasMaterialSnapshot;
        private VisualPresetProfile _initialMaterialSnapshot;
        private bool _hasFogSnapshot;
        private bool _initialFogEnabled;
        private FogMode _initialFogMode;
        private Color _initialFogColor;
        private float _initialFogDensity;
        private bool _isSubscribedToDirector;
        private float _sensoryOverloadIntensity;

        public VisualPreset CurrentPreset { get; private set; }
        public float CurrentRetroIntensity => _currentState.retroIntensity;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            InitializeRuntimeVolumeProfile();
            SnapshotInitialMaterial();
            SnapshotInitialFog();
            ApplyPresetImmediate(_initialPreset);
        }

        private void OnEnable()
        {
            TrySubscribeDirector();
        }

        private void Start()
        {
            TrySubscribeDirector();

            if (_autoSyncWithGameDirector && GameDirector.Instance != null)
            {
                SyncPresetForStage(GameDirector.Instance.CurrentStage, immediate: true);
            }
        }

        private void OnDisable()
        {
            UnsubscribeDirector();
        }

        private void OnDestroy()
        {
            UnsubscribeDirector();
            RestoreInitialMaterial();
            RestoreInitialFog();

            if (_runtimeProfile != null)
            {
                Destroy(_runtimeProfile);
                _runtimeProfile = null;
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }

        // 室内沿用复古滤镜，收低曝光，走出庭院门后恢复序幕暖色。
        public void SetWardLighting(bool powered)
        {
            _isTransitioning = false;
            _currentState = _prologueProfile;
            _currentState.colorFilter = new Color(.78f, .92f, 1f);
            _currentState.postExposure = powered ? -.4f : -1.45f;
            _currentState.saturation = -24f;
            _currentState.bloomIntensity = .2f;
            ApplyProfileToTargets(_currentState);
        }

        private void Update()
        {
            if (!_isTransitioning)
            {
                return;
            }

            _transitionElapsed += Time.deltaTime;
            float rawT = _transitionDuration > 0.0001f ? Mathf.Clamp01(_transitionElapsed / _transitionDuration) : 1f;
            float smoothT = Mathf.SmoothStep(0f, 1f, rawT);

            _currentState = VisualPresetProfile.Lerp(_fromState, _targetState, smoothT);
            ApplyProfileToTargets(_currentState);

            if (rawT >= 1f)
            {
                _isTransitioning = false;
            }
        }

        /// <summary>
        /// 平滑过渡到指定视觉预设（好结局默认使用 1.5s 归零时间）。
        /// </summary>
        public void TransitionToPreset(VisualPreset targetPreset)
        {
            float duration = targetPreset == VisualPreset.GoodEnding_ClearLight
                ? _goodEndingTransitionDuration
                : _defaultTransitionDuration;

            TransitionToPreset(targetPreset, duration);
        }

        /// <summary>
        /// 在指定时长内平滑过渡到目标视觉预设。
        /// </summary>
        public void TransitionToPreset(VisualPreset targetPreset, float durationSeconds)
        {
            CurrentPreset = targetPreset;
            _fromState = _currentState;
            _targetState = GetProfile(targetPreset);
            _transitionDuration = Mathf.Max(0.01f, durationSeconds);
            _transitionElapsed = 0f;
            _isTransitioning = true;
        }

        /// <summary>
        /// 立即切换并应用指定视觉预设（无渐变）。
        /// </summary>
        public void ApplyPresetImmediate(VisualPreset targetPreset)
        {
            CurrentPreset = targetPreset;
            _isTransitioning = false;
            _currentState = GetProfile(targetPreset);
            _fromState = _currentState;
            _targetState = _currentState;
            ApplyProfileToTargets(_currentState);
        }

        /// <summary>
        /// 动态调节 PS1 复古滤镜强度（0 = 完全清晰原画，1 = 完整复古滤镜）。
        /// </summary>
        public void SetRetroIntensity(float intensity0To1)
        {
            _isTransitioning = false;
            _currentState.retroIntensity = Mathf.Clamp01(intensity0To1);

            if (_retroFullScreenMaterial != null && _retroFullScreenMaterial.HasProperty(RetroIntensityId))
            {
                _retroFullScreenMaterial.SetFloat(RetroIntensityId, _currentState.retroIntensity);
            }
        }

        /// <summary>
        /// 设置或清除感官过载滤镜强度（0 = 正常预设，1 = 全屏噪点/暗角/色散拉满，供被抓昏厥演出使用）。
        /// </summary>
        public void SetSensoryOverload(float intensity0To1)
        {
            _sensoryOverloadIntensity = Mathf.Clamp01(intensity0To1);
            ApplyProfileToTargets(_currentState);
        }

        /// <summary>
        /// 清除感官过载状态，恢复当前阶段滤镜。
        /// </summary>
        public void ClearSensoryOverload()
        {
            SetSensoryOverload(0f);
        }

        private void HandleDirectorStageChanged(StoryStage previousStage, StoryStage newStage)
        {
            if (!_autoSyncWithGameDirector)
            {
                return;
            }

            SyncPresetForStage(newStage, immediate: false);
        }

        private void SyncPresetForStage(StoryStage stage, bool immediate)
        {
            VisualPreset targetPreset;
            switch (stage)
            {
                case StoryStage.None:
                    return;
                case StoryStage.Prologue_Windmill:
                case StoryStage.Ending_Bad_Windmill:
                    targetPreset = VisualPreset.Prologue_Windmill;
                    break;
                case StoryStage.Ending_Good_Light:
                    targetPreset = VisualPreset.GoodEnding_ClearLight;
                    break;
                default:
                    targetPreset = VisualPreset.DarkHouse;
                    break;
            }

            if (immediate)
            {
                ApplyPresetImmediate(targetPreset);
            }
            else
            {
                TransitionToPreset(targetPreset);
            }
        }

        private VisualPresetProfile GetProfile(VisualPreset preset)
        {
            switch (preset)
            {
                case VisualPreset.Prologue_Windmill:
                    return _prologueProfile;
                case VisualPreset.GoodEnding_ClearLight:
                    return _goodEndingProfile;
                default:
                    return _darkHouseProfile;
            }
        }

        private void InitializeRuntimeVolumeProfile()
        {
            if (_globalVolume == null)
            {
                _globalVolume = GetComponent<Volume>();
            }

            if (_globalVolume == null)
            {
                return;
            }

            // 运行时克隆 Profile，防止 Play Mode 修改磁盘上的 VolumeProfile.asset
            _runtimeProfile = _globalVolume.sharedProfile != null
                ? Instantiate(_globalVolume.sharedProfile)
                : ScriptableObject.CreateInstance<VolumeProfile>();

            _runtimeProfile.name = "Runtime_SanityVolumeProfile";
            _globalVolume.profile = _runtimeProfile;

            _colorAdjustments = EnsureVolumeComponent<ColorAdjustments>(_runtimeProfile);
            _bloom = EnsureVolumeComponent<Bloom>(_runtimeProfile);
            _vignette = EnsureVolumeComponent<Vignette>(_runtimeProfile);
            _filmGrain = EnsureVolumeComponent<FilmGrain>(_runtimeProfile);
        }

        private static T EnsureVolumeComponent<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet(out T component))
            {
                component = profile.Add<T>(true);
            }
            component.active = true;
            return component;
        }

        private void ApplyProfileToTargets(VisualPresetProfile profile)
        {
            VisualPresetProfile effective = profile;
            if (_sensoryOverloadIntensity > 0.001f)
            {
                effective.noiseIntensity = Mathf.Lerp(profile.noiseIntensity, 0.20f, _sensoryOverloadIntensity);
                effective.retroVignetteIntensity = Mathf.Lerp(profile.retroVignetteIntensity, 1.0f, _sensoryOverloadIntensity);
                effective.chromaticShift = Mathf.Lerp(profile.chromaticShift, 0.005f, _sensoryOverloadIntensity);
                effective.vignetteIntensity = Mathf.Lerp(profile.vignetteIntensity, 1.0f, _sensoryOverloadIntensity);
                effective.filmGrainIntensity = Mathf.Lerp(profile.filmGrainIntensity, 1.0f, _sensoryOverloadIntensity);
                effective.postExposure = Mathf.Lerp(profile.postExposure, -1.8f, _sensoryOverloadIntensity);
            }

            if (_colorAdjustments != null)
            {
                _colorAdjustments.colorFilter.Override(effective.colorFilter);
                _colorAdjustments.postExposure.Override(effective.postExposure);
                _colorAdjustments.saturation.Override(effective.saturation);
                _colorAdjustments.contrast.Override(effective.contrast);
            }

            if (_bloom != null)
            {
                _bloom.intensity.Override(effective.bloomIntensity);
                _bloom.threshold.Override(effective.bloomThreshold);
            }

            if (_vignette != null)
            {
                _vignette.color.Override(effective.vignetteColor);
                _vignette.intensity.Override(effective.vignetteIntensity);
                _vignette.smoothness.Override(effective.vignetteSmoothness);
            }

            if (_filmGrain != null)
            {
                _filmGrain.type.Override(FilmGrainLookup.Medium1);
                _filmGrain.intensity.Override(effective.filmGrainIntensity);
            }

            if (_controlSceneFog)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = effective.fogColor;
                RenderSettings.fogDensity = effective.fogDensity;
            }

            ApplyMaterialParameters(effective);
        }

        private void ApplyMaterialParameters(VisualPresetProfile profile)
        {
            if (_retroFullScreenMaterial == null)
            {
                return;
            }

            SetMaterialFloatIfHas(RetroIntensityId, Mathf.Clamp01(profile.retroIntensity));
            SetMaterialFloatIfHas(TargetVerticalResId, profile.targetVerticalResolution);
            SetMaterialFloatIfHas(ColorStepsId, profile.colorSteps);
            SetMaterialFloatIfHas(DitherStrengthId, profile.ditherStrength);
            SetMaterialFloatIfHas(ScanlineIntensityId, profile.scanlineIntensity);
            SetMaterialFloatIfHas(NoiseIntensityId, profile.noiseIntensity);
            SetMaterialFloatIfHas(ChromaticShiftId, profile.chromaticShift);
            SetMaterialFloatIfHas(RetroVignetteIntensityId, Mathf.Clamp01(profile.retroVignetteIntensity));
        }

        private void SetMaterialFloatIfHas(int propertyId, float value)
        {
            if (_retroFullScreenMaterial.HasProperty(propertyId))
            {
                _retroFullScreenMaterial.SetFloat(propertyId, value);
            }
        }

        private void SnapshotInitialMaterial()
        {
            if (_retroFullScreenMaterial == null)
            {
                return;
            }

            _hasMaterialSnapshot = true;
            _initialMaterialSnapshot = new VisualPresetProfile
            {
                retroIntensity = GetMaterialFloatOrDefault(RetroIntensityId, 1f),
                targetVerticalResolution = GetMaterialFloatOrDefault(TargetVerticalResId, 240f),
                colorSteps = GetMaterialFloatOrDefault(ColorStepsId, 12f),
                ditherStrength = GetMaterialFloatOrDefault(DitherStrengthId, 0.45f),
                scanlineIntensity = GetMaterialFloatOrDefault(ScanlineIntensityId, 0.12f),
                noiseIntensity = GetMaterialFloatOrDefault(NoiseIntensityId, 0.04f),
                chromaticShift = GetMaterialFloatOrDefault(ChromaticShiftId, 0.0006f),
                retroVignetteIntensity = GetMaterialFloatOrDefault(RetroVignetteIntensityId, 0.38f)
            };
        }

        private void RestoreInitialMaterial()
        {
            if (_hasMaterialSnapshot && _retroFullScreenMaterial != null)
            {
                ApplyMaterialParameters(_initialMaterialSnapshot);
            }
        }

        private void SnapshotInitialFog()
        {
            _hasFogSnapshot = true;
            _initialFogEnabled = RenderSettings.fog;
            _initialFogMode = RenderSettings.fogMode;
            _initialFogColor = RenderSettings.fogColor;
            _initialFogDensity = RenderSettings.fogDensity;
        }

        private void RestoreInitialFog()
        {
            if (!_hasFogSnapshot)
            {
                return;
            }

            RenderSettings.fog = _initialFogEnabled;
            RenderSettings.fogMode = _initialFogMode;
            RenderSettings.fogColor = _initialFogColor;
            RenderSettings.fogDensity = _initialFogDensity;
        }

        private float GetMaterialFloatOrDefault(int propertyId, float fallback)
        {
            return _retroFullScreenMaterial.HasProperty(propertyId)
                ? _retroFullScreenMaterial.GetFloat(propertyId)
                : fallback;
        }

        private void TrySubscribeDirector()
        {
            if (_isSubscribedToDirector || GameDirector.Instance == null)
            {
                return;
            }

            GameDirector.Instance.OnStageChanged += HandleDirectorStageChanged;
            GameDirector.Instance.OnSensoryOverloadChanged += SetSensoryOverload;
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
                GameDirector.Instance.OnSensoryOverloadChanged -= SetSensoryOverload;
            }
            _isSubscribedToDirector = false;
        }

        [ContextMenu("Debug/Transition To Prologue (Warm Yellow)")]
        private void Debug_TransitionToPrologue()
        {
            TransitionToPreset(VisualPreset.Prologue_Windmill);
        }

        [ContextMenu("Debug/Transition To DarkHouse (Cold Cyan)")]
        private void Debug_TransitionToDarkHouse()
        {
            TransitionToPreset(VisualPreset.DarkHouse);
        }

        [ContextMenu("Debug/Transition To GoodEnding (Clear Light 1.5s)")]
        private void Debug_TransitionToGoodEnding()
        {
            TransitionToPreset(VisualPreset.GoodEnding_ClearLight);
        }
    }
}
