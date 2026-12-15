using UnityEngine;

namespace HorrorGame.HorrorModules
{
public sealed partial class VillageDay
{
    const int YoungMan = 2;
    const float TiltInterval = 1.5f;
    [SerializeField] AudioClip _tiltTick;
    AudioSource _joint;
    Gaze[] _gazes;
    int _lastTilt;

    // 摄像机每帧驱动眼球，但不会带动头或身体。头的节拍与眼球和嘴形相互独立。
    sealed class Gaze
    {
        public readonly Transform Head;
        readonly Transform _left, _right;
        readonly GameObject _closed, _open;
        readonly int _role;
        readonly Vector3 _center;
        bool _speaking;

        public Gaze(Transform actor, int role)
        {
            _role = role;
            Head = actor.Find("Head");
            _left = Head.Find("Pupil0");
            _right = Head.Find("Pupil1");
            _center = (_left.localPosition + _right.localPosition) * .5f;
            _closed = Head.Find("Mouth/Closed").gameObject;
            _open = Head.Find("Mouth/Open").gameObject;
            if (role == 7) return;

            // 开场只保留每个人手上的工作姿势，肢体停住直到明确的互动或巡逻。
            float reach = role switch { Baker => 75, Mayor => 64, YoungMan => 43, Florist => 76, Miller => 52, _ => 69 };
            actor.Find("Arm0").localRotation = Quaternion.Euler(reach, -12, -6);
            actor.Find("Arm1").localRotation = Quaternion.Euler(reach * .72f, 9, 7);
        }

        public void Talk(bool open)
        {
            if (_speaking == open) return;
            _speaking = open;
            _closed.SetActive(!open);
            _open.SetActive(open);
        }

        public void Look(Vector3 eye, int beat, float time)
        {
            if (!Head.gameObject.activeInHierarchy) return;
            bool avoids = _role == YoungMan;
            float roll = (beat & 1) == 0 ? -5 : 5;
            Head.localRotation = avoids ? Quaternion.Euler(-7, 0, -2) : Quaternion.Euler(0, 0, roll);

            // 朝局部 -Z 看，投影到眼眶平面，限定最大偏转约 28 度。
            // 两颗眼睛共用眼间中点计算的方向，近身时也不会斗鸡。
            var target = Head.InverseTransformPoint(eye) - _center;
            var xy = new Vector2(target.x, target.y) / Mathf.Max(.02f, -target.z);
            if (avoids)
            {
                // 阿禾压低目光，偶尔扫向另一侧；不跟全村一起歪头。
                float t = Mathf.Repeat(time, 3.85f);
                float away = target.x > 0 ? -1 : 1;
                xy = t < 1.35f ? new Vector2(.38f * away, -.25f) :
                     t < 1.61f ? new Vector2(-.18f * away, -.36f) :
                     t < 2.74f ? new Vector2(.09f * away, -.43f) : new Vector2(.46f * away, -.11f);
            }
            xy = Vector2.ClampMagnitude(xy, .53f);
            var look = Quaternion.FromToRotation(Vector3.back, new Vector3(xy.x, xy.y, -1));
            _left.localRotation = _right.localRotation = look;
        }
    }

    void PrepareGaze()
    {
        _gazes = new Gaze[_crowd.Length + 1];
        for (int i = 0; i < _crowd.Length; i++) _gazes[i] = new Gaze(_crowd[i], i);
        _gazes[_crowd.Length] = new Gaze(_runner, 7);
        _lastTilt = Mathf.FloorToInt(Time.timeSinceLevelLoad / TiltInterval);
        _joint = Voice(new GameObject("Head click").transform, 1.45f);
        _joint.transform.SetParent(transform, false);
        _joint.maxDistance = 5.8f;
        _joint.volume = .42f;
    }

    void LateUpdate()
    {
        if (_gazes == null) return;
        float now = Time.timeSinceLevelLoad;
        int beat = Mathf.FloorToInt(now / TiltInterval);
        for (int i = 0; i < _gazes.Length; i++)
            _gazes[i].Look(Eye.position, beat, now);
        if (_lastTilt == beat) return;
        _lastTilt = beat;
        if (Current < Beat.Greeting || Current >= Beat.Wash || !_tiltTick) return;

        // 只让附近最近且无遮挡的一个关节发声，避免人群叠响及隔墙剧透。
        float nearest = _joint.maxDistance * _joint.maxDistance;
        Transform source = null;
        for (int i = 0; i < _gazes.Length; i++)
        {
            var head = _gazes[i].Head;
            if (i == YoungMan || !head.gameObject.activeInHierarchy) continue;
            float distance = (head.position - Eye.position).sqrMagnitude;
            if (distance >= nearest) continue;
            if (Physics.Linecast(Eye.position, head.position, out var hit, 1 << _items[2].gameObject.layer,
                    QueryTriggerInteraction.Ignore) && hit.transform != head.parent) continue;
            nearest = distance;
            source = head;
        }
        if (!source) return;
        _joint.transform.position = source.position;
        _joint.PlayOneShot(_tiltTick);
    }

    // 每秒只判定 12 次音量；静音时闭嘴，长元音也只用开、闭两个姿势。
    sealed class Speech
    {
        const int Frequency = 12;
        readonly AudioClip _clip;
        readonly float[] _samples;
        int _frame = -1, _openCount;
        bool _open;

        public Speech(AudioClip clip)
        {
            _clip = clip;
            _samples = new float[Mathf.Max(1, clip.frequency / Frequency) * clip.channels];
        }

        public bool At(float seconds)
        {
            int frame = Mathf.FloorToInt(seconds * Frequency);
            if (frame == _frame) return _open;
            _frame = frame;
            int start = Mathf.FloorToInt(frame * (_clip.frequency / (float)Frequency));
            if (start >= _clip.samples || _clip.loadState != AudioDataLoadState.Loaded) return _open = false;
            int end = Mathf.Min(_samples.Length, (_clip.samples - start) * _clip.channels);
            if (!_clip.GetData(_samples, start)) return _open = frame % 3 != 0;
            float energy = 0;
            for (int i = 0; i < end; i++) energy += _samples[i] * _samples[i];
            _open = energy > end * .0004f && _openCount < 2;
            _openCount = _open ? _openCount + 1 : 0;
            return _open;
        }
    }
}
}
