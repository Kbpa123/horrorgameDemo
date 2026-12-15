using UnityEngine;

namespace HorrorGame.Editor
{
internal sealed partial class SunCourtBuilder
{
    const int Ink = 0x191621, Wheat = 0xF3B238, Linen = 0xFFE4B3, Chalk = 0xFFFDFC;
    const int Hair = 0x492423, Rose = 0xCE6543, Scarlet = 0xC41426, Night = 0x152331;

    // 脸朝局部 -Z。一个大球放两颗凸眼，再直接插入鼻子和嘴，不做眼窝或下颌雕刻。
    void CarveFace(Transform head, int role, int skin)
    {
        bool miller = role == 4 || role == 7, dark = role == 7;
        float width = role switch { 0 => 32, 1 => 26, 2 => 24, 3 => 28, 5 => 29, _ => 26 };
        float height = role switch { 0 => 25, 1 => 29, 2 => 28, 3 => 26, 5 => 24, _ => 34 };
        float depth = role == 0 ? 24 : 22;
        var face = new Carving();
        face.Ball(skin, Vector3.zero, new(width, height, depth), 11, 7, miller ? -5 : 0);
        float spacing = width * (role == 1 ? .32f : .41f);
        float eye = role switch { 0 => 6.5f, 1 => 7, 2 => 6.4f, 3 => 8, 5 => 5.3f, _ => 8.4f };
        float y = role == 5 ? 2 : 4;
        AddButtonEye(face, head, role, 0, new(-spacing, y, -depth + 3), eye);
        AddButtonEye(face, head, role, 1, new(spacing, y, -depth + 3), eye);
        if (miller)
        {
            // 细长的鼻梁下硬拼一截朝右歪的鼻头。
            face.Loft(dark ? Night : 0xE7A567, 6, new(-10, 5.5f, 6, 3, -26), new(7, 1.3f, 3, -1, -21));
            face.Ball(dark ? Night : 0xEDAE74, new(3, -9, -27), new(6, 5, 7), 7, 4);
        }
        else
        {
            float size = role == 1 ? 7.7f : role == 5 ? 6 : 4;
            face.Ball(role == 1 ? 0xD54E33 : 0xE48B57, new(0, -4, -depth - 1), new(size, size * .91f, size * 1.4f), 7, 4);
        }
        Headwear(face, role);
        Mount(head, role, face);

        // 只给阿禾下撇的嘴。所有普通村民共用同一套嘴形，鼻子下方留出足够的空隙。
        float lipY = miller ? -18.5f : role == 1 ? -15 : -12.6f;
        var lips = Group("Mouth", head, 0, lipY * .01f, (-depth + (miller ? 3.25f : 1.9f)) * .01f);
        MouthPose(lips, role == 2, false);
        MouthPose(lips, role == 2, true);
    }

    // 用两块斜红片拼出对称的 V。打开时增加一条暗缝与下唇，不插值。
    void MouthPose(Transform mouth, bool frown, bool open)
    {
        var pose = Group(open ? "Open" : "Closed", mouth, 0, 0, 0);
        var shape = new Carving();
        float tip = frown ? -3.1f : 3.6f;
        float middle = frown ? 1.5f : -2.1f;
        const int lip = 0xEF0C21;
        foreach (int s in new[] { -1, 1 })
        {
            var corner = new Vector3(10.5f * s, tip, .6f);
            var center = new Vector3(0, middle, -1.48f);
            var lower = center + Vector3.down * (open ? 5.6f : 2.2f);
            shape.Plate(lip, corner + Vector3.up * .8f, center + Vector3.up * 1.05f, lower,
                        corner + Vector3.down * 1.1f);
            if (open)
                shape.Face(0x230B16, corner + Vector3.back * .28f, center + Vector3.back * .3f,
                           lower + Vector3.up * 1.4f + Vector3.back * .29f);
        }
        Mount(pose, frown ? 51 : 50, shape);
        pose.gameObject.SetActive(!open);
    }

    // 眼球中心就是转轴。瞳孔只有一个纯黑色扁球，眼白上没有高光模型。
    void AddButtonEye(Carving face, Transform head, int role, int index, Vector3 center, float radius)
    {
        face.Ball(Chalk, center, Vector3.one * radius, 9, 6);
        float tilt = role == 2 ? (index == 0 ? -28 : 28) : 0;
        float browY = radius + (role == 2 ? 2.6f : 3.4f);
        face.Ball(role == 0 ? 0x807268 : Hair, center + new Vector3(0, browY, 1.6f),
                  new(radius + 1, role == 2 ? 2.05f : 1.18f, 1.8f), 6, 4, tilt);
        var axis = Group("Pupil" + index, head, center.x * .01f, center.y * .01f, center.z * .01f);
        var pupil = new Carving();
        float size = radius * .42f;
        pupil.Ball(0x000000, new(0, 0, -radius + .35f), new(size, size, 1.27f), 12, 4);
        Mount(axis, role, pupil);
    }

    static void Headwear(Carving f, int role)
    {
        switch (role)
        {
        case 0:
            f.Ball(0xB2AEB3, new(1, 15, 7), new(33, 15, 23), 9, 5, 6);
            f.Ball(0xC7C2C2, new(8, 31, 12), new(13, 13, 13), 7, 4);
            break;
        case 1:
            f.Loft(0x143B47, 8, new(17, 33, 31, 0, 0, 3), new(20, 33, 31, 0, 0, 3));
            f.Loft(0x276A63, 8, new(18, 22, 21, 0, 0, 3), new(36, 24, 23, -4, 0, 3));
            f.Ball(Hair, new(-7, -8.1f, -23), new(10, 2.3f, 3), 6, 3, 4);
            f.Ball(Hair, new(7, -8.1f, -23), new(10, 2.3f, 3), 6, 3, -4);
            break;
        case 2:
            f.Ball(Hair, new(0, 16, 5), new(26, 16, 23), 8, 4, -9);
            f.Loft(Hair, 4, new(4, 1, 1, 15, -17), new(23, 10, 11, 8, -12));
            break;
        case 3:
            f.Ball(0x842B22, new(0, 14, 6), new(29, 16, 24), 9, 4);
            for (int s = -1; s <= 1; s += 2)
                f.Ball(0x842B22, new(27 * s, 2, 3), new(9, 18, 10), 6, 4, s * 23);
            for (int k = 0; k < 5; k++)
                f.Ball(Wheat, new(-20 + Mathf.Sin(k * 1.257f) * 5, 16 + Mathf.Cos(k * 1.257f) * 5, -16),
                       new(4, 4, 3), 5, 3);
            f.Ball(Hair, new(-20, 16, -19), new(3, 3, 3), 5, 3);
            break;
        case 5:
            f.Loft(Wheat, 9, new(11, 44, 39, 0, 0, -4), new(14, 44, 39, 0, 0, -4),
                   new(16, 26, 25), new(28, 19, 18));
            break;
        default:
            int cloth = role == 7 ? Night : Chalk;
            f.Loft(cloth, 8, new(20, 26, 22, 0, 0, -4), new(35, 28, 26, -5, 1, -6));
            f.Ball(cloth, new(-12, 36, 4), new(28, 13, 22), 7, 4, 13);
            break;
        }
    }
}
}
