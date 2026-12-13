using UnityEngine;
using UnityEngine.Events;
using HorrorGame.Core;
using HorrorGame.Player;

namespace HorrorGame.HorrorModules
{
    /// <summary>
    /// 场景可拾取关键解谜物品组件（实现 IInteractable）：
    /// 如儿童房钥匙、螺丝刀、保险丝、生排骨/狗粮诱饵等，拾取后加入 SimpleInventory 并支持播放独白。
    /// </summary>
    public class CollectibleKeyItem : MonoBehaviour, IInteractable
    {
        [Header("Item Identity")]
        [Tooltip("全局唯一道具 ID，需与 LockedDoorOrGate._requiredItemId 保持一致。")]
        [SerializeField] private string _itemId = "Key_KidsRoom";
        [SerializeField] private string _itemDisplayName = "Item";
        [SerializeField] private string _promptText = "[E] Pick up";

        [Header("Optional Monologue (Configured in Inspector)")]
        [TextArea(2, 4)]
        [SerializeField] private string _pickupMonologue = string.Empty;
        [SerializeField, Min(0.5f)] private float _pickupMonologueDuration = 4f;

        [Header("Audio & Visual")]
        [SerializeField] private AudioSource _audioSource = null;
        [SerializeField] private AudioClip _pickupClip = null;
        [SerializeField, Range(0f, 1f)] private float _pickupVolume = 0.85f;
        [SerializeField] private bool _hideObjectOnPickup = true;

        [Header("Events")]
        [SerializeField] private UnityEvent _onPickedUp = null;

        private bool _isCollected;

        public string ItemId => _itemId;
        public bool IsCollected => _isCollected;

        /// <summary>
        /// 返回准星聚焦提示；已拾取则返回 null。
        /// </summary>
        public string GetPromptText()
        {
            return _isCollected ? null : _promptText;
        }

        /// <summary>
        /// 玩家按交互键拾取道具时调用，写入 SimpleInventory 并触发可选独白与音效。
        /// </summary>
        public void OnInteract(PlayerInteraction interactor)
        {
            if (_isCollected)
            {
                return;
            }

            SimpleInventory inventory = ResolveInventory();
            if (inventory == null)
            {
                Debug.LogWarning($"[CollectibleKeyItem] SimpleInventory not found in scene for item '{_itemId}'.", this);
                return;
            }

            inventory.AddItem(_itemId, _itemDisplayName);
            _isCollected = true;

            PlayPickupAudio();

            if (GameDirector.Instance != null && !string.IsNullOrWhiteSpace(_pickupMonologue))
            {
                GameDirector.Instance.RequestMonologue(_pickupMonologue, _pickupMonologueDuration);
            }

            _onPickedUp?.Invoke();

            if (_hideObjectOnPickup)
            {
                gameObject.SetActive(false);
            }
        }

        private SimpleInventory ResolveInventory()
        {
            if (SimpleInventory.Instance != null)
            {
                return SimpleInventory.Instance;
            }

            return FindFirstObjectByType<SimpleInventory>();
        }

        private void PlayPickupAudio()
        {
            if (_pickupClip == null)
            {
                return;
            }

            if (_audioSource != null)
            {
                _audioSource.PlayOneShot(_pickupClip, _pickupVolume);
            }
            else
            {
                AudioSource.PlayClipAtPoint(_pickupClip, transform.position, _pickupVolume);
            }
        }

        private void OnDrawGizmos()
        {
            if (_isCollected)
            {
                return;
            }

            Gizmos.color = new Color(0.25f, 0.95f, 0.95f, 0.9f);
            Vector3 p = transform.position;
            const float r = 0.18f;
            Vector3 up = p + Vector3.up * r;
            Vector3 down = p - Vector3.up * r;
            Vector3 left = p - Vector3.right * r;
            Vector3 right = p + Vector3.right * r;
            Vector3 fwd = p + Vector3.forward * r;
            Vector3 back = p - Vector3.forward * r;

            Gizmos.DrawLine(up, left);
            Gizmos.DrawLine(up, right);
            Gizmos.DrawLine(up, fwd);
            Gizmos.DrawLine(up, back);
            Gizmos.DrawLine(down, left);
            Gizmos.DrawLine(down, right);
            Gizmos.DrawLine(down, fwd);
            Gizmos.DrawLine(down, back);
            Gizmos.DrawLine(left, fwd);
            Gizmos.DrawLine(fwd, right);
            Gizmos.DrawLine(right, back);
            Gizmos.DrawLine(back, left);

#if UNITY_EDITOR
            UnityEditor.Handles.Label(p + Vector3.up * 0.28f, $"{name}\n[{_itemId}]");
#endif
        }
    }
}
