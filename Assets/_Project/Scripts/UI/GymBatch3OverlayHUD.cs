using UnityEngine;
using HorrorGame.Core;
using HorrorGame.HorrorModules;
using HorrorGame.Player;

namespace HorrorGame.UI
{
    /// <summary>
    /// 第 3 批白模验证专用 OnGUI 调试 HUD（已适配 1080p ~ 4K DPI 自适应缩放）：
    /// 展示准星/交互按键提示条、手电筒与手机操作提示、衣柜屏息条、木头人僵直、P.T. 循环计数与 15s 终局倒计时，
    /// 并在缺少音频素材时自动合成轻量白模测试音效。
    /// </summary>
    public class GymBatch3OverlayHUD : MonoBehaviour
    {
        [Header("Player & UI References")]
        [SerializeField] private FirstPersonController _playerController = null;
        [SerializeField] private PlayerInteraction _playerInteraction = null;
        [SerializeField] private PhoneMonitorController _phoneMonitor = null;
        [SerializeField] private FlashlightController _flashlight = null;

        [Header("Batch 3 Horror Modules")]
        [SerializeField] private ClosetHideSpot _closetSpot = null;
        [SerializeField] private WeepingShadow _weepingShadow = null;
        [SerializeField] private LoopCorridorPortal _loopPortal = null;
        [SerializeField] private FakeJumpscareTrigger _jumpscareTrigger = null;
        [SerializeField] private FinaleWardrobe _finaleWardrobe = null;

        [Header("Procedural Whitebox Audio Fallback")]
        [SerializeField] private bool _enableProceduralTestAudio = true;
        [SerializeField] private AudioSource _closetBreathSource = null;
        [SerializeField] private AudioSource _closetHeartSource = null;
        [SerializeField] private AudioSource _oneShotFeedbackSource = null;

        private AudioClip _procBreathClip;
        private AudioClip _procHeartClip;
        private AudioClip _procGaspClip;
        private AudioClip _procScareClip;
        private AudioClip _procBangClip;
        private float _lastBangTime = -10f;
        private float _caughtBannerTimer;

        private GUIStyle _boxStyle;
        private GUIStyle _promptStyle;
        private GUIStyle _promptPillStyle;
        private GUIStyle _bannerStyle;
        private GUIStyle _hintStyle;
        private GUIStyle _centeredSmallStyle;

        private void Awake()
        {
            ResolveReferences();

            if (_enableProceduralTestAudio)
            {
                SetupProceduralAudioClips();
            }
        }

        private void OnEnable()
        {
            if (_closetSpot != null)
            {
                _closetSpot.OnGaspTriggered += HandleClosetGasp;
            }

            if (_jumpscareTrigger != null)
            {
                _jumpscareTrigger.OnTriggered += HandleJumpscareTriggered;
            }

            if (_weepingShadow != null)
            {
                _weepingShadow.OnPlayerCaught += HandleShadowCaught;
            }

            if (GameDirector.Instance != null)
            {
                GameDirector.Instance.OnFinaleCountdownTick += HandleFinaleTick;
            }
        }

        private void OnDisable()
        {
            if (_closetSpot != null)
            {
                _closetSpot.OnGaspTriggered -= HandleClosetGasp;
            }

            if (_jumpscareTrigger != null)
            {
                _jumpscareTrigger.OnTriggered -= HandleJumpscareTriggered;
            }

            if (_weepingShadow != null)
            {
                _weepingShadow.OnPlayerCaught -= HandleShadowCaught;
            }

            if (GameDirector.Instance != null)
            {
                GameDirector.Instance.OnFinaleCountdownTick -= HandleFinaleTick;
            }
        }

        private void OnDestroy()
        {
            DestroyProceduralClip(ref _procBreathClip);
            DestroyProceduralClip(ref _procHeartClip);
            DestroyProceduralClip(ref _procGaspClip);
            DestroyProceduralClip(ref _procScareClip);
            DestroyProceduralClip(ref _procBangClip);
        }

