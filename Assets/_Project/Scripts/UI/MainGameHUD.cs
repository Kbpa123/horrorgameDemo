using UnityEngine;
using HorrorGame.Core;
using HorrorGame.HorrorModules;
using HorrorGame.Player;

namespace HorrorGame.UI
{
    /// <summary>
    /// 主关卡（MainGame）简洁游玩 HUD（自适应 1080p ~ 4K 缩放）：
    /// 展示中心准星与交互提示、衣柜屏息条、手机监控按键提示、第一幕危机倒计时与内置占位测试音效。
    /// </summary>
    public class MainGameHUD : MonoBehaviour
    {
        [Header("Scene References (Auto-resolved if empty)")]
        [SerializeField] private PlayerInteraction _playerInteraction = null;
        [SerializeField] private PhoneMonitorController _phoneMonitor = null;
        [SerializeField] private ClosetHideSpot _closetSpot = null;
        [SerializeField] private Act1BedroomSequence _act1Sequence = null;

        [Header("Display Labels (Configured in Inspector)")]
        [SerializeField] private string _hideCountdownFormat = "CRISIS: Hide in the closet! ({0:F1}s)";
        [SerializeField] private string _closetControlsHint = "[Space] Hold Breath   |   [Mouse] Peek   |   [E] Exit";
        [SerializeField] private string _phoneControlsFormat = "{0}   |   [Q/E] Switch CAM   |   [R] Refresh   |   [RMB] Lower";
        [SerializeField] private string _controlsReminder = "[WASD] Move  [Shift] Sprint  [C] Crouch  [E] Interact  [F] Flashlight  [RMB] Phone";
        [SerializeField] private string _act1CompletedBanner = "ACT 1 COMPLETED";
        [SerializeField] private string _clarityHudFormat = "[Clarity: {0}%]";
        [SerializeField] private string _finaleCountdownFormat = "DOOR IMPACT: {0:F1}s";
        [SerializeField] private string _itemPickupToastFormat = "Picked up: {0}";
        [SerializeField] private string _itemConsumedToastFormat = "Used: {0}";
        [SerializeField] private float _itemToastDuration = 3.2f;

        [Header("Optional Procedural Placeholder Audio")]
        [SerializeField] private bool _enablePlaceholderAudio = true;
        [SerializeField] private AudioSource _closetBreathSource = null;
        [SerializeField] private AudioSource _closetHeartSource = null;
        [SerializeField] private AudioSource _oneShotSource = null;
        [SerializeField] private AudioSource _doorDogBreathSource = null;

        private AudioClip _procBreathClip;
        private AudioClip _procHeartClip;
        private AudioClip _procGaspClip;
        private AudioClip _procDogPantClip;
        private Texture2D _caughtNoiseTex;
        private string _itemToastText = string.Empty;
        private float _itemToastTimer;
        private bool _isInventorySubscribed;

        private GUIStyle _boxStyle;
        private GUIStyle _promptPillStyle;
        private GUIStyle _warningBannerStyle;
        private GUIStyle _centeredLabelStyle;
        private GUIStyle _smallHintStyle;

        private void Awake()
        {
            if (_playerInteraction == null) _playerInteraction = GetComponent<PlayerInteraction>();
            if (_phoneMonitor == null) _phoneMonitor = GetComponentInChildren<PhoneMonitorController>();
            if (_closetSpot == null) _closetSpot = FindFirstObjectByType<ClosetHideSpot>();
            if (_act1Sequence == null) _act1Sequence = FindFirstObjectByType<Act1BedroomSequence>();

            if (_enablePlaceholderAudio)
            {
                SetupPlaceholderAudio();
            }
        }

        private void Start()
        {
            TrySubscribeInventory();
        }

        private void OnEnable()
        {
            if (_closetSpot != null)
            {
                _closetSpot.OnGaspTriggered += HandleClosetGasp;
            }

            TrySubscribeInventory();
        }

        private void OnDisable()
        {
            if (_closetSpot != null)
            {
                _closetSpot.OnGaspTriggered -= HandleClosetGasp;
            }

            UnsubscribeInventory();
        }

