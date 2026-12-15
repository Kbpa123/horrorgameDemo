using UnityEngine;

namespace HorrorGame.HorrorModules
{
public sealed partial class VillageDay
{
    // 两人各用一条折线。磨坊主听到异常后沿能走通的直线离开路线，再原路回到出发点。
    int _mayorCorner = 1, _millerCorner = 1;
    float _warningAt, _runningTime, _mayorStride, _millerStride, _footAt, _investigateUntil;
    Vector3 _soundPoint, _departure;
    bool _detour;
    bool Investigating => _rulesLive && Listening && _fairTime < _investigateUntil;

    void Alert()
    {
        if (!Listening) return;
        _investigateUntil = _fairTime + 9 + _harvest * 1.5f;
        _soundPoint = Flat(_player.transform.position);
        ApproachFromCorner();
        _steps.PlayOneShot(Effect(Sound.Tread));
    }

    // 在大环路另一头听到响声时，从镜头外的街角走来。可见或已经靠近时维持原轨迹。
    void ApproachFromCorner()
    {
        bool Hidden(Vector3 p)
        {
            var check = p + Vector3.up * 1.7f;
            var screen = _camera.WorldToViewportPoint(check);
            if (screen.z < -1 || screen.x < -.18f || screen.x > 1.18f) return true;
            int layer = 1 << _items[2].gameObject.layer;
            return Physics.Linecast(Eye.position, check, layer, QueryTriggerInteraction.Ignore) &&
                   Physics.Linecast(Eye.position, p + Vector3.up * 2.65f, layer, QueryTriggerInteraction.Ignore);
        }

        var miller = _crowd[Miller];
        if (Vector3.Distance(miller.position, _soundPoint) < 17 || !Hidden(miller.position)) return;
        float best = 18;
        int chosen = -1;
        for (int i = 0; i < _millerWalk.Length; i++)
        {
            var entry = _millerWalk[i].position;
            float distance = Vector3.Distance(entry, _soundPoint);
            if (distance < 7.5f || distance >= best || !Hidden(entry)) continue;
            var next = _millerWalk[(i + 1) % _millerWalk.Length].position;
            if (Vector3.Distance(next, _soundPoint) >= distance && !LaneClear(entry, _soundPoint)) continue;
            chosen = i;
            best = distance;
        }
        if (chosen == -1) return;
        _detour = false;
        miller.position = _millerWalk[chosen].position;
        _millerCorner = (chosen + 1) % _millerWalk.Length;
        miller.rotation = Quaternion.LookRotation(miller.position - _millerWalk[_millerCorner].position);
    }

    static Vector3 Flat(Vector3 p) => new Vector3(p.x, 0, p.z);

    bool LaneClear(Vector3 from, Vector3 to)
    {
        Vector3 dir = to - from;
        // 只检查实心建筑与障碍，不让玩家自己的控制器、道具触发器挡住路线。
        return dir.sqrMagnitude < .001f ||
               !Physics.SphereCast(from + Vector3.up * .81f, .25f, dir.normalized, out _, dir.magnitude,
                                   1 << _items[2].gameObject.layer, QueryTriggerInteraction.Ignore);
    }

    void TickPatrol()
    {
        Vector3 player = Flat(_player.transform.position);
        var mayor = _crowd[Mayor];
        Vector3 toward = player - mayor.position;
        bool saw = toward.sqrMagnitude < 54 && Vector3.Dot(-mayor.forward, toward.normalized) > .12f &&
                   LaneClear(mayor.position, player);
        if (_fairTime >= _warningAt && saw && _player.IsSprinting && _player.CurrentPlanarSpeed > 2.8f)
            _runningTime += Time.deltaTime;
        else _runningTime = 0;
        if (_runningTime > .26f)
        {
            _warningAt = _fairTime + 8;
            _bicycle.PlayOneShot(Effect(Sound.Bicycle));
            Notice(Picture.Run, 2.2f);
            Slow(2.2f);
            Alert();
        }
        if (_warningAt - _fairTime > 6.4f)
        {
            if (toward.sqrMagnitude > .01f) mayor.rotation = Quaternion.LookRotation(-toward);
            Pose(Mayor, 0, .33f, 0);
        }
        else
        {
            Walk(Mayor, _mayorWalk[_mayorCorner].position, 1.12f, ref _mayorStride);
            if (Vector3.Distance(mayor.position, _mayorWalk[_mayorCorner].position) < .03f)
                _mayorCorner = (_mayorCorner + 1) % _mayorWalk.Length;
        }
        TickMiller(player);
    }

