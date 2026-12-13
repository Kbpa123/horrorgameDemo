using UnityEngine;

namespace HorrorGame.Core
{
    /// <summary>
    /// 双面线索数据资产（ScriptableObject）：
    /// 将线索文本与 MonoBehaviour 彻底解耦，包含表面恐怖印象与翻面/详情真相文本。
    /// </summary>
    [CreateAssetMenu(fileName = "Clue_New", menuName = "HorrorGame/Data/Clue Data", order = 1)]
    public class ClueDataSO : ScriptableObject
    {
        [Header("Identity & Statistics")]
        [Tooltip("唯一线索 ID（留空则自动使用 ScriptableObject 资源名）。")]
        [SerializeField] private string _clueId = string.Empty;
        [SerializeField] private string _clueTitle = string.Empty;
        [Tooltip("是否计入 GameDirector 核心线索统计。")]
        [SerializeField] private bool _countsAsCoreClue = true;

        [Header("Double-Sided Content")]
        [Tooltip("第一眼表面恐怖印象文本（正面）。")]
        [TextArea(3, 8)]
        [SerializeField] private string _surfaceHorrorText = string.Empty;
        [Tooltip("翻面/详细真相文本（背面，留空则隐藏翻面按钮）。")]
        [TextArea(4, 10)]
        [SerializeField] private string _backTruthText = string.Empty;

        [Header("Dynamic Glitch Decoding")]
        [Tooltip("固定乱码随机种子（设为 0 时自动使用 ClueId 的确定性哈希值）。")]
        [SerializeField] private int _glitchSeed = 0;

        [Header("Interaction & Post-Read Monologue")]
        [Tooltip("可选：覆盖默认的交互提示文本；留空则使用 ClueItem 的格式模板。")]
        [SerializeField] private string _interactionPromptOverride = string.Empty;
        [Tooltip("首次关闭该线索阅读界面后触发的主角内心独白（留空则不触发）。")]
        [TextArea(2, 4)]
        [SerializeField] private string _onReadMonologue = string.Empty;
        [SerializeField, Min(0.5f)] private float _onReadMonologueDuration = 4f;

        public string ClueId => string.IsNullOrWhiteSpace(_clueId) ? name : _clueId;
        public string ClueTitle => _clueTitle;
        public bool CountsAsCoreClue => _countsAsCoreClue;
        public string SurfaceHorrorText => _surfaceHorrorText;
        public string BackTruthText => _backTruthText;
        public bool HasBackTruthText => !string.IsNullOrWhiteSpace(_backTruthText);
        public int GlitchSeed => _glitchSeed;
        public string InteractionPromptOverride => _interactionPromptOverride;
        public string OnReadMonologue => _onReadMonologue;
        public float OnReadMonologueDuration => _onReadMonologueDuration;
    }
}
