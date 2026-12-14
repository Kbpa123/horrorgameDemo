using HorrorGame.Core;
using HorrorGame.Player;
using UnityEngine;

namespace HorrorGame.HorrorModules
{
// 所有病区操作沿用玩家的准星射线和交互键。
public sealed class WardStation : MonoBehaviour, IInteractable
{
    public enum Action
    {
        Notice,
        Fuse,
        Circuit,
        Record,
        File,
        MusicBox,
        Piano,
        Dial,
        Confirm
    }
    [SerializeField]
    private WardSequence _ward;
    [SerializeField]
    private Action _action;
    [SerializeField]
    private int _index;
    [SerializeField]
    private string _prompt;
    [SerializeField, TextArea]
    private string _message;

    public string GetPromptText() => _ward.Prompt(_action, _index, _prompt);
    public void OnInteract(PlayerInteraction player)
    {
        _ward.Use(_action, _index, _message);
        if (_action == Action.Fuse)
            gameObject.SetActive(false);
    }
}
}
