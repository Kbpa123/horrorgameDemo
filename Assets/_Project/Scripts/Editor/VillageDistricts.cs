using UnityEngine;
using Picture = HorrorGame.HorrorModules.VillageDay.Picture;

namespace HorrorGame.Editor
{
internal sealed partial class SunCourtBuilder
{
    // 远山和篱笆跟着实际边界一起外移，村内的路宽不随地图尺寸变化。
    void Boundary(Transform edge, int side)
    {
        var hills = new Carving();
        for (int j = -18; j <= 18; j++)
        {
            float x = j * 265;
            float h = Mathf.Sin(j * 37 + side * 10);
            float z = VillageRadius * 100;
            hills.Loft(0x74402B, 4, new(0, 13, 13, x, z - 28), new(122 + 12 * h, 11, 11, x, z - 28));
            hills.Plate(0x704232, new(x - 135, 67, z - 31), new(x - 135, 86, z - 31),
                         new(x + 135, 86, z - 31), new(x + 135, 67, z - 31));
            hills.Loft(j % 4 == 0 ? 0x405C38 : 0x76883B, 6, new(15, 178, 176, x, z + 188),
                       new(294 + h * 90, 97, 112, x, z + 170), new(510 + h * 157, 14, 15, x - 22, z + 165));
            if (j % 3 == 0)
                hills.Loft(0x819244, 5, new(-45, 1115, 640, x, z + 861),
                           new(800 + 320 * h, 158, 160, x + 42, z + 831));
        }
        Mount(edge, 30 + side, hills);
    }

    // 每条路以弯道和不同的远景建筑分区。晾布巷、北坡、果园允许正反两个方向访问。
    void Districts(Transform root)
    {
        var streets = Group("Long ways home", root, 0, 0, 0);
        void Road(params Vector2[] points)
        {
            for (int i = 1; i < points.Length; i++)
            {
                var a = points[i - 1]; var b = points[i];
                PathBox(streets, new(a.x, 0, a.y), new(b.x, 0, b.y), 1.8f, "D6AD79", .029f);
            }
        }
        Road(new(19, 0), new(19, 5), new(26, 5), new(26, 0), new(34, 0));
        Road(new(13, -5), new(13, -14), new(26, -14), new(26, 0));
        Road(new(26, -14), new(40, -14), new(40, -6), new(26, -6));
        Road(new(17, 14), new(26, 14), new(26, 5), new(40, 5), new(40, 14), new(26, 14));
        Road(new(-2, 14), new(-2, 24), new(-8, 24), new(-8, 34), new(-2, 34), new(-2, 37.75f));
        Road(new(-2, 34), new(16, 34), new(16, 25), new(26, 25), new(26, 14));
        Road(new(16, 34), new(36, 34), new(36, 22), new(26, 22));
        Road(new(-25, 14), new(-31, 14), new(-31, 7), new(-39, 7), new(-39, -1.6f), new(-25, -1.6f));
        Road(new(-8, 34), new(-21, 34), new(-21, 29), new(-31, 29), new(-31, 14));
        Road(new(-31, 29), new(-41, 29), new(-41, 15), new(-31, 15));
        Road(new(-39, -1.6f), new(-39, -31), new(-6, -31), new(-6, -14), new(-5, -3), new(-9, -3.16f));
        Road(new(-6, -14), new(13, -14), new(13, -25), new(26, -25), new(26, -14));
        Road(new(-6, -31), new(-6, -37), new(26, -37), new(26, -25));
        Road(new(26, -37), new(39, -37), new(39, -21), new(26, -21));
        Workplaces(streets);
        Homesteads(streets);
        OrchardAndFields(streets);
        Wayfinding(streets);
    }

