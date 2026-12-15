using UnityEngine;
using System.Collections;
using HorrorGame.Core;
using HorrorGame.Player;
using HorrorGame.Rendering;
namespace HorrorGame.HorrorModules
{
// 序幕第一天的局部节拍，保持 GameDirector 的序章阶段。
public sealed partial class VillageDay : MonoBehaviour
{
    public enum Beat
    {
        Nap,
        Inspect,
        Door,
        Greeting,
        Request,
        Bells,
        Rendezvous, Chase,
        Return,
        Gather,
        Dance,
        Wash,
        Sleep,
        Night,
        Morning
    }
    public Beat Current { get; private set; }
    [SerializeField] FirstPersonController _player;
    [SerializeField]
    Camera _camera;
    [SerializeField]
    Transform[] _items, _crowd, _marks, _lamps;
    [SerializeField]
    Transform _pivot, _blades, _torch, _pillow;
    [SerializeField]
    AudioClip[] _sounds;
    [SerializeField]
    int[] _pattern;
    [SerializeField] TMPro.TextMeshProUGUI _caption;
    [SerializeField] TextAsset _dialogue;
    [SerializeField] Transform[] _hangers, _feedback;
    [System.Serializable] class Cue { public int ms; public string text; }
    [System.Serializable] class Track { public string clip; public Cue[] cues; }
    [System.Serializable] class DayText { public string boat, mill; public Track[] tracks; }
    DayText _dayText;
    readonly Coroutine[] _strikes = new Coroutine[4];
    AudioSource _sound;

    // 以原录音的毫秒位置取字幕，支持不同语速。
    void Caption(int slot, float seconds)
    {
        var track = System.Array.Find(_dayText.tracks, t => t.clip == _sounds[slot].name);
        if (track == null) return;
        var cues = track.cues;
        int i = 0;
        while (i + 1 < cues.Length && cues[i + 1].ms <= seconds * 1000f) i++;
        if (_caption.text != cues[i].text) _caption.text = cues[i].text;
    }

    // 每个铃独立回弹，连续击打时从当前姿态重新发力。
    IEnumerator Strike(int index, bool correct)
    {
        var hanger = _hangers[index];
        var ok = _feedback[index * 2].gameObject;
        var miss = _feedback[index * 2 + 1].gameObject;
        ok.SetActive(correct);
        miss.SetActive(!correct);
        var start = hanger.localRotation;
        yield return Ease(.08f, f => hanger.localRotation =
            Quaternion.Slerp(start, Quaternion.Euler(-29, 0, 0), f));
        for (float t = 0; t < .58f; t += Time.deltaTime)
        {
            hanger.localRotation = Quaternion.Euler(-29 * Mathf.Cos(t * 22) * Mathf.Exp(-7 * t), 0, 0);
            yield return null;
        }
        hanger.localRotation = Quaternion.identity;
        ok.SetActive(false);
        miss.SetActive(false);
        _strikes[index] = null;
    }

