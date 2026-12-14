using UnityEngine;
using HorrorGame.Core;
using HorrorGame.Player;

namespace HorrorGame.HorrorModules
{
    // 面板旁的说明牌没有按钮编号，可反复阅读。
    public sealed class CourtSwitch : MonoBehaviour, IInteractable
    {
        [SerializeField] private CourtPuzzle _panel;
        [SerializeField] private int _index = -1;
        [SerializeField] private string _prompt;
        [SerializeField, TextArea] private string _note;

        public string GetPromptText() => _panel.Solved ? null : _prompt;

        public void OnInteract(PlayerInteraction interactor)
        {
            if (_panel.Solved) return;
            if (_index < 0) GameDirector.Instance?.RequestMonologue(_note, 7f);
            else _panel.Press(_index);
        }
    }
}
