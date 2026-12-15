using UnityEngine;
using Picture = HorrorGame.HorrorModules.VillageDay.Picture;
namespace HorrorGame.Editor
{
internal sealed partial class SunCourtBuilder
{
    // 铺路和追逐导线共用端点，避免在转角处断开。
    void PathBox(Transform root, Vector3 a, Vector3 b, float width, string color, float y)
    {
        var mid = (a + b) * .5f;
        var strip = Box(root, color, mid.x, y, mid.z, width, .014f, (a - b).magnitude + width);
        strip.transform.rotation = Quaternion.LookRotation(b - a);
    }
    void Outskirts(Transform root)
    {
        var r = Group("Village lanes", root, 0, 0, 0);
        var path = new Vector3[] { new(-19, 0, -5), new(-19, 0, -1.6f),   new(-17, 0, 0),   new(-16, 0, 2),new(-16, 0, 5),  new(-5, 0, 5),
                                   new(-5, 0, -2),  new(-3, 0, -4.6f), new(-.65f, 0, -3.6f),new(0, 0, -3.6f), new(0, 0, -7.7f) };
        var lights = Group("Thread", r, 0, 0, 0);
        for (int i = 1; i < path.Length; i++)
        {
            PathBox(r, path[i - 1], path[i], 1.85f, "DCB986", .037f);
            PathBox(lights, path[i - 1], path[i], .115f, Rust, .068f);
            for (float u = 0; u < 1; u += 2.3f / Vector3.Distance(path[i], path[i - 1]))
            {
                var v = Vector3.Lerp(path[i - 1], path[i], u);
                Box(lights, Cream, v.x, .085f, v.z, .16f, .035f, .16f);
            }
        }
        // 北坡与东侧作坊构成第二条环路。
        Vector3[] loop = { new(-19, 0, -1.6f), new(-25, 0, -1.6f), new(-25, 0, 14), new(-2, 0, 14), new(17, 0, 14),
                           new(17, 0, 4),   new(13, 0, 4),   new(13, 0, -5),  new(0, 0, -5) };
        for (int i = 1; i < loop.Length; i++)
            PathBox(r, loop[i - 1], loop[i], 1.7f, "D6AD79", .031f);
        PathBox(r, new(-2, 0, 14), new(-2, 0, 4), 1.5f, "D6AD79", .031f);
        PathBox(r, new(4, 0, 0), new(19, 0, 0), 1.6f, "D6AD79", .031f);
        // 渡口对岸能看见卧室，矮篱一直延伸到南界。
        Solid(r, Leaf, -14, .52f, -12.5f, .85f, 1.04f, 31);
        for (int j = -27; j <= 3; j += 2)
            Box(r, Oak, -14, .61f, j, .2f, 1.22f, .22f);
        Solid(r, "BA7244", -16.55f, .55f, -2.5f, 3.35f, 1.1f, .74f);
        Solid(r, Oak, -20f, .6f, .3f, 3.1f, 1.2f, .76f);
        for (int j = 0; j < 3; j++)
            Box(r, Gold, -17 + j * .52f, 1.24f, -2.5f, .4f, .31f, .54f);
        for (int j = 0; j < 4; j++)
        {
            for (int k = 0; k < 3; k++)
            {
                float x = -24 + j * 4, z = 8 + k * 8;
                Solid(r, Oak, x, 1.2f, z, .39f, 2.4f, .4f);
                Box(r, Leaf, x, 2.85f, z, 2.55f, 2.41f, 2.25f, 13);
                for (int n = -1; n < 2; n++)
                    Box(r, Rust, x + n * .71f, 2.32f + .24f * n, z - 1.17f, .24f, .26f, .25f);
            }
        }
        for (int i = 0; i < 6; i++)
        {
            var t = Group("Hay barn", r, i < 3 ? 6 + i * 8 : -10 + (i - 3) * 10, 0, i < 3 ? 21 : -20, i < 3 ? 0 : 180);
            Solid(t, "D29B68", 0, 1.5f, 0, 5, 3, 4);
            Roof(t, 5, 4);
            Box(t, Pine, 0, 1.15f, -2.05f, 2.2f, 2.3f, .15f);
            for (int n = 0; n < 4; n++)
                Box(t, Gold, 2.7f, .5f + n * .63f, -1, 1.3f, .64f, 2.6f);
        }
        // 水岸、栈桥与红旗。
        // 水面低于木板，岸边栏杆留下通往栈桥的缺口。
        Box(r, Pine, -24, .026f, -15.8f, 16, .015f, 20.4f);
        Solid(r, Oak, -26.25f, .46f, -5.6f, 11.5f, .92f, .14f);
        Solid(r, Oak, -32, .46f, -15.8f, .14f, .92f, 20.4f);
        Solid(r, Oak, -24, .46f, -26, 16, .92f, .14f);
        Solid(r, Oak, -16.7f, .46f, -5.6f, 1.6f, .92f, .14f);
        Solid(r, Oak, -16, .46f, -15.8f, .14f, .92f, 20.4f);
        foreach (int side in new[]{-1,1})
        {
            Solid(r, Oak, -19+side*1.48f,.46f,-8,.14f,.92f,6.3f);
            for(int j=0;j<=3;j++)
                Box(r, "BA7244", -19+side*1.48f,.6f,-5-j*2,.24f,1.2f,.24f);
        }
        Solid(r,Oak,-19,.46f,-11.07f,3,.92f,.16f);
        var skiff=Group("Moored boat",r,-22.5f,0,-10,-19);
        Box(skiff,Rust,0,.22f,0,1.56f,.42f,3.58f);
        Box(skiff,Oak,0,.44f,0,1.22f,.1f,3.07f);
        Box(skiff,Oak,0,1.73f,0,.095f,3.43f,.095f);
        for(int j=0;j<7;j++)
            Box(skiff,Cream,.02f,1.36f+.27f*j,.76f-j*.1f,.08f,.28f,1.47f-j*.2f);
        for(int j=0;j<40;j++)
            Box(r,"647840",-24+Mathf.Sin(j*147)*7.2f,.04f,-6.3f-j*.48f,.44f+j%4*.21f,.01f,.045f);
        for (int i = 0; i < 13; i++)
            Box(r, Oak, -19, .045f, -5 - i * .49f, 3, .07f, .46f);
        var flag = Group("Red pennant", r, -20.3f, 0, -5);
        Box(flag, Oak, 0, 2.5f, 0, .13f, 5, .14f);
        Box(flag, Rust, .78f, 2.88f, 0, 1.58f, .96f, .11f);
        Box(flag, Rust, 0, 4.47f, .91f, .1f, 1, 1.85f);
        Box(flag, Gold, 0, 5.1f, 0, .24f, .24f, .24f, 45);
        var meet = Group("Pier", r, -19, 0, -5);
        // 从栈桥前方的小路回看红旗，和触发边界之间留出约两米。
        var retry = Group("Before the crossing", r, -19, .07f, -1.6f, 180);
        _data.FindProperty("_retryPoint").objectReferenceValue = retry;
        // 冷色门框与卧室窗光。
        foreach (int s in new[] { -1, 1 })
            Box(lights, Cream, s * .87f, 1.28f, -5.84f, .13f, 2.58f, .12f);
        Box(lights, Cream, 0, 2.54f, -5.84f, 1.87f, .17f, .16f);
        Box(lights, Gold, -2.1f, 1.58f, -6.13f, 2.37f, 1.4f, .06f);
        // 西侧窗户与屋顶风车在渡口正对视线，正门由灯带勾边。
        Box(lights, Cream, -3.61f,1.67f,-7.55f,.12f,1.18f,1.54f);
        Box(lights, Oak, -3.69f,1.67f,-7.55f,.08f,1.22f,.09f);
        Box(lights, Oak, -3.69f,1.67f,-7.55f,.08f,.09f,1.6f);
        Box(r,Oak,-3.54f,1.67f,-7.55f,.08f,1.42f,1.78f);
        Box(r,Oak,-2.6f,4.15f,-7.6f,.11f,2.25f,.11f);
        foreach(int side in new[]{-1,1})
            Box(r,Rust,-2.7f,5.18f,-7.6f,.14f,1.76f,.21f).transform.localRotation=Quaternion.Euler(side*45,0,0);
        lights.gameObject.SetActive(false);
        var pursuer = Person(r, 7, -19, -9);
        pursuer.GetComponent<Collider>().enabled = false;
        pursuer.localScale = new Vector3(1.19f, 1.32f, 1.2f);
        pursuer.gameObject.SetActive(false);
        _data.FindProperty("_runner").objectReferenceValue = pursuer;
        _data.FindProperty("_pier").objectReferenceValue = meet;
        _data.FindProperty("_thread").objectReferenceValue = lights.gameObject;
        var gate = Group("Swing gate", r, -14.45f, 0, 3.58f);
        Solid(gate, Oak, -1.28f, .68f, 0, 2.56f, 1.36f, .14f);
        Box(gate, Rust, -1.28f, 1.35f, 0, 2.56f, .12f, .16f);
        Solid(r, Leaf, -20, .58f, 3.58f, 6, 1.16f, .27f);
        // 探索时可以从两端穿门熟悉路线。追逐开始后短暂关门。
        gate.localRotation = Quaternion.Euler(0, -85, 0);
        _data.FindProperty("_gate").objectReferenceValue = gate;
        var dials = new Transform[3];
        var apples = new Transform[3];
        for (int n = 0; n < 2; n++)
        {
            var t = Group(n == 0 ? "Ridge" : "Cider press", r, n == 0 ? -2 : CiderX, 0, n == 0 ? RidgeZ : 4, n == 0 ? 0 : 90);
            Solid(t, Oak, 0, .46f, 0, 4.5f, .92f, 1);
            Solid(t, Pine, 0, 1.71f, .4f, 4.5f, 1.82f, .2f);
            Box(t, Rust, 0, 2.72f, 0, 5, .22f, 2);
            Paper(t, n == 0 ? Picture.Vane : Picture.Apple, 0, 3.24f, -.12f, 1.36f, n == 0 ? -3 : 6);
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * .91f;
                var part = Group("Switch", t, x, 1.47f, -.24f);
                Link(part, 13 + n * 4 + i, new Vector3(.75f, .82f, .4f));
                if (n == 0)
                {
                    int[] goal = { 1, 3, 2 };
                    var hint = Group("Pattern", t, x, 2.24f, .15f);
                    dials[i] = Group("Pointer", part, 0, 0, 0);
                    foreach (var pointer in new[] { hint, dials[i] })
                    {
                        Box(pointer, Cream, 0, 0, 0, .088f, .55f, .08f);
                        Box(pointer, Gold, 0, .24f, -.05f, .21f, .21f, .07f, 45);
                    }
                    hint.localRotation = Quaternion.Euler(0, 0, -90 * goal[i]);
                }
                else
                {
                    Box(part, Oak, 0, 0, 0, .66f, .52f, .23f);
                    apples[i] = Box(part, Gold, 0, 0, -.15f, .38f, .36f, .12f, 45).transform;
                    apples[i].gameObject.SetActive(i == 1);
                    Box(t, Gold, x, 2.21f, .14f, .26f, .26f, .12f, 45);
                }
            }
            var prize = Group("Seal", t, 1.77f, 1.48f, -.3f);
            Box(prize, Gold, 0, .19f, 0, .29f, .29f, .1f, 45);
            Box(prize, Gold, 0, -.14f, 0, .08f, .47f, .08f);
            Box(prize, Gold, .09f, -.32f, 0, .2f, .09f, .08f);
            Link(prize, 16 + 4 * n, new Vector3(.58f, .96f, .46f));
            prize.gameObject.SetActive(false);
        }
        Refs("_pointers", dials);
        Refs("_apples", apples);
        Numbers("_goal", 1, 3, 2);
    }
}
}
