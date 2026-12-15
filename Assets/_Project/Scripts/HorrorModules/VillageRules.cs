using HorrorGame.Core;
using UnityEngine;

namespace HorrorGame.HorrorModules
{
public sealed partial class VillageDay
{
    public const int ClapId = 21;
    const int BreadId = 3;
    const int Baker = 0, Mayor = 1, Florist = 3, Miller = 4;
    public enum Picture
    {
        Run, Bread, Hands, Bells, Wind, House, Flower, Done, Hand, Key, Bed, Door, Boat, Apple,
        Vane, Bell, Scarf, Dance, Wash, Miss, Mill, Flag
    }
    enum Sound { Tread, Bicycle, Clap, Paper, Turning }
    [SerializeField] Texture2D[] _drawings;
    [SerializeField] AudioClip[] _festivalSounds;
    [SerializeField] Transform[] _mayorWalk, _millerWalk, _arrival;

    AudioSource _bicycle, _clapping, _steps, _wind;
    Transform _loaf, _offering;
    readonly Transform[] _palms = new Transform[2];
    float _fairTime, _windStop, _nextStop = 25, _gazeTime, _noticeUntil;
    float _slowUntil, _protectedUntil, _bakeAt, _nextClap, _clapDeadline, _clapAgain;
    float _lastMistake = -10, _lastContact = -10;
    int _claps, _harvest;
    bool _rulesLive, _hasBread, _notified, _slowed;
    Picture _notice;

    bool HasDrawings => _drawings != null && _drawings.Length > (int)Picture.Flag;
    bool RuleStage => Current == Beat.Bells || Current == Beat.Return;
    bool Listening => _fairTime >= _protectedUntil && _fairTime > _lastContact + 4;
    bool CanOffer(int id) => id == BreadId ? !_hasBread && _fairTime >= _bakeAt
        : id == ClapId && _fairTime >= _clapAgain;

    // 仅在三处解谜期间启用。电影字幕、剧情锁和渡口检查点均沿用原来的逻辑。
    void StartFair()
    {
        _rulesLive = true;
        _bicycle = Voice(_crowd[Mayor], 5);
        _steps = Voice(_crowd[Miller], 4);
        _clapping = Voice(_crowd[Florist], 3);
        _wind = Voice(_blades, 8);
        _wind.clip = Effect(Sound.Turning);
        _wind.loop = true;
        _wind.Play();
        _offering = _crowd[Baker].Find("Arm0");
        _loaf = _offering.Find("Loaf");
        for (int j = 0; j < 2; j++) _palms[j] = _crowd[Florist].Find("Arm" + j);
        foreach (int i in new[] { Mayor, Miller }) _crowd[i].GetComponent<Collider>().enabled = false;
    }

    void StopFair()
    {
        if (!_rulesLive) return;
        _rulesLive = false;
        RestorePace();
        _wind.Stop(); _steps.Stop(); _clapping.Stop(); _bicycle.Stop();
        _claps = 0;
        _loaf.gameObject.SetActive(false);
        _offering.localRotation = Quaternion.identity;
        foreach (var palm in _palms) palm.localRotation = Quaternion.identity;
        // 寻路结束后不让人挡住通向卧室的捷径。等门合上再归位，避免在玩家眼前闪现。
        foreach (int i in new[] { Mayor, Miller }) Pose(i, 0, 0, 0);
    }

    void ReturnDancers()
    {
        if (_arrival == null || _arrival.Length != _crowd.Length) return;
        for (int i = 0; i < _crowd.Length; i++)
        {
            _crowd[i].position = _arrival[i].position;
            _crowd[i].GetComponent<Collider>().enabled = false;
        }
    }

    AudioClip Effect(Sound sound) => _festivalSounds[(int)sound];
    static AudioSource Voice(Transform actor, float radius)
    {
        var voice = actor.gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.spatialBlend = 1;
        voice.minDistance = radius;
        voice.maxDistance = 24;
        voice.rolloffMode = AudioRolloffMode.Linear;
        voice.dopplerLevel = 0;
        return voice;
    }

    void UpdateFair()
    {
        if (!HasDrawings || !RuleStage)
        {
            StopFair();
            _blades.Rotate(0, 0, 19 * Time.deltaTime);
            return;
        }
        if (!_rulesLive) StartFair();
        if (_busy || Time.deltaTime <= 0 || GameDirector.Instance.IsPaused) return;
        _fairTime += Time.deltaTime;
        if (_slowed && _fairTime >= _slowUntil) RestorePace();
        TickWind();
        TickHands();
        TickPatrol();
    }

