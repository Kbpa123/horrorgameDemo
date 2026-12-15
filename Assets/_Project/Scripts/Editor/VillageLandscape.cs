using UnityEngine;
using Picture = HorrorGame.HorrorModules.VillageDay.Picture;

namespace HorrorGame.Editor
{
internal sealed partial class SunCourtBuilder
{
    // 在拐角用屋面、布架、成排的果树挡住直线视野，先给玩家看见远处地标。
    void Homesteads(Transform parent)
    {
        var areas = Group("Crofts", parent, 0, 0, 0);
        void House(float x, float z, float yaw, string paint = "EDCA93")
        {
            var h = Group("Croft", areas, x, 0, z, yaw);
            Solid(h, paint, 0, 1.51f, 0, 5, 3, 4);
            Roof(h, 5, 4);
            Box(h, Oak, 0, 1, -2.04f, 1.05f, 2, .1f);
            Box(h, Gold, -.32f, 1, -2.15f, .11f, .12f, .1f);
            foreach (int side in new[] { -1, 1 })
            {
                Box(h, Pine, side * 1.55f, 1.55f, -2.035f, 1, 1.2f, .11f);
                Box(h, Gold, side * 1.55f, 1.55f, -2.1f, .83f, .94f, .08f);
                Box(h, Oak, side * 1.55f, 1.55f, -2.15f, .08f, .94f, .05f);
                Box(h, Oak, side * 2.45f, 1.51f, 0, .16f, 3.04f, 4.16f);
                Box(h, Oak, side * 2.52f, 1.5f, .4f, .1f, 1, 1.44f);
                Box(h, Cream, side * 2.59f, 1.5f, .4f, .08f, .83f, 1.27f);
            }
        }
        House(16.3f, -4.1f, 90); House(22.5f, .1f, 180, "D29B68");
        House(32.3f, 9.6f, 0); House(31.4f, -10.1f, -90, "BA7244");
        House(22.2f, 10, 90, Cream); House(4, 29.1f, 180); House(-12.7f, 28.7f, -90, "D29B68");
        House(-26.5f, 38.8f, 0); House(-11, 41.6f, 0, Cream);
        House(32.2f, 29.6f, -90); House(23, 39.2f, 0); House(41, 26, 90, "D29B68");
        House(-36.1f, 21, 90, "BA7244"); House(-43.8f, 3.1f, -90); House(-43.6f, -10.3f, -90, Cream);
        House(-35.6f, -22.4f, 90); House(-23.7f, -36, 180); House(-13, -36.7f, -90, "D29B68");
        House(17.5f, -20, 180); House(30.75f, -27.5f, -90); House(6.9f, -41.6f, 180, "BA7244");

        // 作坊屋顶的大铃、北坡风向标、果园苹果筐，都能从附近路口看到。
        var tower = Group("Bell cot", parent, WorkshopX, 4, 0);
        foreach (int side in new[] { -1, 1 })
        {
            Box(tower, Oak, 0, 1.25f, side * 1, .26f, 3.7f, .23f);
            Box(tower, Rust, 0, 3.15f, side * .69f, 1.51f, .22f, 1.56f).transform.localRotation =
                Quaternion.Euler(side * 18, 0, 0);
        }
        var bell = new Carving();
        bell.Loft(Wheat, 8, new(48, 78, 78), new(66, 77, 77), new(118, 55, 55), new(183, 40, 40), new(197, 19, 19));
        bell.Lump(Rose, 0, 32, 0, 19, 24, 19);
        bell.Loft(Hair, 6, new(185, 11, 11), new(310, 10, 10));
        Mount(tower, 44, bell);

        var vane = Group("North wind", parent, -2, 0, RidgeZ + 1.26f);
        Solid(vane, Oak, 0, 3.35f, 0, .23f, 6.7f, .22f);
        Box(vane, Rust, 0, 5.44f, 0, 4.6f, .22f, .14f);
        Box(vane, Rust, -1.96f, 5.44f, 0, .96f, .96f, .16f, 45);
        foreach (int s in new[] { -1, 1 })
            Box(vane, Gold, 1.9f, 5.44f + s * .3f, 0, 1.17f, .27f, .26f, -s * 32);
        Box(vane, Cream, 0, 6.62f, 0, .55f, .56f, .61f, 45);
        var apple = Group("Cider apple", parent, CiderX, 4.85f, 4);
        var harvest = new Carving();
        harvest.Lump(0xCC3223, 0, 0, 0, 94, 106, 118, -12, 8);
        harvest.Loft(Hair, 4, new(82, 9, 9), new(152, 6, 6, 0, 35));
        harvest.Lump(0x71902A, 0, 133, -35, 24, 24, 47, 9, 6);
        harvest.Loft(Hair, 5, new(-206, 18, 18), new(-76, 15, 15));
        Mount(apple, 44, harvest);
    }

