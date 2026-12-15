using UnityEngine;

namespace HorrorGame.Editor
{
internal sealed partial class SunCourtBuilder
{
    // 肩、髋节点供舞蹈和追逐复用。把圆筒、漏斗裙和扁球鞋直接拼在一起。
    Transform Person(Transform parent, int i, float x, float z)
    {
        bool miller = i == 4 || i == 7, skirt = i == 0 || i == 3;
        int cloth = i switch { 0 => 0xBD4054, 1 => 0x24645C, 2 => 0x3378AE, 3 => Wheat,
                               4 => 0x75486A, 5 => 0x659635, _ => 0x101621 };
        int skin = i switch { 0 => 0xF5AE79, 1 => 0xDC8A5B, 2 => 0xF4B480, 3 => 0xFFA972,
                              4 => 0xEFB075, 5 => 0xC47F50, _ => Night };
        float shoulder = i switch { 0 => 118, 1 => 145, 2 => 138, 3 => 109, 5 => 133, _ => 158 };
        float half = i == 0 || i == 1 ? 27 : miller ? 19 : 21;
        float hip = shoulder * .57f;
        float faceY = (shoulder + (miller ? 42 : 34)) * .01f;
        var person = Group("Dancer " + i, parent, x, 0, z, x > 0 ? 46 : -45);
        var body = person.gameObject.AddComponent<CapsuleCollider>();
        body.height = faceY + .2f;
        body.radius = .31f;
        body.center = Vector3.up * (body.height * .5f);
        if (i < 3) Link(person, i + 3, Vector3.one);

        var coat = new Carving();
        if (skirt)
            coat.Loft(cloth, 8, new(27, i == 0 ? 42 : 34, 31), new(shoulder + 5, half - 3, 17));
        else
            coat.Loft(cloth, 7, new(hip - 3, half, 17), new(shoulder + 4, half, 17));
        coat.Loft(skin, 6, new(shoulder, 7, 7), new(shoulder + 23, 7, 7));
        if (i == 2)
        {
            coat.Loft(Scarlet, 7, new(shoulder - 3, 23, 20, 0, 0, -3), new(shoulder + 10, 18, 17));
            coat.Loft(Scarlet, 4, new(93, 8, 3, 13, -20, -3), new(143, 9, 4, 5, -19));
        }
        if (i == 4 || i == 0)
        {
            float hem = skirt ? 40 : 65;
            float depth = skirt ? -31 : -19;
            coat.Plate(Linen, new(-16, hem, depth), new(-12, shoulder + 2, -18.5f),
                       new(10, shoulder + 2, -18.5f), new(16, hem + 3, depth));
        }
        Mount(person, i, coat);
        var head = Group("Head", person, 0, faceY, miller ? -.09f : -.045f);
        CarveFace(head, i, skin);
        for (int j = 0; j < 2; j++)
        {
            int s = j * 2 - 1;
            var arm = Group("Arm" + j, person, (half + 2) * s * .01f, shoulder * .01f, 0);
            var leg = Group("Leg" + j, person, s * .12f, hip * .01f, 0);
            var sleeve = new Carving();
            float wrist = miller ? -73 : -shoulder * .36f;
            float radius = miller ? 5.4f : 7;
            sleeve.Loft(cloth, 6, new(wrist, radius, radius, s * 4), new(4, radius, radius));
            sleeve.Ball(skin, new(s * 4, wrist - 7, -1), new(9, 11, 9), 6, 4);
            if (i == 0 && j == 0)
            {
                var loaf = new Carving();
                loaf.Ball(0xCE742B, Vector3.zero, new(16, 8, 10), 8, 4);
                for (int b = -1; b <= 1; b++) loaf.Lump(Wheat, b * 7, 5, 0, 2.5f, 3, 7);
                Mount(Group("Loaf", arm, 0, (wrist - 13) * .01f, -.13f), i, loaf);
            }
            Mount(arm, i, sleeve);
            var pants = new Carving();
            pants.Loft(i == 7 ? Night : 0x273559, 6, new(-hip + 8, 6, 7, 3 * s), new(5, 7, 7));
            pants.Ball(i == 7 ? Ink : 0x452B25, new(3 * s, -hip + 9, -7), new(11, 8, 20), 7, 4);
            Mount(leg, i, pants);
        }
        return person;
    }
}
}
