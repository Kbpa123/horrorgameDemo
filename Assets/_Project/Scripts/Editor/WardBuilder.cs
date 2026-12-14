using UnityEditor;
using UnityEngine;
using TMPro;
using HorrorGame.HorrorModules;
using Action = HorrorGame.HorrorModules.WardStation.Action;

namespace HorrorGame.Editor
{
internal sealed partial class SunCourtBuilder
{
    // 序章使用项目内置的中文字体，避免依赖开发机的字体路径。
    public static TMP_FontAsset WardFont(TMP_FontAsset fallback)
    {
        const string path = "Assets/_Project/Fonts/Ward.asset";
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (font) return font;
        font = TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/Fonts/DroidSansFallbackFull.ttf"));
        font.name = "Ward";
        font.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset>{fallback};
        AssetDatabase.CreateAsset(font,path);
        AssetDatabase.AddObjectToAsset(font.material,font);
        AssetDatabase.AddObjectToAsset(font.atlasTexture,font);
        EditorUtility.SetDirty(font);
        AssetDatabase.SaveAssets();
        return font;
    }

    private TMP_FontAsset _font;
    private WardSequence _ward;
    private SerializedObject _data;
    private const string ExitKey = "Ward_Courtyard";

    // 病区和庭院连成一张地图，南墙只保留一个能步行通过的出口。
    public void BuildWard(Transform yard, Transform eye, TMP_FontAsset font)
    {
        _font = font;
        var hall = Group("Ward", yard, 0, 0, 0);
        _ward = hall.gameObject.AddComponent<WardSequence>();
        _data = new SerializedObject(_ward);
        _data.FindProperty("_eye").objectReferenceValue = eye;
        var wall = yard.Find("Courtyard_WallS");
        wall.gameObject.SetActive(false);
        foreach (int s in new[] { -1, 1 })
        {
            Solid(hall, Gold, s * 6.5f, 1.65f, -12, 11.4f, 3.3f, .21f);
            Box(hall, Oak, s * 6.5f, 3.35f, -12, 11.5f, .15f, .5f);
        }
        Door(hall, "庭院", true);
        Solid(hall, Pine, 0, 2.84f, -12, 1.62f, .85f, .2f);
        Label(hall, 0, 2.76f, -12.15f, "庭院", .19f);
        Solid(hall, "D6AD79", 0, -.11f, -27, 3.6f, .22f, 30);
        Solid(hall, Oak, 0, 3.32f, -27, 3.6f, .2f, 30);
        var lights = new GameObject[10];
        for (int j = 0; j < 10; j++)
        {
            float z = -40.5f + j * 3;
            Box(hall, Pine, 0, .006f, z, 1.45f, .012f, 2.96f);
            Box(hall, Pine, 0, 3.12f, z, 1.32f, .17f, .42f);
            lights[j] = Box(hall, Cream, 0, 3.01f, z, 1.18f, .08f, .33f);
            lights[j].SetActive(j % 3 == 0);
            foreach (int s in new[] { -1, 1 })
                Box(hall, "BA7244", s * .68f, .017f, z, .038f, .01f, 2.96f);
        }
        Refs("_powerLights", lights);
        string[] names = { "配电室", "药房", "音乐室", "诊室", "洗衣房", "档案室" };
        for (int i = 0; i < 6; i++)
        {
            int side = i % 2 == 0 ? -1 : 1;
            var room = Group(names[i], hall, 1.8f * side, 0, -37 + 10 * (i / 2), 90 * side);
            Shell(room, names[i], i);
            Furnish(room, i);
        }
        var bed = Group("Room 07", hall, 0, 0, -42, 180);
        Shell(bed, "07 病房", 6);
        Bedroom(bed);
        var figure = Group("Passing visitor", hall, 0, 0, -40);
        Box(figure, Pine, 0, 1.17f, 0, .36f, .94f, .49f);
        Box(figure, Pine, 0, 1.77f, 0, .28f, .36f, .28f);
        for (int i = -1; i <= 1; i += 2)
            Box(figure, Pine, 0, .4f, i * .13f, .19f, .8f, .15f, i * 11);
        figure.gameObject.SetActive(false);
        _data.FindProperty("_figure").objectReferenceValue = figure.gameObject;
        Story();
        BuildSigns(hall,eye);
        _data.ApplyModifiedPropertiesWithoutUndo();
    }

