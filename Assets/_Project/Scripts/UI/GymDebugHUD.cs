using UnityEngine;
using HorrorGame.Core;
using HorrorGame.Player;

namespace HorrorGame.UI
{
    /// <summary>
    /// 白模手感测试专用 HUD（基于 OnGUI，已适配 1080p ~ 4K 自适应缩放）：
    /// 实时显示屏幕中心准星、射线交互提示、角色移动/蹲伏/Yaw 限位、脚步脉冲与手机监控状态。
    /// </summary>
    public class GymDebugHUD : MonoBehaviour
    {
        [Header("Target Components (Auto-resolved if empty)")]
        [SerializeField] private FirstPersonController _playerController = null;
        [SerializeField] private PlayerInteraction _playerInteraction = null;
        [SerializeField] private PhoneMonitorController _phoneMonitor = null;

        [Header("HUD Toggles")]
        [SerializeField] private bool _showCrosshair = true;
        [SerializeField] private bool _showTelemetry = true;
        [SerializeField] private bool _showControlsHint = true;

        private float _footstepFlashTimer;
        private bool _lastStepWasSprint;
        private GUIStyle _boxStyle;
        private GUIStyle _promptPillStyle;
        private GUIStyle _hintStyle;

        private void Awake()
        {
            if (_playerController == null)
            {
                _playerController = GetComponent<FirstPersonController>();
                if (_playerController == null)
                {
                    _playerController = FindFirstObjectByType<FirstPersonController>();
                }
            }

            if (_playerInteraction == null)
            {
                _playerInteraction = GetComponent<PlayerInteraction>();
                if (_playerInteraction == null)
                {
                    _playerInteraction = FindFirstObjectByType<PlayerInteraction>();
                }
            }

            if (_phoneMonitor == null)
            {
                _phoneMonitor = GetComponentInChildren<PhoneMonitorController>();
                if (_phoneMonitor == null)
                {
                    _phoneMonitor = FindFirstObjectByType<PhoneMonitorController>();
                }
            }
        }

        private void OnEnable()
        {
            if (_playerController != null)
            {
                _playerController.OnFootstep += HandleFootstep;
            }
        }

        private void OnDisable()
        {
            if (_playerController != null)
            {
                _playerController.OnFootstep -= HandleFootstep;
            }
        }

        private void Update()
        {
            if (_footstepFlashTimer > 0f)
            {
                _footstepFlashTimer = Mathf.Max(0f, _footstepFlashTimer - Time.deltaTime);
            }
        }

        private void OnGUI()
        {
            EnsureStyles();

            float uiScale = Mathf.Max(0.75f, Screen.height / 1080f);
            float vw = Screen.width / uiScale;
            float vh = Screen.height / uiScale;

            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1f));

            if (_showCrosshair)
            {
                DrawCrosshairAndPrompt(vw, vh);
            }

            if (_showTelemetry)
            {
                DrawTelemetryPanel();
            }

            if (_showControlsHint)
            {
                DrawControlsPanel(vh);
            }

            GUI.matrix = previousMatrix;
        }

        private void HandleFootstep(bool isSprinting)
        {
            _footstepFlashTimer = 0.22f;
            _lastStepWasSprint = isSprinting;
        }

        private void DrawCrosshairAndPrompt(float vw, float vh)
        {
            bool cursorUnlocked = GameDirector.Instance != null && GameDirector.Instance.IsCursorUnlocked;
            bool phoneRaised = _phoneMonitor != null && _phoneMonitor.IsPhoneRaised;

            if (cursorUnlocked || phoneRaised)
            {
                return;
            }

            float centerX = vw * 0.5f;
            float centerY = vh * 0.5f;
            bool hasTarget = _playerInteraction != null && _playerInteraction.HasValidTarget;

            float dotSize = hasTarget ? 10f : 6f;
            Color previousColor = GUI.color;
            GUI.color = hasTarget ? Color.green : new Color(1f, 1f, 1f, 0.85f);
            GUI.DrawTexture(
                new Rect(centerX - dotSize * 0.5f, centerY - dotSize * 0.5f, dotSize, dotSize),
                Texture2D.whiteTexture);
            GUI.color = previousColor;

            if (hasTarget && !string.IsNullOrEmpty(_playerInteraction.CurrentPrompt))
            {
                Rect promptRect = new Rect(centerX - 240f, centerY + 26f, 480f, 42f);
                GUI.Box(promptRect, _playerInteraction.CurrentPrompt, _promptPillStyle);
            }
        }

        private void DrawTelemetryPanel()
        {
            GameDirector director = GameDirector.Instance;
            string stageText = director != null ? director.CurrentStage.ToString() : "No GameDirector";
            string cluesText = director != null ? director.CollectedClueCount.ToString() : "0";
            string locksText = director != null ? director.ActiveInputLocks.ToString() : "None";
            string countdownText = (director != null && director.IsFinaleCountdownActive)
                ? $" | Finale: {director.FinaleCountdownRemaining:F1}s"
                : string.Empty;

            string moveText = "N/A";
            if (_playerController != null)
            {
                string stepPulse = _footstepFlashTimer > 0f
                    ? (_lastStepWasSprint ? " [STEP-RUN]" : " [STEP]")
                    : string.Empty;
                moveText = $"Speed: {_playerController.CurrentPlanarSpeed:F2} m/s | " +
                           $"Crouch: {_playerController.IsCrouching} | " +
                           $"Sprint: {_playerController.IsSprinting} | " +
                           $"YawClamp: {_playerController.IsYawClamped}{stepPulse}";
            }

            string phoneText = "N/A";
            if (_phoneMonitor != null)
            {
                SecurityCameraFeed feed = _phoneMonitor.CurrentCameraFeed;
                string camId = feed != null ? feed.cameraId : "None";
                phoneText = $"Raised: {_phoneMonitor.IsPhoneRaised} | " +
                            $"CAM: {camId} | " +
                            $"Static: {_phoneMonitor.IsStaticNoiseActive}";
            }

            string body =
                $"<b>GYM_TEST TELEMETRY</b>\n" +
                $"Stage: {stageText}{countdownText}\n" +
                $"Clues: {cluesText} | InputLocks: {locksText}\n" +
                $"Player: {moveText}\n" +
                $"Phone: {phoneText}";

            GUI.Box(new Rect(20f, 20f, 680f, 134f), body, _boxStyle);
        }

        private void DrawControlsPanel(float vh)
        {
            const string controls =
                "<b>CONTROLS</b>\n" +
                "WASD: Move | Shift: Sprint | C / Ctrl: Crouch | Mouse: Look\n" +
                "E: Interact (or Exit Closet) | Mouse1 (Right Click): Toggle 3D Phone\n" +
                "Phone Up -> Q / E: Switch CCTV | R: 0.3s Static Refresh\n" +
                "Editor Debug -> 0: Prologue | 1-7: Jump StoryStage01..07";

            GUI.Box(new Rect(20f, vh - 134f, 680f, 114f), controls, _hintStyle);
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

            if (_promptPillStyle == null)
            {
                _promptPillStyle = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 20,
                    fontStyle = FontStyle.Bold,
                    padding = new RectOffset(12, 12, 8, 8)
                };
                _promptPillStyle.normal.textColor = new Color(0.98f, 0.96f, 0.65f, 1f);
            }

            if (_hintStyle == null)
            {
                _hintStyle = new GUIStyle(_boxStyle)
                {
                    fontSize = 16
                };
            }
        }
    }
}
