using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using HorrorGame.Core;
using HorrorGame.HorrorModules;
using HorrorGame.Player;
using HorrorGame.Rendering;
using HorrorGame.UI;

namespace HorrorGame.Editor
{
    /// <summary>
    /// 一键生成第 3 批全恐怖机关验证场景（Assets/_Project/Scenes/Gym_Batch3_Verify.unity）：
    /// 串联 ClosetHideSpot（躲衣柜+屏息）-> FakeJumpscareTrigger（0.15s假贴脸）-> WeepingShadow（一二三木头人）
    /// -> LoopCorridorPortal（P.T. 3次循环走廊）-> FinaleWardrobe + EndingPanelUI（15s终局博弈与双结局结算）。
    /// </summary>
    public static class Batch3VerifySceneBuilder
    {
        private const string ScenesFolder = "Assets/_Project/Scenes";
        private const string MaterialsFolder = "Assets/_Project/Materials";
        private const string DataFolder = "Assets/_Project/ScriptableObjects";
        private const string ScenePath = ScenesFolder + "/Gym_Batch3_Verify.unity";

        private const string Ps1ShaderName = "HorrorGame/PostProcess/PS1RetroPostProcess";
        private const string Ps1MaterialPath = MaterialsFolder + "/Mat_PS1Retro.mat";
        private const string Ps1FeatureName = "PS1RetroFullScreenPass";
        private const string DynamicFontPath = MaterialsFolder + "/Font_GymDynamicSDF.asset";

        private const string RenderTexturePath = MaterialsFolder + "/RT_PhoneMonitor.renderTexture";
        private const string StaticTexturePath = MaterialsFolder + "/Tex_PhoneStatic.asset";
        private const string PhoneScreenMaterialPath = MaterialsFolder + "/Mat_PhoneScreen.mat";

        private const string Clue1Path = DataFolder + "/Clue_Verify_01_IntakeNote.asset";
        private const string Clue2Path = DataFolder + "/Clue_Verify_02_WardMemo.asset";
        private const string InteractableLayerName = "Interactable";

        [MenuItem("Tools/HorrorGame/Build Gym_Batch3_Verify Scene")]
        public static void BuildBatch3VerifyScene()
        {
            EnsureFolder(ScenesFolder);
            EnsureFolder(MaterialsFolder);
            EnsureFolder(DataFolder);

            int interactableLayer = EnsureInteractableLayer();

            Material ps1RetroMat = CreateOrUpdatePs1RetroMaterial();
            EnsureFullScreenPassOnRenderer("Assets/Settings/PC_Renderer.asset", ps1RetroMat);
            EnsureFullScreenPassOnRenderer("Assets/Settings/Mobile_Renderer.asset", ps1RetroMat);

            TMP_FontAsset uiFont = ResolveOrCreateDynamicTmpFont();
            RenderTexture monitorRt = CreateOrLoadMonitorRenderTexture();
            Texture2D staticNoiseTex = CreateOrLoadStaticNoiseTexture();
            Material phoneScreenMat = CreateOrUpdatePhoneScreenMaterial(monitorRt);

            Material floorMat = CreateOrUpdateLitMaterial("Mat_GymFloor", new Color(0.14f, 0.16f, 0.19f));
            Material wallMat = CreateOrUpdateLitMaterial("Mat_GymWall", new Color(0.24f, 0.27f, 0.31f));
            Material woodMat = CreateOrUpdateLitMaterial("Mat_GymWood", new Color(0.18f, 0.12f, 0.08f));
            Material accentMat = CreateOrUpdateLitMaterial("Mat_GymAccent", new Color(0.95f, 0.76f, 0.32f));
            Material shadowMat = CreateOrUpdateLitMaterial("Mat_GymShadow", new Color(0.04f, 0.04f, 0.05f));
            Material redMat = CreateOrUpdateLitMaterial("Mat_GymCctvTarget", new Color(0.78f, 0.20f, 0.24f));
            Material frameNormalMat = CreateOrUpdateLitMaterial("Mat_LoopFrameNormal", new Color(0.28f, 0.48f, 0.68f));
            Material frameDistortedMat = CreateOrUpdateLitMaterial("Mat_LoopFrameDistorted", new Color(0.76f, 0.10f, 0.12f));
            Material doorUnlockedMat = CreateOrUpdateLitMaterial("Mat_DoorUnlocked", new Color(0.30f, 0.85f, 0.45f));
            Material phoneBodyMat = CreateOrUpdateLitMaterial("Mat_GymPhoneBody", new Color(0.08f, 0.08f, 0.10f));

            ClueDataSO clue1 = CreateOrLoadClueData(
                Clue1Path,
                "CLUE_VERIFY_01",
                "Hospital Intake Note",
                "PATIENT #17 ADMITTED AT 03:15 AM.\nDO NOT TRUST THE WINDMILL BELLS.",
                "BACKSIDE NOTE:\nThe bells are only the speaker outside Ward 4B. Do not push the door when the pounding starts.",
                "Wait... the dates on the back do not match my memory.");

            ClueDataSO clue2 = CreateOrLoadClueData(
                Clue2Path,
                "CLUE_VERIFY_02",
                "Ward 4B Memo",
                "IT IS SCRATCHING AT THE WARDROBE.\nBLOCK THE DOOR BEFORE IT ENTERS!",
                "BACKSIDE NOTE:\nThe knocking outside is the rescue team. Restraint is the only way out.",
                "Someone was trying to keep the door open, not break in.");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            SetupEnclosedHorrorLighting();
            BuildGameDirector();
            SanityVolumeController sanityController = BuildSanityVolumeController(ps1RetroMat);

            BuildFiveZoneShell(floorMat, wallMat);
            List<HorrorGame.Player.SecurityCameraFeed> cameraFeeds = BuildCctvFeeds(redMat);

            BuildEventSystem();
            BuildUiCanvas(uiFont, out ClueReaderUI clueReaderUI, out EndingPanelUI endingPanelUI);

            BuildPlayerRig(
                interactableLayer,
                monitorRt,
                staticNoiseTex,
                phoneScreenMat,
                phoneBodyMat,
                cameraFeeds,
                out Transform playerTransform,
                out Camera mainCamera,
                out Light flashlightSpot,
                out PhoneMonitorController phoneController,
                out GymBatch3OverlayHUD overlayHud);

            BindPhoneToClueReader(clueReaderUI, phoneController);

            // 5 个恐怖机关区构建
            ClosetHideSpot closetSpot = BuildZone1ClosetAndClue(
                interactableLayer,
                woodMat,
                accentMat,
                redMat,
                clue1,
                clueReaderUI,
                out AudioSource closetBreathSource,
                out AudioSource closetHeartSource);

            FakeJumpscareTrigger jumpscareTrigger = BuildZone2FakeJumpscare(shadowMat, redMat);

            WeepingShadow weepingShadow = BuildZone3WeepingShadowAndClue(
                interactableLayer,
                wallMat,
                shadowMat,
                redMat,
                accentMat,
                playerTransform,
                mainCamera,
                flashlightSpot,
                clue2,
                clueReaderUI);

            LoopCorridorPortal loopPortal = BuildZone4PtLoopCorridor(
                wallMat,
                frameNormalMat,
                frameDistortedMat,
                shadowMat,
                redMat,
                doorUnlockedMat);

            FinaleWardrobe finaleWardrobe = BuildZone5FinaleBedroom(
                interactableLayer,
                wallMat,
                accentMat,
                redMat,
                mainCamera.transform,
                sanityController,
                endingPanelUI);

            // 将各模块引用绑定到 GymBatch3OverlayHUD（提供实时状态与白模合成测试音效）
            SerializedObject hudSo = new SerializedObject(overlayHud);
            hudSo.FindProperty("_closetSpot").objectReferenceValue = closetSpot;
            hudSo.FindProperty("_weepingShadow").objectReferenceValue = weepingShadow;
            hudSo.FindProperty("_loopPortal").objectReferenceValue = loopPortal;
            hudSo.FindProperty("_jumpscareTrigger").objectReferenceValue = jumpscareTrigger;
            hudSo.FindProperty("_finaleWardrobe").objectReferenceValue = finaleWardrobe;
            hudSo.FindProperty("_closetBreathSource").objectReferenceValue = closetBreathSource;
            hudSo.FindProperty("_closetHeartSource").objectReferenceValue = closetHeartSource;
            hudSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            SceneAsset savedScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            if (savedScene != null)
            {
                EditorGUIUtility.PingObject(savedScene);
            }

            Debug.Log($"[Batch3VerifySceneBuilder] Built '{ScenePath}' successfully. Press Play to test all Batch 3 horror modules!");
        }