    GameObject Solid(Transform t, string paint, float x, float y, float z, float w, float h, float d)
    {
        var block = Box(t, paint, x, y, z, w, h, d, 0, true);
        block.layer = _layer;
        return block;
    }

    TMP_Text Label(Transform t, float x, float y, float z, string title, float height)
    {
        var node = Group(title, t, x, y, z);
        var text = node.gameObject.AddComponent<TextMeshPro>();
        text.font = _font;
        text.fontSize = height * 10;
        text.alignment = TextAlignmentOptions.Center;
        text.rectTransform.sizeDelta = new Vector2(2, .42f);
        text.text = title;
        text.color = new Color(1, .9f, .64f);
        return text;
    }

    void Door(Transform room, string title, bool exit = false)
    {
        var pivot = Group("Hinge", room, -.79f, 0, exit ? -12 : 0);
        var door = Solid(pivot, exit ? Oak : Pine, .79f, 1.2f, 0, 1.57f, 2.4f, .14f);
        door.name = title + " Door";
        foreach (int s in new[] { -1, 1 })
        {
            Box(pivot, Gold, 1.39f, 1.08f, s * .14f, .21f, .07f, .14f);
            Box(pivot, Oak, .79f, 1.78f, s * .08f, .95f, .52f, .06f);
            Box(pivot, exit ? Gold : "647840", .79f, 1.78f, s * .12f, .84f, .4f, .04f);
        }
        if (!exit)
        {
            var d = new SerializedObject(door.AddComponent<SimpleHingedDoor>());
            d.FindProperty("_doorPivot").objectReferenceValue = pivot;
            d.FindProperty("_openPromptText").stringValue = "[E] 进入" + title;
            d.FindProperty("_closePromptText").stringValue = "[E] 关门";
            d.ApplyModifiedPropertiesWithoutUndo();
        }
        else
        {
            var d = new SerializedObject(door.AddComponent<LockedDoorOrGate>());
            d.FindProperty("_doorPivot").objectReferenceValue = pivot;
            d.FindProperty("_requiredItemId").stringValue = ExitKey;
            d.FindProperty("_lockedPromptText").stringValue = "[E] 庭院门 · 已锁";
            d.FindProperty("_unlockWithItemPromptText").stringValue = "[E] 用黄铜钥匙开门";
            d.FindProperty("_missingItemMonologue").stringValue = "钥匙由药房保管。按住 J 看看我记下了什么。";
            d.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    void Shell(Transform room, string name, int index)
    {
        Solid(room, "DCB986", 0, -.1f, 3, 8, .2f, 6);
        Solid(room, "D29B68", 0, 3.32f, 3, 8, .2f, 6);
        Solid(room, Cream, 0, 1.6f, 6, 8, 3.2f, .18f);
        Solid(room, Pine, 0, 2.84f, 0, 1.64f, .86f, .18f);
        Label(room, 0, 2.68f, -.13f, name, .19f);
        foreach (int s in new[] { -1, 1 })
        {
            Solid(room, Cream, s * 3.91f, 1.61f, 3, .18f, 3.22f, 6);
            Solid(room, Cream, s * 2.9f, 1.61f, 0, 4.2f, 3.22f, .18f);
            Box(room, Pine, s * 2.9f, .52f, -.1f, 4.2f, 1.04f, .05f);
            Box(room, Oak, s * 2.9f, 1.07f, -.15f, 4.2f, .08f, .11f);
            Box(room, Oak, s * .82f, 1.2f, -.13f, .1f, 2.4f, .16f);
            Box(room, Leaf, s * 3.8f, .58f, 3, .08f, 1.16f, 5.9f);
            Box(room, Oak, s * 3.76f, 1.18f, 3, .12f, .07f, 5.9f);
            Box(room, Oak, s * 1.7f, 3.15f, 3, .65f, .12f, 1.48f);
            Box(room, Cream, s * 1.7f, 3.06f, 3, .5f, .07f, 1.36f);
        }
        if (index == 6)
            Door(room, "走廊");
        else
        {
            Label(room, 1.56f, 1.55f, -.17f, "0" + (index + 1), .27f);
            Box(room, Pine, 1.56f, 1.55f, -.12f, .68f, .44f, .06f);
        }
    }

    void Bedroom(Transform bed)
    {
        // 床头朝南，玩家站位在床侧，起身时镜头从枕头移动到站位。
        Solid(bed, Oak, 1.05f, .31f, 4.04f, 1.4f, .62f, 2.65f);
        Box(bed, Cream, 1.05f, .68f, 4.04f, 1.38f, .17f, 2.62f);
        Box(bed, Leaf, 1.05f, .82f, 3.68f, 1.41f, .17f, 1.84f);
        Box(bed, Cream, 1.05f, .85f, 5, 1, .19f, .44f);
        Box(bed, Pine, 1.05f, .56f, 5.39f, 1.52f, 1.12f, .12f);
        _data.FindProperty("_pillow").objectReferenceValue = Group("Pillow", bed, 1.05f, 1.04f, 5);
        var table = Group("Music box", bed, -1.55f, 0, 3.7f, 90);
        Solid(table, Oak, 0, .48f, 0, 1.3f, .96f, .76f);
        Box(table, Rust, 0, 1.16f, 0, .7f, .4f, .51f);
        for (int i = -1; i <= 1; i++)
            Box(table, Gold, i * .16f, 1.18f, -.27f, .06f, .21f, .06f, 22);
        Station(table, Action.MusicBox, 0, 0, 1.2f, -.3f, "转动床边八音盒");
        var note = Group("Chart", bed, 1.62f, 1.5f, .15f, 180);
        Box(note, Rust, 0, 0, 0, .7f, .95f, .09f);
        Box(note, Cream, 0, 0, -.055f, .58f, .8f, .025f);
        for(int i=0;i<5;i++) Box(note, Oak, 0, .2f-.1f*i, -.08f,.42f,.027f,.012f);
        Label(bed,0,2.7f,.15f,"07",.28f).transform.localRotation=Quaternion.Euler(0,180,0);
        Station(note, Action.Notice, 0, 0, 0, -.08f, "读床尾交班单",
                "07 床，禁止独自外出。洗衣房的备用保险丝还没有送回配电室。");
    }

    void Furnish(Transform room, int i)
    {
        var desk = Group("Desk", room, 0, 0, 5.28f);
        Solid(desk, Oak, 0, .48f, 0, 3.8f, .96f, 1);
        Box(desk, Pine, 0, 1.6f, .29f, 3.8f, 1.4f, .18f);
        // 侧墙设置不同功能的家具，保留通向控制台的走道。
        for (int j = 0; j < 3; j++)
        {
            float z = 1.55f + j * 1.4f;
            Solid(room, i == 4 ? Cream : Oak, -3.12f, .68f, z, 1.02f, 1.36f, 1.29f);
            if (i == 4)
            {
                Box(room, Pine, -2.56f, .72f, z, .09f, .75f, .75f, 45);
                Box(room, Leaf, -2.5f, .72f, z, .08f, .56f, .56f);
            }
            else
                for (int k = -2; k <= 2; k++)
                {
                    float h = .34f + .08f * ((j + k + 3) % 3);
                    Box(room,
                        i == 1       ? Cream
                        : k % 2 == 0 ? Rust
                                     : Leaf,
                        -3.13f, 1.36f + h / 2, z + k * .21f, .3f, h, .17f);
                    if (i == 1)
                        Box(room, Pine, -3.13f, 1.4f + h, z + k * .21f, .18f, .08f, .14f);
                }
        }
        if (i == 3)
        {
            Solid(room, Pine, 2.65f, .44f, 3, 1.17f, .88f, 2.6f);
            Box(room, Cream, 2.65f, .97f, 3, 1.17f, .18f, 2.58f);
            Box(room, Oak, 3.43f, 1.25f, 3, .065f, 2.5f, .065f);
            Box(room, Cream, 3.28f, 2, 3, .24f, .46f, .1f);
        }
        if (i >= 1 && i <= 3)
        {
            var paper = Group("Reader", room, 2.7f, 0, 4.91f, -32);
            Solid(paper, Rust, 0, 1, 0, 1, 2, .45f);
            Box(paper, Cream, 0, 1.47f, -.26f, .68f, .78f, .08f);
            for (int n = 0; n < 4; n++)
                Box(paper, Oak, 0, 1.72f - .14f * n, -.32f, .44f, .03f, .03f);
            Station(paper, Action.Record, i - 1, 0, 1.46f, -.35f, "抄下查房卡");
        }
        if (i == 0)
            Panel(desk, Action.Circuit, new[] { "4", "6", "9", "12" }, "配电总表");
        if (i == 1)
            Safe(desk);
        if (i == 2)
            Panel(desk, Action.Piano, new[] { "低", "中", "高" }, "把床边的歌弹完");
        if (i == 3)
        {
            Label(desk, 0, 1.98f, .15f, "07 床", .22f);
            Box(desk, Cream, 0, 1.49f, .1f, .62f, .56f, .08f);
            Station(desk, Action.Notice, 1, 0, 1.49f, -.04f, "阅读病历",
                    "他说门外有风车。病区的窗户已经封了七年，他是怎么看见的？");
        }
        if (i == 4)
        {
            Label(desk, 0, 1.93f, .15f, "备用件", .2f);
            var fuse = Station(desk, Action.Fuse, 0, 0, 1.35f, 0, "取下备用保险丝",
                               "带回 01 配电室。把亮起的回路加到总表的额定值。");
            Box(fuse, Cream, 0, 0, 0, .54f, .16f, .17f);
            foreach (int side in new[] { -1, 1 })
                Box(fuse, Gold, side * .24f, 0, 0, .13f, .21f, .23f);
        }
        if (i == 5)
            Panel(desk, Action.File, new[] { "药房", "音乐", "诊室" }, "按查房时间从早到晚归档");
    }
    Transform Station(Transform p, Action kind, int i, float x, float y, float z, string prompt, string message = "")
    {
        var t = Group(kind.ToString() + i, p, x, y, z);
        Target(t, new Vector3(.49f, .56f, .28f));
        var so = new SerializedObject(t.gameObject.AddComponent<WardStation>());
        so.FindProperty("_ward").objectReferenceValue = _ward;
        so.FindProperty("_action").enumValueIndex = (int)kind;
        so.FindProperty("_index").intValue = i;
        so.FindProperty("_prompt").stringValue = "[E] " + prompt;
        so.FindProperty("_message").stringValue = message;
        so.ApplyModifiedPropertiesWithoutUndo();
        return t;
    }

    void Panel(Transform desk, Action kind, string[] names, string title)
    {
        bool music = kind == Action.Piano;
        var lamps = new GameObject[music ? 6 : names.Length];
        for (int j = 0; j < lamps.Length; j++)
        {
            lamps[j] =
                Box(desk, Gold, (j - (lamps.Length - 1) * .5f) * (music ? .33f : .67f), 1.78f, .12f, .14f, .12f, .1f);
            lamps[j].SetActive(false);
        }
        Refs(music ? "_pianoLights" : kind == Action.File ? "_files" : "_breakers", lamps);
        if (kind == Action.Circuit)
            _data.FindProperty("_meter").objectReferenceValue = Label(desk, 0, 2.06f, .13f, "0 / 19", .19f);
        else
            Label(desk, 0, 2.06f, .13f, title, .16f);
        for (int j = 0; j < names.Length; j++)
        {
            float x = (j - (names.Length - 1) * .5f) * .67f;
            Box(desk, music ? Cream : Rust, x, 1.37f, 0, .53f, .52f, .34f);
            Label(desk, x, 1.38f, -.19f, names[j], .15f).color = music ? Color.black : Color.white;
            Station(desk, kind, j, x, 1.36f, -.21f,
                    (music                 ? "弹奏 "
                     : kind == Action.File ? "归档 "
                                           : "切换回路 ") +
                        names[j]);
        }
    }

    void Safe(Transform desk)
    {
        Label(desk, 0, 2.03f, .12f, "庭院钥匙", .2f);
        var digits = new TMP_Text[3];
        for (int i = 0; i < 3; i++)
        {
            float x = -1.3f + i * .58f;
            Box(desk, Oak, x, 1.43f, 0, .51f, .59f, .32f);
            digits[i] = Label(desk, x, 1.43f, -.18f, "0", .26f);
            Station(desk, Action.Dial, i, x, 1.43f, -.21f, "拨动第 " + (i + 1) + " 位");
        }
        Refs("_numbers", digits);
        Box(desk, Rust, .47f, 1.43f, 0, .49f, .49f, .34f);
        Station(desk, Action.Confirm, 0, .47f, 1.43f, -.21f, "确认密码");
        Box(desk, Oak, 1.32f, 1.43f, .14f, .75f, .95f, .09f);
        var key = Key(desk, true);
        key.name = ExitKey;
        var so = new SerializedObject(key.GetComponent<CollectibleKeyItem>());
        so.FindProperty("_itemId").stringValue = ExitKey;
        so.FindProperty("_itemDisplayName").stringValue = "庭院黄铜钥匙";
        so.FindProperty("_promptText").stringValue = "[E] 取出庭院钥匙";
        so.FindProperty("_pickupMonologue").stringValue = "走廊尽头有一线阳光。";
        so.ApplyModifiedPropertiesWithoutUndo();
        _data.FindProperty("_key").objectReferenceValue = key;
    }

    void Refs(string field, UnityEngine.Object[] values)
    {
        var items = _data.FindProperty(field);
        items.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            items.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }
    void Numbers(string field, params int[] values)
    {
        var items = _data.FindProperty(field);
        items.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            items.GetArrayElementAtIndex(i).intValue = values[i];
    }
    void Texts(string field, params string[] values)
    {
        var items = _data.FindProperty(field);
        items.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            items.GetArrayElementAtIndex(i).stringValue = values[i];
    }
    void Story()
    {
        Numbers("_loads", 4, 6, 9, 12);
        _data.FindProperty("_target").intValue = 19;
        Numbers("_chronology", 1, 2, 0);
        Numbers("_tune", 0, 2, 1, 1, 0, 2);
        Numbers("_code", 7, 3, 6);
        Texts("_cards", "02 药房    09:40    编号 3    晴", "03 音乐室    07:20    编号 6    雨",
              "04 诊室    08:15    编号 7    雾");
        Texts("_tasks", "找备用保险丝。床尾的交班单上应该有记录。", "01 配电室    调整开关，让总表达到 19。",
              "去药房、音乐室和诊室，抄下红柜上的三张查房卡。", "06 档案室    从最早的查房记录开始归档。",
              "07 病房    档案里夹着一把小发条，正好能拧动床边的八音盒。", "03 音乐室    在琴键上重现床边的旋律。",
              "02 药房    琴盖内侧刻着「雾散，天晴，又下起雨」。按天气顺序拨入卡片编号。",
              "拿走药房柜里的黄铜钥匙，打开走廊尽头的庭院门。");
        Texts("_messages", "这里是……七号床？床尾好像挂着一张纸。按住 J 查看手记。",
              "灯亮了。药房、音乐室和诊室的查房卡现在能读了。", "顺序不对。得按时间重新归档。",
              "档案里有把八音盒发条……我床边那只？", "", "最后一个音散了。从第一拍重新弹吧。",
              "琴盖内侧刻着「雾散，天晴，又下起雨」。药房密码跟查房卡上的编号有关。",
              "锁没开。按住 J 再看看三张卡的天气。", "八音盒    低 · 高 · 中 · 中 · 低 · 高", "钥匙落在右边的暗格里。",
              "", "阳光……左边的花房里，好像有铃声。", "07 床    /    随身手记");
    }
}
}
