using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using HorrorGame.Core;
using HorrorGame.HorrorModules;
using HorrorGame.Player;
using HorrorGame.UI;

namespace HorrorGame.Editor
{
    /// <summary>
    /// 一键生成白模测试场景（Assets/_Project/Scenes/Gym_Test.unity）：
    /// 自动创建 Interactable 图层、低分辨率监控 RenderTexture、雪花噪点贴图、材质与完整玩家/监控/机关验证场景。
    /// </summary>
    public static class GymTestSceneBuilder
    {
        private const string ScenesFolder = "Assets/_Project/Scenes";
        private const string MaterialsFolder = "Assets/_Project/Materials";
        private const string ScenePath = ScenesFolder + "/Gym_Test.unity";
        private const string RenderTexturePath = MaterialsFolder + "/RT_PhoneMonitor.renderTexture";
        private const string StaticTexturePath = MaterialsFolder + "/Tex_PhoneStatic.asset";
        private const string PhoneScreenMaterialPath = MaterialsFolder + "/Mat_PhoneScreen.mat";
        private const string InteractableLayerName = "Interactable";

        [MenuItem("Tools/HorrorGame/Build Gym_Test Whitebox Scene")]
        public static void BuildGymTestScene()
        {
            EnsureFolder(ScenesFolder);
            EnsureFolder(MaterialsFolder);

            int interactableLayer = EnsureInteractableLayer();

            RenderTexture monitorRt = CreateOrLoadMonitorRenderTexture();
            Texture2D staticNoiseTex = CreateOrLoadStaticNoiseTexture();
            Material phoneScreenMat = CreateOrUpdatePhoneScreenMaterial(monitorRt);

            Material floorMat = CreateOrUpdateLitMaterial("Mat_GymFloor", new Color(0.14f, 0.16f, 0.19f));
            Material wallMat = CreateOrUpdateLitMaterial("Mat_GymWall", new Color(0.24f, 0.27f, 0.31f));
            Material crouchArchMat = CreateOrUpdateLitMaterial("Mat_GymCrouchArch", new Color(0.19f, 0.34f, 0.38f));
            Material accentMat = CreateOrUpdateLitMaterial("Mat_GymAccent", new Color(0.95f, 0.76f, 0.32f));
            Material phoneBodyMat = CreateOrUpdateLitMaterial("Mat_GymPhoneBody", new Color(0.08f, 0.08f, 0.10f));
            Material cctvTargetMat = CreateOrUpdateLitMaterial("Mat_GymCctvTarget", new Color(0.78f, 0.20f, 0.24f));

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            SetupLighting();
            BuildEnvironmentGeometry(floorMat, wallMat, crouchArchMat);
            List<SecurityCameraFeed> cameraFeeds = BuildCctvCamerasAndProps(cctvTargetMat);
            BuildGameDirector();
            BuildPlayerRig(
                interactableLayer,
                monitorRt,
                staticNoiseTex,
                phoneScreenMat,
                phoneBodyMat,
                cameraFeeds);
            BuildInteractableProps(interactableLayer, accentMat);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            SceneAsset savedAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            if (savedAsset != null)
            {
                EditorGUIUtility.PingObject(savedAsset);
            }

            Debug.Log($"[GymTestSceneBuilder] Built whitebox scene successfully at '{ScenePath}'. Press Play to test!");
        }

        private static void SetupLighting()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Color.black;
            RenderSettings.fogDensity = 0.08f;

            // 默认禁用所有平行光，确保密封白模房间仅靠局域点光源/屏幕微光照明
            Light[] existingLights = UnityEngine.Object.FindObjectsByType<Light>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            for (int i = 0; i < existingLights.Length; i++)
            {
                if (existingLights[i] != null && existingLights[i].type == LightType.Directional)
                {
                    existingLights[i].enabled = false;
                    existingLights[i].gameObject.SetActive(false);
                }
            }

