using UnityEngine;
using HorrorGame.Core;
using HorrorGame.Player;
namespace HorrorGame.HorrorModules
{
// 图标与动作均由当日流程控制。
public sealed class VillageItem : MonoBehaviour, IInteractable
{
    [SerializeField]
    private VillageDay _day;
    [SerializeField]
    private int _id;
    public string GetPromptText() => _day.Available(_id) ? "◇" : null;
    public void OnInteract(PlayerInteraction player) => _day.Use(_id);
}
}
