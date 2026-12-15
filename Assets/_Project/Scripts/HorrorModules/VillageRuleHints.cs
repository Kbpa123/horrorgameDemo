using UnityEngine;

namespace HorrorGame.HorrorModules
{
public sealed partial class VillageDay
{
    // 与告示板用同一张原图，按原始宽高绘制，不覆盖电影字幕。
    void Card(Picture picture, float x, float y, float width, float angle = 0, float opacity = 1)
    {
        var oldMatrix = GUI.matrix;
        var original = GUI.color;
        var rect = new Rect(x - width * .5f, y - width * .3125f, width, width * .625f);
        if (angle != 0) GUIUtility.RotateAroundPivot(angle, new Vector2(x, y));
        GUI.color = new Color(.08f, .04f, 0, opacity * .65f);
        GUI.DrawTexture(new Rect(rect.x - 1, rect.y - 1, rect.width + 3, rect.height + 4), Texture2D.whiteTexture);
        GUI.color = new Color(1, 1, 1, opacity);
        GUI.DrawTexture(rect, _drawings[(int)picture]);
        GUI.color = original;
        GUI.matrix = oldMatrix;
    }

    void DrawErrand(float w, float h)
    {
        float size = Mathf.Min(w * .185f, h * .31f);
        Card(Picture.Scarf, w * .5f - size, h * .34f, size, -7);
        Card(Picture.Key, w * .5f, h * .34f, size, 3);
        Card(Picture.Boat, w * .5f + size, h * .34f, size, -5);
        Card(Picture.Bell, w * .5f - size * .68f, h * .57f, size * .69f, 4);
        Card(Picture.Vane, w * .5f, h * .57f, size * .69f, -6);
        Card(Picture.Apple, w * .5f + size * .68f, h * .59f, size * .69f, 8);
    }

    void DrawDirections(float w, float h, float unit)
    {
        if (_rulesLive) DrawRules(w, h, unit);
        if (_ray.HasValidTarget)
            Card(Picture.Hand, w * .5f, h * .5f + unit * .64f, unit * 1.08f, -4);

        int id = Current switch
        {
            Beat.Inspect => _seen == 1 ? 1 : 0,
            Beat.Door => 2,
            Beat.Greeting => 3,
            Beat.Bells => NextSite(),
            Beat.Wash => 11,
            Beat.Sleep => 12,
            _ => 5
        };
        var target = Current == Beat.Rendezvous ? _pier : Current == Beat.Gather ? _marks[6] : _items[id];
        var mark = id switch
        {
            0 => Picture.Boat, 1 => Picture.Mill, 2 => Picture.Door, 3 => Picture.Bread,
            6 => Picture.Bell, 13 => Picture.Vane, 17 => Picture.Apple, 11 => Picture.Wash, 12 => Picture.Bed,
            10 or 16 or 20 => Picture.Key,
            _ => Current == Beat.Rendezvous ? Picture.Flag : Current == Beat.Gather ? Picture.Dance : Picture.Scarf
        };
        if (Time.time < _wrong) mark = Picture.Miss;
        var pos = target.position;
        if (id == 3 || id == 5) pos += Vector3.up * 1.55f;
        var pt = _camera.WorldToScreenPoint(pos);
        if (pt.z < 0)
        {
            pt.x = pt.x < w / 2 ? w : 0;
            pt.y = h * .5f;
        }
        if (Vector3.Distance(Eye.position, pos) < 2.55f && _ray.HasValidTarget && Time.time >= _wrong) return;
        float x = Mathf.Clamp(pt.x, unit, w - unit);
        float y = Mathf.Clamp(h - pt.y - unit * 1.45f, unit * .67f, h - unit * .75f);
        Card(mark, x, y, unit * 1.54f, -3, .93f);
    }

    void DrawRules(float width, float height, float unit)
    {
        float cx = width * .5f;
        if (_hasBread) Card(Picture.Bread, unit * 1.1f, height - unit, unit * 1.65f, 7);
        if (_fairTime < _protectedUntil)
            Card(Picture.Flower, _hasBread ? unit * 2.8f : unit, height - unit, unit * 1.5f, -3,
                 Mathf.Clamp01(_protectedUntil - _fairTime));
        if (_fairTime < _noticeUntil)
            Card(_notice, cx, height * .14f, unit * 2.45f, -4, Mathf.Clamp01((_noticeUntil - _fairTime) * 4));
        else if (_windStop > _fairTime && _gazeTime > .2f)
            Card(Picture.Wind, cx, height * .14f, unit * 2, 5, .42f + _gazeTime * .31f);

        bool pointing = _ray.HasValidTarget;
        if (pointing && ReferenceEquals(_ray.CurrentTarget, _items[BreadId].GetComponent<VillageItem>()))
            Card(Picture.Bread, cx, height * .36f, unit * 1.7f, -6);
        if (_claps > 0 || pointing && ReferenceEquals(_ray.CurrentTarget, _items[ClapId].GetComponent<VillageItem>()))
        {
            for (int j = 0; j < 3; j++)
            {
                bool beat = j == _claps && _fairTime >= _nextClap;
                Card(j < _claps ? Picture.Done : Picture.Hands, cx + (j - 1) * unit * 1.55f, height * .36f,
                     unit * (beat ? 1.58f : 1.2f), j % 2 == 0 ? -5 : 6, j < _claps || beat ? 1 : .5f);
            }
        }
    }
}
}
