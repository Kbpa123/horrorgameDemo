using UnityEngine;
using UnityEngine.InputSystem;
using HorrorGame.Player;
using HorrorGame.Core;
using UnityEngine.UI;

namespace HorrorGame.HorrorModules
{
// 手记、空间路牌和机关共用同一张图集。图形编号仅在内部使用。
public sealed partial class WardSequence
{
    [SerializeField]
    private Texture2D _atlas;
    [SerializeField]
    private PlayerInteraction _player;
    [SerializeField]
    private RawImage[] _dials;
    [SerializeField]
    private CourtPuzzle _bells, _calls;
    [SerializeField]
    private LockedDoorOrGate _officeDoor, _millDoor;
    private float _showUntil, _errorUntil;
    [SerializeField]
    private Transform[] _destinations;
    public Transform Destination
    {
        get {
            if (_phase == 2)
                for (int i = 0; i < 3; i++)
                    if (!_found[i])
                        return _destinations[i + 1];
            return _destinations[new[] { 4, 0, 1, 5, 6, 2, 1, 7 }[_phase]];
        }
    }
    private int _tone = -1;
    private static readonly int[][] Steps = { new[] { 4, 10, 8 },          new[] { 8, 10, 0 }, new[] { 1, 2, 3 },
                                              new[] { 5, 10, 14, 15, 16 }, new[] { 6, 10, 2 }, new[] { 2 },
                                              new[] { 11, 12, 13, 10, 1 }, new[] { 9, 10, 7 } };
    private static readonly int[][] Cards = { new[] { 1, 16, 12, 23 }, new[] { 2, 14, 13, 26 },
                                              new[] { 3, 15, 11, 27 } };
    private static readonly int[] Bells = { 41, 10, 38, 36, 37 };
    private static readonly int[] Calls = { 40, 10, 39 };
    private static readonly int[] Office = { 9, 10, 40 };
    private static readonly int[] Mill = { 9, 10, 7 };
    private static readonly int[] Done = { 34 };
    private static readonly int[] Tune = { 17, 19, 18, 18, 17, 19 };
    public int Phase => _phase;

    public static Rect Tile(int id) => new Rect((id % 8 * 128 + 2) / 1024f, ((7 - id / 8) * 128 + 2) / 1024f,
                                                124 / 1024f, 124 / 1024f);
    public void ShowGuide()
    {
        _showUntil = Time.time + 5f;
    }

    private void Icon(int id, float x, float y, float size)
    {
        GUI.DrawTextureWithTexCoords(new Rect(x, y, size, size), _atlas, Tile(id));
    }
    private void Strip(int[] icons, float x, float y, float size)
    {
        foreach (int id in icons)
        {
            Icon(id, x, y, size);
            x += size * 1.05f;
        }
    }
    private void Meter(float x, float y, float size)
    {
        float dot = size * .22f;
        for (int row = 0; row < 2; row++)
            for (int i = 0; i < 31; i++)
            {
                GUI.color = i < (row == 0 ? _target : _total) ? (row == 0 ? new Color(1, .8f, .34f) : Color.cyan)
                                                              : new Color(.15f, .22f, .22f);
                GUI.DrawTexture(new Rect(x + i * dot + (i / 5) * dot * .5f, y + row * dot * 1.45f, dot * .82f, dot),
                                Texture2D.whiteTexture);
            }
        GUI.color = Color.white;
    }
    private void Pictures()
    {
        float s = Mathf.Clamp(Screen.height * .072f, 32, 86);
        float x = s * .4f, y = s * .42f;
        var focus = _player.CurrentTarget;
        bool journal =
            Keyboard.current != null && (Keyboard.current.jKey.isPressed || Keyboard.current.tabKey.isPressed);
        bool detail = journal || Time.time < _showUntil || focus is WardStation;
        float cx = Screen.width * .5f, cy = Screen.height * .5f;
        GUI.DrawTexture(new Rect(cx - 2, cy - 2, 4, 4), Texture2D.whiteTexture);
        if (_player.HasValidTarget)
            Icon(35, cx - s * .34f, cy + 14, s * .68f);
        if (Time.time < _errorUntil)
            Icon(42, cx - s * .45f, cy - s * 1.25f, s * .9f);
        if (_outside)
        {
            var inv = SimpleInventory.Instance;
            int[] icons = !_bells.Solved            ? Bells
                          : !_officeDoor.IsUnlocked ? Office
                          : !_calls.Solved          ? Calls
                          : !_millDoor.IsUnlocked   ? Mill
                                                    : Done;
            if ((_bells.Solved && !_officeDoor.IsUnlocked && !inv.HasItem("Court_Office")) ||
                (_calls.Solved && !_millDoor.IsUnlocked && !inv.HasItem("Court_Mill")))
                Icon(9, x, y, s);
            else
                Strip(icons, x, y, s);
            return;
        }
        Strip(Steps[_phase], x, y, s);
        if (_phase == 1)
            Meter(x, y + s * 1.3f, s);
        if (_tone >= 0)
            Icon(17 + _tone, cx - s * .6f, cy - s * 2, s * 1.2f);
        if (!detail)
            return;
        y += s * 1.3f;
        for (int i = 0; i < 3; i++)
            if (_found[i])
            {
                Strip(Cards[i], x, y, s);
                y += s * 1.1f;
            }
        if (_phase == 5)
            Strip(Tune, x, y, s);
    }
}
}