        private void Update()
        {
            if (_caughtBannerTimer > 0f)
            {
                _caughtBannerTimer = Mathf.Max(0f, _caughtBannerTimer - Time.deltaTime);
            }
        }

        private void OnGUI()
        {
            EnsureStyles();

            // 按 1080p 基准缩放 GUI 矩阵，确保 2K/4K 屏幕下提示文字清晰可读
            float uiScale = Mathf.Max(0.75f, Screen.height / 1080f);
            float virtualWidth = Screen.width / uiScale;
            float virtualHeight = Screen.height / uiScale;

            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1f));

            DrawCrosshairAndPrompt(virtualWidth, virtualHeight);
            DrawTelemetryBox();
            DrawClosetBreathBar(virtualWidth);
            DrawPhoneActionBar(virtualWidth, virtualHeight);
            DrawFinaleCountdownBanner(virtualWidth);
            DrawCaughtBanner(virtualWidth);
            DrawControlsHint(virtualHeight);

            GUI.matrix = previousMatrix;
        }

        private void DrawCrosshairAndPrompt(float vw, float vh)
        {
            bool cursorUnlocked = GameDirector.Instance != null && GameDirector.Instance.IsCursorUnlocked;
            bool phoneRaised = _phoneMonitor != null && _phoneMonitor.IsPhoneRaised;
            bool hiding = _closetSpot != null && _closetSpot.IsPlayerHiding;

            if (cursorUnlocked || phoneRaised || hiding)
            {
                return;
            }

            float cx = vw * 0.5f;
            float cy = vh * 0.5f;
            bool hasTarget = _playerInteraction != null && _playerInteraction.HasValidTarget;

            float dotSize = hasTarget ? 10f : 6f;
            Color prev = GUI.color;
            GUI.color = hasTarget ? new Color(0.45f, 1f, 0.55f, 1f) : new Color(1f, 1f, 1f, 0.9f);
            GUI.DrawTexture(new Rect(cx - dotSize * 0.5f, cy - dotSize * 0.5f, dotSize, dotSize), Texture2D.whiteTexture);
            GUI.color = prev;

            if (hasTarget && !string.IsNullOrEmpty(_playerInteraction.CurrentPrompt))
            {
                GUI.Box(
                    new Rect(cx - 250f, cy + 26f, 500f, 44f),
                    _playerInteraction.CurrentPrompt,
                    _promptPillStyle);
            }
        }

        private void DrawTelemetryBox()
        {
            GameDirector director = GameDirector.Instance;
            string stageText = director != null ? director.CurrentStage.ToString() : "N/A";
            string cluesText = director != null ? $"{director.CollectedClueCount} / 6" : "0 / 6";
            string flashText = _flashlight != null ? (_flashlight.IsOn ? "ON" : "OFF") : "N/A";

            string closetText = _closetSpot != null
                ? (_closetSpot.IsPlayerHiding
                    ? (_closetSpot.IsHoldingBreath ? "HIDING (Breath Held)" : "HIDING (Peeking)")
                    : "Outside")
                : "N/A";

            string shadowText = _weepingShadow != null
                ? (_weepingShadow.IsActive
                    ? $"Active | Frozen: {_weepingShadow.IsFrozen} | WP: {_weepingShadow.CurrentWaypointIndex}"
                    : "Inactive")
                : "N/A";

            string loopText = _loopPortal != null
                ? $"{_loopPortal.CurrentLoopCount} / {_loopPortal.RequiredLoopCount} (Unlocked: {_loopPortal.IsUnlocked})"
                : "N/A";

            string body =
                $"<b>GYM_BATCH3_VERIFY TELEMETRY</b>\n" +
                $"Stage: {stageText}  |  Clues: {cluesText}  |  Flashlight [F]: {flashText}\n" +
                $"Closet: {closetText}  |  Speed: {(_playerController != null ? _playerController.CurrentPlanarSpeed : 0f):F2} m/s\n" +
                $"WeepingShadow: {shadowText}\n" +
                $"PT Loop Corridor: {loopText}";

            GUI.Box(new Rect(20f, 20f, 640f, 128f), body, _boxStyle);
        }

        private void DrawClosetBreathBar(float vw)
        {
            if (_closetSpot == null || !_closetSpot.IsPlayerHiding)
            {
                return;
            }

            float width = 520f;
            float x = (vw - width) * 0.5f;
            float y = 24f;

            string stateTag = _closetSpot.IsGaspingCooldown
                ? "<color=#FF5555>OUT OF BREATH (GASP!)</color>"
                : (_closetSpot.IsHoldingBreath
                    ? "<color=#66D9FF>HOLDING BREATH</color>"
                    : "<color=#A8F0A8>BREATHING</color>");

            GUI.Box(new Rect(x - 18f, y - 6f, width + 36f, 92f), string.Empty, _boxStyle);
            GUI.Label(new Rect(x, y, width, 28f), $"<b>INSIDE CLOSET</b>  [{stateTag}]", _promptStyle);

            Rect barBg = new Rect(x, y + 32f, width, 16f);
            Color prev = GUI.color;
            GUI.color = new Color(0.10f, 0.12f, 0.14f, 0.98f);
            GUI.DrawTexture(barBg, Texture2D.whiteTexture);

            float norm = _closetSpot.BreathRemainingNormalized;
            GUI.color = _closetSpot.IsGaspingCooldown
                ? new Color(0.95f, 0.25f, 0.25f, 1f)
                : (_closetSpot.IsHoldingBreath ? new Color(0.35f, 0.85f, 1f, 1f) : new Color(0.45f, 0.95f, 0.55f, 1f));
            GUI.DrawTexture(new Rect(barBg.x, barBg.y, barBg.width * norm, barBg.height), Texture2D.whiteTexture);
            GUI.color = prev;

            GUI.Label(
                new Rect(x - 10f, y + 54f, width + 20f, 26f),
                "[Hold Space] Hold Breath   |   [Mouse] Peek (-15°..+15°)   |   [E] Exit Closet",
                _centeredSmallStyle);
        }

        private void DrawPhoneActionBar(float vw, float vh)
        {
            if (_phoneMonitor == null || !_phoneMonitor.IsPhoneRaised)
            {
                return;
            }

            SecurityCameraFeed feed = _phoneMonitor.CurrentCameraFeed;
            string camLabel = feed != null ? $"{feed.cameraId} ({feed.displayName})" : "NO SIGNAL";
            string staticTag = _phoneMonitor.IsStaticNoiseActive ? "  [REFRESHING...]" : string.Empty;

            float width = 760f;
            float x = (vw - width) * 0.5f;
            float y = vh - 86f;

            string text =
                $"<b>PHONE MONITOR: {camLabel}{staticTag}</b>\n" +
                "[Q] Prev CAM   |   [E] Next CAM   |   [R] 0.3s Static Refresh   |   [Right Click] Lower Phone";
            GUI.Box(new Rect(x, y, width, 64f), text, _promptPillStyle);
        }

        private void DrawFinaleCountdownBanner(float vw)
        {
            if (GameDirector.Instance == null || !GameDirector.Instance.IsFinaleCountdownActive)
            {
                return;
            }

            float remaining = GameDirector.Instance.FinaleCountdownRemaining;
            float width = 680f;
            float x = (vw - width) * 0.5f;
            float y = 24f;

            string text =
                $"<b>DOOR POUNDING: {remaining:F1}s</b>\n" +
                "[E] Push Wardrobe (Bad Ending)   |   Hold Back to 0s (True Ending)";
            GUI.Box(new Rect(x, y, width, 82f), text, _bannerStyle);
        }

        private void DrawCaughtBanner(float vw)
        {
            if (_caughtBannerTimer <= 0f)
            {
                return;
            }

            float width = 560f;
            float x = (vw - width) * 0.5f;
            GUI.Box(new Rect(x, 120f, width, 54f), "CAUGHT BY WEEPING SHADOW! (Resetting Position)", _bannerStyle);
        }

        private void DrawControlsHint(float vh)
        {
            const string controls =
                "<b>KEYBINDS</b>\n" +
                "[WASD] Move   [Shift] Sprint   [C / Ctrl] Crouch   [Mouse] Look\n" +
                "[E] Interact / Closet / Push Wardrobe   [F] Flashlight (or Flip Clue)\n" +
                "[Space] Hold Breath (in Closet)   [Right Click] Phone ([Q/E] CAM, [R] Refresh)\n" +
                "[0] & [1-7] Jump StoryStage (Editor)";

            GUI.Box(new Rect(20f, vh - 134f, 700f, 114f), controls, _hintStyle);
        }

        private void HandleClosetGasp()
        {
            if (_enableProceduralTestAudio && _oneShotFeedbackSource != null && _procGaspClip != null)
            {
                _oneShotFeedbackSource.PlayOneShot(_procGaspClip, 0.9f);
            }
        }

        private void HandleJumpscareTriggered()
        {
            if (_enableProceduralTestAudio && _oneShotFeedbackSource != null && _procScareClip != null)
            {
                _oneShotFeedbackSource.PlayOneShot(_procScareClip, 0.85f);
            }
        }

        private void HandleShadowCaught()
        {
            _caughtBannerTimer = 2.0f;
            HandleJumpscareTriggered();
            if (_weepingShadow != null)
            {
                _weepingShadow.ResetToStart();
            }
        }

        private void HandleFinaleTick(float remainingSeconds, float normalizedRemaining)
        {
            if (!_enableProceduralTestAudio || _oneShotFeedbackSource == null || _procBangClip == null)
            {
                return;
            }

            float progress = 1f - normalizedRemaining;
            float interval = Mathf.Lerp(1.1f, 0.30f, progress);
            if (Time.time - _lastBangTime >= interval)
            {
                _lastBangTime = Time.time;
                _oneShotFeedbackSource.PlayOneShot(_procBangClip, Mathf.Lerp(0.3f, 0.95f, progress));
            }
        }

        private void ResolveReferences()
        {
            if (_playerController == null) _playerController = GetComponent<FirstPersonController>();
            if (_playerInteraction == null) _playerInteraction = GetComponent<PlayerInteraction>();
            if (_phoneMonitor == null) _phoneMonitor = GetComponentInChildren<PhoneMonitorController>();
            if (_flashlight == null) _flashlight = GetComponentInChildren<FlashlightController>();
            if (_closetSpot == null) _closetSpot = FindFirstObjectByType<ClosetHideSpot>();
            if (_weepingShadow == null) _weepingShadow = FindFirstObjectByType<WeepingShadow>();
            if (_loopPortal == null) _loopPortal = FindFirstObjectByType<LoopCorridorPortal>();
            if (_jumpscareTrigger == null) _jumpscareTrigger = FindFirstObjectByType<FakeJumpscareTrigger>();
            if (_finaleWardrobe == null) _finaleWardrobe = FindFirstObjectByType<FinaleWardrobe>();
        }

        private void SetupProceduralAudioClips()
        {
            if (_oneShotFeedbackSource == null)
            {
                _oneShotFeedbackSource = gameObject.AddComponent<AudioSource>();
                _oneShotFeedbackSource.playOnAwake = false;
                _oneShotFeedbackSource.spatialBlend = 0f;
            }

            if (_closetBreathSource != null && _closetBreathSource.clip == null)
            {
                _procBreathClip = CreateBreathLoopClip();
                _closetBreathSource.clip = _procBreathClip;
                _closetBreathSource.loop = true;
                _closetBreathSource.playOnAwake = false;
            }

            if (_closetHeartSource != null && _closetHeartSource.clip == null)
            {
                _procHeartClip = CreateHeartbeatLoopClip();
                _closetHeartSource.clip = _procHeartClip;
                _closetHeartSource.loop = true;
                _closetHeartSource.playOnAwake = false;
            }

            _procGaspClip = CreateBurstClip(0.45f, 340f, 0.35f);
            _procScareClip = CreateBurstClip(0.22f, 620f, 0.50f);
            _procBangClip = CreateThumpClip(0.18f, 82f, 0.65f);
        }

        private static AudioClip CreateBreathLoopClip()
        {
            const int sampleRate = 22050;
            const int samples = sampleRate * 2;
            float[] data = new float[samples];
            System.Random rng = new System.Random(101);
            float lp = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Pow(Mathf.Sin(t * Mathf.PI * 0.5f), 2f) * 0.14f;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, white, 0.08f);
                data[i] = lp * env;
            }

            AudioClip clip = AudioClip.Create("Proc_BreathLoop", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateHeartbeatLoopClip()
        {
            const int sampleRate = 22050;
            const int samples = sampleRate;
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float lub = t < 0.14f ? Mathf.Exp(-t * 28f) * Mathf.Sin(2f * Mathf.PI * 62f * t) : 0f;
                float dub = (t >= 0.24f && t < 0.38f) ? Mathf.Exp(-(t - 0.24f) * 32f) * Mathf.Sin(2f * Mathf.PI * 54f * (t - 0.24f)) * 0.8f : 0f;
                data[i] = (lub + dub) * 0.5f;
            }

            AudioClip clip = AudioClip.Create("Proc_HeartLoop", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateBurstClip(float duration, float toneHz, float amp)
        {
            const int sampleRate = 22050;
            int samples = Mathf.RoundToInt(sampleRate * duration);
            float[] data = new float[samples];
            System.Random rng = new System.Random(404);

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Exp(-t * (5f / duration));
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.5f;
                float tone = Mathf.Sin(2f * Mathf.PI * toneHz * t) * 0.5f;
                data[i] = (noise + tone) * env * amp;
            }

            AudioClip clip = AudioClip.Create("Proc_Burst", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateThumpClip(float duration, float freqHz, float amp)
        {
            const int sampleRate = 22050;
            int samples = Mathf.RoundToInt(sampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Exp(-t * 22f);
                data[i] = Mathf.Sin(2f * Mathf.PI * freqHz * t) * env * amp;
            }

            AudioClip clip = AudioClip.Create("Proc_Thump", samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static void DestroyProceduralClip(ref AudioClip clip)
        {
            if (clip != null)
            {
                Destroy(clip);
                clip = null;
            }
        }

        private void EnsureStyles()
        {
            if (_boxStyle == null)
            {
                _boxStyle = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.UpperLeft,
                    richText = true,
                    fontSize = 18,
                    padding = new RectOffset(14, 14, 10, 10)
                };
                _boxStyle.normal.textColor = Color.white;
            }

            if (_promptStyle == null)
            {
                _promptStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    richText = true,
                    fontSize = 20,
                    fontStyle = FontStyle.Bold
                };
                _promptStyle.normal.textColor = new Color(0.98f, 0.94f, 0.65f, 1f);
            }

            if (_promptPillStyle == null)
            {
                _promptPillStyle = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.MiddleCenter,
                    richText = true,
                    fontSize = 20,
                    fontStyle = FontStyle.Bold,
                    padding = new RectOffset(14, 14, 8, 8)
                };
                _promptPillStyle.normal.textColor = new Color(1f, 0.94f, 0.62f, 1f);
            }

            if (_bannerStyle == null)
            {
                _bannerStyle = new GUIStyle(_boxStyle)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 22
                };
                _bannerStyle.normal.textColor = new Color(1f, 0.45f, 0.38f, 1f);
            }

            if (_hintStyle == null)
            {
                _hintStyle = new GUIStyle(_boxStyle)
                {
                    fontSize = 16
                };
            }

            if (_centeredSmallStyle == null)
            {
                _centeredSmallStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    richText = true,
                    fontSize = 16
                };
                _centeredSmallStyle.normal.textColor = Color.white;
            }
        }
    }
}
