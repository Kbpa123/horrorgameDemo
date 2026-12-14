using UnityEngine;
using UnityEditor;
using HorrorGame.HorrorModules;
using HorrorGame.Player;
namespace HorrorGame.Editor
{
internal sealed partial class SunCourtBuilder
{
    VillageDay _day;
    readonly Transform[] _targets = new Transform[13];
    readonly string[] _colors = { Gold, Pine, Rust, Cream };
    // 门前广场、木屋和村民的编队共用一张场景。
    public void Village(Transform root, Transform blades, FirstPersonController player, int layer)
    {
        _layer = layer;
        var cam = player.GetComponentInChildren<Camera>(true);
        SetupLight(root, cam);
        cam.backgroundColor = new Color(.96f, .48f, .34f);
        BuildMill(root, blades);
        _day = root.gameObject.AddComponent<VillageDay>();
        _data = new SerializedObject(_day);
        void Ref(string n, Object o) => _data.FindProperty(n).objectReferenceValue = o;
        Ref("_camera", cam);
        Ref("_player", player);
        Ref("_blades", blades);
        _atlas = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Textures/WardSigns.png");
        Ref("_icons", _atlas);
        Ref("_road", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Textures/Village/Road.png"));
        string[] names = { "Talk0",   "Talk1",  "Talk2",  "Talk3",  "Talk4",  "Round",
                           "Outside", "Chime0", "Chime1", "Chime2", "Chime3", "Splash" };
        var clips = System.Array.ConvertAll(
            names, n => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Village/" + n + ".wav"));
        Refs("_sounds", clips);
        BuildFilmCaptions();
        root.Find("Courtyard_StonePath").gameObject.SetActive(false);
        Box(root, Leaf, 0, .005f, 0, 24, .01f, 24);
        for (int i = -5; i <= 5; i++)
            for (int j = -4; j < 6; j++)
                if (Mathf.Abs(i) < 2 || Mathf.Abs(j) < 2 || i * i + j * j < 16)
                    Box(root, (i + j) % 2 == 0 ? "D6AD79" : "DCB986", 1.2f * i, .015f, 1.2f * j, 1.19f, .02f, 1.19f);
        for (int i = 0; i < 4; i++)
        {
            var edge = Group("Hills", root, 0, 0, 0, i * 90);
            var wall = root.Find("Courtyard_Wall" + "NESW"[i]);
            wall.GetComponent<Renderer>().enabled = false;
            for (int j = -4; j <= 4; j++)
            {
                float x = j * 2.65f;
                Box(edge, Oak, x, .63f, 11.65f, .16f, 1.26f, .16f);
                Box(edge, Oak, x, .79f, 11.66f, 2.7f, .15f, .11f);
                Box(edge, "869548", x, .2f, 22, 11, 10, 7, 45);
                Box(edge, Oak, x, 1, 13, .42f, 2, .44f);
                Box(edge, j % 2 == 0 ? Leaf : Pine, x, 2.9f, 13, 2, 3 + j % 3 * .38f, 2, 8);
            }
        }
        foreach (var pos in new[] { new Vector3(-9, 0, 1), new Vector3(-6, 0, 9), new Vector3(7, 0, 9),
                                    new Vector3(-8, 0, -8), new Vector3(8, 0, -8) })
        {
            var h = Group("Cottage", root, pos.x, 0, pos.z, pos.z < 0 ? 180 : pos.x == -9 ? -90 : 0);
            Solid(h, "EDCA93", 0, 1.52f, 0, 5, 3, 4);
            Roof(h, 5, 4);
            Box(h, Oak, 0, 1, -2.03f, 1.1f, 2, .14f);
            foreach (int s in new[] { -1, 1 })
            {
                Box(h, Pine, s * 1.45f, 1.6f, -2.09f, 1, 1, .14f);
                Box(h, Gold, s * 1.45f, 1.6f, -2.18f, .82f, .8f, .04f);
                Box(h, Oak, s * 1.45f, 1.6f, -2.22f, .07f, .85f, .04f);
                Solid(h, Rust, s * 1.55f, .26f, -2.3f, 1.3f, .52f, .51f);
                for (int k = -2; k <= 2; k++)
                    Box(h, k % 2 == 0 ? Cream : Gold, s * 1.55f + k * .22f, .71f, -2.3f, .21f, .37f, .2f, k * 9);
            }
        }
        Home(root);
        Workshop(root);
        var people = new Transform[6];
        var marks = new Transform[7];
        var stage = Group("Harvest", root, 0, 0, 3.6f);
        float[] xs = { -1.6f, -4, 3.65f, -4.6f, 4.8f, 2.8f }, zs = { -3.2f, .1f, -1.4f, 4, 4.6f, 5.7f };
        for (int i = 0; i < 6; i++)
        {
            people[i] = Person(root, i, xs[i], zs[i]);
            marks[i] = Group("Step", stage, (i % 3 - 1) * 1.72f + (i / 3) * .48f, 0, i / 3 * 1.55f - .65f);
        }
        marks[6] = Group("Watch", stage, 0, 0, -5.1f);
        Refs("_crowd", people);
        Refs("_marks", marks);
        Refs("_items", _targets);
        _data.ApplyModifiedPropertiesWithoutUndo();
    }
    // 独立字幕层，避免启用原有的线索面板和其他文字界面。
    void BuildFilmCaptions()
    {
        var canvas = new GameObject("Film Captions", typeof(RectTransform), typeof(Canvas));
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvas.AddComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .65f;
        var label = new GameObject("Dialogue", typeof(RectTransform)).AddComponent<TMPro.TextMeshProUGUI>();
        label.transform.SetParent(canvas.transform, false);
        label.rectTransform.anchorMin = new Vector2(.06f, .055f);
        label.rectTransform.anchorMax = new Vector2(.94f, .18f);
        label.rectTransform.sizeDelta = Vector2.zero;
        label.rectTransform.anchoredPosition = Vector2.zero;
        label.font = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/_Project/Fonts/Ward.asset");
        label.fontSize = 46;
        label.alignment = TMPro.TextAlignmentOptions.Center;
        label.color = Color.white;
        label.raycastTarget = false;
        label.text = string.Empty;
        _data.FindProperty("_caption").objectReferenceValue = label;
        _data.FindProperty("_dialogue").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Project/ScriptableObjects/VillageDay.json");
    }

    void Roof(Transform t, float w, float d)
    {
        foreach (int s in new[] { -1, 1 })
            Box(t, Rust, s * w * .25f, 3.48f, 0, w * .61f, .22f, d + .58f, -s * 21);
        Box(t, Oak, 0, 3, 0, w + .3f, .22f, d + .3f);
        for (int i = 0; i < 4; i++)
            Box(t, "BA7244", 0, 3.14f + i * .24f, 0, w * (.88f - .21f * i), .25f, d);
        Box(t, Oak, 1.45f, 3.87f, .91f, .54f, 1.48f, .54f);
    }
    void Link(Transform t, int id, Vector3 scale)
    {
        _targets[id] = t;
        if (!t.GetComponent<Collider>())
            Target(t, scale);
        t.gameObject.layer = _layer;
        var so = new SerializedObject(t.gameObject.AddComponent<VillageItem>());
        so.FindProperty("_day").objectReferenceValue = _day;
        so.FindProperty("_id").intValue = id;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
    void Home(Transform r)
    {
        var h = Group("Home", r, 0, 0, -9);
        Roof(h, 7, 6);
        Box(h, "BA7244", 0, .025f, 0, 7, .02f, 6);
        Solid(h, Cream, 0, 1.5f, -2.82f, 7, 3, .16f);
        foreach (int s in new[] { -1, 1 })
        {
            Solid(h, "EDCA93", s * 3.4f, 1.5f, 0, .2f, 3, 6);
            Box(h, Oak, s * 3.27f, .57f, 0, .1f, 1.1f, 6);
            Box(h, Oak, s * 2.2f, 2.83f, 0, .24f, .26f, 6);
        }
        Solid(h, Cream, 2.15f, 1.5f, 3, 2.7f, 3, .15f);
        Solid(h, Cream, 0, 2.7f, 3, 1.6f, .6f, .15f);
        Solid(h, Cream, -2.15f, .43f, 3, 2.7f, .86f, .15f);
        Solid(h, Cream, -2.15f, 2.68f, 3, 2.7f, .64f, .15f);
        var pane = Solid(h, Oak, -2.15f, 1.61f, 3, 2.7f, 1.5f, .06f);
        pane.GetComponent<Renderer>().enabled = false;
        foreach (float x in new[] { -3.32f, -2.15f, -.9f })
            Box(h, Oak, x, 1.59f, 3, .09f, 1.6f, .18f);
        var hinge = Group("Latch", h, -.8f, 0, 3);
        _data.FindProperty("_pivot").objectReferenceValue = hinge;
        var door = Solid(hinge, Pine, .8f, 1.21f, 0, 1.58f, 2.41f, .14f);
        Link(door.transform, 2, Vector3.one);
        Box(hinge, Gold, 1.38f, 1.06f, -.13f, .17f, .14f, .13f);
        var fire = Group("Procession", h, -2.14f, 1.58f, 3.45f);
        Box(fire, Oak, 0, -.7f, 0, .09f, 1.4f, .1f);
        Box(fire, Rust, 0, 0, 0, .25f, .55f, .24f, 15);
        Box(fire, Gold, 0, .1f, -.14f, .13f, .37f, .1f, -9);
        fire.gameObject.SetActive(false);
        _data.FindProperty("_torch").objectReferenceValue = fire;
        var bed = Solid(h, Oak, -1.86f, .34f, -1.27f, 1.62f, .66f, 2.51f);
        Box(h, Cream, -1.86f, .75f, -1.27f, 1.58f, .16f, 2.5f);
        Box(h, Rust, -1.86f, .84f, -.95f, 1.6f, .12f, 1.82f);
        Box(h, Cream, -1.86f, .91f, -2.14f, 1, .2f, .49f);
        Link(Group("Sleep", h, -1.86f, .86f, -1.3f), 12, new Vector3(1.6f, .35f, 2.42f));
        _data.FindProperty("_pillow").objectReferenceValue = Group("Pillow", h, -1.86f, 1.13f, -2.14f);
        Solid(h, Oak, 2.79f, .45f, -.5f, .91f, .9f, 3.4f);
        var boat = Group("Carved boat", h, 2.63f, 1.28f, -1.44f);
        Link(boat, 0, new Vector3(.65f, .8f, .94f));
        Box(boat, Rust, 0, -.21f, 0, .32f, .18f, .85f);
        Box(boat, Oak, 0, .14f, 0, .05f, .7f, .05f);
        for (int i = 0; i < 5; i++)
            Box(boat, Cream, 0, .08f + i * .08f, .15f - i * .025f, .04f, .08f, .3f - i * .05f);
        var toy = Group("Paper mill", h, 2.61f, 1.39f, .47f);
        Link(toy, 1, new Vector3(.65f, .94f, .87f));
        Box(toy, Gold, 0, -.12f, 0, .39f, .71f, .46f);
        foreach (int s in new[] { -1, 1 })
            Box(toy, Rust, -.24f, .12f, 0, .08f, .82f, .08f).transform.localRotation = Quaternion.Euler(s * 45, 0, 0);
        var bowl = Group("Wash", h, 2.35f, 1, 2.23f);
        Solid(h, Oak, 2.35f, .46f, 2.23f, 1.32f, .92f, 1);
        Box(bowl, Cream, 0, 0, 0, .88f, .26f, .82f);
        Box(bowl, Pine, 0, .14f, 0, .71f, .04f, .67f);
        Link(bowl, 11, new Vector3(1, .44f, .88f));
    }
    void Workshop(Transform r)
    {
        var t = Group("Chime house", r, 8.9f, 0, 0, 90);
        Roof(t, 6, 5);
        Solid(t, Oak, 0, 1.5f, 2.5f, 6, 3, .17f);
        foreach (int s in new[] { -1, 1 })
        {
            Solid(t, "EDCA93", s * 2.95f, 1.5f, 0, .15f, 3, 5);
            Solid(t, "EDCA93", s * 1.95f, 1.5f, -2.5f, 2.1f, 3, .17f);
            Sign(t, 38, s * 1.5f, 1.75f, -2.62f, .58f);
        }
        Solid(t, Pine, 0, 2.7f, -2.5f, 1.8f, .6f, .18f);
        Solid(t, "BA7244", 0, .44f, 1.76f, 4.7f, .88f, 1);
        int[] pattern = { 2, 0, 3, 1, 2 };
        Numbers("_pattern", pattern);
        var lamps = new Transform[5];
        for (int j = 0; j < 5; j++)
        {
            float x = (j - 2) * .51f;
            Box(t, _colors[pattern[j]], x, 2.14f, 1.83f, .34f, .34f, .14f, 45);
            for(int k=0;k<=pattern[j];k++) Box(t,pattern[j]==1?Cream:Oak,x+(k-pattern[j]*.5f)*.071f,2.14f,1.745f,.05f,.063f,.022f);
            lamps[j] = Box(t, Gold, x, 2.48f, 1.83f, .18f, .11f, .13f).transform;
            lamps[j].gameObject.SetActive(false);
        }
        var moving = new Transform[4];
        var feedback = new Transform[8];
        for (int j = 0; j < 4; j++)
        {
            var bell = Group("Bell " + j, t, (j - 1.5f) * .66f, 1.44f, 1.47f);
            // 触发体固定，铃身绕挂点摆动。
            var hanger = Group("Hanger", bell, 0, .48f, 0);
            moving[j] = hanger;
            var shell = Group("Shell", hanger, 0, -.48f, 0);
            for (int state = 0; state < 2; state++)
            {
                var mark = Group("Strike", bell, 0, .36f, -.19f);
                Sign(mark, state == 0 ? 34 : 42, 0, 0, 0, .32f);
                mark.gameObject.SetActive(false);
                feedback[j * 2 + state] = mark;
            }
            Box(shell, Oak, 0, .25f, 0, .043f, .56f, .04f);
            Box(shell, _colors[j], 0, 0, 0, .32f, .35f, .32f);
            for(int k=0;k<=j;k++) Box(shell,j==1?Cream:Oak,(k-j*.5f)*.071f,0,-.17f,.05f,.063f,.022f);
            Box(shell, _colors[j], 0, -.16f, 0, .48f, .085f, .46f);
            Box(shell, Gold, 0, -.25f, 0, .1f, .12f, .1f);
            Link(bell, 6 + j, new Vector3(.55f, .72f, .55f));
        }
        Refs("_hangers", moving);
        Refs("_feedback", feedback);
        Refs("_lamps", lamps);
        var key = Group("Brass", t, 1.87f, 1.43f, 1.49f);
        Box(key, Gold, 0, .16f, 0, .31f, .31f, .09f, 45);
        Box(key, Oak, 0, .16f, -.06f, .15f, .15f, .04f, 45);
        Box(key, Gold, 0, -.13f, 0, .085f, .47f, .07f);
        Box(key, Gold, .1f, -.31f, 0, .2f, .1f, .08f);
        Link(key, 10, new Vector3(.58f, .88f, .42f));
        key.gameObject.SetActive(false);
    }
    Transform Person(Transform r, int i, float x, float z)
    {
        var t = Group("Dancer " + i, r, x, 0, z, x > 0 ? 46 : -45);
        var body = t.gameObject.AddComponent<CapsuleCollider>();
        body.height = 1.8f;
        body.radius = .31f;
        body.center = Vector3.up * .9f;
        if (i < 3)
            Link(t, i + 3, Vector3.one);
        string cloth = i == 2 ? Pine : _colors[i % 4];
        Box(t, cloth, 0, 1.12f, 0, .46f, .71f, .29f);
        Box(t, Oak, 0, .9f, 0, .47f, .08f, .31f);
        var head = Group("Head", t, 0, 1.63f, 0);
        Box(head, "D6AD79", 0, 0, 0, .33f, .38f, .32f);
        Box(head, Oak, 0, .17f, 0, .37f, .16f, .36f);
        if (i == 2)
        {
            Box(t, Rust, 0, 1.46f, 0, .52f, .16f, .38f);
            Box(t, Rust, .13f, 1.25f, -.18f, .13f, .4f, .07f, -9);
        }
        else
        {
            Box(head, "D29B68", 0, .24f, 0, .66f, .05f, .57f);
            Box(head, cloth, 0, .31f, 0, .43f, .13f, .42f);
        }
        for (int j = 0; j < 2; j++)
        {
            int s = j * 2 - 1;
            Box(head, Pine, s * .079f, .008f, -.17f, .036f, .043f, .02f);
            var a = Group("Arm" + j, t, s * .29f, 1.37f, 0);
            Box(a, cloth, 0, -.23f, 0, .14f, .53f, .18f);
            Box(a, "D6AD79", 0, -.55f, 0, .13f, .17f, .14f);
            var leg = Group("Leg" + j, t, s * .12f, .81f, 0);
            Box(leg, Pine, 0, -.36f, 0, .18f, .74f, .19f);
            Box(leg, Oak, 0, -.74f, -.055f, .19f, .14f, .28f);
        }
        return t;
    }
}
}
