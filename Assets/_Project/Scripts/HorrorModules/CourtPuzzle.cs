using UnityEngine;
using HorrorGame.Core;

namespace HorrorGame.HorrorModules
{
    // 同一块面板管理三盏反馈灯，完成时只释放一次钥匙。
    public sealed class CourtPuzzle : MonoBehaviour
    {
        [SerializeField] private GameObject[] _lamps;
        [SerializeField] private GameObject _reward;
        [SerializeField] private int[] _order;
        [SerializeField] private string _retry;
        [SerializeField] private string _success;
        private int _step;
        public bool Solved { get; private set; }

        private AudioClip _tone;
        private AudioSource _speaker;

        // 用衰减的基音和泛音生成铃声，三个按钮各有音高。
        private void Awake()
        {
            _speaker = gameObject.AddComponent<AudioSource>();
            _speaker.playOnAwake = false;
            bool bell = _order.Length > 0;
            const int rate = 24000;
            var samples = new float[bell ? rate : rate / 8];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / rate;
                float phase = t * (bell ? 523f : 260f) * 2 * Mathf.PI;
                samples[i] = (.32f * Mathf.Sin(phase) + .1f * Mathf.Sin(phase * 2.02f))
                    * Mathf.Exp(-t * (bell ? 6f : 52f));
            }
            _tone = AudioClip.Create("Court chime", samples.Length, 1, rate, false);
            _tone.SetData(samples, 0);
        }

        private void OnDestroy()
        {
            if (_tone) Destroy(_tone);
        }

        public void Press(int index)
        {
            if (Solved) return;
            _speaker.pitch = Mathf.Pow(2, index * .25f);
            _speaker.PlayOneShot(_tone);
            if (_order.Length > 0)
            {
                if (_order[_step] != index)
                {
                    _step = 0;
                    foreach (var lamp in _lamps) lamp.SetActive(false);
                    GameDirector.Instance?.RequestMonologue(_retry, 3f);
                    return;
                }
                _lamps[index].SetActive(true);
                if (++_step < _order.Length) return;
            }
            else
            {
                // 值班室的开关同步翻转自身及相邻灯。
                for (int i = 0; i < _lamps.Length; i++)
                    if (Mathf.Abs(i - index) <= 1)
                        _lamps[i].SetActive(!_lamps[i].activeSelf);
                foreach (var lamp in _lamps)
                    if (!lamp.activeSelf) return;
            }
            Solved = true;
            _reward.SetActive(true);
            GameDirector.Instance?.RequestMonologue(_success, 4f);
        }
    }
}
