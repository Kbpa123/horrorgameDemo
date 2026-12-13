using System;
using UnityEngine;
using UnityEngine.InputSystem;
using HorrorGame.Core;

namespace HorrorGame.Player
{
    /// <summary>
    /// 第一人称手电筒控制器（New Input System）：
    /// 默认按 F 键切换开关，与 WeepingShadow 的光照注视判定联动；
    /// 自动响应 GameDirector 暂停与交互锁（避免在阅读线索界面按 F 翻面时误开关手电）。
    /// </summary>
    public class FlashlightController : MonoBehaviour
    {
        [Header("Light & Audio")]
        [Tooltip("手电筒聚光灯组件（留空则自动查找子物体中的 Light）。")]
        [SerializeField] private Light _flashlight = null;
        [SerializeField] private bool _startOn = true;
        [SerializeField] private AudioSource _audioSource = null;
        [SerializeField] private AudioClip _toggleClip = null;
        [SerializeField, Range(0f, 1f)] private float _toggleVolume = 0.65f;

        [Header("Input (New Input System)")]
        [SerializeField] private InputActionReference _toggleAction = null;
        [SerializeField] private Key _toggleKey = Key.F;

        private bool _ownsToggleEnable;

        public bool IsOn { get; private set; }
        public Light FlashlightLight => _flashlight;

        /// <summary>手电筒开关状态变化事件：(isOn)</summary>
        public event Action<bool> OnFlashlightToggled;

        private void Awake()
        {
            if (_flashlight == null)
            {
                _flashlight = GetComponentInChildren<Light>();
            }

            ApplyLightState(_startOn, notify: false);
        }

        private void OnEnable()
        {
            if (_toggleAction != null && _toggleAction.action != null && !_toggleAction.action.enabled)
            {
                _toggleAction.action.Enable();
                _ownsToggleEnable = true;
            }
        }

        private void OnDisable()
        {
            if (_ownsToggleEnable && _toggleAction != null && _toggleAction.action != null)
            {
                _toggleAction.action.Disable();
            }
            _ownsToggleEnable = false;
        }

        private void Update()
        {
            if (!CanToggleNow())
            {
                return;
            }

            if (ReadTogglePressedThisFrame())
            {
                Toggle();
            }
        }

        /// <summary>
        /// 切换手电筒开关状态。
        /// </summary>
        public void Toggle()
        {
            SetOn(!IsOn);
        }

        /// <summary>
        /// 设置手电筒开启或关闭。
        /// </summary>
        public void SetOn(bool on)
        {
            if (IsOn == on && _flashlight != null && _flashlight.enabled == on)
            {
                return;
            }

            ApplyLightState(on, notify: true);
        }

        private void ApplyLightState(bool on, bool notify)
        {
            IsOn = on;
            if (_flashlight != null)
            {
                _flashlight.enabled = on;
            }

            if (notify)
            {
                if (_toggleClip != null)
                {
                    if (_audioSource != null)
                    {
                        _audioSource.PlayOneShot(_toggleClip, _toggleVolume);
                    }
                    else
                    {
                        AudioSource.PlayClipAtPoint(_toggleClip, transform.position, _toggleVolume);
                    }
                }

                OnFlashlightToggled?.Invoke(IsOn);
            }
        }

        private bool CanToggleNow()
        {
            if (GameDirector.Instance == null)
            {
                return true;
            }

            return !GameDirector.Instance.IsPaused
                && !GameDirector.Instance.IsInputLocked(PlayerInputLock.Interact);
        }

        private bool ReadTogglePressedThisFrame()
        {
            if (_toggleAction != null && _toggleAction.action != null)
            {
                return _toggleAction.action.WasPressedThisFrame();
            }

            Keyboard keyboard = Keyboard.current;
            return keyboard != null && _toggleKey != Key.None && keyboard[_toggleKey].wasPressedThisFrame;
        }
    }
}