    PlayerInteraction _ray;
    const string Lock = "VillageFilm", Key = "MillBrass";
    bool _busy, _drawing;
    int _seen, _step;
    float _black = 1, _wrong;
    Vector3 _spawn;
    Transform Eye => _camera.transform;
    IEnumerator Start()
    {
        Shader.SetGlobalFloat("_VillageSun", 1);
        _dayText = JsonUtility.FromJson<DayText>(_dialogue.text);
        _spawn = _player.transform.position;
        _caption.outlineColor = Color.black;
        _caption.outlineWidth = .22f;
        _ray = _player.GetComponent<PlayerInteraction>();
        _sound = gameObject.AddComponent<AudioSource>();
        PrepareGaze();
        yield return Wake(false);
    }
    void Update()
    {
        TickRoute();
        UpdateFair();
        if (Current == Beat.Gather && !_busy &&
            Vector3.Distance(_player.transform.position, _marks[6].position) < 1.65f)
            StartCoroutine(Dance());
    }
    void Hold(bool value)
    {
        _busy = value;
        if (value)
            GameDirector.Instance.AcquireInputLock(Lock, PlayerInputLock.All);
        else
            GameDirector.Instance.ReleaseInputLock(Lock);
    }
    void ResetEye()
    {
        Eye.localPosition = Vector3.zero;
        Eye.localRotation = Quaternion.identity;
        _camera.fieldOfView = 65;
    }
    IEnumerator Ease(float length, System.Action<float> apply)
    {
        for (float t = 0; t < length; t += Time.deltaTime)
        {
            apply(Mathf.SmoothStep(0, 1, t / length));
            yield return null;
        }
        apply(1);
    }
    IEnumerator Wake(bool morning)
    {
        Hold(true);
        _player.TeleportTo(_spawn, Quaternion.identity);
        yield return Ease(3.6f, f =>
                                {
                                    _black = Mathf.Clamp01(1 - f * 4);
                                    Eye.position = Vector3.Lerp(_pillow.position, Eye.parent.position, f) +
                                                   Vector3.up * Mathf.Sin(f * Mathf.PI) * .26f;
                                    Eye.rotation = Quaternion.Euler(-54 * (1 - f), 0, 12 * (1 - f));
                                });
        ResetEye();
        Current = morning ? Beat.Morning : Beat.Inspect;
        Hold(false);
    }
    public bool Available(int id)
    {
        if (_busy)
            return false;
        if (id == ClapId || (id == BreadId && RuleStage)) return _rulesLive && RuleStage && CanOffer(id);
        switch (Current)
        {
        case Beat.Inspect:
            return id < 2 && (_seen & (1 << id)) == 0;
        case Beat.Door:
            return id == 2;
        case Beat.Greeting:
            return id == 3 || id == 4;
        case Beat.Request:
            return id >= 3 && id <= 5;
        case Beat.Bells:
            return id == 5 || PuzzleAvailable(id);
        case Beat.Return:
            return id == 5;
        case Beat.Wash:
            return id == 11;
        case Beat.Sleep:
            return id == 12;
        default:
            return false;
        }
    }
    public void Use(int id)
    {
        if (!Available(id))
            return;
        if (_rulesLive && RuleStage && (id == BreadId || id == ClapId))
        {
            AcceptOffer(id);
            return;
        }
        if (id >= 13 || id == 10)
        {
            UsePuzzle(id);
            return;
        }
        if (id >= 6 && id <= 9)
        {
            int k = id - 6;
            _sound.PlayOneShot(_sounds[7 + k]);
            bool correct = k == _pattern[_step];
            if (_strikes[k] != null) StopCoroutine(_strikes[k]);
            _strikes[k] = StartCoroutine(Strike(k, correct));
            if (correct) _wrong = 0;
            if (!correct)
            {
                MissedBell();
                _step = 0;
                _wrong = Time.time + .65f;
            }
            else
                _step++;
            for (int j = 0; j < _lamps.Length; j++)
                _lamps[j].gameObject.SetActive(j < _step);
            if (_step == _pattern.Length)
            {
                _items[10].gameObject.SetActive(true);
            }
            return;
        }
        StartCoroutine(Action(id));
    }
    IEnumerator Action(int id)
    {
        Hold(true);
        if (id < 2 || id == 11)
        {
            var before = Eye.rotation;
            var look = Quaternion.LookRotation(_items[id].position - Eye.position);
            if (id == 11)
                _sound.PlayOneShot(_sounds[11]);
            yield return Ease(.54f, f =>
                                    {
                                        Eye.rotation = Quaternion.Slerp(before, look, f);
                                        _camera.fieldOfView = 65 - 31 * f;
                                    });
            if (id < 2)
                _sound.PlayOneShot(_sounds[7 + id]);
            if (id < 2) _caption.text = id == 0 ? _dayText.boat : _dayText.mill;
            yield return new WaitForSeconds(id < 2 ? 3.1f : 1.25f);
            _caption.text = string.Empty;
            yield return Ease(.4f, f =>
                                   {
                                       Eye.rotation = Quaternion.Slerp(look, before, f);
                                       _camera.fieldOfView = 34 + 31 * f;
                                   });
            ResetEye();
            if (id == 11)
                Current = Beat.Sleep;
            else
            {
                _seen |= 1 << id;
                if (_seen == 3)
                    Current = Beat.Door;
            }
        }
        else if (id == 2)
        {
            yield return Ease(.82f, f => _pivot.localRotation = Quaternion.Euler(0, -95 * f, 0));
            Current = Beat.Greeting;
        }
        else if (id <= 5)
        {
            bool returning = Current == Beat.Return;
            if (returning && !HandOver())
            {
                Hold(false);
                yield break;
            }
            int slot = returning ? 3 : id - 3;
            _drawing = slot == 2;
            _sound.clip = _sounds[slot];
            _sound.pitch = id == 4 ? 1.12f : 1;
            _sound.Play();
            var npc = _items[id];
            var speaker = _gazes[id - 3];
            var speech = new Speech(_sound.clip);
            var initial = npc.rotation;
            npc.rotation =
                Quaternion.LookRotation(Vector3.ProjectOnPlane(npc.position - _player.transform.position, Vector3.up));
            for (float t = 0; t < _sound.clip.length / _sound.pitch; t += Time.deltaTime)
            {
                Caption(slot, t * _sound.pitch);
                speaker.Talk(speech.At(t * _sound.pitch));
                yield return null;
            }
            speaker.Talk(false);
            _caption.text = string.Empty;
            npc.rotation = initial;
            _sound.pitch = 1;
            _drawing = false;
            if (returning)
            {
                StopFair();
                Current = Beat.Rendezvous;
                Hold(false);
                yield break;
            }
            Current = id == 5 ? Beat.Bells : Beat.Request;
        }
        else
        {
            yield return Night();
            yield break;
        }
        Hold(false);
    }
    // 脚步、拍掌和旋律在同一音轨中逐层加入。
    void Pose(int i, float swing, float lift, float stride)
    {
        var t = _crowd[i];
        for (int j = 0; j < 2; j++)
        {
            int s = j * 2 - 1;
            t.Find("Arm" + j).localRotation = Quaternion.Euler(s * swing * 22, 0, s * (9 + lift * 127));
            t.Find("Leg" + j).localRotation = Quaternion.Euler(stride * s * 26, 0, s * lift * 7);
        }
    }
    IEnumerator Gather()
    {
        var look=Eye.rotation;
        _sound.PlayOneShot(_sounds[4]);
        var invitation = new Speech(_sounds[4]);
        var starts = new Vector3[6];
        for (int i = 0; i < 6; i++)
        {
            starts[i] = _crowd[i].position;
            _crowd[i].GetComponent<Collider>().enabled = false;
        }
        for (float t = 0; t < 5; t += Time.deltaTime)
        {
            _gazes[Baker].Talk(t < _sounds[4].length && invitation.At(t));
            if (t < _sounds[4].length) Caption(4, t);
            else _caption.text = string.Empty;
            Eye.rotation=Quaternion.Slerp(look,Quaternion.LookRotation(_marks[0].parent.position+Vector3.up-Eye.position),Mathf.Clamp01(t/2));
            for (int i = 0; i < 6; i++)
            {
                var person = _crowd[i];
                float f = Mathf.Clamp01((t - i * .16f) / 4);
                Vector3 dir = _marks[i].position - starts[i];
                person.position = starts[i] + dir * f;
                person.rotation = f == 1 ? Quaternion.identity : Quaternion.LookRotation(-dir);
                float step = f == 1 ? 0 : Mathf.Sin(t * 10 + i);
                Pose(i, step, 0, -step);
            }
            yield return null;
        }
        _gazes[Baker].Talk(false);
        var view=Eye.eulerAngles;ResetEye();_player.SetLookRotation(view.y,Mathf.DeltaAngle(0,view.x));
        Hold(false);
    }
    IEnumerator Dance()
    {
        Current = Beat.Dance;
        Hold(true);
        var from = Eye.rotation;
        yield return Ease(1,
                          f => Eye.rotation = Quaternion.Slerp(
                              from, Quaternion.LookRotation(_marks[0].parent.position + Vector3.up - Eye.position), f));
        _sound.clip = _sounds[5];
        _sound.Play();
        for (float t = 0; t < 20; t += Time.deltaTime)
        {
            for (int i = 0; i < 6; i++)
            {
                float a = Mathf.PI * 2 * (t - .035f * i);
                float pose = Mathf.SmoothStep(0, 1, (t - 17.45f) * 2);
                float swing = Mathf.Sin(a) * (1 - pose);
                _crowd[i].position = _marks[i].position + new Vector3(.23f * swing, .085f * Mathf.Abs(swing), 0);
                _crowd[i].rotation = Quaternion.Euler(0, 18 * swing, 0);
                Pose(i, swing, Mathf.Lerp(.33f + .24f * Mathf.Cos(a), 1, pose), -swing);
            }
            yield return null;
        }
        yield return Ease(1.25f, f => _black = f);
        _pivot.localRotation = Quaternion.identity;
        _player.TeleportTo(_spawn, Quaternion.identity);
        ResetEye();
        SanityVolumeController.Instance.SetWardLighting(false);
        _camera.backgroundColor = new Color(.04f, .055f, .11f);
        yield return new WaitForSeconds(.7f);
        yield return Ease(1, f => _black = 1 - f);
        Current = Beat.Wash;
        Hold(false);
    }
    IEnumerator Night()
    {
        Current = Beat.Night;
        yield return Ease(1, f => _black = f);
        Eye.position = _pillow.position;
        Eye.LookAt(_torch.position);
        _sound.clip = _sounds[6];
        _sound.Play();
        _torch.gameObject.SetActive(true);
        Vector3 center = _torch.position;
        for (float t = 0; t < 12; t += Time.deltaTime)
        {
            _black = Mathf.Clamp01(Mathf.Max(1 - t, t - 10));
            _torch.position =
                center + Vector3.right * 1.42f * Mathf.Sin(t * 1.4f) + Vector3.up * .12f * Mathf.Sin(t * 9);
            Shader.SetGlobalVector("_VillageFire", new Vector4(_torch.position.x, _torch.position.y, _torch.position.z,
                                                               .5f + Mathf.PerlinNoise(t * 12, 0)));
            yield return null;
        }
        _torch.gameObject.SetActive(false);
        Shader.SetGlobalVector("_VillageFire", Vector4.zero);
        yield return new WaitForSeconds(1);
        _camera.backgroundColor = new Color(.59f, .85f, 1);
        SanityVolumeController.Instance.TransitionToPreset(VisualPreset.Prologue_Windmill, .8f);
        yield return Wake(true);
    }
    void OnDestroy()
    {
        RestorePace();
        Shader.SetGlobalFloat("_VillageSun", 0);
        Shader.SetGlobalFloat(HomeLight, 0);
        Shader.SetGlobalVector("_VillageFire", Vector4.zero);
        if (_busy && GameDirector.Instance)
            GameDirector.Instance.ReleaseInputLock(Lock);
    }
    void OnGUI()
    {
        if (!_camera)
            return;
        float w = Screen.width, h = Screen.height, s = h * .064f;
        if (!_busy && Current != Beat.Morning && Current != Beat.Chase)
        {
            GUI.DrawTexture(new Rect(w / 2 - 2, h / 2 - 2, 4, 4), Texture2D.whiteTexture);
            if (HasDrawings) DrawDirections(w, h, s);
        }
        if (_drawing && HasDrawings) DrawErrand(w, h);
        if (_black > 0)
        {
            GUI.color = new Color(0, 0, 0, _black);
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }
    void OnDrawGizmos()
    {
        DrawRoute(_mayorWalk, Color.green);
        DrawRoute(_millerWalk, Color.magenta);
        if (_arrival != null)
            foreach (var t in _arrival)
                if (t) Gizmos.DrawWireSphere(t.position, .26f);
        if (_pier)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(_pier.position, PierRadius);
            Gizmos.DrawWireCube(Bedroom.center, Bedroom.size);
        }
        if (_retryPoint)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(_retryPoint.position, .3f);
            Gizmos.DrawRay(_retryPoint.position, _retryPoint.forward);
        }
        if (_marks == null)
            return;
        Gizmos.color = Color.yellow;
        foreach (var t in _marks)
            if (t)
                Gizmos.DrawWireSphere(t.position, .28f);
        if (_pillow)
            Gizmos.DrawWireSphere(_pillow.position, .16f);
    }
}
}