    void TickMiller(Vector3 player)
    {
        var actor = _crowd[Miller];
        Vector3 position = actor.position;
        float distance = Vector3.Distance(player, position);
        bool heard = Investigating;
        bool visible = distance < 13 && LaneClear(position, player);
        if (heard && visible && (_player.CurrentPlanarSpeed > 1 || distance < 3))
            _soundPoint = player;

        // 目标可见才离开道路。保证目标变动时，回到路口的直线依然畅通。
        bool approach = heard && (position - _soundPoint).sqrMagnitude < 256 &&
                        LaneClear(position, _soundPoint) && (!_detour || LaneClear(_departure, _soundPoint));
        if (approach && !_detour)
        {
            _detour = true;
            _departure = position;
        }
        Vector3 target = approach ? _soundPoint : _detour ? _departure : _millerWalk[_millerCorner].position;
        float speed = (heard ? 3.05f : 1.38f) + .24f * _harvest;
        if (visible && distance < 1.14f && Listening && (heard || _player.IsSprinting))
        {
            _lastContact = _fairTime;
            _investigateUntil = _fairTime;
            if (_hasBread)
            {
                _hasBread = false;
                _bakeAt = _fairTime + 14;
                _protectedUntil = _fairTime + 8;
                _sound.PlayOneShot(Effect(Sound.Paper));
                Notice(Picture.Bread);
            }
            else
            {
                Slow(2.45f);
                _steps.PlayOneShot(Effect(Sound.Tread));
                Notice(Picture.Wind);
            }
        }
        if (_fairTime - _lastContact < 1.1f)
        {
            if (distance > .01f) actor.rotation = Quaternion.LookRotation(position - player);
            Pose(Miller, .48f, .23f, 0);
            return;
        }
        bool moving = Walk(Miller, target, speed, ref _millerStride);
        if (moving && _fairTime >= _footAt)
        {
            _footAt = _fairTime + 1.15f / speed;
            _steps.pitch = (heard ? 1.06f : .82f) + .075f * Mathf.Sin(_millerStride);
            _steps.PlayOneShot(Effect(Sound.Tread), heard ? .87f : .43f);
        }
        if ((actor.position - target).sqrMagnitude > .001f || approach) return;
        if (_detour) _detour = false;
        else _millerCorner = (_millerCorner + 1) % _millerWalk.Length;
    }

    bool Walk(int id, Vector3 goal, float speed, ref float stride)
    {
        var actor = _crowd[id];
        Vector3 dir = goal - actor.position;
        if (dir.sqrMagnitude < .001f)
        {
            Pose(id, 0, 0, 0);
            return false;
        }
        float step = speed * Time.deltaTime;
        actor.rotation = Quaternion.RotateTowards(actor.rotation, Quaternion.LookRotation(-dir), 405 * Time.deltaTime);
        actor.position = Vector3.MoveTowards(actor.position, goal, step);
        stride += step * 3.5f;
        float swing = Mathf.Sin(stride);
        Pose(id, swing, 0, -swing);
        return true;
    }

    void DrawRoute(Transform[] points, Color tint)
    {
        if (points == null) return;
        Gizmos.color = tint;
        for (int i = 0; i < points.Length; i++)
        {
            var a = points[i];
            var b = points[(i + 1) % points.Length];
            if (!a || !b) continue;
            Gizmos.DrawWireSphere(a.position, .23f);
            Gizmos.DrawLine(a.position, b.position);
        }
    }
}
}