            GameObject dirLightObj = new GameObject("Directional Light");
            Light dirLight = dirLightObj.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(0.72f, 0.80f, 0.92f);
            dirLight.intensity = 0.65f;
            dirLightObj.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            dirLight.enabled = false;
            dirLightObj.SetActive(false);
        }

        private static void BuildEnvironmentGeometry(Material floorMat, Material wallMat, Material crouchArchMat)
        {
            GameObject envRoot = new GameObject("Environment");

            CreateBox("Floor", envRoot.transform, new Vector3(0f, -0.1f, 0f), new Vector3(24f, 0.2f, 24f), floorMat);
            CreateBox("Ceiling", envRoot.transform, new Vector3(0f, 4.1f, 0f), new Vector3(24.4f, 0.2f, 24.4f), wallMat);

            // 外围四面墙
            CreateBox("Wall_North", envRoot.transform, new Vector3(0f, 2f, 12f), new Vector3(24f, 4f, 0.4f), wallMat);
            CreateBox("Wall_South", envRoot.transform, new Vector3(0f, 2f, -12f), new Vector3(24f, 4f, 0.4f), wallMat);
            CreateBox("Wall_West", envRoot.transform, new Vector3(-12f, 2f, 0f), new Vector3(0.4f, 4f, 24f), wallMat);
            CreateBox("Wall_East", envRoot.transform, new Vector3(12f, 2f, 0f), new Vector3(0.4f, 4f, 24f), wallMat);

            // 左侧蹲伏测试通道（顶部净高 1.38m：站立 1.8m 无法进入且下方不可起身，蹲伏 1.1m 可通过）
            GameObject crouchZone = new GameObject("Zone_CrouchTunnel");
            crouchZone.transform.SetParent(envRoot.transform);
            CreateBox("Tunnel_WallLeft", crouchZone.transform, new Vector3(-7.2f, 2f, 0f), new Vector3(0.4f, 4f, 6f), crouchArchMat);
            CreateBox("Tunnel_WallRight", crouchZone.transform, new Vector3(-3.8f, 2f, 0f), new Vector3(0.4f, 4f, 6f), crouchArchMat);
            CreateBox("Tunnel_LowCeiling", crouchZone.transform, new Vector3(-5.5f, 2.69f, 0f), new Vector3(3.0f, 2.62f, 6f), crouchArchMat);

            // 后侧隔断墙，构成 P.T. 循环走廊与 CAM_03 走廊区域
            CreateBox("Corridor_Partition", envRoot.transform, new Vector3(0f, 2f, 5.5f), new Vector3(12f, 4f, 0.35f), wallMat);

            // 右侧衣柜白模隔间
            GameObject closetBooth = new GameObject("Zone_ClosetBooth");
            closetBooth.transform.SetParent(envRoot.transform);
            CreateBox("Closet_Back", closetBooth.transform, new Vector3(7.5f, 1.5f, 0f), new Vector3(0.3f, 3f, 2.6f), wallMat);
            CreateBox("Closet_SideNorth", closetBooth.transform, new Vector3(6.2f, 1.5f, 1.25f), new Vector3(2.6f, 3f, 0.3f), wallMat);
            CreateBox("Closet_SideSouth", closetBooth.transform, new Vector3(6.2f, 1.5f, -1.25f), new Vector3(2.6f, 3f, 0.3f), wallMat);
        }

