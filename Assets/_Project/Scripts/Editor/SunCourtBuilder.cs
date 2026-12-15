using UnityEngine;
using UnityEditor;

using System.Collections.Generic;

namespace HorrorGame.Editor
{
// 序章庭院与风车装饰，复用原有扇叶旋转节点。
internal sealed partial class SunCourtBuilder
{
    readonly Dictionary<string, Material> _materials = new();
    static Transform Group(string name, Transform p, float x, float y, float z, float yaw = 0)
    {
        var t = new GameObject(name).transform;
        t.SetParent(p, false);
        t.localPosition = new(x, y, z);
        t.localRotation = Quaternion.Euler(0, yaw, 0);
        return t;
    }
    GameObject Box(Transform p, string col, float x, float y, float z, float w, float h, float d, float roll = 0,
             bool solid = false)
    {
        var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
        b.name = col;
        b.transform.SetParent(p, false);
        b.transform.localPosition = new(x, y, z);
        b.transform.localScale = new(w, h, d);
        b.transform.localRotation = Quaternion.Euler(0, 0, roll);
        if (!solid)
            Object.DestroyImmediate(b.GetComponent<Collider>());
        if (!_materials.TryGetValue(col, out var m))
        {
            string path = "Assets/_Project/Materials/Garden/Garden_" + col + ".mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
                throw new System.InvalidOperationException("缺少庭院材质 " + path);
            _materials[col] = m;
        }
        b.GetComponent<Renderer>().sharedMaterial = m;
        return b;
    }
    const string Oak = "643D32", Cream = "FFE4A9", Rust = "AF5036", Leaf = "647840", Pine = "294941", Gold = "F9BA38";
    public void Build(Transform courtyard, Transform blades, Camera eye)
    {
        var root = Group("Sun Court", null, 0, 0, 0);
        BuildMill(root, blades);
        BuildWalls(root, courtyard);
        BuildGarden(root, courtyard);
        SetupLight(root, eye);
    }
    void BuildMill(Transform root, Transform blades)
    {
        blades.localRotation = Quaternion.Euler(0, 0, 32);
        for (int i = 0; i < 4; i++)
        {
            var a = Group("Sail", blades, 0, 0, 0);
            a.localRotation = Quaternion.Euler(0, 0, 90 * i);
            Box(a, Cream, .39f, 1.91f, 0, .57f, 1.88f, .045f);
            Box(a, Gold, .39f, 2.58f, -.04f, .57f, .38f, .035f);
            Box(a, Oak, .69f, 1.91f, 0, .055f, 2, .08f);
            for (int j = 0; j < 6; j++)
                Box(a, Oak, .39f, .96f + .38f * j, -.07f, .71f, .04f, .05f);
        }
        Box(blades, Rust, 0, 0, -.13f, .65f, .65f, .38f, 45);
        Box(blades, Gold, 0, 0, -.35f, .36f, .36f, .1f);
        var mill = Group("Mill", root, 0, 0, 9);
        for (int i = 0; i < 5; i++)
            Box(mill, Rust, 0, 6.86f + i * .24f, 0, 3.36f - .59f * i, .25f, 3.36f - .59f * i);
        Box(mill, Oak, 0, 1.13f, -1.32f, 1.46f, 2.26f, .1f);
        for (int i = -2; i <= 2; i++)
            Box(mill, Pine, .246f * i, 1.04f, -1.39f, .23f, 2.08f, .06f);
        Box(mill, Gold, .43f, .97f, -1.45f, .11f, .11f, .1f);
        Box(mill, Cream, 0, 2.31f, -1.34f, 1.72f, .14f, .26f);
    }
    // 围墙外保留病房窗户和树列。
    void BuildWalls(Transform root, Transform courtyard)
    {
        for (int i = 0; i < 4; i++)
        {
            var side = Group("Wall", root, 0, 0, 0, i * 90);
            if (i == 2) continue; // 南边接疗养院病区。
            Box(side, Cream, 0, 1.85f, 12, 24, .15f, .57f);
            for (int j = -3; j <= 3; j++)
                Box(side, Oak, j * 3.8f, 1, 11.8f, .24f, 2, .3f, 0, true);
            for (int j = -2; j <= 2; j++)
            {
                var tree = Group("Cypress", side, j * 4.6f, 0, 13.6f);
                Box(tree, Oak, 0, 1, 0, .4f, 2, .4f);
                float h = 3.2f + Mathf.Sin(i * 17 + j * 9);
                Box(tree, Leaf, 0, 2.9f, 0, 1.55f, h, 1.6f);
                Box(tree, "869548", 0, 3.2f + h * .5f, 0, .9f, .85f, .94f);
            }
            if (i == 0)
                continue;
            Box(side, "D29B68", 0, 3.7f, 19, 35, 7.4f, 4);
            Box(side, Rust, 0, 7.5f, 19, 36, .38f, 5);
            for (int j = -7; j <= 7; j++)
            {
                float x = j * 2.2f;
                Box(side, Cream, x, 5, 16.94f, 1.55f, 2.38f, .2f);
                Box(side, Pine, x, 5, 16.79f, 1.34f, 2.17f, .16f);
                Box(side, Cream, x, 5, 16.68f, .065f, 2.2f, .08f);
                Box(side, Cream, x, 5.43f, 16.68f, 1.4f, .075f, .08f);
            }
        }
        foreach (var n in new[] { "Windmill_Tower", "Courtyard_WallW", "Courtyard_WallE", "Courtyard_WallS",
                                  "Courtyard_WallN" })
            courtyard.Find(n).GetComponent<Renderer>().sharedMaterial = _materials[Gold];
    }
    void BuildGarden(Transform root, Transform courtyard)
    {
        courtyard.Find("Courtyard_Floor").GetComponent<Renderer>().sharedMaterial = _materials[Leaf];
        for (int j = 0; j < 24; j++)
            for (int k = -1; k <= 1; k++)
                Box(root, new[] { "D6AD79", "EDCA93", "DCB986" }[(j * j + k + 4 + j) % 3], .79f * k, .024f,
                    -8.62f + j * .75f, .77f, .015f, .72f);
        // 固定花圃布局，不影响其他生成器的随机序列。
        var state = Random.state;
        try
        {
            Random.InitState(72);
            foreach (int s in new[] { -1, 1 })
            {
                for (int j = 0; j < 3; j++)
                {
                    var bed = Group("Marigolds", root, s * 2.4f, 0, -6 + j * 6);
                    Box(bed, "A76A47", 0, .14f, 0, 1.46f, .28f, 4.3f, 0, true);
                    Box(bed, Pine, 0, .32f, 0, 1.36f, .19f, 4.18f);
                    for (int f = 0; f < 42; f++)
                    {
                        float x = Random.Range(-.57f, .57f), z = Random.Range(-2f, 2f), y = Random.Range(.5f, .81f);
                        Box(bed, "869548", x, (y + .4f) / 2, z, .06f, y - .4f, .064f);
                        Box(bed, new[] { Gold, Cream, "E47732" }[f % 3], x, y, z, .18f, .16f, .19f,
                            Random.Range(0, 90));
                    }
                }
                for (int j = -1; j <= 1; j++)
                {
                    var seat = Group("Visiting bench", root, s * 5, 0, j * 6, s * 90);
                    Box(seat, Oak, 0, .46f, 0, 2.3f, .12f, .6f, 0, true);
                    for (int k = 0; k < 3; k++)
                        Box(seat, "BA7244", 0, .65f + .16f * k, .28f, 2.3f, .125f, .08f);
                    for (int k = -1; k <= 1; k += 2)
                        Box(seat, Pine, k * .9f, .22f, 0, .13f, .44f, .5f);
                    Box(seat, Pine, 0, .73f, .34f, 2.2f, .55f, .06f, 0, true);
                }
            }
        }
        finally
        {
            Random.state = state;
        }
    }
    static Light SetupLight(Transform root, Camera eye)
    {
        var sun = Group("Afternoon", root, 0, 10, 0).gameObject.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.shadows = LightShadows.Hard;
        sun.color = new Color(1, .83f, .58f);
        sun.transform.rotation = Quaternion.Euler(54, 26, 0);
        sun.intensity = 2.2f;
        RenderSettings.fogColor = new Color(1, .81f, .54f);
        eye.clearFlags = CameraClearFlags.SolidColor;
        eye.backgroundColor = new Color(.68f, .86f, 1f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = Color.white * .82f;
        RenderSettings.fogDensity = .011f;
        return sun;
    }
}
}