using System;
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
    /// 一键生成第 2 批全系统验证白模场景（Assets/_Project/Scenes/Gym_Batch2_Verify.unity）：
    /// 自动配置 PS1 后处理材质与 URP FullScreenPass、SanityVolumeController、2 份双面线索 SO、
    /// ClueReaderUI + SubtitlesUI 画布，以及从序幕风车镇 -> 黑暗之家 -> 好/坏结局的 3 段线性验证跑道。
    /// </summary>
    public static class Batch2VerifySceneBuilder
    {
        private const string ScenesFolder = "Assets/_Project/Scenes";
        private const string MaterialsFolder = "Assets/_Project/Materials";
        private const string DataFolder = "Assets/_Project/ScriptableObjects";
        private const string ScenePath = ScenesFolder + "/Gym_Batch2_Verify.unity";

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

        [MenuItem("Tools/HorrorGame/Build Gym_Batch2_Verify Scene")]
        public static void BuildBatch2VerifyScene()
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
            Material prologueMat = CreateOrUpdateLitMaterial("Mat_GymPrologueWarm", new Color(0.95f, 0.78f, 0.34f));
            Material darkAccentMat = CreateOrUpdateLitMaterial("Mat_GymDarkAccent", new Color(0.32f, 0.56f, 0.68f));
            Material goodGateMat = CreateOrUpdateLitMaterial("Mat_GymGoodGate", new Color(0.92f, 0.96f, 0.88f));
            Material badGateMat = CreateOrUpdateLitMaterial("Mat_GymBadGate", new Color(0.86f, 0.26f, 0.22f));
            Material phoneBodyMat = CreateOrUpdateLitMaterial("Mat_GymPhoneBody", new Color(0.08f, 0.08f, 0.10f));
            Material cctvTargetMat = CreateOrUpdateLitMaterial("Mat_GymCctvTarget", new Color(0.78f, 0.20f, 0.24f));

            ClueDataSO clue1 = CreateOrLoadClueData(
                Clue1Path,
                "CLUE_VERIFY_01",
                "Hospital Intake Note",
                "PATIENT #17 ADMITTED AT 03:15 AM.\nDO NOT TRUST THE WINDMILL BELLS.",
                "BACKSIDE NOTE (FAINT PENCIL):\nThe bells are only the speaker outside Ward 4B. Do not push the door when the pounding starts.",
                "Wait... the dates on the back do not match my memory.");

            ClueDataSO clue2 = CreateOrLoadClueData(
                Clue2Path,
                "CLUE_VERIFY_02",
                "Ward 4B Memo",
                "IT IS SCRATCHING AT THE WARDROBE.\nBLOCK THE DOOR BEFORE IT ENTERS!",
                "BACKSIDE NOTE (NURSE HANDWRITING):\nThe knocking outside is the rescue team. Restraint is the only way out.",
                "Someone was trying to keep the door open, not break in.");

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            SetupLighting();
            BuildGameDirector();
            BuildSanityVolumeController(ps1RetroMat);

            BuildThreeZoneEnvironment(floorMat, wallMat, prologueMat, darkAccentMat, goodGateMat, badGateMat);
            List<HorrorGame.Player.SecurityCameraFeed> cameraFeeds = BuildCctvFeeds(cctvTargetMat);

            BuildEventSystem();
            BuildUiCanvas(uiFont, out ClueReaderUI clueReaderUI, out PhoneMonitorController dummyPhoneRef);
            _ = dummyPhoneRef;

            BuildPlayerRig(
                interactableLayer,
                monitorRt,
                staticNoiseTex,
                phoneScreenMat,
                phoneBodyMat,
                cameraFeeds,
                out PhoneMonitorController phoneController);

            BindPhoneToClueReader(clueReaderUI, phoneController);

            BuildCluePedestals(interactableLayer, prologueMat, clue1, clue2, clueReaderUI);
            BuildStageTriggerZones();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            SceneAsset savedScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            if (savedScene != null)
            {
                EditorGUIUtility.PingObject(savedScene);
            }

            Debug.Log(
                $"[Batch2VerifySceneBuilder] Built '{ScenePath}' and configured PS1 FullScreenPass on PC_Renderer/Mobile_Renderer. Press Play to verify!");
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

            GameObject dirLightObj = new GameObject("Directional Light");
            Light dirLight = dirLightObj.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(0.95f, 0.94f, 0.90f);
            dirLight.intensity = 0.95f;
            dirLightObj.transform.rotation = Quaternion.Euler(46f, -32f, 0f);
            dirLight.enabled = false;
            dirLightObj.SetActive(false);

            // 序幕区暖黄强光（用于验证风车镇 Bloom 泛光）
            CreatePointLight("Light_Zone1_PrologueWarm", new Vector3(0f, 3.2f, -7f), new Color(1f, 0.84f, 0.42f), 14f, 4.5f);
            // 正篇黑暗区冷微光
            CreatePointLight("Light_Zone2_DarkHouse", new Vector3(0f, 3.2f, 5f), new Color(0.55f, 0.75f, 0.95f), 14f, 2.2f);
            // 终局分叉区灯光
            CreatePointLight("Light_Zone3_GoodDoor", new Vector3(2.5f, 3.0f, 21f), new Color(1f, 0.98f, 0.92f), 10f, 3.2f);
            CreatePointLight("Light_Zone3_BadDoor", new Vector3(-2.5f, 3.0f, 21f), new Color(1f, 0.42f, 0.28f), 10f, 2.8f);
        }

        private static void BuildGameDirector()
        {
            GameObject directorObj = new GameObject("GameDirector");
            GameDirector director = directorObj.AddComponent<GameDirector>();

            SerializedObject so = new SerializedObject(director);
            so.FindProperty("_initialStage").enumValueIndex = GetEnumPropertyIndex(
                so.FindProperty("_initialStage"),
                StoryStage.Prologue_Windmill.ToString());
            so.FindProperty("_persistAcrossScenes").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildSanityVolumeController(Material ps1RetroMat)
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
                VisualPreset.Prologue_Windmill.ToString());
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildThreeZoneEnvironment(
            Material floorMat,
            Material wallMat,
            Material prologueMat,
            Material darkAccentMat,
            Material goodGateMat,
            Material badGateMat)
        {
            GameObject envRoot = new GameObject("Environment");

            // 贯通跑道地板与封闭天花板 (x: -7..7, z: -14..26)
            CreateBox("Floor_MainTrack", envRoot.transform, new Vector3(0f, -0.1f, 6f), new Vector3(14f, 0.2f, 40f), floorMat);
            CreateBox("Ceiling_MainTrack", envRoot.transform, new Vector3(0f, 4.1f, 6f), new Vector3(14.4f, 0.2f, 40.4f), wallMat);

            // 外围墙体
            CreateBox("Wall_West", envRoot.transform, new Vector3(-7f, 2f, 6f), new Vector3(0.4f, 4f, 40f), wallMat);
            CreateBox("Wall_East", envRoot.transform, new Vector3(7f, 2f, 6f), new Vector3(0.4f, 4f, 40f), wallMat);
            CreateBox("Wall_South", envRoot.transform, new Vector3(0f, 2f, -14f), new Vector3(14f, 4f, 0.4f), wallMat);
            CreateBox("Wall_North", envRoot.transform, new Vector3(0f, 2f, 26f), new Vector3(14f, 4f, 0.4f), wallMat);

            // Zone 1 序幕风车镇装饰柱（暖黄高光参照）
            CreateBox("Prologue_PillarLeft", envRoot.transform, new Vector3(-3.8f, 1.5f, -7f), new Vector3(0.8f, 3f, 0.8f), prologueMat);
            CreateBox("Prologue_PillarRight", envRoot.transform, new Vector3(3.8f, 1.5f, -7f), new Vector3(0.8f, 3f, 0.8f), prologueMat);

            // Zone 1 -> Zone 2 门框分隔
            CreateBox("Gate1_FrameLeft", envRoot.transform, new Vector3(-4.5f, 2f, -2f), new Vector3(5f, 4f, 0.4f), wallMat);
            CreateBox("Gate1_FrameRight", envRoot.transform, new Vector3(4.5f, 2f, -2f), new Vector3(5f, 4f, 0.4f), wallMat);

            // Zone 2 黑暗之家隔柱
            CreateBox("DarkHouse_PillarA", envRoot.transform, new Vector3(-4.2f, 2f, 5f), new Vector3(0.9f, 4f, 0.9f), darkAccentMat);
            CreateBox("DarkHouse_PillarB", envRoot.transform, new Vector3(4.2f, 2f, 5f), new Vector3(0.9f, 4f, 0.9f), darkAccentMat);

            // Zone 2 -> Zone 3 门框分隔
            CreateBox("Gate2_FrameLeft", envRoot.transform, new Vector3(-4.5f, 2f, 12f), new Vector3(5f, 4f, 0.4f), wallMat);
            CreateBox("Gate2_FrameRight", envRoot.transform, new Vector3(4.5f, 2f, 12f), new Vector3(5f, 4f, 0.4f), wallMat);

            // Zone 3 终局分叉标示门柱（左：坏结局重回风车镇；右：好结局门外的光）
            CreateBox("Zone3_CenterDivider", envRoot.transform, new Vector3(0f, 1.6f, 20.5f), new Vector3(0.5f, 3.2f, 6f), wallMat);
            CreateBox("BadEnding_GateMarker", envRoot.transform, new Vector3(-2.8f, 1.5f, 21.5f), new Vector3(2.4f, 3.0f, 0.3f), badGateMat);
            CreateBox("GoodEnding_GateMarker", envRoot.transform, new Vector3(2.8f, 1.5f, 21.5f), new Vector3(2.4f, 3.0f, 0.3f), goodGateMat);
        }

        private static List<HorrorGame.Player.SecurityCameraFeed> BuildCctvFeeds(Material cctvTargetMat)
        {
            GameObject cctvRoot = new GameObject("CCTV_System");
            List<HorrorGame.Player.SecurityCameraFeed> feeds = new List<HorrorGame.Player.SecurityCameraFeed>();

            GameObject prop1 = CreateBox("Prop_CAM01_Target", cctvRoot.transform, new Vector3(0f, 1.4f, 8.5f), new Vector3(0.65f, 0.65f, 0.65f), cctvTargetMat);
            prop1.AddComponent<GymCctvMotionProp>();
            Camera cam1 = CreateCctvCamera("CAM_01_DarkHall", cctvRoot.transform, new Vector3(-4.5f, 3.2f, 11.2f), new Vector3(0f, 1.2f, 5.5f));
            feeds.Add(new HorrorGame.Player.SecurityCameraFeed
            {
                cameraId = "CAM_01",
                displayName = "DARK_HALL",
                feedCamera = cam1,
                isUnlocked = true,
                hasSignal = true
            });

            GameObject prop2 = CreateBox("Prop_CAM02_Target", cctvRoot.transform, new Vector3(0f, 1.3f, -7f), new Vector3(0.65f, 0.65f, 0.65f), cctvTargetMat);
            prop2.AddComponent<GymCctvMotionProp>();
            Camera cam2 = CreateCctvCamera("CAM_02_PrologueYard", cctvRoot.transform, new Vector3(4.5f, 3.2f, -2.5f), new Vector3(0f, 1.0f, -8f));
            feeds.Add(new HorrorGame.Player.SecurityCameraFeed
            {
                cameraId = "CAM_02",
                displayName = "COURTYARD",
                feedCamera = cam2,
                isUnlocked = true,
                hasSignal = true
            });

            return feeds;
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
            out PhoneMonitorController unusedPhone)
        {
            unusedPhone = null;

            GameObject canvasObj = new GameObject("UI_Canvas");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();

            // 1. SubtitlesUI（底部居中独白字幕条）
            GameObject subRoot = new GameObject("SubtitlesUI");
            subRoot.transform.SetParent(canvasObj.transform, false);
            RectTransform subRootRect = subRoot.AddComponent<RectTransform>();
            subRootRect.anchorMin = new Vector2(0.5f, 0f);
            subRootRect.anchorMax = new Vector2(0.5f, 0f);
            subRootRect.pivot = new Vector2(0.5f, 0f);
            subRootRect.anchoredPosition = new Vector2(0f, 64f);
            subRootRect.sizeDelta = new Vector2(1060f, 92f);

            CanvasGroup subCanvasGroup = subRoot.AddComponent<CanvasGroup>();

            GameObject subBg = CreateUiPanel("Background", subRoot.transform, new Color(0f, 0f, 0f, 0.72f));
            StretchFull(subBg.GetComponent<RectTransform>());

            TMP_Text subText = CreateTmpText(
                "SubtitleText",
                subBg.transform,
                fontAsset,
                28,
                TextAlignmentOptions.Center,
                Color.white);
            RectTransform subTextRect = subText.rectTransform;
            StretchFull(subTextRect);
            subTextRect.offsetMin = new Vector2(28f, 12f);
            subTextRect.offsetMax = new Vector2(-28f, -12f);

            SubtitlesUI subtitlesUI = subRoot.AddComponent<SubtitlesUI>();
            SerializedObject subSo = new SerializedObject(subtitlesUI);
            subSo.FindProperty("_canvasGroup").objectReferenceValue = subCanvasGroup;
            subSo.FindProperty("_subtitleText").objectReferenceValue = subText;
            subSo.FindProperty("_backgroundRoot").objectReferenceValue = subBg;
            subSo.FindProperty("_enableTypewriter").boolValue = true;
            subSo.ApplyModifiedPropertiesWithoutUndo();

            // 2. ClueReaderUI（半透明黑底白字双面线索阅读器）
            GameObject readerObj = new GameObject("ClueReaderUI");
            readerObj.transform.SetParent(canvasObj.transform, false);
            StretchFull(readerObj.AddComponent<RectTransform>());

            GameObject panelRoot = CreateUiPanel("ReaderPanel", readerObj.transform, new Color(0.03f, 0.03f, 0.04f, 0.88f));
            RectTransform panelRect = panelRoot.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.sizeDelta = new Vector2(780f, 540f);

            CanvasGroup panelGroup = panelRoot.AddComponent<CanvasGroup>();

            TMP_Text sideText = CreateTmpText("SideIndicatorText", panelRoot.transform, fontAsset, 20, TextAlignmentOptions.TopRight, new Color(0.75f, 0.85f, 0.95f));
            SetAnchoredRect(sideText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(-72f, 32f));

            TMP_Text titleText = CreateTmpText("TitleText", panelRoot.transform, fontAsset, 34, TextAlignmentOptions.TopLeft, new Color(1f, 0.90f, 0.58f));
            SetAnchoredRect(titleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(-72f, 48f));

            TMP_Text bodyText = CreateTmpText("BodyText", panelRoot.transform, fontAsset, 26, TextAlignmentOptions.TopLeft, Color.white);
            RectTransform bodyRect = bodyText.rectTransform;
            bodyRect.anchorMin = new Vector2(0f, 0f);
            bodyRect.anchorMax = new Vector2(1f, 1f);
            bodyRect.offsetMin = new Vector2(40f, 106f);
            bodyRect.offsetMax = new Vector2(-40f, -92f);

            Button flipBtn = CreateUiButton("FlipButton", panelRoot.transform, fontAsset, "[F] Flip", new Color(0.20f, 0.25f, 0.30f, 1f), out TMP_Text flipLabel);
            SetAnchoredRect(flipBtn.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 28f), new Vector2(210f, 52f));

            Button closeBtn = CreateUiButton("CloseButton", panelRoot.transform, fontAsset, "[Esc / E] Close", new Color(0.30f, 0.16f, 0.16f, 1f), out TMP_Text _);
            SetAnchoredRect(closeBtn.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40f, 28f), new Vector2(230f, 52f));

            clueReaderUI = readerObj.AddComponent<ClueReaderUI>();
            SerializedObject readerSo = new SerializedObject(clueReaderUI);
            readerSo.FindProperty("_panelRoot").objectReferenceValue = panelRoot;
            readerSo.FindProperty("_canvasGroup").objectReferenceValue = panelGroup;
            readerSo.FindProperty("_titleText").objectReferenceValue = titleText;
            readerSo.FindProperty("_bodyText").objectReferenceValue = bodyText;
            readerSo.FindProperty("_sideIndicatorText").objectReferenceValue = sideText;
            readerSo.FindProperty("_flipButtonLabel").objectReferenceValue = flipLabel;
            readerSo.FindProperty("_flipButton").objectReferenceValue = flipBtn;
            readerSo.FindProperty("_closeButton").objectReferenceValue = closeBtn;
            readerSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildPlayerRig(
            int interactableLayer,
            RenderTexture monitorRt,
            Texture2D staticNoiseTex,
            Material phoneScreenMat,
            Material phoneBodyMat,
            List<HorrorGame.Player.SecurityCameraFeed> cameraFeeds,
            out PhoneMonitorController phoneController)
        {
            GameObject playerObj = new GameObject("Player");
            playerObj.tag = "Player";
            playerObj.transform.position = new Vector3(0f, 0f, -10.5f);
            playerObj.transform.rotation = Quaternion.identity;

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
            Camera mainCam = mainCamObj.AddComponent<Camera>();
            mainCam.clearFlags = CameraClearFlags.SolidColor;
            mainCam.backgroundColor = Color.black;
            mainCam.nearClipPlane = 0.05f;
            mainCam.fieldOfView = 65f;
            mainCamObj.AddComponent<AudioListener>();

            // 必须开启 URP Camera Post Processing，Volume 与全屏后处理才会生效
            UniversalAdditionalCameraData urpCamData = mainCamObj.AddComponent<UniversalAdditionalCameraData>();
            urpCamData.renderPostProcessing = true;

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

            GymDebugHUD hud = playerObj.AddComponent<GymDebugHUD>();
            SerializedObject hudSo = new SerializedObject(hud);
            hudSo.FindProperty("_playerController").objectReferenceValue = fpc;
            hudSo.FindProperty("_playerInteraction").objectReferenceValue = interaction;
            hudSo.FindProperty("_phoneMonitor").objectReferenceValue = phoneController;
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

        private static void BuildCluePedestals(
            int interactableLayer,
            Material accentMat,
            ClueDataSO clue1,
            ClueDataSO clue2,
            ClueReaderUI clueReaderUI)
        {
            GameObject cluesRoot = new GameObject("ClueItems");

            CreateCluePedestal(
                "CluePedestal_01",
                "ClueItem_01_IntakeNote",
                cluesRoot.transform,
                new Vector3(-1.8f, 0f, 3.2f),
                interactableLayer,
                accentMat,
                clue1,
                clueReaderUI);

            CreateCluePedestal(
                "CluePedestal_02",
                "ClueItem_02_WardMemo",
                cluesRoot.transform,
                new Vector3(1.8f, 0f, 6.8f),
                interactableLayer,
                accentMat,
                clue2,
                clueReaderUI);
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

        private static void BuildStageTriggerZones()
        {
            GameObject triggerRoot = new GameObject("StageTriggers");

            // 触发器 1：离开暖黄序幕 -> 进入冷青黑暗之家 (Stage01_WakeUp)
            CreateStageTrigger(
                "Trigger_01_PrologueToDarkHouse",
                triggerRoot.transform,
                new Vector3(0f, 1.5f, -2f),
                new Vector3(4.5f, 3f, 1.2f),
                requireSpecific: true,
                requiredStage: StoryStage.Prologue_Windmill,
                advanceStage: true,
                useExplicitTarget: true,
                targetStage: StoryStage.Stage01_WakeUp,
                monologue: "The warm light just died... Where am I?",
                gizmoColor: new Color(1f, 0.78f, 0.2f, 0.30f));

            // 触发器 2：穿过黑暗大厅 -> 线性推进至 Stage02_MonitorSpotDiff
            CreateStageTrigger(
                "Trigger_02_Stage01To02",
                triggerRoot.transform,
                new Vector3(0f, 1.5f, 12f),
                new Vector3(4.5f, 3f, 1.2f),
                requireSpecific: true,
                requiredStage: StoryStage.Stage01_WakeUp,
                advanceStage: true,
                useExplicitTarget: false,
                targetStage: StoryStage.Stage02_MonitorSpotDiff,
                monologue: "Something moved down the hall. Raise the phone to check the cameras.",
                gizmoColor: new Color(0.2f, 0.85f, 1f, 0.30f));

            // 触发器 3（右侧）：好结局测试门（1.5s 滤镜平滑归零，恢复高清暖白光）
            CreateStageTrigger(
                "Trigger_03_GoodEnding_ClearLight",
                triggerRoot.transform,
                new Vector3(2.8f, 1.5f, 20.5f),
                new Vector3(3.2f, 3f, 1.4f),
                requireSpecific: false,
                requiredStage: StoryStage.Stage02_MonitorSpotDiff,
                advanceStage: true,
                useExplicitTarget: true,
                targetStage: StoryStage.Ending_Good_Light,
                monologue: "The door opens. Sunlight pours in - everything is crystal clear.",
                gizmoColor: new Color(0.4f, 1f, 0.55f, 0.32f));

            // 触发器 4（左侧）：坏结局测试门（切回序幕暖黄滤镜）
            CreateStageTrigger(
                "Trigger_04_BadEnding_Windmill",
                triggerRoot.transform,
                new Vector3(-2.8f, 1.5f, 20.5f),
                new Vector3(3.2f, 3f, 1.4f),
                requireSpecific: false,
                requiredStage: StoryStage.Stage02_MonitorSpotDiff,
                advanceStage: true,
                useExplicitTarget: true,
                targetStage: StoryStage.Ending_Bad_Windmill,
                monologue: "No... I pushed too soon. Back to Windmill Town.",
                gizmoColor: new Color(1f, 0.30f, 0.25f, 0.32f));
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
            so.FindProperty("_triggerOnce").boolValue = true;
            so.FindProperty("_monologueText").stringValue = monologue;
            so.FindProperty("_monologueDuration").floatValue = 4.5f;
            so.FindProperty("_gizmoColor").colorValue = gizmoColor;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Material CreateOrUpdatePs1RetroMaterial()
        {
            Shader shader = Shader.Find(Ps1ShaderName);
            if (shader == null)
            {
                Debug.LogWarning($"[Batch2VerifySceneBuilder] Shader '{Ps1ShaderName}' not found yet; creating fallback Unlit material.");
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
                Debug.LogWarning(
                    "[Batch2VerifySceneBuilder] Could not auto-create TMP_FontAsset. Please run Window -> TextMeshPro -> Import TMP Essential Resources and assign fonts on UI_Canvas.");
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
                if (string.Equals(names[i], enumName, StringComparison.Ordinal))
                {
                    return i;
                }
            }
            return 0;
        }
    }
}