        private static List<SecurityCameraFeed> BuildCctvCamerasAndProps(Material cctvTargetMat)
        {
            GameObject cctvRoot = new GameObject("CCTV_System");
            List<SecurityCameraFeed> feeds = new List<SecurityCameraFeed>();

            // 机位 1：大厅视角
            CreateMotionProp("Prop_CAM01_Landmark", cctvRoot.transform, new Vector3(2.2f, 1.2f, 1.5f), cctvTargetMat);
            Camera cam1 = CreateCctvCamera("CAM_01_MainHall", cctvRoot.transform, new Vector3(-2.5f, 3.3f, 4.6f), new Vector3(0.5f, 1.0f, -1.5f));
            feeds.Add(new SecurityCameraFeed
            {
                cameraId = "CAM_01",
                displayName = "MAIN_HALL",
                feedCamera = cam1,
                isUnlocked = true,
                hasSignal = true
            });

            // 机位 2：蹲伏通道视角
            CreateMotionProp("Prop_CAM02_TunnelLandmark", cctvRoot.transform, new Vector3(-5.5f, 0.7f, 2.3f), cctvTargetMat);
            Camera cam2 = CreateCctvCamera("CAM_02_CrouchTunnel", cctvRoot.transform, new Vector3(-5.5f, 1.15f, -2.6f), new Vector3(-5.5f, 0.7f, 2.3f));
            feeds.Add(new SecurityCameraFeed
            {
                cameraId = "CAM_02",
                displayName = "TUNNEL",
                feedCamera = cam2,
                isUnlocked = true,
                hasSignal = true
            });

            // 机位 3：后侧走廊视角
            CreateMotionProp("Prop_CAM03_CorridorLandmark", cctvRoot.transform, new Vector3(0f, 1.3f, 9.0f), cctvTargetMat);
            Camera cam3 = CreateCctvCamera("CAM_03_BackCorridor", cctvRoot.transform, new Vector3(-5.0f, 2.8f, 10.8f), new Vector3(0.5f, 1.1f, 8.8f));
            feeds.Add(new SecurityCameraFeed
            {
                cameraId = "CAM_03",
                displayName = "CORRIDOR",
                feedCamera = cam3,
                isUnlocked = true,
                hasSignal = true
            });

            return feeds;
        }