        private static void SetupEnclosedHorrorLighting()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Color.black;
            RenderSettings.fogDensity = 0.065f;

            GameObject dirLightObj = new GameObject("Directional Light");
            Light dirLight = dirLightObj.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.enabled = false;
            dirLightObj.SetActive(false);

            // 各测试区局域微光（主光源仍为玩家手电筒）
            CreatePointLight("Light_Zone1_ClosetRoom", new Vector3(-2f, 3.2f, 1.5f), new Color(0.55f, 0.72f, 0.90f), 11f, 1.8f);
            CreatePointLight("Light_Zone3_StatueHall", new Vector3(0f, 3.3f, 18f), new Color(0.45f, 0.65f, 0.85f), 14f, 1.4f);
            CreatePointLight("Light_Zone4_PTCorridor", new Vector3(0f, 3.3f, 34.5f), new Color(0.65f, 0.75f, 0.88f), 13f, 1.6f);
            CreatePointLight("Light_Zone5_Bedroom", new Vector3(0f, 3.2f, 49.5f), new Color(0.80f, 0.72f, 0.58f), 12f, 1.9f);
        }

        private static void BuildGameDirector()
        {
            GameObject directorObj = new GameObject("GameDirector");
            GameDirector director = directorObj.AddComponent<GameDirector>();

            SerializedObject so = new SerializedObject(director);
            so.FindProperty("_initialStage").enumValueIndex = GetEnumPropertyIndex(
                so.FindProperty("_initialStage"),
                StoryStage.Stage04_ClosetHide.ToString());
            so.FindProperty("_persistAcrossScenes").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static SanityVolumeController BuildSanityVolumeController(Material ps1RetroMat)
        {
            GameObject volObj = new GameObject("SanityVolumeController");
            Volume volume = volObj.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;

            SanityVolumeController controller = volObj.AddComponent<SanityVolumeController>();
            SerializedObject so = new SerializedObject(controller);
            so.FindProperty("_globalVolume").objectReferenceValue = volume;
            so.FindProperty("_retroFullScreenMaterial").objectReferenceValue = ps1RetroMat;
            so.FindProperty("_autoSyncWithGameDirector").boolValue = true;
            so.FindProperty("_initialPreset").enumValueIndex = GetEnumPropertyIndex(
                so.FindProperty("_initialPreset"),
                VisualPreset.DarkHouse.ToString());
            so.ApplyModifiedPropertiesWithoutUndo();
            return controller;
        }

        private static void BuildFiveZoneShell(Material floorMat, Material wallMat)
        {
            GameObject envRoot = new GameObject("Environment_Shell");

            // 封闭全通道地板与天花板 (x: -7..+7, z: -6..+54)
            CreateBox("Floor_MainTrack", envRoot.transform, new Vector3(0f, -0.1f, 24f), new Vector3(14f, 0.2f, 60f), floorMat);
            CreateBox("Ceiling_MainTrack", envRoot.transform, new Vector3(0f, 4.1f, 24f), new Vector3(14.4f, 0.2f, 60.4f), wallMat);

            CreateBox("Wall_West", envRoot.transform, new Vector3(-7f, 2f, 24f), new Vector3(0.4f, 4f, 60f), wallMat);
            CreateBox("Wall_East", envRoot.transform, new Vector3(7f, 2f, 24f), new Vector3(0.4f, 4f, 60f), wallMat);
            CreateBox("Wall_South", envRoot.transform, new Vector3(0f, 2f, -6f), new Vector3(14f, 4f, 0.4f), wallMat);
            CreateBox("Wall_North", envRoot.transform, new Vector3(0f, 2f, 54f), new Vector3(14f, 4f, 0.4f), wallMat);

            // Zone 1 -> Zone 2 门框 (z = 6)
            CreateBox("Gate_Z6_Left", envRoot.transform, new Vector3(-4.4f, 2f, 6f), new Vector3(5.2f, 4f, 0.35f), wallMat);
            CreateBox("Gate_Z6_Right", envRoot.transform, new Vector3(4.4f, 2f, 6f), new Vector3(5.2f, 4f, 0.35f), wallMat);

            // Zone 3 -> Zone 4 走廊入口隔墙 (z = 26)
            CreateBox("Gate_Z26_Left", envRoot.transform, new Vector3(-4.6f, 2f, 26f), new Vector3(4.8f, 4f, 0.35f), wallMat);
            CreateBox("Gate_Z26_Right", envRoot.transform, new Vector3(4.6f, 2f, 26f), new Vector3(4.8f, 4f, 0.35f), wallMat);
        }

        private static List<HorrorGame.Player.SecurityCameraFeed> BuildCctvFeeds(Material redMat)
        {
            GameObject cctvRoot = new GameObject("CCTV_System");
            List<HorrorGame.Player.SecurityCameraFeed> feeds = new List<HorrorGame.Player.SecurityCameraFeed>();

            Camera cam1 = CreateCctvCamera("CAM_01_ClosetRoom", cctvRoot.transform, new Vector3(-5.8f, 3.2f, 5.2f), new Vector3(1f, 1f, 1.5f));
            feeds.Add(new HorrorGame.Player.SecurityCameraFeed
            {
                cameraId = "CAM_01",
                displayName = "CLOSET_RM",
                feedCamera = cam1,
                isUnlocked = true,
                hasSignal = true
            });

            Camera cam2 = CreateCctvCamera("CAM_02_StatueHall", cctvRoot.transform, new Vector3(5.8f, 3.3f, 24.5f), new Vector3(0f, 1.2f, 16f));
            feeds.Add(new HorrorGame.Player.SecurityCameraFeed
            {
                cameraId = "CAM_02",
                displayName = "STATUE_HALL",
                feedCamera = cam2,
                isUnlocked = true,
                hasSignal = true
            });

            return feeds;
        }

        private static ClosetHideSpot BuildZone1ClosetAndClue(
            int interactableLayer,
            Material wallMat,
            Material accentMat,
            Material redMat,
            ClueDataSO clue1,
            ClueReaderUI clueReaderUI,
            out AudioSource breathSource,
            out AudioSource heartSource)
        {
            GameObject zone1 = new GameObject("Zone1_ClosetAndClue");

            // 柜外巡逻参考物（躲进衣柜透过门缝偷看时可观察到）
            GameObject outsideProp = CreateBox("ClosetPeek_OutsideTarget", zone1.transform, new Vector3(-0.6f, 1.2f, 2.0f), new Vector3(0.6f, 0.6f, 0.6f), redMat);
            outsideProp.AddComponent<GymCctvMotionProp>();

            // 线索 1 台座
            CreateCluePedestal("CluePedestal_01", "ClueItem_01", zone1.transform, new Vector3(-3.2f, 0f, 1.5f), interactableLayer, accentMat, clue1, clueReaderUI);

            // 右侧封闭木质衣柜（带顶板、双门板与居中 0.26m 门缝，在柜内偷看时左右门板形成真实遮挡框）
            CreateBox("Closet_Back", zone1.transform, new Vector3(6.2f, 1.35f, 2.0f), new Vector3(0.2f, 2.7f, 2.3f), wallMat);
            CreateBox("Closet_SideNorth", zone1.transform, new Vector3(5.25f, 1.35f, 3.05f), new Vector3(2.1f, 2.7f, 0.2f), wallMat);
            CreateBox("Closet_SideSouth", zone1.transform, new Vector3(5.25f, 1.35f, 0.95f), new Vector3(2.1f, 2.7f, 0.2f), wallMat);
            CreateBox("Closet_Roof", zone1.transform, new Vector3(5.25f, 2.72f, 2.0f), new Vector3(2.2f, 0.2f, 2.3f), wallMat);
            CreateBox("Closet_DoorSouth", zone1.transform, new Vector3(4.25f, 1.35f, 1.41f), new Vector3(0.14f, 2.7f, 0.92f), wallMat);
            CreateBox("Closet_DoorNorth", zone1.transform, new Vector3(4.25f, 1.35f, 2.59f), new Vector3(0.14f, 2.7f, 0.92f), wallMat);
            GameObject handleObj = CreateBox("Closet_DoorHandle", zone1.transform, new Vector3(4.15f, 1.15f, 2.25f), new Vector3(0.06f, 0.24f, 0.06f), accentMat);
            UnityEngine.Object.DestroyImmediate(handleObj.GetComponent<Collider>());

            GameObject peekAnchor = new GameObject("ClosetPeekAnchor");
            peekAnchor.transform.SetParent(zone1.transform, false);
            peekAnchor.transform.position = new Vector3(4.72f, 0f, 2.0f);
            peekAnchor.transform.rotation = Quaternion.Euler(0f, -90f, 0f);

            GameObject exitAnchor = new GameObject("ClosetExitAnchor");
            exitAnchor.transform.SetParent(zone1.transform, false);
            exitAnchor.transform.position = new Vector3(3.05f, 0f, 2.0f);
            exitAnchor.transform.rotation = Quaternion.Euler(0f, -90f, 0f);

            GameObject closetDoor = new GameObject("Interactable_ClosetDoor");
            closetDoor.transform.SetParent(zone1.transform, false);
            closetDoor.transform.position = new Vector3(4.18f, 1.35f, 2.0f);
            closetDoor.layer = interactableLayer;
            BoxCollider closetCol = closetDoor.AddComponent<BoxCollider>();
            closetCol.isTrigger = true;
            closetCol.size = new Vector3(0.35f, 2.6f, 2.0f);

            breathSource = closetDoor.AddComponent<AudioSource>();
            breathSource.playOnAwake = false;
            breathSource.loop = true;

            heartSource = closetDoor.AddComponent<AudioSource>();
            heartSource.playOnAwake = false;
            heartSource.loop = true;

            ClosetHideSpot spot = closetDoor.AddComponent<ClosetHideSpot>();
            SerializedObject so = new SerializedObject(spot);
            so.FindProperty("_enterPromptText").stringValue = "[E] Hide In Closet (Peek & Hold Breath)";
            so.FindProperty("_insidePeekAnchor").objectReferenceValue = peekAnchor.transform;
            so.FindProperty("_exitAnchor").objectReferenceValue = exitAnchor.transform;
            so.FindProperty("_minRelativeYaw").floatValue = -15f;
            so.FindProperty("_maxRelativeYaw").floatValue = 15f;
            so.FindProperty("_maxHoldBreathDuration").floatValue = 5f;
            so.FindProperty("_breathingAudio").objectReferenceValue = breathSource;
            so.FindProperty("_heartbeatAudio").objectReferenceValue = heartSource;
            so.ApplyModifiedPropertiesWithoutUndo();

            return spot;
        }

        private static FakeJumpscareTrigger BuildZone2FakeJumpscare(Material shadowMat, Material redMat)
        {
            GameObject zone2 = new GameObject("Zone2_FakeJumpscare");

            GameObject spawnAnchor = new GameObject("JumpscareSpawnAnchor");
            spawnAnchor.transform.SetParent(zone2.transform, false);
            spawnAnchor.transform.position = new Vector3(0f, 0f, 9.4f);

            // 贴脸黑影轮廓（黑体 + 双红眼）
            GameObject shadowObj = new GameObject("FakeJumpscare_ShadowFigure");
            shadowObj.transform.SetParent(zone2.transform, false);
            shadowObj.transform.position = spawnAnchor.transform.position;

            GameObject body = CreateBox("ShadowBody", shadowObj.transform, new Vector3(0f, 1.15f, 0f), new Vector3(0.75f, 2.3f, 0.35f), shadowMat);
            UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>());
            GameObject eyeL = CreateBox("EyeL", shadowObj.transform, new Vector3(-0.14f, 1.85f, 0.19f), new Vector3(0.10f, 0.06f, 0.05f), redMat);
            UnityEngine.Object.DestroyImmediate(eyeL.GetComponent<Collider>());
            GameObject eyeR = CreateBox("EyeR", shadowObj.transform, new Vector3(0.14f, 1.85f, 0.19f), new Vector3(0.10f, 0.06f, 0.05f), redMat);
            UnityEngine.Object.DestroyImmediate(eyeR.GetComponent<Collider>());

            GameObject triggerObj = new GameObject("Trigger_FakeJumpscare_015s");
            triggerObj.transform.SetParent(zone2.transform, false);
            triggerObj.transform.position = new Vector3(0f, 1.5f, 7.2f);
            BoxCollider box = triggerObj.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(3.6f, 3f, 1.0f);

            FakeJumpscareTrigger trigger = triggerObj.AddComponent<FakeJumpscareTrigger>();
            SerializedObject so = new SerializedObject(trigger);
            so.FindProperty("_shadowObject").objectReferenceValue = shadowObj;
            so.FindProperty("_spawnAnchor").objectReferenceValue = spawnAnchor.transform;
            so.FindProperty("_flashDuration").floatValue = 0.15f;
            so.FindProperty("_destroyShadowAfterFlash").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();

            return trigger;
        }