        private void Update()
        {
            if (_itemToastTimer > 0f)
            {
                _itemToastTimer -= Time.unscaledDeltaTime;
            }

            if (!_isInventorySubscribed)
            {
                TrySubscribeInventory();
            }
        }

        private void OnDestroy()
        {
            UnsubscribeInventory();
            if (_procBreathClip != null) Destroy(_procBreathClip);
            if (_procHeartClip != null) Destroy(_procHeartClip);
            if (_procGaspClip != null) Destroy(_procGaspClip);
            if (_procDogPantClip != null) Destroy(_procDogPantClip);
            if (_caughtNoiseTex != null) Destroy(_caughtNoiseTex);
        }

        private void OnGUI()
        {
            EnsureStyles();

            float uiScale = Mathf.Max(0.75f, Screen.height / 1080f);
            float vw = Screen.width / uiScale;
            float vh = Screen.height / uiScale;

            Matrix4x4 prevMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1f));

            DrawCrosshairAndPrompt(vw, vh);
            DrawHideCountdownWarning(vw);
            DrawFinaleCountdownBanner(vw);
            DrawClosetBreathBar(vw);
            DrawPhoneControlsStrip(vw, vh);
            DrawAct1CompletionBanner(vw);
            DrawTopRightClarityBadge(vw);
            DrawBottomLeftInventoryToast(vh);
            DrawBottomControlsReminder();
            DrawCaughtBlackoutOverlay(vw, vh);

            GUI.matrix = prevMatrix;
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
            GUI.color = hasTarget ? new Color(0.55f, 1f, 0.65f, 1f) : new Color(1f, 1f, 1f, 0.85f);
            GUI.DrawTexture(new Rect(cx - dotSize * 0.5f, cy - dotSize * 0.5f, dotSize, dotSize), Texture2D.whiteTexture);
            GUI.color = prev;