        private static void BuildGameDirector()
        {
            GameObject directorObj = new GameObject("GameDirector");
            GameDirector director = directorObj.AddComponent<GameDirector>();

            SerializedObject so = new SerializedObject(director);
            so.FindProperty("_initialStage").enumValueIndex = GetEnumPropertyIndex(
                so.FindProperty("_initialStage"),
                StoryStage.Stage01_WakeUp.ToString());
            so.FindProperty("_persistAcrossScenes").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildPlayerRig(
            int interactableLayer,
            RenderTexture monitorRt,
            Texture2D staticNoiseTex,
            Material phoneScreenMat,
            Material phoneBodyMat,
            List<SecurityCameraFeed> cameraFeeds)
        {
            GameObject playerObj = new GameObject("Player");
            playerObj.transform.position = new Vector3(0f, 0f, -5f);
            playerObj.transform.rotation = Quaternion.identity;

            CharacterController cc = playerObj.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, 0.9f, 0f);

            // 让 CAM_01 监控中能看到玩家身体胶囊（去掉碰撞体避免影响射线与 CharacterController）
            GameObject bodyVisual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            bodyVisual.name = "PlayerBodyVisual";
            bodyVisual.transform.SetParent(playerObj.transform, false);
            bodyVisual.transform.localPosition = new Vector3(0f, 0.85f, 0f);
            bodyVisual.transform.localScale = new Vector3(0.5f, 0.7f, 0.5f);
            UnityEngine.Object.DestroyImmediate(bodyVisual.GetComponent<Collider>());

            GameObject cameraPivot = new GameObject("CameraPivot");
            cameraPivot.transform.SetParent(playerObj.transform, false);
            cameraPivot.transform.localPosition = new Vector3(0f, 1.6f, 0f);

            GameObject mainCamObj = new GameObject("Main Camera");
            mainCamObj.tag = "MainCamera";
            mainCamObj.transform.SetParent(cameraPivot.transform, false);
            mainCamObj.transform.localPosition = Vector3.zero;
            Camera mainCam = mainCamObj.AddComponent<Camera>();
            mainCam.clearFlags = CameraClearFlags.SolidColor;
            mainCam.backgroundColor = Color.black;
            mainCam.nearClipPlane = 0.05f;
            mainCam.fieldOfView = 65f;
            mainCamObj.AddComponent<AudioListener>();

            // 手机放下/举起锚点与 3D 手机模型
            GameObject loweredAnchor = new GameObject("PhoneLoweredAnchor");
            loweredAnchor.transform.SetParent(mainCamObj.transform, false);
            loweredAnchor.transform.localPosition = new Vector3(0.26f, -0.42f, 0.34f);
            loweredAnchor.transform.localRotation = Quaternion.Euler(55f, -15f, 10f);

            GameObject raisedAnchor = new GameObject("PhoneRaisedAnchor");
            raisedAnchor.transform.SetParent(mainCamObj.transform, false);
            raisedAnchor.transform.localPosition = new Vector3(0f, -0.05f, 0.36f);
            raisedAnchor.transform.localRotation = Quaternion.identity;

            GameObject phoneRoot = new GameObject("PhoneModelRoot");
            phoneRoot.transform.SetParent(mainCamObj.transform, false);
            phoneRoot.transform.localPosition = loweredAnchor.transform.localPosition;
            phoneRoot.transform.localRotation = loweredAnchor.transform.localRotation;

            GameObject phoneBody = GameObject.CreatePrimitive(PrimitiveType.Cube);
            phoneBody.name = "PhoneBody";
            phoneBody.transform.SetParent(phoneRoot.transform, false);
            phoneBody.transform.localScale = new Vector3(0.11f, 0.19f, 0.012f);
            UnityEngine.Object.DestroyImmediate(phoneBody.GetComponent<Collider>());
            phoneBody.GetComponent<Renderer>().sharedMaterial = phoneBodyMat;

            // Unity Quad 默认法线朝向 -Z，正好面向位于本地原点的主摄像机
            GameObject phoneScreen = GameObject.CreatePrimitive(PrimitiveType.Quad);
            phoneScreen.name = "PhoneScreen";
            phoneScreen.transform.SetParent(phoneRoot.transform, false);
            phoneScreen.transform.localPosition = new Vector3(0f, 0.004f, -0.007f);
            phoneScreen.transform.localRotation = Quaternion.identity;
            phoneScreen.transform.localScale = new Vector3(0.096f, 0.155f, 1f);
            UnityEngine.Object.DestroyImmediate(phoneScreen.GetComponent<Collider>());
            Renderer screenRenderer = phoneScreen.GetComponent<Renderer>();
            screenRenderer.sharedMaterial = phoneScreenMat;

            GameObject screenLightObj = new GameObject("PhoneScreenLight");
            screenLightObj.transform.SetParent(phoneRoot.transform, false);
            screenLightObj.transform.localPosition = new Vector3(0f, 0f, -0.06f);
            Light screenLight = screenLightObj.AddComponent<Light>();
            screenLight.type = LightType.Point;
            screenLight.range = 1.8f;
            screenLight.intensity = 0.55f;
            screenLight.color = new Color(0.72f, 0.90f, 1.0f);
            screenLight.enabled = false;

            // 挂载并自动绑定核心玩家脚本
            FirstPersonController fpc = playerObj.AddComponent<FirstPersonController>();
            SerializedObject fpcSo = new SerializedObject(fpc);
            fpcSo.FindProperty("_cameraPivot").objectReferenceValue = cameraPivot.transform;
            fpcSo.ApplyModifiedPropertiesWithoutUndo();

            PhoneMonitorController phoneController = playerObj.AddComponent<PhoneMonitorController>();
            SerializedObject phoneSo = new SerializedObject(phoneController);
            phoneSo.FindProperty("_phoneModelRoot").objectReferenceValue = phoneRoot.transform;
            phoneSo.FindProperty("_loweredAnchor").objectReferenceValue = loweredAnchor.transform;
            phoneSo.FindProperty("_raisedAnchor").objectReferenceValue = raisedAnchor.transform;
            phoneSo.FindProperty("_phoneScreenLight").objectReferenceValue = screenLight;
            phoneSo.FindProperty("_monitorRenderTexture").objectReferenceValue = monitorRt;
            phoneSo.FindProperty("_phoneScreenRenderer").objectReferenceValue = screenRenderer;
            phoneSo.FindProperty("_noSignalFallbackTexture").objectReferenceValue = staticNoiseTex;
            phoneSo.FindProperty("_staticNoiseTexture").objectReferenceValue = staticNoiseTex;
            phoneSo.FindProperty("_playerController").objectReferenceValue = fpc;

            SerializedProperty feedsProp = phoneSo.FindProperty("_cameraFeeds");
            feedsProp.arraySize = cameraFeeds.Count;
            for (int i = 0; i < cameraFeeds.Count; i++)
            {
                SerializedProperty elem = feedsProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("cameraId").stringValue = cameraFeeds[i].cameraId;
                elem.FindPropertyRelative("displayName").stringValue = cameraFeeds[i].displayName;
                elem.FindPropertyRelative("feedCamera").objectReferenceValue = cameraFeeds[i].feedCamera;
                elem.FindPropertyRelative("isUnlocked").boolValue = cameraFeeds[i].isUnlocked;
                elem.FindPropertyRelative("hasSignal").boolValue = cameraFeeds[i].hasSignal;
            }
            phoneSo.ApplyModifiedPropertiesWithoutUndo();

            PlayerInteraction interaction = playerObj.AddComponent<PlayerInteraction>();
            SerializedObject interactSo = new SerializedObject(interaction);
            interactSo.FindProperty("_raycastCamera").objectReferenceValue = mainCam;
            interactSo.FindProperty("_interactionLayerMask").intValue = 1 << interactableLayer;
            interactSo.FindProperty("_phoneMonitor").objectReferenceValue = phoneController;
            interactSo.ApplyModifiedPropertiesWithoutUndo();

            GymDebugHUD hud = playerObj.AddComponent<GymDebugHUD>();
            SerializedObject hudSo = new SerializedObject(hud);
            hudSo.FindProperty("_playerController").objectReferenceValue = fpc;
            hudSo.FindProperty("_playerInteraction").objectReferenceValue = interaction;
            hudSo.FindProperty("_phoneMonitor").objectReferenceValue = phoneController;
            hudSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildInteractableProps(int interactableLayer, Material accentMat)
        {
            GameObject interactRoot = new GameObject("Interactables");

            // 1. 中心桌台灯（测试射线交互 + 线索计数）
            CreateBox("Desk_Base", interactRoot.transform, new Vector3(0f, 0.45f, 0.5f), new Vector3(1.8f, 0.9f, 1.0f), accentMat);

            GameObject deskLampObj = CreateBox(
                "Interactable_DeskLamp",
                interactRoot.transform,
                new Vector3(0f, 1.08f, 0.5f),
                new Vector3(0.32f, 0.36f, 0.32f),
                accentMat);
            deskLampObj.layer = interactableLayer;

            GameObject lampLightObj = new GameObject("DeskLampLight");
            lampLightObj.transform.SetParent(deskLampObj.transform, false);
            lampLightObj.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            Light lampLight = lampLightObj.AddComponent<Light>();
            lampLight.type = LightType.Point;
            lampLight.color = new Color(1f, 0.84f, 0.42f);
            lampLight.range = 9f;
            lampLight.intensity = 2.4f;
            lampLight.enabled = true;

            GymWhiteboxInteractable lampInteractable = deskLampObj.AddComponent<GymWhiteboxInteractable>();
            SerializedObject lampSo = new SerializedObject(lampInteractable);
            lampSo.FindProperty("_actionType").enumValueIndex = (int)GymInteractAction.ToggleLightAndClue;
            lampSo.FindProperty("_promptText").stringValue = "[E] Toggle Desk Lamp (+Clue)";
            lampSo.FindProperty("_activePromptText").stringValue = "[E] Turn On Desk Lamp";
            lampSo.FindProperty("_targetLight").objectReferenceValue = lampLight;
            lampSo.FindProperty("_clueId").stringValue = "CLUE_GYM_01";
            lampSo.ApplyModifiedPropertiesWithoutUndo();

            // 2. 右侧衣柜白模（测试躲衣柜与 [-15, +15] 度水平视角限位）
            GameObject closetStandPoint = new GameObject("ClosetStandPoint");
            closetStandPoint.transform.SetParent(interactRoot.transform, false);
            closetStandPoint.transform.position = new Vector3(6.3f, 0f, 0f);
            closetStandPoint.transform.rotation = Quaternion.Euler(0f, -90f, 0f);

            GameObject closetTriggerObj = CreateBox(
                "Interactable_ClosetPeek",
                interactRoot.transform,
                new Vector3(5.05f, 1.1f, 0.8f),
                new Vector3(0.28f, 2.0f, 0.5f),
                accentMat);
            closetTriggerObj.layer = interactableLayer;

            GymWhiteboxInteractable closetInteractable = closetTriggerObj.AddComponent<GymWhiteboxInteractable>();
            SerializedObject closetSo = new SerializedObject(closetInteractable);
            closetSo.FindProperty("_actionType").enumValueIndex = (int)GymInteractAction.ClosetPeekTest;
            closetSo.FindProperty("_promptText").stringValue = "[E] Hide In Closet (Yaw -15..+15)";
            closetSo.FindProperty("_closetStandPoint").objectReferenceValue = closetStandPoint.transform;
            closetSo.FindProperty("_closetMinYaw").floatValue = -15f;
            closetSo.FindProperty("_closetMaxYaw").floatValue = 15f;
            closetSo.ApplyModifiedPropertiesWithoutUndo();

            // 3. 后走廊循环传送门（测试 CharacterController 无回弹相对传送）
            GameObject loopDoorObj = CreateBox(
                "Interactable_LoopTeleportDoor",
                interactRoot.transform,
                new Vector3(4.5f, 1.2f, 9.5f),
                new Vector3(0.4f, 2.4f, 1.4f),
                accentMat);
            loopDoorObj.layer = interactableLayer;

            GymWhiteboxInteractable loopInteractable = loopDoorObj.AddComponent<GymWhiteboxInteractable>();
            SerializedObject loopSo = new SerializedObject(loopInteractable);
            loopSo.FindProperty("_actionType").enumValueIndex = (int)GymInteractAction.RelativeLoopTeleport;
            loopSo.FindProperty("_promptText").stringValue = "[E] Test Loop Teleport (-8m X)";
            loopSo.FindProperty("_teleportOffset").vector3Value = new Vector3(-8f, 0f, 0f);
            loopSo.FindProperty("_teleportYawOffset").floatValue = 0f;
            loopSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject CreateBox(
            string name,
            Transform parent,
            Vector3 position,
            Vector3 scale,
            Material material)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.position = position;
            box.transform.localScale = scale;
            if (material != null)
            {
                box.GetComponent<Renderer>().sharedMaterial = material;
            }
            return box;
        }

        private static void CreateMotionProp(string name, Transform parent, Vector3 position, Material material)
        {
            GameObject prop = CreateBox(name, parent, position, new Vector3(0.65f, 0.65f, 0.65f), material);
            prop.AddComponent<GymCctvMotionProp>();
        }

        private static Camera CreateCctvCamera(string name, Transform parent, Vector3 position, Vector3 lookTarget)
        {
            GameObject camObj = new GameObject(name);
            camObj.transform.SetParent(parent, false);
            camObj.transform.position = position;
            camObj.transform.LookAt(lookTarget);

            Camera cam = camObj.AddComponent<Camera>();
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.fieldOfView = 68f;
            cam.nearClipPlane = 0.1f;
            return cam;
        }

        private static RenderTexture CreateOrLoadMonitorRenderTexture()
        {
            RenderTexture existing = AssetDatabase.LoadAssetAtPath<RenderTexture>(RenderTexturePath);
            if (existing != null)
            {
                return existing;
            }

            RenderTexture rt = new RenderTexture(320, 240, 16)
            {
                filterMode = FilterMode.Point,
                name = "RT_PhoneMonitor"
            };
            AssetDatabase.CreateAsset(rt, RenderTexturePath);
            return rt;
        }

        private static Texture2D CreateOrLoadStaticNoiseTexture()
        {
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(StaticTexturePath);
            if (existing != null)
            {
                return existing;
            }

            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
                name = "Tex_PhoneStatic"
            };

            System.Random rng = new System.Random(1998);
            Color32[] pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                byte v = (byte)rng.Next(20, 235);
                pixels[i] = new Color32(v, v, v, 255);
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            AssetDatabase.CreateAsset(tex, StaticTexturePath);
            return tex;
        }

