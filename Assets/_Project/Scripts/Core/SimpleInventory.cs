using System;
using System.Collections.Generic;
using UnityEngine;

namespace HorrorGame.Core
{
    /// <summary>
    /// 极简生活化随身道具管理器（无网格背包 UI）：
    /// 使用字符串 ID 集合管理钥匙、螺丝刀、保险丝、狗粮/生排骨诱饵等关键解谜物品；
    /// 被抓昏厥重置时保留所有已收集道具，仅在重玩关卡时清空。
    /// </summary>
    public class SimpleInventory : MonoBehaviour
    {
        public static SimpleInventory Instance { get; private set; }

        [Header("Lifecycle & Diagnostics")]
        [SerializeField] private bool _persistAcrossScenes = false;
        [SerializeField] private bool _enableDebugLogs = true;

        private readonly HashSet<string> _itemIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<string> _orderedItemIds = new List<string>();
        private readonly Dictionary<string, string> _displayNamesById = new Dictionary<string, string>(StringComparer.Ordinal);

        public IReadOnlyList<string> OwnedItemIds => _orderedItemIds;
        public int ItemCount => _orderedItemIds.Count;

        /// <summary>获得新道具事件：(itemId, displayName)</summary>
        public event Action<string, string> OnItemAdded;

        /// <summary>消耗道具事件：(itemId)</summary>
        public event Action<string> OnItemConsumed;

        /// <summary>背包内容变化事件</summary>
        public event Action OnInventoryChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (_persistAcrossScenes)
            {
                DontDestroyOnLoad(gameObject);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>
        /// 查询当前是否持有指定 ID 的道具。
        /// </summary>
        public bool HasItem(string itemId)
        {
            return !string.IsNullOrWhiteSpace(itemId) && _itemIds.Contains(itemId);
        }

        /// <summary>
        /// 向随身道具栏添加物品；若已持有则返回 false。
        /// </summary>
        public bool AddItem(string itemId, string displayName = null)
        {
            if (string.IsNullOrWhiteSpace(itemId))
            {
                return false;
            }

            string normalizedName = string.IsNullOrWhiteSpace(displayName) ? itemId : displayName;
            if (!_itemIds.Add(itemId))
            {
                return false;
            }

            _orderedItemIds.Add(itemId);
            _displayNamesById[itemId] = normalizedName;

            if (_enableDebugLogs)
            {
                Debug.Log($"[SimpleInventory] Added item '{itemId}' ({normalizedName}). Total: {_orderedItemIds.Count}", this);
            }

            OnItemAdded?.Invoke(itemId, normalizedName);
            OnInventoryChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// 消耗指定 ID 的道具；若未持有返回 false。
        /// </summary>
        public bool ConsumeItem(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId) || !_itemIds.Remove(itemId))
            {
                return false;
            }

            _orderedItemIds.Remove(itemId);
            _displayNamesById.Remove(itemId);

            if (_enableDebugLogs)
            {
                Debug.Log($"[SimpleInventory] Consumed item '{itemId}'. Remaining: {_orderedItemIds.Count}", this);
            }

            OnItemConsumed?.Invoke(itemId);
            OnInventoryChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// 获取道具对应的展示名称（未记录时返回原始 ID）。
        /// </summary>
        public string GetDisplayName(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId))
            {
                return string.Empty;
            }

            return _displayNamesById.TryGetValue(itemId, out string displayName) ? displayName : itemId;
        }

        /// <summary>
        /// 清空全部道具（仅重玩整局时调用，被抓重生不清空）。
        /// </summary>
        public void ClearInventory()
        {
            if (_orderedItemIds.Count == 0 && _itemIds.Count == 0)
            {
                return;
            }

            _itemIds.Clear();
            _orderedItemIds.Clear();
            _displayNamesById.Clear();
            OnInventoryChanged?.Invoke();
        }
    }
}
