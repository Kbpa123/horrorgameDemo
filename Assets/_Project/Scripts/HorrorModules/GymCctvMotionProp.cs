using UnityEngine;

namespace HorrorGame.HorrorModules
{
    /// <summary>
    /// 白模监控视野参考物：持续自转与上下浮动，用于在手机 12.5 FPS 低帧率监控与按 R 刷新时直观验证画面变化。
    /// </summary>
    public class GymCctvMotionProp : MonoBehaviour
    {
        [SerializeField] private Vector3 _rotationSpeed = new Vector3(0f, 75f, 0f);
        [SerializeField] private Vector3 _bobAxis = Vector3.up;
        [SerializeField, Min(0f)] private float _bobAmplitude = 0.2f;
        [SerializeField, Min(0f)] private float _bobFrequency = 2f;

        private Vector3 _initialLocalPosition;

        private void Awake()
        {
            _initialLocalPosition = transform.localPosition;
        }

        private void Update()
        {
            transform.Rotate(_rotationSpeed * Time.deltaTime, Space.Self);

            if (_bobAmplitude > 0f && _bobFrequency > 0f)
            {
                float offset = Mathf.Sin(Time.time * _bobFrequency) * _bobAmplitude;
                transform.localPosition = _initialLocalPosition + _bobAxis.normalized * offset;
            }
        }
    }
}