        private static WeepingShadow BuildZone3WeepingShadowAndClue(
            int interactableLayer,
            Material wallMat,
            Material shadowMat,
            Material redMat,
            Material accentMat,
            Transform playerTransform,
            Camera mainCamera,
            Light flashlightSpot,
            ClueDataSO clue2,
            ClueReaderUI clueReaderUI)
        {
            GameObject zone3 = new GameObject("Zone3_WeepingShadowHall");

            // 中央遮挡柱（测试墙体遮挡射线）
            CreateBox("Occlusion_TestPillar", zone3.transform, new Vector3(2.5f, 1.5f, 17.5f), new Vector3(1.2f, 3f, 1.2f), wallMat);

            // 线索 2 台座
            CreateCluePedestal("CluePedestal_02", "ClueItem_02", zone3.transform, new Vector3(4.5f, 0f, 21.5f), interactableLayer, accentMat, clue2, clueReaderUI);

            // 进入 Zone 3 的阶段触发器（激活 Stage05 与独白）
            CreateStageTrigger(
                "Trigger_EnterZone3_Statue",
                zone3.transform,
                new Vector3(0f, 1.5f, 10.6f),
                new Vector3(4.2f, 3f, 1.0f),
                requireSpecific: false,
                requiredStage: StoryStage.Stage04_ClosetHide,
                advanceStage: true,
                useExplicitTarget: true,
                targetStage: StoryStage.Stage05_FakeJumpscareAndStatue,
                startFinaleOnStage07: false,
                monologue: "Do not look away! Keep the flashlight [F] on it, or it moves.",
                gizmoColor: new Color(0.95f, 0.35f, 0.2f, 0.28f));

            // 预设路径点 WP_0 -> WP_1 -> WP_2
            Transform[] waypoints = new Transform[3];
            waypoints[0] = CreateAnchor("WP_0", zone3.transform, new Vector3(0f, 0f, 19.5f));
            waypoints[1] = CreateAnchor("WP_1", zone3.transform, new Vector3(-2.2f, 0f, 16.0f));
            waypoints[2] = CreateAnchor("WP_2", zone3.transform, new Vector3(0.4f, 0f, 12.8f));

            // 木头人黑影实体
            GameObject shadowRoot = new GameObject("WeepingShadow_Statue");
            shadowRoot.transform.SetParent(zone3.transform, false);
            shadowRoot.transform.position = new Vector3(0f, 0f, 23.0f);
            shadowRoot.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            GameObject body = CreateBox("StatueBody", shadowRoot.transform, new Vector3(0f, 1.15f, 0f), new Vector3(0.7f, 2.3f, 0.45f), shadowMat);
            UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>());
            GameObject eyeL = CreateBox("StatueEyeL", shadowRoot.transform, new Vector3(-0.14f, 1.85f, 0.24f), new Vector3(0.09f, 0.06f, 0.04f), redMat);
            UnityEngine.Object.DestroyImmediate(eyeL.GetComponent<Collider>());
            GameObject eyeR = CreateBox("StatueEyeR", shadowRoot.transform, new Vector3(0.14f, 1.85f, 0.24f), new Vector3(0.09f, 0.06f, 0.04f), redMat);
            UnityEngine.Object.DestroyImmediate(eyeR.GetComponent<Collider>());