    void RestorePace()
    {
        if (_slowed && _player) _player.SetSpeedMultiplier(1);
        _slowed = false;
    }
    void Slow(float duration)
    {
        _slowed = true;
        _slowUntil = Mathf.Max(_slowUntil, _fairTime + duration);
        _player.SetSpeedMultiplier(.52f);
    }
    void Notice(Picture icon, float seconds = 1.8f)
    {
        _notice = icon;
        _noticeUntil = _fairTime + seconds;
    }

    // 敲错一次只提示。短时间内再次敲错，磨坊主才会离开小路。
    void MissedBell()
    {
        if (!_rulesLive) return;
        Notice(Picture.Bells);
        if (_fairTime - _lastMistake < 4) Alert();
        _lastMistake = _fairTime;
    }
    void StopWind()
    {
        _nextStop = _fairTime + 31;
        _windStop = _fairTime + 6;
        _notified = false;
        _gazeTime = 0;
    }
    void TickWind()
    {
        if (_fairTime >= _nextStop) StopWind();
        bool stopped = _fairTime < _windStop;
        _wind.volume = Mathf.MoveTowards(_wind.volume, stopped ? 0 : .52f, Time.deltaTime * 1.3f);
        if (!stopped)
        {
            _blades.Rotate(0, 0, 19 * Time.deltaTime);
            return;
        }
        if (_notified) return;
        var delta = _blades.position - Eye.position;
        bool staring = Vector3.Dot(delta.normalized, Eye.forward) > .968f &&
                       !Physics.Linecast(Eye.position, _blades.position + Vector3.back * .16f,
                           1 << _items[2].gameObject.layer, QueryTriggerInteraction.Ignore);
        _gazeTime = Mathf.MoveTowards(_gazeTime, staring ? 1.8f : 0, Time.deltaTime * (staring ? 1 : 3));
        if (_gazeTime < 1.8f) return;
        _notified = true;
        Notice(Picture.Wind);
        Alert();
    }

    // 有意按下第一次交互才开始计时，路过的玩家不必停下来。
    void AcceptOffer(int id)
    {
        if (id == BreadId)
        {
            _hasBread = true;
            _loaf.gameObject.SetActive(false);
            _sound.PlayOneShot(Effect(Sound.Paper));
            Notice(Picture.Bread);
            return;
        }
        if (_fairTime < _nextClap) return;
        _claps++;
        _nextClap = _fairTime + .34f;
        _clapDeadline = _fairTime + 1.85f;
        _clapping.pitch = .8f + .13f * _claps;
        _clapping.PlayOneShot(Effect(Sound.Clap));
        if (_claps != 3) return;
        _claps = 0;
        _clapAgain = _fairTime + 23;
        _protectedUntil = _fairTime + 12;
        _investigateUntil = _fairTime;
        RestorePace();
        Notice(Picture.Done);
    }
    void TickHands()
    {
        bool bread = CanOffer(BreadId);
        _loaf.gameObject.SetActive(bread);
        Offer(Baker, bread, 1);
        Offer(Florist, CanOffer(ClapId), 2);
        if (_claps == 0 || _fairTime < _clapDeadline) return;
        _claps = 0;
        _clapAgain = _fairTime + 3;
        Notice(Picture.Hands);
        Alert();
    }

    readonly bool[] _offeringNow = new bool[6];
    void Offer(int role, bool available, int count)
    {
        var actor = _crowd[role];
        var dir = actor.position - _player.transform.position;
        dir.y = 0;
        bool near = available && dir.sqrMagnitude < 10.24f;
        // 只在上前接饼、拍手时转身一次，之后只有眼睛跟随。
        if (near && !_offeringNow[role] && dir.sqrMagnitude > .04f) actor.rotation = Quaternion.LookRotation(dir);
        _offeringNow[role] = near;
        float reach = role == Baker ? 76 : 68;
        float together = role == Baker ? 0 : Mathf.Clamp01((_nextClap - _fairTime) * 4);
        for (int j = 0; j < count; j++)
        {
            var arm = role == Baker ? _offering : _palms[j];
            var target = near ? Quaternion.Euler(reach, (j == 0 ? -1 : 1) * together * 32, 0) : Quaternion.identity;
            arm.localRotation = Quaternion.RotateTowards(arm.localRotation, target, 450 * Time.deltaTime);
        }
    }
}
}