    void OrchardAndFields(Transform parent)
    {
        // 共用三种树形，不为每一棵树复制网格。
        var grove = Group("Orchards", parent, 0, 0, 0);
        var patterns = new Transform[3];
        for (int k = 0; k < patterns.Length; k++)
        {
            var tree = Group("Leaf " + k, grove, 0, 0, 0);
            var crown = new Carving();
            crown.Loft(0x77422A, 6, new(1, 29, 27), new(156, 18, 16, 13), new(282, 10, 12, 2));
            int paint = k == 0 ? 0x678B32 : k == 1 ? 0x40683C : 0xB07926;
            crown.Lump(paint, 0, 314, 0, 144, 154, 138, 27, 7);
            crown.Lump(paint, -65, 267, 32, 102, 114, 118, -17, 5);
            if (k == 0)
                for (int n = 0; n < 8; n++)
                    crown.Lump(0xD52719, 134 * Mathf.Sin(n * .79f), 253 + n % 3 * 24, 129 * Mathf.Cos(n * .79f), 13, 17, 16);
            Mount(tree, 45, crown);
            Block(tree, new(.03f, 1.1f, 0), new(.44f, 2.2f, .43f));
            patterns[k] = tree;
            tree.gameObject.SetActive(false);
        }
        void Tree(float x, float z, int kind, float scale = 1)
        {
            var t = Object.Instantiate(patterns[kind], grove, false);
            t.localPosition = new(x, 0, z);
            t.localRotation = Quaternion.Euler(0, Mathf.Repeat(x * z, 360), 0);
            t.localScale = Vector3.one * scale;
            t.gameObject.SetActive(true);
        }
        for (int a = 0; a < 4; a++)
            for (int b = 0; b < 4; b++)
            {
                Tree(-44 + 4.78f * a, 32.9f + 4 * b, 0, 1 + .12f * Mathf.Sin(a * 16 + b));
                if (a < 2 || b >= 3) Tree(-28.4f + 4.47f * a, -3.81f + b * 4.33f, 0, .85f);
                if (b != 2 && a != 2) Tree(29.7f + a * 4.55f, -2.8f - 4.6f * b, (a + b) % 3, .94f);
            }
        for (int i = 0; i < 6; i++)
        {
            Tree(-42, -17.5f - i * 4.1f, i % 2, 1.16f);
            Tree(43.15f, 7.65f + i * 2.9f, 1, 1.2f);
            Tree(-5.3f, 15.5f + i * 3, 2, .82f);
            if (i < 4) Tree(-19.5f + i * 3.71f, 37.4f, 1, .85f);
        }
        foreach (var loc in new Vector2[] { new(-4.77f, -10.9f), new(-12.1f, -10.8f), new(4.64f, -7.2f),
                     new(-4.63f, 6.7f), new(4.43f, 6.41f), new(9.97f, 5.67f), new(-12.4f, 2.25f),
                     new(10.7f, -10.9f), new(18.04f, -11.6f), new(14.9f, 7.57f), new(-33, 1.8f) })
            Tree(loc.x, loc.y, 1);
        foreach (var t in patterns) Object.DestroyImmediate(t.gameObject);

        // 收割后的田垄保留可走的田埂，低麦茬不挡碰撞。
        var field = Group("Sheaves", parent, 0, 0, 0);
        var crop = new Carving();
        for (int row = 0; row < 9; row++)
            for (int j = 0; j < 13; j++)
            {
                float x = row * 75 - 300, z = j * 52 - 312;
                float h = 60 + 15 * Mathf.Sin(row * 4 + j * 57);
                crop.Loft((row + j) % 2 == 0 ? 0xBC7C26 : 0xE0A442, 4, new(0, 35, 25, x, z),
                          new(h * .67f, 14, 19, x + 4, z), new(h, 24, 27, x + 8, z, 8));
            }
        Mount(field, 46, crop);
        foreach (var pos in new Vector2[] { new(8, -31), new(17, -31), new(33, -33), new(-33, -38), new(23, 30),
                    new(13, 40), new(4, 41), new(34, 40), new(-19, 20), new(32, 20), new(-15, -43) })
        {
            var sheaves = Object.Instantiate(field, parent, false);
            sheaves.localPosition = new(pos.x, 0, pos.y);
            Box(sheaves, "D29B68", 0, .016f, 0, 6.96f, .025f, 7.15f);
        }
        Object.DestroyImmediate(field.gameObject);
    }

    void Wayfinding(Transform parent)
    {
        // 路口只钉涂鸦，纸的朝向与来路一致。短木斜角指向岔路口。
        void Post(float x, float z, float yaw, Picture mark, int direction)
        {
            var sign = Group("Waypost", parent, x, 0, z, yaw);
            Box(sign, Oak, 0, 1, 0, .11f, 2, .14f);
            Box(sign, Oak, 0, 1.55f, -.08f, 1.12f, .76f, .12f);
            Box(sign, Rust, .55f * direction, 1.55f, -.052f, .53f, .54f, .09f, 45);
            Paper(sign, mark, 0, 1.55f, -.154f, 1, direction * 3);
        }
        Post(11.46f, -4.51f, -69, Picture.Scarf, -1);
        Post(17.54f, .96f, -90, Picture.Bell, 1);
        Post(24.59f, 4, -90, Picture.Bell, -1);
        Post(12.44f, 12.68f, 0, Picture.Vane, -1);
        Post(-3.2f, 22.37f, 0, Picture.Vane, -1);
        Post(-7, 32.52f, 0, Picture.Vane, 1);
        Post(-29.54f, 12.41f, -90, Picture.Apple, -1);
        Post(-37.86f, 8.07f, -90, Picture.Apple, -1);
        Post(-26.2f, .1f, 180, Picture.Flag, -1);
        Post(-20.44f, -1.03f, 90, Picture.Flag, 1);
        Post(11.74f, -12.42f, 180, Picture.House, 1);
        Post(24.83f, -12.41f, 0, Picture.Scarf, -1);
    }
}
}