        private static Material CreateOrUpdatePhoneScreenMaterial(RenderTexture monitorRt)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(PhoneScreenMaterialPath);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null)
                {
                    shader = Shader.Find("Unlit/Texture");
                }
                if (shader == null)
                {
                    shader = Shader.Find("Sprites/Default");
                }

                mat = new Material(shader)
                {
                    name = "Mat_PhoneScreen"
                };
                AssetDatabase.CreateAsset(mat, PhoneScreenMaterialPath);
            }

            if (mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", monitorRt);
            }
            if (mat.HasProperty("_MainTex"))
            {
                mat.SetTexture("_MainTex", monitorRt);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateLitMaterial(string assetName, Color color)
        {
            string path = $"{MaterialsFolder}/{assetName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null)
                {
                    shader = Shader.Find("Standard");
                }

                mat = new Material(shader)
                {
                    name = assetName
                };
                AssetDatabase.CreateAsset(mat, path);
            }

            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }
            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", color);
            }
            if (mat.HasProperty("_Smoothness"))
            {
                mat.SetFloat("_Smoothness", 0.15f);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static int EnsureInteractableLayer()
        {
            int existing = LayerMask.NameToLayer(InteractableLayerName);
            if (existing >= 0)
            {
                return existing;
            }

            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets != null && assets.Length > 0)
            {
                SerializedObject tagManager = new SerializedObject(assets[0]);
                SerializedProperty layersProp = tagManager.FindProperty("layers");
                if (layersProp != null && layersProp.isArray)
                {
                    for (int i = 6; i < layersProp.arraySize; i++)
                    {
                        SerializedProperty layerProp = layersProp.GetArrayElementAtIndex(i);
                        if (string.IsNullOrEmpty(layerProp.stringValue))
                        {
                            layerProp.stringValue = InteractableLayerName;
                            tagManager.ApplyModifiedProperties();
                            AssetDatabase.SaveAssets();
                            return i;
                        }
                    }
                }
            }

            Debug.LogWarning($"[GymTestSceneBuilder] Could not allocate '{InteractableLayerName}' layer; falling back to Default layer (0).");
            return 0;
        }

        private static void EnsureFolder(string targetFolder)
        {
            if (AssetDatabase.IsValidFolder(targetFolder))
            {
                return;
            }

            string[] parts = targetFolder.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        private static int GetEnumPropertyIndex(SerializedProperty enumProp, string enumName)
        {
            string[] names = enumProp.enumNames;
            for (int i = 0; i < names.Length; i++)
            {
                if (string.Equals(names[i], enumName, StringComparison.Ordinal))
                {
                    return i;
                }
            }
            return 0;
        }
    }
}
