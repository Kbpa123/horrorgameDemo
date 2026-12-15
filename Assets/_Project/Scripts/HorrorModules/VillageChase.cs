using System.Collections;
using System.Collections.Generic;
using HorrorGame.Core;
using HorrorGame.Rendering;
using UnityEngine;

namespace HorrorGame.HorrorModules
{
public sealed partial class VillageDay
{
    [SerializeField]
    Transform _runner, _pier, _gate, _retryPoint;
    const float PierRadius = 1.6f;
    const float GateOpenTime = .4f;
    static readonly Quaternion OpenGate = Quaternion.Euler(0, -85, 0);
    static readonly int HomeLight = Shader.PropertyToID("_VillageHome");
    static readonly Bounds Bedroom = new Bounds(new Vector3(0, 1, -9.12f), new Vector3(6.6f, 3, 4.94f));
    [SerializeField]
    GameObject _thread;
    [SerializeField]
    Transform[] _pointers, _apples;
    [SerializeField]
    int[] _goal;
    readonly int[] _angles = new int[3];
    readonly int[] _prizes = { 10, 16, 20 };
    readonly string[] _keys = { Key, "RidgeKey", "OrchardKey" };
    readonly Queue<Vector3> _trail = new Queue<Vector3>();
    Vector3 _lastSample;
    float _chaseTime, _nextFoot;
    float _gateProgress;
    AudioSource _feet;
    bool PuzzleAvailable(int id)
    {
        if (id == 10 || id == 16 || id == 20)
            return _items[id].gameObject.activeSelf;
        int area = id >= 17 ? 2 : id >= 13 ? 1 : id >= 6 && id < 10 ? 0 : -1;
        return area >= 0 && !_items[_prizes[area]].gameObject.activeSelf &&
               !SimpleInventory.Instance.HasItem(_keys[area]);
    }
    int NextSite()
    {
        // 玩家可以自行决定访问顺序，提示优先显示尚未拿取的钥匙。
        int[] first = { 6, 13, 17 };
        for (int i = 0; i < 3; i++)
            if (_items[_prizes[i]].gameObject.activeSelf)
                return _prizes[i];
        for (int i = 0; i < 3; i++)
            if (!SimpleInventory.Instance.HasItem(_keys[i]))
                return first[i];
        return 5;
    }
    bool HandOver()
    {
        var bag = SimpleInventory.Instance;
        foreach (var key in _keys)
            if (!bag.HasItem(key))
                return false;
        foreach (var key in _keys)
            bag.ConsumeItem(key);
        return true;
    }
    void UsePuzzle(int id)
    {
        int slot = System.Array.IndexOf(_prizes, id);
        if (slot >= 0)
        {
            SimpleInventory.Instance.AddItem(_keys[slot]);
            _harvest++;
            StopWind();
            _items[id].gameObject.SetActive(false);
            _sound.PlayOneShot(_sounds[10]);
            if (NextSite() == 5)
                Current = Beat.Return;
            return;
        }
        if (id < 16)
        {
            int n = id - 13;
            _angles[n] = (_angles[n] + 1) % 4;
            _pointers[n].localRotation = Quaternion.Euler(0, 0, -90 * _angles[n]);
            _sound.PlayOneShot(_sounds[7 + _angles[n]]);
            for (int i = 0; i < 3; i++)
                if (_angles[i] != _goal[i])
                    return;
            _items[16].gameObject.SetActive(true);
        }
        else
        {
            int n = id - 17;
            for (int j = 0; j < 3; j++)
                if (Mathf.Abs(n - j) <= 1)
                    _apples[j].gameObject.SetActive(!_apples[j].gameObject.activeSelf);
            _sound.PlayOneShot(_sounds[7 + n]);
            foreach (var a in _apples)
                if (!a.gameObject.activeSelf)
                    return;
            _items[20].gameObject.SetActive(true);
        }
        _sound.PlayOneShot(_sounds[10]);
    }
    void TickRoute()
    {
        if (_busy)
            return;
        Vector3 p = _player.transform.position;
        if (Current == Beat.Rendezvous && Vector3.Distance(p, _pier.position) < PierRadius)
        {
            StartCoroutine(Alarm());
            return;
        }
        if (Current != Beat.Chase)
            return;
        if (Bedroom.Contains(p))
        {
            StartCoroutine(ReachHome());
            return;
        }
        _chaseTime += Time.deltaTime;
        // 开门进度随追逐更新，重试时没有残留协程会再次推开栅门。
        if (_gateProgress > 0 || (Mathf.Abs(p.x + 16) < 2 && Mathf.Abs(p.z - 3.58f) < 1.55f))
        {
            _gateProgress = Mathf.Min(1, _gateProgress + Time.deltaTime / GateOpenTime);
            _gate.localRotation = Quaternion.Slerp(Quaternion.identity, OpenGate, Mathf.SmoothStep(0, 1, _gateProgress));
        }
        // 记录玩家确实走过的折线，追兵沿折线插值，转弯时不会穿过建筑。
        p.y = 0;
        if (_trail.Count == 0 || Vector3.Distance(_lastSample, p) > .23f)
        {
            _trail.Enqueue(p);
            _lastSample = p;
        }
        if (_chaseTime < 1.4f)
            return;
        float gap = Vector3.Distance(p, _runner.position);
        float speed = Mathf.Clamp(3.55f + (gap - 5) * .15f, 2.45f, 4.75f);
        float left = Time.deltaTime * speed;
        while (_trail.Count > 0 && left > 0)
        {
            var next = _trail.Peek();
            var delta = next - _runner.position;
            if (delta.sqrMagnitude > .0001f)
                _runner.rotation = Quaternion.LookRotation(-delta);
            _runner.position = Vector3.MoveTowards(_runner.position, next, left);
            left -= delta.magnitude;
            if (left >= 0)
                _trail.Dequeue();
        }
        if (_chaseTime > _nextFoot)
        {
            _nextFoot = _chaseTime + 1.1f / speed;
            _feet.PlayOneShot(HasDrawings ? Effect(Sound.Tread) : _sounds[7]);
        }
        for (int i = 0; i < 2; i++)
        {
            float swing = Mathf.Sin(_chaseTime * speed * 3) * (i == 0 ? 1 : -1);
            _runner.Find("Leg" + i).localRotation = Quaternion.Euler(swing * 32, 0, 0);
            _runner.Find("Arm" + i).localRotation = Quaternion.Euler(34 - swing * 32, 0, 0);
        }
        if (Vector3.Distance(p, _runner.position) < .87f)
            RetryAtPier();
    }
    IEnumerator Alarm()
    {
        Hold(true);
        _trail.Clear();
        _nextFoot = _chaseTime = 0;
        _gateProgress = 0;
        _gate.localRotation = Quaternion.identity;
        Shader.SetGlobalFloat(HomeLight, 1);
        _runner.rotation = Quaternion.Euler(0,180,0);
        _runner.position = _pier.position + Vector3.back * 4;
        _runner.gameObject.SetActive(true);
        if (!_feet)
        {
            _feet = _runner.gameObject.AddComponent<AudioSource>();
            _feet.spatialBlend = 1;
            _feet.minDistance = 4;
            _feet.pitch = HasDrawings ? .88f : .24f;
        }
        _thread.SetActive(true);
        SanityVolumeController.Instance.SetWardLighting(false);
        var rot = Eye.rotation;
        var view = Quaternion.LookRotation(new Vector3(0, 1.45f, -6) - Eye.position);
        yield return Ease(.65f, f => Eye.rotation = Quaternion.Slerp(rot, view, f));
        _feet.PlayOneShot(_sounds[8]);
        yield return new WaitForSeconds(.7f);
        yield return Ease(.4f, f => Eye.rotation = Quaternion.Slerp(view, Quaternion.identity, f));
        ResetEye();
        _player.SetLookRotation(0, 0);
        Current = Beat.Chase;
        Hold(false);
    }
    void ClearChase()
    {
        _trail.Clear();
        _gateProgress = _nextFoot = _chaseTime = 0;
        _gate.localRotation = OpenGate;
        Shader.SetGlobalFloat(HomeLight, 0);
        _feet.Stop();
        _runner.gameObject.SetActive(false);
        _thread.SetActive(false);
    }

    // 渡口是本次追逐的局部检查点。交付状态、背包和清晰度保持原状。
    void RetryAtPier()
    {
        ClearChase();
        Current = Beat.Rendezvous;
        _player.TeleportTo(_retryPoint.position, _retryPoint.rotation);
        ResetEye();
        SanityVolumeController.Instance.ApplyPresetImmediate(VisualPreset.Prologue_Windmill);
    }

    IEnumerator ReachHome()
    {
        Hold(true);
        yield return Ease(.36f, f => _pivot.localRotation = Quaternion.Euler(0, -95 * (1 - f), 0));
        _sound.PlayOneShot(_sounds[7]);
        yield return new WaitForSeconds(1);
        ClearChase();
        ReturnDancers();
        SanityVolumeController.Instance.TransitionToPreset(VisualPreset.Prologue_Windmill, 1.5f);
        yield return Ease(.7f, f => _pivot.localRotation = Quaternion.Euler(0, -95 * f, 0));
        Current = Beat.Gather;
        yield return Gather();
    }
}
}
