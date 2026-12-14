using HorrorGame.Core;
using HorrorGame.Player;
using UnityEngine;

namespace HorrorGame.HorrorModules
{
// 医护人员的声音由带节奏的滤波噪声合成，不含可辨识的语音。
public sealed class WardGuide : MonoBehaviour, IInteractable
{
    [SerializeField]
    private WardSequence _ward;
    [SerializeField]
    private Transform _arm;
    [SerializeField]
    private AudioClip[] _voice;
    [SerializeField]
    private int _role;
    private AudioSource _audio;
    private AudioClip _noise;
    private float _gesture;
    private Quaternion _rest, _point;

    private void Awake()
    {
        _rest = _arm.localRotation;
        _audio = gameObject.AddComponent<AudioSource>();
        _audio.playOnAwake = false;
        _audio.spatialBlend = .55f;
        _audio.minDistance = 2;
        _audio.maxDistance = 8;
        if (_role == 0)
            return;
        var random = new System.Random(47 + _role);
        var samples = new float[48000];
        float filtered = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / 24000f;
            filtered = Mathf.Lerp(filtered, (float)random.NextDouble() * 2 - 1, .17f + .09f * Mathf.Sin(21 * t));
            float pulse = .48f + .38f * Mathf.Sin(17 * t + Mathf.Sin(8 * t));
            samples[i] = filtered * pulse * Mathf.Sin(t * Mathf.PI * .5f);
        }
        _noise = AudioClip.Create("Interference", samples.Length, 1, 24000, false);
        _noise.SetData(samples, 0);
    }
    public string GetPromptText() => "◇";
    public void OnInteract(PlayerInteraction player)
    {
        _audio.clip = _role == 0 ? _voice[_ward.Phase] : _noise;
        _audio.Play();
        _gesture = Time.time + 2.7f;
        var direction = transform.InverseTransformDirection(_ward.Destination.position - _arm.position);
        direction.y = -.25f;
        _point = Quaternion.FromToRotation(Vector3.down, direction.normalized);
        _ward.ShowGuide();
    }
    private void Update()
    {
        float lift = Mathf.Clamp01((_gesture - Time.time) * 3);
        var pose = Quaternion.Slerp(_rest * Quaternion.Euler(2 * Mathf.Sin(Time.time * 2), 0, 0), _point, lift);
        _arm.localRotation = Quaternion.Slerp(_arm.localRotation, pose, Time.deltaTime * 8);
    }
    private void OnDestroy()
    {
        if (_noise)
            Destroy(_noise);
    }
}
}