    void Workplaces(Transform parent)
    {
        var bakery = Group("Oven yard", parent, -10.14f, 0, -3.16f, -90);
        Solid(bakery, "BA7244", 0, .48f, 0, 3.62f, .96f, 1.12f);
        Box(bakery, Cream, 0, .97f, 0, 3.75f, .06f, 1.2f);
        var bread = new Carving();
        for (int i = -2; i <= 2; i++)
        {
            bread.Lump(0xD68532, 66 * i, 112, 0, 27, 13, 29, i);
            for (int k = -1; k <= 1; k++) bread.Lump(0xFFCB53, i * 66, 121, k * 13, 17, 5, 3, 3);
        }
        Mount(bakery, 40, bread);
        Awning(bakery);
        Paper(bakery, Picture.Bread, 0, 1.92f, .15f, 1, 7);

        var well = Group("Winding well", parent, 9.76f, 0, -2.36f);
        var ring = new Carving();
        ring.Loft(0x9A7A65, 9, new(2, 99, 99), new(68, 84, 84), new(76, 99, 99), new(90, 99, 99));
        ring.Loft(0x1E353B, 9, new(91, 80, 80), new(93, 80, 80));
        ring.Loft(0x896133, 8, new(92, 15, 15, 0, -6), new(120, 20, 20, 0, -6));
        Mount(well, 40, ring);
        Block(well, new(0, .43f, 0), new(1.65f, .86f, 1.65f));
        foreach (int side in new[] { -1, 1 }) Box(well, Oak, side * .79f, 1.4f, 0, .13f, 2.8f, .13f);
        Box(well, Oak, 0, 2.37f, 0, 2.32f, .17f, .17f);
        Box(well, Oak, 0, 1.68f, -.05f, .04f, 1.26f, .04f);
        Box(well, Rust, 0, 2.74f, 0, 2.7f, .17f, 1.55f, -7);

        var boat = Group("Skiff shed", parent, 14.48f, 0, -12.02f);
        Solid(boat, Oak, 0, .51f, 0, 3.5f, .26f, .97f);
        var hull = new Carving();
        hull.Loft(0xBF4A2B, 8, new(64, 110, 30), new(93, 168, 52), new(99, 188, 55, 0, 0, 7));
        hull.Loft(0x6A3C29, 8, new(101, 167, 45, 0, 0, 7), new(106, 167, 45, 0, 0, 7));
        hull.Face(Linen, new(-72, 213, -12), new(-72, 122, -12), new(35, 122, -12));
        Mount(boat, 40, hull);
        Box(boat, Oak, -.73f, 1.37f, -.12f, .06f, 1.6f, .06f);
        foreach (int side in new[] { -1, 1 })
        {
            Solid(boat, Oak, 1.3f * side, .32f, 0, .18f, .64f, .86f);
            Box(boat, Oak, side * 1.92f, 1.5f, -.5f, .16f, 3, .16f);
            Box(boat, Rust, side * 1.22f, 3.12f, 0, 2.62f, .15f, 3.52f, -side * 18);
        }
        var notice = Group("Flag sketch", boat, -.93f, 2.49f, .12f, 180);
        Paper(notice, Picture.Boat, 0, 0, 0, .79f, 4);
        var flowers = Group("Flower beds", parent, 7, 0, 11.62f);
        Solid(flowers, Oak, 0, .21f, 0, 4.1f, .42f, .84f);
        var bunch = new Carving();
        for (int j = -8; j <= 8; j++)
        {
            float h = 82 + Mathf.Sin(j * 8) * 16;
            bunch.Loft(0x477334, 4, new(36, 2, 3, j * 22), new(h, 3, 3, j * 22, 4));
            bunch.Lump(j % 2 == 0 ? 0xFAAC23 : 0xED6244, j * 22, h, 4, 12, 11, 11, j * .35f, 5);
        }
        Mount(flowers, 40, bunch);
        for (int j = -1; j <= 1; j++)
        {
            Solid(parent, Cream, -1.02f, .5f, 11.54f + j * .65f, .69f, 1, .59f);
            Box(parent, "D6AD79", -1.02f, .76f, 11.54f + j * .65f, .71f, .1f, .62f);
        }
        Solid(parent, "BA7244", -29.88f, .48f, 11.9f, .84f, .96f, 2.35f);
        for (int j = -3; j <= 3; j++)
            Box(parent, Rust, -29.86f, 1.09f, 11.9f + j * .29f, .28f, .26f, .27f, j * 13);
    }

    void Block(Transform parent, Vector3 center, Vector3 size)
    {
        var collider = parent.gameObject.AddComponent<BoxCollider>();
        collider.center = center;
        collider.size = size;
        parent.gameObject.layer = _layer;
    }

    void Awning(Transform t)
    {
        foreach (int s in new[] { -1, 1 }) Box(t, Oak, s * 1.76f, 1.31f, .31f, .12f, 2.64f, .12f);
        for (int i = -4; i <= 4; i++)
        {
            string paint = i % 2 == 0 ? Rust : Cream;
            var cloth = Box(t, paint, i * .46f, 2.58f, 0, .46f, .09f, 2);
            cloth.transform.localRotation = Quaternion.Euler(-11, 0, 0);
            Box(t, paint, i * .46f, 2.27f, -.96f, .46f, .28f, .075f);
        }
    }
}
}