            if (hasTarget && !string.IsNullOrEmpty(_playerInteraction.CurrentPrompt))
            {
                GUI.Box(new Rect(cx - 260f, cy + 26f, 520f, 44f), _playerInteraction.CurrentPrompt, _promptPillStyle);
            }
        }

        private void DrawHideCountdownWarning(float vw)
        {
            if (_act1Sequence == null || !_act1Sequence.IsHideCountdownActive)
            {
                return;
            }

            if (_closetSpot != null && _closetSpot.IsPlayerHiding)
            {
                return;
            }

            float width = 620f;
            float x = (vw - width) * 0.5f;
            string text = string.Format(_hideCountdownFormat, _act1Sequence.HideCountdownRemaining);
            GUI.Box(new Rect(x, 26f, width, 54f), text, _warningBannerStyle);
        }

        private void DrawFinaleCountdownBanner(float vw)
        {
            if (GameDirector.Instance == null
                || !GameDirector.Instance.IsFinaleCountdownActive
                || GameDirector.Instance.IsCursorUnlocked)
            {
                return;
            }

            float width = 700f;
            float x = (vw - width) * 0.5f;
            string text = string.Format(_finaleCountdownFormat, GameDirector.Instance.FinaleCountdownRemaining);
            GUI.Box(new Rect(x, 26f, width, 54f), text, _warningBannerStyle);
        }

        private void DrawClosetBreathBar(float vw)
        {
            if (_closetSpot == null || !_closetSpot.IsPlayerHiding)
            {
                return;
            }

            float width = 480f;
            float x = (vw - width) * 0.5f;
            float y = 24f;

            GUI.Box(new Rect(x - 18f, y - 6f, width + 36f, 76f), string.Empty, _boxStyle);

            Rect barBg = new Rect(x, y + 12f, width, 16f);
            Color prev = GUI.color;
            GUI.color = new Color(0.10f, 0.12f, 0.15f, 0.96f);
            GUI.DrawTexture(barBg, Texture2D.whiteTexture);

            float norm = _closetSpot.BreathRemainingNormalized;
            GUI.color = _closetSpot.IsGaspingCooldown
                ? new Color(0.95f, 0.25f, 0.25f, 1f)
                : (_closetSpot.IsHoldingBreath ? new Color(0.35f, 0.85f, 1f, 1f) : new Color(0.45f, 0.95f, 0.55f, 1f));
            GUI.DrawTexture(new Rect(barBg.x, barBg.y, barBg.width * norm, barBg.height), Texture2D.whiteTexture);
            GUI.color = prev;

            GUI.Label(new Rect(x - 10f, y + 36f, width + 20f, 26f), _closetControlsHint, _centeredLabelStyle);
        }

        private void DrawPhoneControlsStrip(float vw, float vh)
        {
            if (_phoneMonitor == null || !_phoneMonitor.IsPhoneRaised)
            {
                return;
            }

            SecurityCameraFeed feed = _phoneMonitor.CurrentCameraFeed;
            string camName = feed != null
                ? (string.IsNullOrEmpty(feed.displayName) ? feed.cameraId : $"{feed.cameraId} · {feed.displayName}")
                : "---";

            float width = 760f;
            float x = (vw - width) * 0.5f;
            float y = vh - 148f;
            string text = string.Format(_phoneControlsFormat, camName);
            GUI.Box(new Rect(x, y, width, 46f), text, _promptPillStyle);
        }

        private void DrawAct1CompletionBanner(float vw)
        {
            if (_act1Sequence == null || !_act1Sequence.IsAct1Completed)
            {
                return;
            }

            if (GameDirector.Instance != null
                && (GameDirector.Instance.IsCursorUnlocked
                    || GameDirector.Instance.CurrentStage >= StoryStage.Stage05_FakeJumpscareAndStatue))
            {
                return;
            }

            int clues = GameDirector.Instance != null ? GameDirector.Instance.CollectedClueCount : 0;
            float width = 520f;
            float x = (vw - width) * 0.5f;
            GUI.Box(new Rect(x, 26f, width, 54f), $"{_act1CompletedBanner} ({clues} / 6)", _promptPillStyle);
        }

        private void DrawTopRightClarityBadge(float vw)
        {
            if (GameDirector.Instance == null || GameDirector.Instance.IsCursorUnlocked)
            {
                return;
            }

            const float width = 250f;
            float x = vw - width - 22f;
            string label = string.Format(_clarityHudFormat, GameDirector.Instance.ReadingClarityPercent);
            GUI.Box(new Rect(x, 18f, width, 38f), label, _promptPillStyle);
        }

        private void DrawBottomControlsReminder()
        {
            if (GameDirector.Instance != null
                && (GameDirector.Instance.IsCursorUnlocked
                    || GameDirector.Instance.CurrentStage >= StoryStage.Stage05_FakeJumpscareAndStatue))
            {
                return;
            }

            GUI.Label(new Rect(22f, 18f, 900f, 28f), _controlsReminder, _smallHintStyle);
        }

        private void DrawBottomLeftInventoryToast(float vh)
        {
            if (_itemToastTimer <= 0f || string.IsNullOrEmpty(_itemToastText))
            {
                return;
            }

            if (GameDirector.Instance != null
                && (GameDirector.Instance.IsCursorUnlocked || GameDirector.Instance.CaughtBlackoutAlpha > 0.05f))
            {
                return;
            }

            float alpha = Mathf.Clamp01(_itemToastTimer / 0.45f);
            Color prevColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.Box(new Rect(24f, vh - 76f, 400f, 46f), _itemToastText, _promptPillStyle);
            GUI.color = prevColor;
        }

        private void TrySubscribeInventory()
        {
            if (_isInventorySubscribed || SimpleInventory.Instance == null)
            {
                return;
            }

            SimpleInventory.Instance.OnItemAdded += HandleItemAdded;
            SimpleInventory.Instance.OnItemConsumed += HandleItemConsumed;
            _isInventorySubscribed = true;
        }

        private void UnsubscribeInventory()
        {
            if (!_isInventorySubscribed || SimpleInventory.Instance == null)
            {
                _isInventorySubscribed = false;
                return;
            }

            SimpleInventory.Instance.OnItemAdded -= HandleItemAdded;
            SimpleInventory.Instance.OnItemConsumed -= HandleItemConsumed;
            _isInventorySubscribed = false;
        }

        private void HandleItemAdded(string itemId, string displayName)
        {
            string label = string.IsNullOrEmpty(displayName) ? itemId : displayName;
            _itemToastText = string.Format(_itemPickupToastFormat, label);
            _itemToastTimer = Mathf.Max(0.5f, _itemToastDuration);
        }

        private void HandleItemConsumed(string itemId)
        {
            string displayName = SimpleInventory.Instance != null ? SimpleInventory.Instance.GetDisplayName(itemId) : itemId;
            string label = string.IsNullOrEmpty(displayName) ? itemId : displayName;
            _itemToastText = string.Format(_itemConsumedToastFormat, label);
            _itemToastTimer = Mathf.Max(0.5f, _itemToastDuration);
        }

        private void DrawCaughtBlackoutOverlay(float vw, float vh)
        {
            if (GameDirector.Instance == null)
            {
                return;
            }

            float blackout = GameDirector.Instance.CaughtBlackoutAlpha;
            float staticAlpha = GameDirector.Instance.CaughtStaticNoiseAlpha;
            if (blackout <= 0.001f && staticAlpha <= 0.001f)
            {
                return;
            }

            Color prevColor = GUI.color;
            if (blackout > 0.001f)
            {
                GUI.color = new Color(0f, 0f, 0f, blackout);
                GUI.DrawTexture(new Rect(0f, 0f, vw, vh), Texture2D.whiteTexture);
            }

            if (staticAlpha > 0.001f)
            {
                EnsureCaughtNoiseTexture();
                float jitterU = Mathf.Repeat(Time.unscaledTime * 17.3f, 1f);
                float jitterV = Mathf.Repeat(Time.unscaledTime * 23.7f, 1f);
                GUI.color = new Color(1f, 1f, 1f, staticAlpha * (1f - blackout * 0.72f));
                GUI.DrawTextureWithTexCoords(
                    new Rect(0f, 0f, vw, vh),
                    _caughtNoiseTex,
                    new Rect(jitterU, jitterV, 6f, 3.5f));
            }

            GUI.color = prevColor;
        }

        private void EnsureCaughtNoiseTexture()
        {
            if (_caughtNoiseTex != null)
            {
                return;
            }

            const int size = 128;
            _caughtNoiseTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat
            };

            System.Random rng = new System.Random(7788);
            Color32[] pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                byte v = (byte)rng.Next(10, 245);
                pixels[i] = new Color32(v, v, v, 255);
            }

            _caughtNoiseTex.SetPixels32(pixels);
            _caughtNoiseTex.Apply();
        }

        private void HandleClosetGasp()
        {
            if (_enablePlaceholderAudio && _oneShotSource != null && _procGaspClip != null)
            {
                _oneShotSource.PlayOneShot(_procGaspClip, 0.9f);
            }
        }

        private void SetupPlaceholderAudio()
        {
            if (_oneShotSource == null)
            {
                _oneShotSource = gameObject.AddComponent<AudioSource>();
                _oneShotSource.playOnAwake = false;
                _oneShotSource.spatialBlend = 0f;
            }

            if (_closetBreathSource != null && _closetBreathSource.clip == null)
            {
                _procBreathClip = CreateBreathClip();
                _closetBreathSource.clip = _procBreathClip;
                _closetBreathSource.loop = true;
                _closetBreathSource.playOnAwake = false;
            }

            if (_closetHeartSource != null && _closetHeartSource.clip == null)
            {
                _procHeartClip = CreateHeartClip();
                _closetHeartSource.clip = _procHeartClip;
                _closetHeartSource.loop = true;
                _closetHeartSource.playOnAwake = false;
            }

            _procGaspClip = CreateGaspClip();

            if (_doorDogBreathSource != null)
            {
                if (_doorDogBreathSource.clip == null)
                {
                    _procDogPantClip = CreateDogPantClip();
                    _doorDogBreathSource.clip = _procDogPantClip;
                }

                _doorDogBreathSource.loop = true;
                _doorDogBreathSource.spatialBlend = 1f;
                if (_doorDogBreathSource.enabled && _doorDogBreathSource.gameObject.activeInHierarchy && !_doorDogBreathSource.isPlaying)
                {
                    _doorDogBreathSource.Play();
                }
            }
        }

        private static AudioClip CreateBreathClip()
        {
            const int sr = 22050;
            const int samples = sr * 2;
            float[] data = new float[samples];
            System.Random rng = new System.Random(101);
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Pow(Mathf.Sin(t * Mathf.PI * 0.5f), 2f) * 0.14f;
                lp = Mathf.Lerp(lp, (float)(rng.NextDouble() * 2.0 - 1.0), 0.08f);
                data[i] = lp * env;
            }
            AudioClip clip = AudioClip.Create("Act1_ProcBreath", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateHeartClip()
        {
            const int sr = 22050;
            float[] data = new float[sr];
            for (int i = 0; i < sr; i++)
            {
                float t = (float)i / sr;
                float lub = t < 0.14f ? Mathf.Exp(-t * 28f) * Mathf.Sin(2f * Mathf.PI * 62f * t) : 0f;
                float dub = (t >= 0.24f && t < 0.38f) ? Mathf.Exp(-(t - 0.24f) * 32f) * Mathf.Sin(2f * Mathf.PI * 54f * (t - 0.24f)) * 0.8f : 0f;
                data[i] = (lub + dub) * 0.5f;
            }
            AudioClip clip = AudioClip.Create("Act1_ProcHeart", sr, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateGaspClip()
        {
            const int sr = 22050;
            int samples = Mathf.RoundToInt(sr * 0.45f);
            float[] data = new float[samples];
            System.Random rng = new System.Random(404);
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-t * 11f);
                data[i] = (((float)(rng.NextDouble() * 2.0 - 1.0) * 0.5f) + Mathf.Sin(2f * Mathf.PI * 340f * t) * 0.5f) * env * 0.35f;
            }
            AudioClip clip = AudioClip.Create("Act1_ProcGasp", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateDogPantClip()
        {
            const int sr = 22050;
            const int samples = (int)(sr * 1.4f);
            float[] data = new float[samples];
            System.Random rng = new System.Random(606);
            float lp = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / sr;
                float cycle = Mathf.Repeat(t * 2.8f, 1f);
                float env = cycle < 0.42f ? Mathf.Sin(cycle / 0.42f * Mathf.PI) : 0.08f;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, white, 0.14f);
                float throat = Mathf.Sin(2f * Mathf.PI * 105f * t) * 0.12f;
                data[i] = (lp * 0.36f + throat) * env;
            }

            AudioClip clip = AudioClip.Create("Act1_ProcDogPant", samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void EnsureStyles()
        {
            if (_boxStyle == null)
            {
                _boxStyle = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.MiddleCenter,
                    richText = true,
                    fontSize = 18
                };
                _boxStyle.normal.textColor = Color.white;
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
                _promptPillStyle.normal.textColor = new Color(1f, 0.94f, 0.68f, 1f);
            }

            if (_warningBannerStyle == null)
            {
                _warningBannerStyle = new GUIStyle(_promptPillStyle)
                {
                    fontSize = 22
                };
                _warningBannerStyle.normal.textColor = new Color(1f, 0.40f, 0.34f, 1f);
            }

            if (_centeredLabelStyle == null)
            {
                _centeredLabelStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 16
                };
                _centeredLabelStyle.normal.textColor = Color.white;
            }

            if (_smallHintStyle == null)
            {
                _smallHintStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleLeft,
                    fontSize = 15
                };
                _smallHintStyle.normal.textColor = new Color(0.85f, 0.90f, 0.95f, 0.72f);
            }
        }
    }
}
