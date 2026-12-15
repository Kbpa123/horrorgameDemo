using HorrorGame.HorrorModules;
using UnityEngine;
using Picture = HorrorGame.HorrorModules.VillageDay.Picture;
using UnityEditor;

namespace HorrorGame.Editor
{
internal sealed partial class SunCourtBuilder
{
    // 布告牌只提供图画。实际事件复用同一张纸，帮助玩家把声音与村规对应起来。
    void BuildFestival(Transform root, Transform[] people)
    {
        const string path = "Assets/_Project/";
        string[] clips = { "Tread", "Bicycle", "Clap", "Paper", "Turning" };
        Refs("_festivalSounds", System.Array.ConvertAll(clips, clip =>
            AssetDatabase.LoadAssetAtPath<AudioClip>(path + "Audio/Festival/" + clip + ".wav")));
        Link(people[3], VillageDay.ClapId, Vector3.one);

        // 面包摊边的木屋南墙兼作村里的布告栏，沿巷子走近时才看到正面。
        var board = Group("Five pictures", root, -8.37f, .17f, -1.58f);
        Box(board, Oak, 0, 1.42f, 0, 2.52f, 1.32f, .12f);
        Box(board, "BA7244", 0, 2.12f, 0, 2.61f, .11f, .28f);
        Box(board, "BA7244", 0, .75f, 0, 2.57f, .09f, .16f);
        Paper(board, Picture.Run, -.79f, 1.71f, -.074f, .77f, 4);
        Paper(board, Picture.Bread, .01f, 1.7f, -.082f, .73f, -3);
        Paper(board, Picture.Hands, .8f, 1.68f, -.09f, .76f, 6);
        Paper(board, Picture.Bells, -.53f, 1.105f, -.096f, .89f, -5);
        Paper(board, Picture.Wind, .47f, 1.14f, -.103f, .91f, 3);
        // 共用小路转角，保证每一段都沿巷道，追逐时所有巡逻暂停。
        Transform[] Route(string name, params Vector2[] points)
        {
            var parent = Group(name, root, 0, 0, 0);
            var result = new Transform[points.Length];
            for (int i = 0; i < points.Length; i++)
                result[i] = Group("Corner " + i, parent, points[i].x, 0, points[i].y);
            return result;
        }
        var mayor = Route("Bell walk", new(8.15f, -2.65f), new(8.15f, 0), new(2.25f, 0),
            new(2.25f, 2.7f), new(-4, 2.7f), new(-4, -1.12f), new(7.8f, -1.12f));
        var miller = Route("Flour walk", new(.34f, 11.88f), new(.34f, 13.12f), new(-2, 13.12f), new(-2, 4), new(4.8f, 4.6f),
            new(4.8f, 0), new(13, 0), new(19, 0), new(19, 5), new(26, 5), new(26, 0), new(32.8f, 0),
            new(26, 0), new(26, 5), new(26, 14), new(-2, 14), new(-2, 24), new(-8, 24), new(-8, 34),
            new(-2, 34), new(-2, 37.45f), new(-2, 34), new(-8, 34), new(-8, 24), new(-2, 24),
            new(-2, 14), new(-31, 14), new(-31, 7), new(-39, 7), new(-39, 4), new(-39, 7),
            new(-31, 7), new(-31, 14), new(-2, 14), new(.34f, 13.12f));
        // 房门暂时关闭时，村民已走到广场四周的入口，最后几步才在玩家眼前完成。
        Refs("_arrival", Route("Procession entrances", new(-5.8f, -2.05f), new(-5.45f, 1.2f),
            new(5.84f, -.25f), new(-4.85f, 5.35f), new(-2.15f, 6.75f), new(5.36f, 5.6f)));
        Refs("_mayorWalk", mayor);
        Refs("_millerWalk", miller);
    }
}
}
