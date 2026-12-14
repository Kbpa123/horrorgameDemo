using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;
using HorrorGame.Core;
using TMPro;
using HorrorGame.Rendering;
using Action = HorrorGame.HorrorModules.WardStation.Action;

namespace HorrorGame.HorrorModules
{
// 病区进度只属于本次序章，不改全局剧情阶段或认知清晰度。
public sealed partial class WardSequence : MonoBehaviour
{
    [SerializeField]
    private Transform _eye;
    [SerializeField]
    private Transform _pillow;
    [SerializeField]
    private GameObject _key;
    [SerializeField]
    private GameObject _figure;
    [SerializeField]
    private GameObject[] _powerLights, _breakers, _files, _pianoLights;
    [SerializeField]
    private TMP_Text[] _numbers;
    [SerializeField]
    private TMP_Text _meter;
    [SerializeField]
    private string[] _tasks, _messages, _cards;
    [SerializeField]
    private int[] _loads, _chronology, _tune, _code;
    [SerializeField]
    private int _target;
    private readonly bool[] _found = new bool[3];
    private readonly int[] _digits = new int[3];
    private int _phase, _total, _fileIndex, _noteIndex;
    private float _time;
    private AudioSource _speaker;
    private AudioClip _sound;
    private bool _playing, _awake, _outside;
    private const string WakeLock = "WardWake";

    private void Start()
    {
        GameDirector.Instance.AcquireInputLock(WakeLock, PlayerInputLock.All);
        _speaker = gameObject.AddComponent<AudioSource>();
        var samples = new float[24000];
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / 24000f, a = t * 2 * Mathf.PI * 330;
            samples[i] = (.24f * Mathf.Sin(a) + .08f * Mathf.Sin(2.01f * a)) * Mathf.Exp(-6 * t);
        }
        _sound = AudioClip.Create("Ward bell", samples.Length, 1, 24000, false);
        _sound.SetData(samples, 0);
        Ring(0);
    }

    // 先在枕头上睁眼，坐起后镜头跟随身体移到床边。
    private void LateUpdate()
    {
        if (_awake)
        {
            if (!_outside && _eye.position.z > -11.65f)
            {
                _outside = true;
                SanityVolumeController.Instance?.TransitionToPreset(VisualPreset.Prologue_Windmill, 1.6f);
                Say(11);
            }
            return;
        }
        if (_time == 0)
            SanityVolumeController.Instance?.SetWardLighting(false);
        _time += Time.deltaTime;
        var kb = Keyboard.current;
        if (kb != null && kb.spaceKey.wasPressedThisFrame)
            _time = 6;
        float sit = Mathf.SmoothStep(0, 1, (_time - 1.25f) / 2.3f);
        float stand = Mathf.SmoothStep(0, 1, (_time - 3.55f) / 1.8f);
        var bed = _pillow.position + new Vector3(.1f, .48f, .6f) * sit;
        _eye.position = Vector3.Lerp(bed, _eye.parent.position, stand);
        _eye.localRotation = Quaternion.Euler(Mathf.Lerp(-68, 6, sit) * (1 - stand), 0, 13 * (1 - sit));
        if (stand >= 1)
        {
            _awake = true;
            _eye.localPosition = Vector3.zero;
            _eye.localRotation = Quaternion.identity;
            GameDirector.Instance.ReleaseInputLock(WakeLock);
            Say(0);
        }
    }

