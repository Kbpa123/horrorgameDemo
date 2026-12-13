using HorrorGame.Player;

namespace HorrorGame.Core
{
    /// <summary>
    /// 场景可交互物体统一接口（如线索纸条、衣柜门、开关、终局大衣柜）。
    /// </summary>
    public interface IInteractable
    {
        /// <summary>
        /// 返回准星悬停时的操作提示文本；若当前不可交互请返回 null。
        /// </summary>
        string GetPromptText();

        /// <summary>
        /// 玩家按下交互键时执行具体交互逻辑。
        /// </summary>
        /// <param name="interactor">发起交互的玩家射线组件。</param>
        void OnInteract(PlayerInteraction interactor);
    }
}