            WeepingShadow shadow = shadowRoot.AddComponent<WeepingShadow>();
            SerializedObject so = new SerializedObject(shadow);
            so.FindProperty("_activeOnStart").boolValue = false;
            so.FindProperty("_autoActivateOnStage").boolValue = true;
            so.FindProperty("_activationStage").enumValueIndex = GetEnumPropertyIndex(
                so.FindProperty("_activationStage"),
                StoryStage.Stage05_FakeJumpscareAndStatue.ToString());
            so.FindProperty("_playerCamera").objectReferenceValue = mainCamera;
            so.FindProperty("_playerFlashlight").objectReferenceValue = flashlightSpot;
            so.FindProperty("_playerTarget").objectReferenceValue = playerTransform;
            so.FindProperty("_moveSpeed").floatValue = 3.0f;

            SerializedProperty wpProp = so.FindProperty("_waypoints");
            wpProp.arraySize = waypoints.Length;
            for (int i = 0; i < waypoints.Length; i++)
            {
                wpProp.GetArrayElementAtIndex(i).objectReferenceValue = waypoints[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            return shadow;
        }

        private static LoopCorridorPortal BuildZone4PtLoopCorridor(
            Material wallMat,
            Material frameNormalMat,
            Material frameDistortedMat,
            Material shadowMat,
            Material redMat,
            Material doorUnlockedMat)
        {
            GameObject zone4 = new GameObject("Zone4_PTLoopCorridor");

            // P.T. 狭长走廊墙体 (x: -2.4..+2.4, z: 26..44)
            CreateBox("Corridor_WallLeft", zone4.transform, new Vector3(-2.4f, 2f, 35f), new Vector3(0.35f, 4f, 18f), wallMat);
            CreateBox("Corridor_WallRight", zone4.transform, new Vector3(2.4f, 2f, 35f), new Vector3(0.35f, 4f, 18f), wallMat);

            Transform startAnchor = CreateAnchor("CorridorStartAnchor", zone4.transform, new Vector3(0f, 0f, 28.5f));

            // 墙面挂画相框（第 1 次循环替换材质）
            GameObject pictureFrame = CreateBox("LoopProp_PictureFrame", zone4.transform, new Vector3(-2.18f, 1.7f, 34.5f), new Vector3(0.08f, 1.1f, 0.9f), frameNormalMat);
            Renderer frameRenderer = pictureFrame.GetComponent<Renderer>();

            // 第 2 次循环出现的诡异剪影
            GameObject loop2Shadow = CreateBox("Loop2_EerieSilhouette", zone4.transform, new Vector3(1.5f, 1.2f, 37.0f), new Vector3(0.55f, 2.4f, 0.35f), shadowMat);
            loop2Shadow.SetActive(false);

            // 第 3 次循环才解锁的房门（红门封锁 -> 绿框放行）
            GameObject lockedBlocker = CreateBox("BedroomDoor_LockedBlocker", zone4.transform, new Vector3(0f, 1.5f, 43.8f), new Vector3(4.5f, 3.0f, 0.3f), redMat);

            GameObject unlockedFrameRoot = new GameObject("BedroomDoor_UnlockedArch");
            unlockedFrameRoot.transform.SetParent(zone4.transform, false);
            CreateBox("UnlockedJambL", unlockedFrameRoot.transform, new Vector3(-1.7f, 1.5f, 43.8f), new Vector3(1.0f, 3.0f, 0.3f), doorUnlockedMat);
            CreateBox("UnlockedJambR", unlockedFrameRoot.transform, new Vector3(1.7f, 1.5f, 43.8f), new Vector3(1.0f, 3.0f, 0.3f), doorUnlockedMat);
            unlockedFrameRoot.SetActive(false);

            // 走廊尽头传送门触发器（根节点贴地 y=0，与 CorridorStartAnchor 等高）
            GameObject portalObj = new GameObject("LoopCorridorPortal");
            portalObj.transform.SetParent(zone4.transform, false);
            portalObj.transform.position = new Vector3(0f, 0f, 42.0f);
            BoxCollider portalCol = portalObj.AddComponent<BoxCollider>();
            portalCol.isTrigger = true;
            portalCol.center = new Vector3(0f, 1.5f, 0f);
            portalCol.size = new Vector3(4.2f, 3.0f, 1.0f);

            LoopCorridorPortal portal = portalObj.AddComponent<LoopCorridorPortal>();
            SerializedObject so = new SerializedObject(portal);
            so.FindProperty("_corridorStartAnchor").objectReferenceValue = startAnchor;
            so.FindProperty("_requiredLoopCount").intValue = 3;
            so.FindProperty("_lockedDoorBlocker").objectReferenceValue = lockedBlocker;
            so.FindProperty("_unlockedDoorObject").objectReferenceValue = unlockedFrameRoot;
            so.FindProperty("_advanceStageOnUnlock").boolValue = false;

            SerializedProperty variantsProp = so.FindProperty("_loopVariants");
            variantsProp.arraySize = 2;

            // Loop 1: 替换画框材质
            SerializedProperty v1 = variantsProp.GetArrayElementAtIndex(0);
            v1.FindPropertyRelative("triggerAtLoopCount").intValue = 1;
            v1.FindPropertyRelative("targetRenderer").objectReferenceValue = frameRenderer;
            v1.FindPropertyRelative("materialIndex").intValue = 0;
            v1.FindPropertyRelative("replacementMaterial").objectReferenceValue = frameDistortedMat;

            // Loop 2: 激活走廊侧影
            SerializedProperty v2 = variantsProp.GetArrayElementAtIndex(1);
            v2.FindPropertyRelative("triggerAtLoopCount").intValue = 2;
            SerializedProperty v2Enable = v2.FindPropertyRelative("objectsToEnable");
            v2Enable.arraySize = 1;
            v2Enable.GetArrayElementAtIndex(0).objectReferenceValue = loop2Shadow;

            so.ApplyModifiedPropertiesWithoutUndo();
            return portal;
        }

        private static FinaleWardrobe BuildZone5FinaleBedroom(
            int interactableLayer,
            Material wallMat,
            Material accentMat,
            Material redMat,
            Transform cameraShakeTarget,
            SanityVolumeController sanityController,
            EndingPanelUI endingPanelUI)
        {
            GameObject zone5 = new GameObject("Zone5_FinaleBedroom");

            // 走入终局卧室立即开启 15s 撞门倒计时
            CreateStageTrigger(
                "Trigger_EnterZone5_Finale15s",
                zone5.transform,
                new Vector3(0f, 1.5f, 45.4f),
                new Vector3(4.5f, 3f, 1.0f),
                requireSpecific: false,
                requiredStage: StoryStage.Stage06_PTLoopCorridor,
                advanceStage: true,
                useExplicitTarget: true,
                targetStage: StoryStage.Stage07_Finale,
                startFinaleOnStage07: true,
                monologue: "Something is banging on the door! Push the wardrobe [E] or hold back for 15s!",
                gizmoColor: new Color(1f, 0.45f, 0.15f, 0.30f));

            // 终局房门（实体碰撞体，接受大衣柜撞击）
            CreateBox("Bedroom_OuterDoor", zone5.transform, new Vector3(0f, 1.5f, 52.8f), new Vector3(2.2f, 3.0f, 0.3f), redMat);
            CreateBox("Bedroom_WallL", zone5.transform, new Vector3(-4.0f, 2f, 52.8f), new Vector3(5.8f, 4f, 0.3f), wallMat);
            CreateBox("Bedroom_WallR", zone5.transform, new Vector3(4.0f, 2f, 52.8f), new Vector3(5.8f, 4f, 0.3f), wallMat);

            // 大衣柜与前向推倒参考方向
            GameObject pushDirAnchor = new GameObject("WardrobePushDirRef");
            pushDirAnchor.transform.SetParent(zone5.transform, false);
            pushDirAnchor.transform.position = new Vector3(0f, 0f, 49.4f);
            pushDirAnchor.transform.rotation = Quaternion.identity;

            GameObject wardrobeObj = CreateBox("Interactable_FinaleWardrobe", zone5.transform, new Vector3(0f, 1.1f, 49.4f), new Vector3(1.5f, 2.2f, 0.8f), accentMat);
            wardrobeObj.layer = interactableLayer;

            Rigidbody rb = wardrobeObj.AddComponent<Rigidbody>();
            rb.mass = 30f;
            rb.isKinematic = true;

            AudioSource doorAudio = wardrobeObj.AddComponent<AudioSource>();
            doorAudio.playOnAwake = false;

            FinaleWardrobe finaleWardrobe = wardrobeObj.AddComponent<FinaleWardrobe>();
            SerializedObject so = new SerializedObject(finaleWardrobe);
            so.FindProperty("_countdownDuration").floatValue = 15f;
            so.FindProperty("_autoStartOnStage07").boolValue = true;
            so.FindProperty("_pushPromptText").stringValue = "[E] Push Wardrobe Against Door";
            so.FindProperty("_wardrobeRigidbody").objectReferenceValue = rb;
            so.FindProperty("_pushDirectionReference").objectReferenceValue = pushDirAnchor.transform;
            so.FindProperty("_pushImpulse").floatValue = 220f;
            so.FindProperty("_toppleTorque").vector3Value = new Vector3(45f, 0f, 0f);
            so.FindProperty("_doorAudioSource").objectReferenceValue = doorAudio;
            so.FindProperty("_cameraShakeTarget").objectReferenceValue = cameraShakeTarget;
            so.FindProperty("_sanityVolumeController").objectReferenceValue = sanityController;
            so.FindProperty("_endingPanelUI").objectReferenceValue = endingPanelUI;
            so.FindProperty("_endingPanelDelay").floatValue = 1.8f;
            so.ApplyModifiedPropertiesWithoutUndo();

            return finaleWardrobe;
        }

        private static void BuildEventSystem()
        {
            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<InputSystemUIInputModule>();
        }

        private static void BuildUiCanvas(
            TMP_FontAsset fontAsset,
            out ClueReaderUI clueReaderUI,
            out EndingPanelUI endingPanelUI)
        {
            GameObject canvasObj = new GameObject("UI_Canvas");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            // 1. SubtitlesUI
            GameObject subRoot = new GameObject("SubtitlesUI");
            subRoot.transform.SetParent(canvasObj.transform, false);
            RectTransform subRootRect = subRoot.AddComponent<RectTransform>();
            SetAnchoredRect(subRootRect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 64f), new Vector2(1060f, 92f));
            CanvasGroup subGroup = subRoot.AddComponent<CanvasGroup>();

            GameObject subBg = CreateUiPanel("Background", subRoot.transform, new Color(0f, 0f, 0f, 0.72f));
            StretchFull(subBg.GetComponent<RectTransform>());
            TMP_Text subText = CreateTmpText("SubtitleText", subBg.transform, fontAsset, 26, TextAlignmentOptions.Center, Color.white);
            StretchFull(subText.rectTransform);
            subText.rectTransform.offsetMin = new Vector2(28f, 12f);
            subText.rectTransform.offsetMax = new Vector2(-28f, -12f);

            SubtitlesUI subtitlesUI = subRoot.AddComponent<SubtitlesUI>();
            SerializedObject subSo = new SerializedObject(subtitlesUI);
            subSo.FindProperty("_canvasGroup").objectReferenceValue = subGroup;
            subSo.FindProperty("_subtitleText").objectReferenceValue = subText;
            subSo.FindProperty("_backgroundRoot").objectReferenceValue = subBg;
            subSo.FindProperty("_enableTypewriter").boolValue = true;
            subSo.ApplyModifiedPropertiesWithoutUndo();

            // 2. ClueReaderUI
            GameObject readerObj = new GameObject("ClueReaderUI");
            readerObj.transform.SetParent(canvasObj.transform, false);
            StretchFull(readerObj.AddComponent<RectTransform>());

            GameObject readerPanel = CreateUiPanel("ReaderPanel", readerObj.transform, new Color(0.03f, 0.03f, 0.04f, 0.88f));
            SetAnchoredRect(readerPanel.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780f, 540f));
            CanvasGroup readerGroup = readerPanel.AddComponent<CanvasGroup>();