    private void OnGUI()
    {

        if (!_awake)
        {
            GUI.depth = -200;
            float open = Mathf.SmoothStep(0, 1, (_time - .35f) / 1.2f) *
                         (1 - .86f * Mathf.Exp(-Mathf.Pow((_time - 1.69f) * 9, 2)));
            float h = Screen.height * (1 - open) * .5f;
            var tint = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, h), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0, Screen.height - h, Screen.width, h), Texture2D.whiteTexture);
            GUI.color = tint;
            return;
        }
        Pictures();
    }

    private void Ring(int i)
    {
        _speaker.pitch = Mathf.Pow(2f, i * .25f);
        _speaker.PlayOneShot(_sound);
    }

    private void Say(int index)
    {
        if (index == 2 || index == 5 || index == 7)
            _errorUntil = Time.time + 1;
        ShowGuide();
    }
    public string Prompt(Action action, int i, string label)
    {
        if (action == Action.Circuit && _phase >= 2 || action == Action.File && _phase >= 4 ||
            action == Action.Piano && _phase >= 6 || (action == Action.Dial || action == Action.Confirm) && _phase >= 7)
            return null;
        return "◇";
    }

    public void Use(Action action, int i, string message)
    {
        if (!_awake)
            return;
        switch (action)
        {
        case Action.Notice:
            ShowGuide();
            break;
        case Action.Fuse:
            _phase = 1;
            Ring(1);
            ShowGuide();
            break;
        case Action.Circuit:
            if (_phase != 1)
            {
                ShowGuide();
                return;
            }
            var lamp = _breakers[i];
            lamp.SetActive(!lamp.activeSelf);
            _total += lamp.activeSelf ? _loads[i] : -_loads[i];
            ShowGuide();
            Ring(lamp.activeSelf ? 1 : 0);
            if (_total == _target)
            {
                _phase = 2;
                StartCoroutine(PowerUp());
                Say(1);
            }
            break;
        case Action.Record:
            if (_phase < 2)
            {
                ShowGuide();
                return;
            }
            _found[i] = true;
            ShowGuide();
            if (_phase == 2 && _found[0] && _found[1] && _found[2])
            {
                _phase = 3;
                Ring(2);
            }
            break;
        case Action.File:
            if (_phase != 3)
            {
                ShowGuide();
                return;
            }
            if (_chronology[_fileIndex] != i)
            {
                _fileIndex = 0;
                foreach (var light in _files)
                    light.SetActive(false);
                Say(2);
                return;
            }
            _files[i].SetActive(true);
            Ring(i);
            if (++_fileIndex == 3)
            {
                _phase = 4;
                Say(3);
            }
            break;
        case Action.MusicBox:
            if (_phase < 4)
            {
                ShowGuide();
                return;
            }
            if (!_playing)
                StartCoroutine(PlayTune());
            break;
        case Action.Piano:
            if (_phase != 5 || _playing)
            {
                ShowGuide();
                return;
            }
            Ring(i);
            if (_tune[_noteIndex] != i)
            {
                _noteIndex = 0;
                foreach (var light in _pianoLights)
                    light.SetActive(false);
                Say(5);
                return;
            }
            _pianoLights[_noteIndex].SetActive(true);
            if (++_noteIndex == _tune.Length)
            {
                _phase = 6;
                Say(6);
            }
            break;
        case Action.Dial:
            if (_phase != 6)
            {
                ShowGuide();
                return;
            }
            _digits[i] = (_digits[i] + 1) % 10;
            _dials[i].uvRect = Tile(20 + _digits[i]);
            Ring(0);
            break;
        case Action.Confirm:
            if (_phase != 6)
            {
                ShowGuide();
                return;
            }
            for (int j = 0; j < 3; j++)
                if (_digits[j] != _code[j])
                {
                    Say(7);
                    return;
                }
            _phase = 7;
            _key.SetActive(true);
            Ring(3);
            Say(9);
            break;
        }
    }

    private IEnumerator PowerUp()
    {
        SanityVolumeController.Instance?.SetWardLighting(true);
        foreach (var lamp in _powerLights)
        {
            lamp.SetActive(true);
            yield return new WaitForSeconds(.13f);
        }
        Ring(-2);
    }
    private IEnumerator PlayTune()
    {
        _playing = true;
        foreach (int note in _tune)
        {
            _tone = note;
            Ring(note);
            yield return new WaitForSeconds(.42f);
            _tone = -1;
            yield return new WaitForSeconds(.14f);
        }
        if (_phase == 4)
        {
            _phase = 5;
            StartCoroutine(PassingFigure());
        }
        Say(8);
        _playing = false;
    }
    // 隔着病房门，黑影从走廊一侧走向另一侧。
    private IEnumerator PassingFigure()
    {
        _figure.SetActive(true);
        for (float t = 0; t < 1; t += Time.deltaTime * .68f)
        {
            _figure.transform.localPosition = new Vector3(Mathf.Lerp(-1.5f, 1.5f, t), 0, -40);
            yield return null;
        }
        _figure.SetActive(false);
    }
    private void OnDestroy()
    {
        if (!_awake && GameDirector.Instance)
            GameDirector.Instance.ReleaseInputLock(WakeLock);
        if (_sound)
            Destroy(_sound);
    }
}
}
