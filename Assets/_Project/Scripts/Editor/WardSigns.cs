using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using HorrorGame.HorrorModules;
using HorrorGame.Player;

namespace HorrorGame.Editor
{
internal sealed partial class SunCourtBuilder
{
    // 图形板随场景序列化，近看和手记使用相同图集。
    private Texture2D _atlas;
    private RawImage Sign(Transform parent, int tile, float x, float y, float z, float size)
    {
        var canvas = new GameObject("Pictogram", typeof(RectTransform), typeof(Canvas));
        canvas.transform.SetParent(parent, false);
        canvas.transform.localPosition = new Vector3(x, y, z);
        canvas.transform.localScale = Vector3.one * (size / 100);
        canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var image = new GameObject("Symbol", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        image.transform.SetParent(canvas.transform, false);
        image.rectTransform.sizeDelta = Vector2.one * 100;
        image.texture = _atlas;
        image.uvRect = WardSequence.Tile(tile);
        image.raycastTarget = false;
        return image;
    }

    void BuildSigns(Transform hall, Transform eye)
    {
        _atlas = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Textures/WardSigns.png");
        _data.FindProperty("_atlas").objectReferenceValue = _atlas;
        _data.FindProperty("_player").objectReferenceValue = eye.GetComponentInParent<PlayerInteraction>();
        var rooms = new[] { "配电室", "药房", "音乐室", "诊室", "洗衣房", "档案室", "Room 07" };
        var targets = new Transform[8];
        for (int i = 0; i < rooms.Length; i++)
            targets[i] = hall.Find(rooms[i]);
        targets[7] = hall.Find("Hinge");
        Refs("_destinations", targets);
        for (int i = 0; i < rooms.Length; i++)
        {
            var room = hall.Find(rooms[i]);
            Sign(room, i, 0, 2.78f, -.15f, .64f);
            Sign(room, 44 + i, 1.56f, 1.55f, -.2f, .44f);
            if (i == 6)
            {
                var chart = room.Find("Chart");
                Sign(chart, 4, 0, .15f, -.12f, .32f);
                Sign(chart, 8, 0, -.18f, -.12f, .29f);
                Sign(room.Find("Music box"), 2, 0, 1.18f, -.32f, .34f);
                continue;
            }
            var desk = room.Find("Desk");
            Sign(desk, new[] { 0, 9, 2, 51, 8, 5 }[i], 0, 2.05f, .1f, .4f);
            if (i == 0 || i == 2 || i == 5)
            {
                int n = i == 0 ? 4 : 3;
                for (int j = 0; j < n; j++)
                    Sign(desk, (i == 0 ? 30 : i == 2 ? 17 : 1) + j, (j - (n - 1) * .5f) * .67f, 1.35f, -.21f, .43f);
            }
            if (i == 1)
            {
                var dials = new RawImage[3];
                for (int j = 0; j < 3; j++)
                    dials[j] = Sign(desk, 20, -1.3f + j * .58f, 1.43f, -.19f, .45f);
                Refs("_dials", dials);
                Sign(desk, 34, .47f, 1.43f, -.21f, .4f);
            }
            if (i >= 1 && i <= 3)
                Sign(room.Find("Reader"), i, 0, 1.49f, -.34f, .45f);
        }
        Sign(hall, 7, 0, 2.79f, -12.17f, .61f);
        var flowers = GameObject.Find("Conservatory");
        var office = GameObject.Find("Nurses Station");
        Sign(flowers.transform, 41, 0, 2.75f, -.39f, .54f);
        Sign(office.transform, 40, 0, 2.75f, -.39f, .54f);
        _data.FindProperty("_bells").objectReferenceValue = flowers.GetComponentInChildren<CourtPuzzle>();
        _data.FindProperty("_calls").objectReferenceValue = office.GetComponentInChildren<CourtPuzzle>();
        _data.FindProperty("_officeDoor").objectReferenceValue = office.GetComponentInChildren<LockedDoorOrGate>();
        _data.FindProperty("_millDoor").objectReferenceValue =
            GameObject.Find("Mill lock").GetComponent<LockedDoorOrGate>();
        BuildGuide(hall, 0, 1.16f, -39.54f, 32);
        BuildGuide(hall, 1, -1.19f, -31.4f, -39);
        BuildGuide(hall, 2, 1.19f, -21.4f, 42);
    }

    // 三种服装分别标识病人、护士、医生。肩部为指路动作的旋转轴。
    void BuildGuide(Transform hall, int role, float x, float z, float yaw)
    {
        var t = Group(new[] { "Patient", "Nurse", "Doctor" }[role], hall, x, 0, z, yaw);
        var collider = t.gameObject.AddComponent<CapsuleCollider>();
        t.gameObject.layer = _layer;
        collider.height = 1.8f;
        collider.center = Vector3.up * .9f;
        collider.radius = .32f;
        string cloth = role == 0 ? Leaf : Cream;
        const string skin = "D29B68";
        Box(t, cloth, 0, 1.09f, 0, .45f, .69f, .29f);
        Box(t, skin, 0, 1.48f, 0, .14f, .16f, .15f);
        Box(t, skin, 0, 1.65f, 0, .295f, .34f, .28f);
        Box(t, Oak, 0, 1.82f, .01f, .32f, .105f, .32f);
        Box(t, Oak, 0, 1.68f, .125f, .31f, .23f, .08f);
        Transform arm = null;
        foreach (int side in new[] { -1, 1 })
        {
            Box(t, Pine, side * .075f, 1.68f, -.146f, .038f, .025f, .018f);
            Box(t, role == 0 ? Leaf : Pine, side * .118f, .45f, 0, .18f, .78f, .21f);
            Box(t, Oak, side * .118f, .075f, -.045f, .19f, .15f, .31f);
            var shoulder = Group("Shoulder", t, side * .29f, 1.34f, 0);
            shoulder.localRotation = Quaternion.Euler(7, 0, side * 6);
            Box(shoulder, cloth, 0, -.19f, 0, .145f, .47f, .21f);
            Box(shoulder, skin, 0, -.49f, -.04f, .115f, .23f, .14f);
            if (side == -1)
                arm = shoulder;
        }
        if (role == 0)
        {
            for (int i = -2; i <= 2; i++)
                Box(t, Cream, i * .082f, 1.09f, -.15f, .025f, .64f, .013f);
            Box(t, Rust, 0, 1.57f, -.15f, .078f, .017f, .01f);
        }
        else
        {
            Box(t, Pine, 0, 1.59f, -.151f, .29f, .115f, .04f);
            Box(t, Rust, .11f, 1.28f, -.16f, .09f, .03f, .026f);
            Box(t, Rust, .11f, 1.28f, -.16f, .03f, .09f, .026f);
            if (role == 1)
            {
                Box(t, Cream, 0, 1.89f, .02f, .38f, .12f, .32f);
                Box(t, Leaf, 0, .94f, 0, .47f, .086f, .31f);
            }
            else
            {
                Box(t, Pine, 0, 1.17f, -.16f, .07f, .48f, .035f);
                Box(t, Oak, 0, 1.685f, -.17f, .32f, .028f, .024f);
            }
        }
        var so = new SerializedObject(t.gameObject.AddComponent<WardGuide>());
        so.FindProperty("_ward").objectReferenceValue = _ward;
        so.FindProperty("_role").intValue = role;
        so.FindProperty("_arm").objectReferenceValue = arm;
        if (role == 0)
        {
            var clips = so.FindProperty("_voice");
            clips.arraySize = 8;
            for (int i = 0; i < 8; i++)
                clips.GetArrayElementAtIndex(i).objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Ward/Patient" + i + ".wav");
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
}
