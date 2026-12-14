using UnityEngine;
using UnityEditor;
using HorrorGame.HorrorModules;

namespace HorrorGame.Editor
{
internal sealed partial class SunCourtBuilder
{
    const string OfficeKey = "Court_Office", MillKey = "Court_Mill";
    int _layer;

    // 房间局部正 Z 朝里，门口对准花圃之间的空隙。
    public void BuildRooms(Transform yard, int layer, GameObject trigger)
    {
        _layer = layer;
        BuildRoom(Group("Conservatory", yard, -6.6f, 0, -3, -90), true);
        BuildRoom(Group("Nurses Station", yard, 6.6f, 0, 3, 90), false);
        trigger.SetActive(false);
        trigger.GetComponent<BoxCollider>().size = new Vector3(5.4f, 2.4f, 5.4f);
        var door = Group("Mill lock", yard, 0, 1.1f, 7.48f);
        Target(door, new Vector3(1.42f, 2.2f, .12f));
        Lock(door, null, trigger);
    }

    void Target(Transform t, Vector3 size)
    {
        t.gameObject.layer = _layer;
        var hit = t.gameObject.AddComponent<BoxCollider>();
        hit.size = size;
        hit.isTrigger = true;
    }

    void Lock(Transform t, Transform pivot, GameObject trigger)
    {
        bool office = pivot != null;
        var so = new SerializedObject(t.gameObject.AddComponent<LockedDoorOrGate>());
        so.FindProperty("_requiredItemId").stringValue = office ? OfficeKey : MillKey;
        so.FindProperty("_lockedPromptText").stringValue = office ? "[E] 值班室 · 已锁" : "[E] 风车门 · 已锁";
        so.FindProperty("_unlockWithItemPromptText").stringValue = office ? "[E] 打开值班室" : "[E] 转动风车钥匙";
        so.FindProperty("_missingItemMonologue").stringValue =
            office ? "门上写着，备用钥匙寄存在花房。" : "钥匙孔下挂着一块红十字牌。去值班室看看。";
        so.FindProperty("_unlockedMonologue").stringValue =
            office ? "呼叫灯还亮着。值班的人去哪了？" : "里面有人在拧门把手。";
        so.FindProperty("_doorPivot").objectReferenceValue = pivot;
        if (trigger)
        {
            var list = so.FindProperty("_objectsToEnableOnUnlock");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).objectReferenceValue = trigger;
            so.FindProperty("_monologueDuration").floatValue = .6f;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    void BuildRoom(Transform room, bool flowers)
    {
        string trim = flowers ? Pine : Rust;
        Box(room, "D6AD79", 0, .01f, 2.38f, 5.6f, .02f, 4.8f);
        Box(room, Cream, 0, 1.55f, 4.8f, 5.6f, 3.1f, .14f, 0, true).layer = _layer;
        Box(room, trim, 0, 3.1f, 2.35f, 6, .22f, 5.45f, 0, true);
        Box(room, Oak, 0, 2.74f, 0, 5.6f, .55f, .2f, 0, true);
        for (int i = 0; i < 7; i++)
            Box(room, "EDCA93", 0, .015f, -.4f - i * .72f, 1.48f, .03f, .66f);
        foreach (int s in new[] { -1, 1 })
        {
            Box(room, Cream, s * 2.73f, 1.55f, 2.4f, .16f, 3.1f, 4.8f, 0, true).layer = _layer;
            Box(room, trim, s * 1.8f, 1.25f, 0, 2, 2.5f, .16f, 0, true).layer = _layer;
            Box(room, Oak, s * .83f, 1.26f, -.1f, .13f, 2.52f, .18f);
            Box(room, Cream, s * 1.78f, 1.59f, -.1f, 1.38f, 1.44f, .1f);
            for (int j = -1; j <= 1; j += 2)
                Box(room, "647840", s * 1.78f + j * .32f, 1.59f, -.17f, .58f, 1.3f, .07f);
            Box(room, Oak, s * 1.78f, .82f, -.2f, 1.57f, .09f, .34f);
            // 两侧架子分别陈列盆栽和药瓶。
            Box(room, Oak, s * 2.3f, .45f, 2.6f, .63f, .9f, 3.3f, 0, true);
            for (int j = 0; j < 5; j++)
            {
                float z = 1.35f + j * .61f;
                Box(room, flowers ? Rust : Cream, s * 2.3f, 1.06f, z, .3f, .32f, .3f);
                Box(room, flowers ? Leaf : Pine, s * 2.3f, 1.25f, z, .24f, flowers ? .38f : .08f, .24f);
                if (flowers)
                    Box(room, j % 2 == 0 ? Gold : Cream, s * 2.3f, 1.5f, z, .26f, .24f, .26f, 45);
            }
        }
        Box(room, Cream, 0, 2.75f, -.15f, .53f, .51f, .1f);
        Box(room, trim, 0, 2.75f, -.23f, .39f, .12f, .08f);
        Box(room, trim, 0, 2.75f, -.23f, .12f, .39f, .08f);
        if (flowers)
            Box(room, Gold, 0, 2.75f, -.29f, .22f, .22f, .09f, 45);
        else
        {
            var hinge = Group("Office hinge", room, -.79f, 0, 0);
            var door = Box(hinge, Pine, .79f, 1.23f, 0, 1.57f, 2.44f, .12f, 0, true);
            door.layer = _layer;
            Box(hinge, Gold, 1.38f, 1.1f, -.12f, .13f, .13f, .16f);
            Box(hinge, Cream, .79f, 1.8f, -.08f, .92f, .48f, .05f);
            Lock(door.transform, hinge, null);
        }
        BuildPanel(room, flowers);
    }

    void BuildPanel(Transform room, bool flowers)
    {
        var desk = Group("Control desk", room, 0, 0, 4);
        Box(desk, Oak, 0, .44f, 0, 3.45f, .88f, 1, 0, true);
        Box(desk, Pine, 0, 1.55f, .31f, 3.45f, 1.43f, .18f, 0, true);
        var panel = desk.gameObject.AddComponent<CourtPuzzle>();
        var so = new SerializedObject(panel);
        var lamps = so.FindProperty("_lamps");
        lamps.arraySize = 3;
        var order = so.FindProperty("_order");
        order.arraySize = flowers ? 3 : 0;
        string[] names = { "白", "红", "黄" };
        string[] colors = { Cream, Rust, Gold };
        for (int i = 0; i < 3; i++)
        {
            float x = (i - 1) * .61f;
            if (flowers)
                order.GetArrayElementAtIndex(i).intValue = (i + 2) % 3;
            Box(desk, Oak, x, 1.93f, .15f, .32f, .32f, .15f);
            var lamp = Box(desk, Gold, x, 1.93f, .05f, .23f, .23f, .09f, 45);
            lamp.SetActive(!flowers && i == 1);
            lamps.GetArrayElementAtIndex(i).objectReferenceValue = lamp;
            var button = Group("Button " + i, desk, x, 1.44f, .03f);
            Box(button, flowers ? colors[i] : Cream, 0, 0, 0, .32f, .34f, .28f);
            if (flowers)
                Box(button, colors[i], 0, -.15f, 0, .44f, .07f, .35f);
            Bind(button, panel, i, flowers ? "[E] 敲响" + names[i] + "铃" : "[E] 切换 " + (i + 1) + " 号灯");
        }
        var note = Group("Instructions", desk, -1.31f, 1.52f, .12f);
        Box(note, Cream, 0, 0, 0, .59f, .8f, .07f);
        for (int i = 0; i < 4; i++)
            Box(note, i == 0 ? Rust : Oak, 0, .24f - i * .14f, -.05f, .4f, .04f, .02f);
        Bind(note, panel, -1, flowers ? "[E] 读园丁的歌谣" : "[E] 读交班记录",
             flowers ? "先敲向日葵的黄，再敲百合的白，最后敲玫瑰的红。"
                     : "每个开关也会翻转左右相邻的灯。三间病房全亮，钥匙盒才会开。");
        Box(desk, Rust, 1.31f, 1.43f, .12f, .61f, .91f, .13f);
        Box(desk, Oak, 1.31f, 1.43f, .04f, .52f, .8f, .07f);
        so.FindProperty("_reward").objectReferenceValue = Key(desk, flowers);
        so.FindProperty("_retry").stringValue = "铃声断了。从头再来，看看左边的纸条。";
        so.FindProperty("_success").stringValue = "咔哒。右边的钥匙露出来了。";
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    void Bind(Transform t, CourtPuzzle panel, int index, string prompt, string note = "")
    {
        Target(t, new Vector3(.51f, index < 0 ? .81f : .54f, .4f));
        var so = new SerializedObject(t.gameObject.AddComponent<CourtSwitch>());
        so.FindProperty("_panel").objectReferenceValue = panel;
        so.FindProperty("_index").intValue = index;
        so.FindProperty("_prompt").stringValue = prompt;
        so.FindProperty("_note").stringValue = note;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    GameObject Key(Transform desk, bool office)
    {
        var key = Group(office ? OfficeKey : MillKey, desk, 1.31f, 1.43f, -.08f);
        Target(key, new Vector3(.56f, .84f, .36f));
        Box(key, Gold, 0, .18f, 0, .25f, .25f, .08f, 45);
        Box(key, Oak, 0, .18f, -.05f, .12f, .12f, .04f, 45);
        Box(key, Gold, 0, -.11f, 0, .07f, .4f, .08f);
        Box(key, Gold, .08f, -.25f, 0, .16f, .08f, .08f);
        var so = new SerializedObject(key.gameObject.AddComponent<CollectibleKeyItem>());
        string label = office ? "值班室钥匙" : "风车钥匙";
        so.FindProperty("_itemId").stringValue = key.name;
        so.FindProperty("_itemDisplayName").stringValue = label;
        so.FindProperty("_promptText").stringValue = "[E] 拿取" + label;
        so.FindProperty("_pickupMonologue").stringValue =
            office ? "对面有红十字的房间，应该就是值班室。" : "钥匙上刻着一架小风车。";
        so.ApplyModifiedPropertiesWithoutUndo();
        key.gameObject.SetActive(false);
        return key.gameObject;
    }
}
}