            TMP_Text sideText = CreateTmpText("SideIndicatorText", readerPanel.transform, fontAsset, 20, TextAlignmentOptions.TopRight, new Color(0.75f, 0.85f, 0.95f));
            SetAnchoredRect(sideText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(-72f, 32f));

            TMP_Text titleText = CreateTmpText("TitleText", readerPanel.transform, fontAsset, 32, TextAlignmentOptions.TopLeft, new Color(1f, 0.90f, 0.58f));
            SetAnchoredRect(titleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(-72f, 48f));

            TMP_Text bodyText = CreateTmpText("BodyText", readerPanel.transform, fontAsset, 25, TextAlignmentOptions.TopLeft, Color.white);
            StretchFull(bodyText.rectTransform);
            bodyText.rectTransform.offsetMin = new Vector2(40f, 106f);
            bodyText.rectTransform.offsetMax = new Vector2(-40f, -92f);

            Button flipBtn = CreateUiButton("FlipButton", readerPanel.transform, fontAsset, "[F] Flip", new Color(0.20f, 0.25f, 0.30f, 1f), out TMP_Text flipLabel);
            SetAnchoredRect(flipBtn.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 28f), new Vector2(210f, 52f));

            Button closeBtn = CreateUiButton("CloseButton", readerPanel.transform, fontAsset, "[Esc / E] Close", new Color(0.30f, 0.16f, 0.16f, 1f), out TMP_Text _);
            SetAnchoredRect(closeBtn.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40f, 28f), new Vector2(230f, 52f));

            clueReaderUI = readerObj.AddComponent<ClueReaderUI>();
            SerializedObject readerSo = new SerializedObject(clueReaderUI);
            readerSo.FindProperty("_panelRoot").objectReferenceValue = readerPanel;
            readerSo.FindProperty("_canvasGroup").objectReferenceValue = readerGroup;
            readerSo.FindProperty("_titleText").objectReferenceValue = titleText;
            readerSo.FindProperty("_bodyText").objectReferenceValue = bodyText;
            readerSo.FindProperty("_sideIndicatorText").objectReferenceValue = sideText;
            readerSo.FindProperty("_flipButtonLabel").objectReferenceValue = flipLabel;
            readerSo.FindProperty("_flipButton").objectReferenceValue = flipBtn;
            readerSo.FindProperty("_closeButton").objectReferenceValue = closeBtn;
            readerSo.ApplyModifiedPropertiesWithoutUndo();

            // 3. EndingPanelUI
            GameObject endingObj = new GameObject("EndingPanelUI");
            endingObj.transform.SetParent(canvasObj.transform, false);
            StretchFull(endingObj.AddComponent<RectTransform>());

            GameObject endingPanel = CreateUiPanel("EndingPanel", endingObj.transform, new Color(0.02f, 0.02f, 0.03f, 0.88f));
            StretchFull(endingPanel.GetComponent<RectTransform>());
            CanvasGroup endingGroup = endingPanel.AddComponent<CanvasGroup>();

            TMP_Text endTitle = CreateTmpText("EndingTitleText", endingPanel.transform, fontAsset, 54, TextAlignmentOptions.Center, new Color(1f, 0.90f, 0.56f));
            SetAnchoredRect(endTitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 145f), new Vector2(900f, 80f));

            TMP_Text endDesc = CreateTmpText("EndingDescriptionText", endingPanel.transform, fontAsset, 28, TextAlignmentOptions.Center, Color.white);
            SetAnchoredRect(endDesc.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(860f, 130f));

            TMP_Text clueProgress = CreateTmpText("ClueProgressText", endingPanel.transform, fontAsset, 30, TextAlignmentOptions.Center, new Color(0.75f, 0.92f, 1f));
            SetAnchoredRect(clueProgress.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -70f), new Vector2(640f, 48f));

            Button replayBtn = CreateUiButton("ReplayButton", endingPanel.transform, fontAsset, "Replay Scene", new Color(0.20f, 0.34f, 0.24f, 1f), out TMP_Text _);
            SetAnchoredRect(replayBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -155f), new Vector2(260f, 58f));

            endingPanelUI = endingObj.AddComponent<EndingPanelUI>();
            SerializedObject endSo = new SerializedObject(endingPanelUI);
            endSo.FindProperty("_panelRoot").objectReferenceValue = endingPanel;
            endSo.FindProperty("_canvasGroup").objectReferenceValue = endingGroup;
            endSo.FindProperty("_endingTitleText").objectReferenceValue = endTitle;
            endSo.FindProperty("_endingDescriptionText").objectReferenceValue = endDesc;
            endSo.FindProperty("_clueProgressText").objectReferenceValue = clueProgress;
            endSo.FindProperty("_replayButton").objectReferenceValue = replayBtn;
            endSo.FindProperty("_badEndingTitle").stringValue = "BAD ENDING: RETURN TO WINDMILL TOWN";
            endSo.FindProperty("_badEndingDescription").stringValue = "You blocked the door before seeing who was outside. The warm illusion swallows you again.";
            endSo.FindProperty("_goodEndingTitle").stringValue = "TRUE ENDING: THE LIGHT OUTSIDE THE DOOR";
            endSo.FindProperty("_goodEndingDescription").stringValue = "You resisted the panic. As the door opens, morning sunlight breaks through the dark house.";
            endSo.FindProperty("_totalCoreClues").intValue = 6;
            endSo.FindProperty("_clueProgressFormat").stringValue = "True Clues Discovered: {0} / {1}";
            endSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildPlayerRig(
            int interactableLayer,
            RenderTexture monitorRt,
            Texture2D staticNoiseTex,
            Material phoneScreenMat,
            Material phoneBodyMat,
            List<HorrorGame.Player.SecurityCameraFeed> cameraFeeds,
            out Transform playerTransform,
            out Camera mainCam,
            out Light flashlightSpot,
            out PhoneMonitorController phoneController,
            out GymBatch3OverlayHUD overlayHud)
        {
            GameObject playerObj = new GameObject("Player");
            playerObj.tag = "Player";
            playerObj.transform.position = new Vector3(0f, 0f, -2.5f);
            playerObj.transform.rotation = Quaternion.identity;
            playerTransform = playerObj.transform;

            CharacterController cc = playerObj.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, 0.9f, 0f);

            GameObject cameraPivot = new GameObject("CameraPivot");
            cameraPivot.transform.SetParent(playerObj.transform, false);
            cameraPivot.transform.localPosition = new Vector3(0f, 1.6f, 0f);

            GameObject mainCamObj = new GameObject("Main Camera");
            mainCamObj.tag = "MainCamera";
            mainCamObj.transform.SetParent(cameraPivot.transform, false);
            mainCam = mainCamObj.AddComponent<Camera>();
            mainCam.clearFlags = CameraClearFlags.SolidColor;
            mainCam.backgroundColor = Color.black;
            mainCam.nearClipPlane = 0.05f;
            mainCam.fieldOfView = 65f;
            mainCamObj.AddComponent<AudioListener>();

            UniversalAdditionalCameraData urpCamData = mainCamObj.AddComponent<UniversalAdditionalCameraData>();
            urpCamData.renderPostProcessing = true;

            // 玩家手电筒（SpotLight，挂于主摄像机下，并与 WeepingShadow 联动）
            GameObject flashObj = new GameObject("FlashlightSpot");
            flashObj.transform.SetParent(mainCamObj.transform, false);
            flashObj.transform.localPosition = new Vector3(0.16f, -0.10f, 0.1f);
            flashlightSpot = flashObj.AddComponent<Light>();
            flashlightSpot.type = LightType.Spot;
            flashlightSpot.color = new Color(1f, 0.95f, 0.84f);
            flashlightSpot.range = 24f;
            flashlightSpot.spotAngle = 54f;
            flashlightSpot.innerSpotAngle = 28f;
            flashlightSpot.intensity = 6.5f;
            flashlightSpot.shadows = LightShadows.Soft;

            FlashlightController flashlightController = playerObj.AddComponent<FlashlightController>();
            SerializedObject flashSo = new SerializedObject(flashlightController);
            flashSo.FindProperty("_flashlight").objectReferenceValue = flashlightSpot;
            flashSo.FindProperty("_startOn").boolValue = true;
            flashSo.ApplyModifiedPropertiesWithoutUndo();

            // 3D 手机模型与锚点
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

            GameObject phoneScreen = GameObject.CreatePrimitive(PrimitiveType.Quad);
            phoneScreen.name = "PhoneScreen";
            phoneScreen.transform.SetParent(phoneRoot.transform, false);
            phoneScreen.transform.localPosition = new Vector3(0f, 0.004f, -0.007f);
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
            screenLight.color = new Color(0.72f, 0.90f, 1f);
            screenLight.enabled = false;

            FirstPersonController fpc = playerObj.AddComponent<FirstPersonController>();
            SerializedObject fpcSo = new SerializedObject(fpc);
            fpcSo.FindProperty("_cameraPivot").objectReferenceValue = cameraPivot.transform;
            fpcSo.ApplyModifiedPropertiesWithoutUndo();

            phoneController = playerObj.AddComponent<PhoneMonitorController>();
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

            overlayHud = playerObj.AddComponent<GymBatch3OverlayHUD>();
            SerializedObject hudSo = new SerializedObject(overlayHud);
            hudSo.FindProperty("_playerController").objectReferenceValue = fpc;
            hudSo.FindProperty("_playerInteraction").objectReferenceValue = interaction;
            hudSo.FindProperty("_phoneMonitor").objectReferenceValue = phoneController;
            hudSo.FindProperty("_flashlight").objectReferenceValue = flashlightController;
            hudSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BindPhoneToClueReader(ClueReaderUI clueReaderUI, PhoneMonitorController phoneController)
        {
            if (clueReaderUI == null || phoneController == null)
            {
                return;
            }

            SerializedObject so = new SerializedObject(clueReaderUI);
            so.FindProperty("_phoneMonitor").objectReferenceValue = phoneController;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateCluePedestal(
            string pedestalName,
            string clueName,
            Transform parent,
            Vector3 worldPos,
            int interactableLayer,
            Material accentMat,
            ClueDataSO clueData,
            ClueReaderUI clueReaderUI)
        {
            CreateBox(pedestalName, parent, worldPos + new Vector3(0f, 0.45f, 0f), new Vector3(0.8f, 0.9f, 0.8f), null);

            GameObject paperObj = CreateBox(clueName, parent, worldPos + new Vector3(0f, 0.93f, 0f), new Vector3(0.38f, 0.04f, 0.28f), accentMat);
            paperObj.transform.rotation = Quaternion.Euler(0f, 18f, 0f);
            paperObj.layer = interactableLayer;

            ClueItem clueItem = paperObj.AddComponent<ClueItem>();
            SerializedObject so = new SerializedObject(clueItem);
            so.FindProperty("_clueData").objectReferenceValue = clueData;
            so.FindProperty("_clueReaderUI").objectReferenceValue = clueReaderUI;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateStageTrigger(
            string name,
            Transform parent,
            Vector3 position,
            Vector3 boxSize,
            bool requireSpecific,
            StoryStage requiredStage,
            bool advanceStage,
            bool useExplicitTarget,
            StoryStage targetStage,
            bool startFinaleOnStage07,
            string monologue,
            Color gizmoColor)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.position = position;

            BoxCollider box = obj.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = boxSize;

            StageTriggerZone zone = obj.AddComponent<StageTriggerZone>();
            SerializedObject so = new SerializedObject(zone);
            so.FindProperty("_requireSpecificStage").boolValue = requireSpecific;
            so.FindProperty("_requiredStage").enumValueIndex = GetEnumPropertyIndex(
                so.FindProperty("_requiredStage"),
                requiredStage.ToString());
            so.FindProperty("_advanceStageOnTrigger").boolValue = advanceStage;
            so.FindProperty("_useExplicitTargetStage").boolValue = useExplicitTarget;
            so.FindProperty("_targetStage").enumValueIndex = GetEnumPropertyIndex(
                so.FindProperty("_targetStage"),
                targetStage.ToString());
            so.FindProperty("_startFinaleCountdownOnStage07").boolValue = startFinaleOnStage07;
            so.FindProperty("_triggerOnce").boolValue = true;
            so.FindProperty("_monologueText").stringValue = monologue;
            so.FindProperty("_monologueDuration").floatValue = 4.5f;
            so.FindProperty("_gizmoColor").colorValue = gizmoColor;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Transform CreateAnchor(string name, Transform parent, Vector3 worldPos)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            return go.transform;
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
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

        private static void CreatePointLight(string name, Vector3 pos, Color color, float range, float intensity)
        {
            GameObject go = new GameObject(name);
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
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

        private static Material CreateOrUpdatePs1RetroMaterial()
        {
            Shader shader = Shader.Find(Ps1ShaderName);
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(Ps1MaterialPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "Mat_PS1Retro" };
                AssetDatabase.CreateAsset(mat, Ps1MaterialPath);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_RetroIntensity")) mat.SetFloat("_RetroIntensity", 1.0f);
            if (mat.HasProperty("_TargetVerticalResolution")) mat.SetFloat("_TargetVerticalResolution", 240f);
            if (mat.HasProperty("_ColorSteps")) mat.SetFloat("_ColorSteps", 12f);
            if (mat.HasProperty("_DitherStrength")) mat.SetFloat("_DitherStrength", 0.45f);
            if (mat.HasProperty("_ScanlineIntensity")) mat.SetFloat("_ScanlineIntensity", 0.12f);
            if (mat.HasProperty("_NoiseIntensity")) mat.SetFloat("_NoiseIntensity", 0.04f);
            if (mat.HasProperty("_NoiseSpeed")) mat.SetFloat("_NoiseSpeed", 16f);
            if (mat.HasProperty("_ChromaticShift")) mat.SetFloat("_ChromaticShift", 0.0006f);
            if (mat.HasProperty("_VignetteIntensity")) mat.SetFloat("_VignetteIntensity", 0.38f);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureFullScreenPassOnRenderer(string rendererAssetPath, Material passMaterial)
        {
            UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererAssetPath);
            if (rendererData == null)
            {
                return;
            }

            FullScreenPassRendererFeature existingFeature = null;
            List<ScriptableRendererFeature> features = rendererData.rendererFeatures;
            for (int i = 0; i < features.Count; i++)
            {
                if (features[i] is FullScreenPassRendererFeature fs && fs.name == Ps1FeatureName)
                {
                    existingFeature = fs;
                    break;
                }
            }

            if (existingFeature == null)
            {
                existingFeature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                existingFeature.name = Ps1FeatureName;
                existingFeature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing;
                existingFeature.fetchColorBuffer = true;
                existingFeature.passMaterial = passMaterial;

                AssetDatabase.AddObjectToAsset(existingFeature, rendererData);
                AssetDatabase.SaveAssets();

                if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(existingFeature, out string _, out long localId))
                {
                    SerializedObject rendererSo = new SerializedObject(rendererData);
                    SerializedProperty featuresProp = rendererSo.FindProperty("m_RendererFeatures");
                    SerializedProperty mapProp = rendererSo.FindProperty("m_RendererFeatureMap");

                    if (featuresProp != null && mapProp != null)
                    {
                        int newIdx = featuresProp.arraySize;
                        featuresProp.InsertArrayElementAtIndex(newIdx);
                        featuresProp.GetArrayElementAtIndex(newIdx).objectReferenceValue = existingFeature;

                        int mapIdx = mapProp.arraySize;
                        mapProp.InsertArrayElementAtIndex(mapIdx);
                        mapProp.GetArrayElementAtIndex(mapIdx).longValue = localId;

                        rendererSo.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
            }
            else
            {
                existingFeature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing;
                existingFeature.fetchColorBuffer = true;
                existingFeature.passMaterial = passMaterial;
                existingFeature.SetActive(true);
                EditorUtility.SetDirty(existingFeature);
            }

            rendererData.SetDirty();
            EditorUtility.SetDirty(rendererData);
        }

        private static TMP_FontAsset ResolveOrCreateDynamicTmpFont()
        {
            if (Resources.Load<TMP_Settings>("TMP Settings") != null && TMP_Settings.defaultFontAsset != null)
            {
                return TMP_Settings.defaultFontAsset;
            }

            string[] existingFontGuids = AssetDatabase.FindAssets("t:TMP_FontAsset");
            if (existingFontGuids != null && existingFontGuids.Length > 0)
            {
                string firstPath = AssetDatabase.GUIDToAssetPath(existingFontGuids[0]);
                TMP_FontAsset projectFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(firstPath);
                if (projectFont != null)
                {
                    return projectFont;
                }
            }

            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DynamicFontPath);
            if (existing != null)
            {
                return existing;
            }

            Font osFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Arial", "Microsoft YaHei" }, 32);
            TMP_FontAsset dynamicFont = osFont != null ? TMP_FontAsset.CreateFontAsset(osFont) : null;
            if (dynamicFont == null)
            {
                return null;
            }

            dynamicFont.name = "Font_GymDynamicSDF";
            dynamicFont.atlasPopulationMode = AtlasPopulationMode.Dynamic;

            AssetDatabase.CreateAsset(dynamicFont, DynamicFontPath);
            if (dynamicFont.material != null)
            {
                dynamicFont.material.name = "Font_GymDynamicSDF_Mat";
                AssetDatabase.AddObjectToAsset(dynamicFont.material, dynamicFont);
            }
            if (dynamicFont.atlasTexture != null)
            {
                dynamicFont.atlasTexture.name = "Font_GymDynamicSDF_Atlas";
                AssetDatabase.AddObjectToAsset(dynamicFont.atlasTexture, dynamicFont);
            }

            EditorUtility.SetDirty(dynamicFont);
            AssetDatabase.SaveAssets();
            return dynamicFont;
        }

        private static ClueDataSO CreateOrLoadClueData(
            string assetPath,
            string clueId,
            string title,
            string surfaceText,
            string backText,
            string monologue)
        {
            ClueDataSO clue = AssetDatabase.LoadAssetAtPath<ClueDataSO>(assetPath);
            if (clue == null)
            {
                clue = ScriptableObject.CreateInstance<ClueDataSO>();
                AssetDatabase.CreateAsset(clue, assetPath);
            }

            SerializedObject so = new SerializedObject(clue);
            so.FindProperty("_clueId").stringValue = clueId;
            so.FindProperty("_clueTitle").stringValue = title;
            so.FindProperty("_countsAsCoreClue").boolValue = true;
            so.FindProperty("_surfaceHorrorText").stringValue = surfaceText;
            so.FindProperty("_backTruthText").stringValue = backText;
            so.FindProperty("_onReadMonologue").stringValue = monologue;
            so.FindProperty("_onReadMonologueDuration").floatValue = 4.5f;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(clue);
            return clue;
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
                mat = new Material(shader) { name = "Mat_PhoneScreen" };
                AssetDatabase.CreateAsset(mat, PhoneScreenMaterialPath);
            }

            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", monitorRt);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", monitorRt);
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
                mat = new Material(shader) { name = assetName };
                AssetDatabase.CreateAsset(mat, path);
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject CreateUiPanel(string name, Transform parent, Color backgroundColor)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            Image img = go.AddComponent<Image>();
            img.color = backgroundColor;
            return go;
        }

        private static TMP_Text CreateTmpText(
            string name,
            Transform parent,
            TMP_FontAsset font,
            float fontSize,
            TextAlignmentOptions alignment,
            Color color)
        {
            GameObject go = new GameObject(name);
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (font != null)
            {
                tmp.font = font;
            }
            tmp.fontSize = fontSize;
            tmp.alignment = alignment;
            tmp.color = color;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            go.SetActive(true);
            return tmp;
        }

        private static Button CreateUiButton(
            string name,
            Transform parent,
            TMP_FontAsset font,
            string label,
            Color bgColor,
            out TMP_Text labelTmp)
        {
            GameObject go = CreateUiPanel(name, parent, bgColor);
            Button btn = go.AddComponent<Button>();

            labelTmp = CreateTmpText("Label", go.transform, font, 22, TextAlignmentOptions.Center, Color.white);
            labelTmp.text = label;
            StretchFull(labelTmp.rectTransform);

            return btn;
        }

        private static void StretchFull(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void SetAnchoredRect(
            RectTransform rect,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 sizeDelta)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = sizeDelta;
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
                if (string.Equals(names[i], enumName, System.StringComparison.Ordinal))
                {
                    return i;
                }
            }
            return 0;
        }
    }
}
