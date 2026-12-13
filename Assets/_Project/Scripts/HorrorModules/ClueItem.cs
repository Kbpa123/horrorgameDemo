using UnityEngine;
using UnityEngine.Events;
using HorrorGame.Core;
using HorrorGame.Player;
using HorrorGame.UI;

namespace HorrorGame.HorrorModules
{
    /// <summary>
    /// 场景双面线索道具组件（实现 IInteractable）：
    /// 玩家按 E 拾取后记录核心线索统计并弹出 ClueReaderUI。
    /// </summary>
    public class ClueItem : MonoBehaviour, IInteractable
    {
        [Header("Clue Data")]
        [SerializeField] private ClueDataSO _clueData = null;
        [Tooltip("未在 ClueDataSO 设置覆盖提示时使用的格式，{0} 将替换为线索标题。")]
        [SerializeField] private string _promptFormat = "[E] {0}";

        [Header("Pickup Behavior")]
        [SerializeField] private bool _hideVisualAfterPickup = false;
        [SerializeField] private bool _disableInteractionAfterPickup = false;

        [Header("References & Events")]
        [Tooltip("可选：手动绑定 ClueReaderUI；留空则在运行时自动查找场景实例。")]
        [SerializeField] private ClueReaderUI _clueReaderUI = null;
        [SerializeField] private UnityEvent _onPickedUp = null;

        private bool _hasBeenRead;

        public ClueDataSO ClueData => _clueData;
        public bool HasBeenRead => _hasBeenRead;

        /// <summary>
        /// 返回准星悬停提示文本；不可交互时返回 null。
        /// </summary>
        public string GetPromptText()
        {
            if (_clueData == null)
            {
                return null;
            }

            if (_hasBeenRead && (_hideVisualAfterPickup || _disableInteractionAfterPickup))
            {
                return null;
            }

            if (!string.IsNullOrEmpty(_clueData.InteractionPromptOverride))
            {
                return _clueData.InteractionPromptOverride;
            }

            return string.Format(_promptFormat, _clueData.ClueTitle);
        }

        /// <summary>
        /// 玩家按交互键拾取/查阅线索时触发。
        /// </summary>
        public void OnInteract(PlayerInteraction interactor)
        {
            if (_clueData == null)
            {
                return;
            }

            if (GameDirector.Instance != null)
            {
                GameDirector.Instance.RegisterClueCollected(_clueData);
            }

            ClueReaderUI reader = ResolveReaderUI();
            if (reader != null)
            {
                reader.OpenClue(_clueData);
            }
            else
            {
                Debug.LogWarning($"[ClueItem] No ClueReaderUI found in scene for clue '{_clueData.ClueId}'.", this);
            }

            _hasBeenRead = true;
            _onPickedUp?.Invoke();

            if (_hideVisualAfterPickup)
            {
                gameObject.SetActive(false);
            }
        }

        private ClueReaderUI ResolveReaderUI()
        {
            if (_clueReaderUI != null)
            {
                return _clueReaderUI;
            }

            if (ClueReaderUI.Instance != null)
            {
                return ClueReaderUI.Instance;
            }

            _clueReaderUI = FindFirstObjectByType<ClueReaderUI>();
            return _clueReaderUI;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.85f, 0.25f, 0.9f);
            Gizmos.DrawWireCube(transform.position, Vector3.one * 0.35f);
            Gizmos.DrawWireSphere(transform.position, 0.08f);
        }
    }
}
