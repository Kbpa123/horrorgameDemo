using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using HorrorGame.Core;
using HorrorGame.HorrorModules;
using HorrorGame.Player;
using HorrorGame.Rendering;
using HorrorGame.UI;

namespace HorrorGame.Editor
{
    /// <summary>
    /// 独立分幕场景一键生成器（每幕单独一个 .unity 场景，后续可自由衔接）：
    /// 00: 序幕风车镇 | 02: 第二幕走廊假贴脸与客厅木头人 | 03: 第三幕 P.T. 循环走廊 | 04: 终幕撞门双结局
    /// （第一幕卧室仍使用 Tools/Build Act 1 - Bedroom 独立生成）。
    /// </summary>
    public static class StandaloneScenesBuilder
    {
        private const string ScenesFolder = "Assets/_Project/Scenes";
        private const string MaterialsFolder = "Assets/_Project/Materials";
        private const string DataFolder = "Assets/_Project/ScriptableObjects";

        private const string Scene00Path = ScenesFolder + "/Scene00_Prologue_Windmill.unity";
        private const string Scene02Path = ScenesFolder + "/Scene02_Act2_HallwayLivingRoom.unity";
        private const string Scene03Path = ScenesFolder + "/Scene03_Act3_PTLoopCorridor.unity";
        private const string Scene04Path = ScenesFolder + "/Scene04_Finale_Bedroom.unity";

        private const string Ps1ShaderName = "HorrorGame/PostProcess/PS1RetroPostProcess";
        private const string Ps1MaterialPath = MaterialsFolder + "/Mat_PS1Retro.mat";
        private const string Ps1FeatureName = "PS1RetroFullScreenPass";
        private const string ChineseFontPath = MaterialsFolder + "/Font_ChineseDynamicSDF.asset";
        private const string RenderTexturePath = MaterialsFolder + "/RT_PhoneMonitor.renderTexture";
        private const string StaticTexturePath = MaterialsFolder + "/Tex_PhoneStatic.asset";
        private const string PhoneScreenMaterialPath = MaterialsFolder + "/Mat_PhoneScreen.mat";
        private const string FrostedGlassMaterialPath = MaterialsFolder + "/Mat_Act1_FrostedGlass.mat";
        private const string InteractableLayerName = "Interactable";
        private const string HallucinationOnlyLayerName = "HallucinationOnly";
        private const string RealityOnlyLayerName = "RealityOnly";

        [MenuItem("Tools/Build Standalone Scenes/Build All Remaining Scenes (00, 02, 03, 04)")]
        public static void BuildAllRemainingStandaloneScenes()
        {
            BuildScene00PrologueWindmill();
            BuildScene02Act2HallwayLivingRoom();
            BuildScene03Act3PtLoopCorridor();
            BuildScene04FinaleBedroom();
            Debug.Log("[StandaloneScenesBuilder] 全部 4 个独立场景（00, 02, 03, 04）已生成完毕！");
        }

        [MenuItem("Tools/Build Standalone Scenes/00 - Prologue Windmill")]
        public static void BuildScene00PrologueWindmill()
        {
            SharedAssets assets = PrepareNewScene(out Scene scene, out int interactableLayer);

            SetupBaseLighting(
                new Color(0.24f, 0.20f, 0.12f),
                new Color(0.88f, 0.74f, 0.44f),
                0.025f);

            BuildGameDirector(StoryStage.Prologue_Windmill, 0.20f);
            BuildSanityVolumeController(assets.Ps1RetroMat, VisualPreset.Prologue_Windmill);
            BuildEventSystem();
            BuildUiCanvas(assets.ChineseFont, includeEndingPanel: false, out ClueReaderUI clueReaderUI, out _);

            GameObject root = new GameObject("Zone0_Prologue_WindmillCourtyard");

            // 独立庭院居中在原点附近 (x: -12..+12, z: -12..+12)
            CreateBox("Courtyard_Floor", root.transform, new Vector3(0f, -0.1f, 0f), new Vector3(24f, 0.2f, 24f), assets.CourtyardGroundMat);
            CreateBox("Courtyard_StonePath", root.transform, new Vector3(0f, 0.01f, 0f), new Vector3(2.4f, 0.02f, 18f), assets.WoodMat);

            CreateBox("Courtyard_WallS", root.transform, new Vector3(0f, 0.9f, -12f), new Vector3(24.4f, 1.8f, 0.4f), assets.WindmillWallMat);
            CreateBox("Courtyard_WallN", root.transform, new Vector3(0f, 0.9f, 12f), new Vector3(24.4f, 1.8f, 0.4f), assets.WindmillWallMat);
            CreateBox("Courtyard_WallW", root.transform, new Vector3(-12f, 0.9f, 0f), new Vector3(0.4f, 1.8f, 24.4f), assets.WindmillWallMat);
            CreateBox("Courtyard_WallE", root.transform, new Vector3(12f, 0.9f, 0f), new Vector3(0.4f, 1.8f, 24.4f), assets.WindmillWallMat);

            // 高耸黄色风车塔与旋转扇叶
            CreateBox("Windmill_Tower", root.transform, new Vector3(0f, 3.0f, 9.0f), new Vector3(2.6f, 6.0f, 2.6f), assets.WindmillWallMat);
            CreateBox("Windmill_Roof", root.transform, new Vector3(0f, 6.4f, 9.0f), new Vector3(3.0f, 0.8f, 3.0f), assets.WoodMat);

            GameObject bladesObj = new GameObject("Windmill_Blades");
            bladesObj.transform.SetParent(root.transform, false);
            bladesObj.transform.position = new Vector3(0f, 5.2f, 7.55f);
            GameObject bladeV = CreateBox("Blade_Vertical", bladesObj.transform, Vector3.zero, new Vector3(0.28f, 5.6f, 0.10f), assets.WoodMat);
            UnityEngine.Object.DestroyImmediate(bladeV.GetComponent<Collider>());
            GameObject bladeH = CreateBox("Blade_Horizontal", bladesObj.transform, Vector3.zero, new Vector3(5.6f, 0.28f, 0.10f), assets.WoodMat);
            UnityEngine.Object.DestroyImmediate(bladeH.GetComponent<Collider>());

            CreateBox("LampPost_Left", root.transform, new Vector3(-2.6f, 1.4f, -3.0f), new Vector3(0.14f, 2.8f, 0.14f), assets.WoodMat);
            CreateBox("LampHead_Left", root.transform, new Vector3(-2.6f, 2.9f, -3.0f), new Vector3(0.32f, 0.28f, 0.32f), assets.LampShadeMat);
            CreateBox("LampPost_Right", root.transform, new Vector3(2.6f, 1.4f, 3.0f), new Vector3(0.14f, 2.8f, 0.14f), assets.WoodMat);
            CreateBox("LampHead_Right", root.transform, new Vector3(2.6f, 2.9f, 3.0f), new Vector3(0.32f, 0.28f, 0.32f), assets.LampShadeMat);

            CreatePointLight("Light_Prologue_Warm1", root.transform, new Vector3(0f, 4.2f, -4f), new Color(1f, 0.86f, 0.52f), 16f, 5.5f);
            CreatePointLight("Light_Prologue_Warm2", root.transform, new Vector3(0f, 4.4f, 5f), new Color(1f, 0.86f, 0.52f), 18f, 6.2f);

            Transform spawn = CreateAnchor("Spawn_Prologue", root.transform, new Vector3(0f, 0f, -8.5f), Quaternion.identity);

            GameObject triggerObj = new GameObject("Trigger_Prologue_Hijack");
            triggerObj.transform.SetParent(root.transform, false);
            triggerObj.transform.position = new Vector3(0f, 1.2f, 5.2f);
            BoxCollider trigCol = triggerObj.AddComponent<BoxCollider>();
            trigCol.isTrigger = true;
            trigCol.size = new Vector3(4.5f, 2.4f, 2.2f);

            StageTriggerZone hijackTrigger = triggerObj.AddComponent<StageTriggerZone>();
            SerializedObject trigSo = new SerializedObject(hijackTrigger);
            trigSo.FindProperty("_requireSpecificStage").boolValue = true;
            trigSo.FindProperty("_requiredStage").enumValueIndex = GetEnumPropertyIndex(
                trigSo.FindProperty("_requiredStage"),
                StoryStage.Prologue_Windmill.ToString());
            trigSo.FindProperty("_advanceStageOnTrigger").boolValue = false;
            trigSo.FindProperty("_triggerOnce").boolValue = true;
            trigSo.FindProperty("_gizmoColor").colorValue = new Color(1f, 0.84f, 0.35f, 0.30f);
            trigSo.ApplyModifiedPropertiesWithoutUndo();

            GameObject hijackShadow = CreateBrotherShadowFigure("Shadow_PrologueHijack", root.transform, new Vector3(0f, 0f, 6.6f), Quaternion.Euler(0f, 180f, 0f), assets.ShadowMat, null, out _);
            hijackShadow.SetActive(false);

            List<HorrorGame.Player.SecurityCameraFeed> feeds = new List<HorrorGame.Player.SecurityCameraFeed>();
            BuildPlayerRig(spawn, interactableLayer, assets, feeds, null, null, out FirstPersonController fpc, out PhoneMonitorController phone, out MainGameHUD mainHud);
            BindPhoneToClueReader(clueReaderUI, phone);
            BindBasicMainHudLabels(mainHud);

            GameObject bridgeObj = new GameObject("PrologueBridge");
            FullGameDirectorBridge bridge = bridgeObj.AddComponent<FullGameDirectorBridge>();
            SerializedObject bSo = new SerializedObject(bridge);
            bSo.FindProperty("_playerController").objectReferenceValue = fpc;
            bSo.FindProperty("_windmillBlades").objectReferenceValue = bladesObj.transform;
            bSo.FindProperty("_windmillSpinSpeed").floatValue = 28f;
            bSo.FindProperty("_prologueHijackTrigger").objectReferenceValue = hijackTrigger;
            bSo.FindProperty("_prologueHijackShadow").objectReferenceValue = hijackShadow;
            bSo.FindProperty("_prologueHijackDuration").floatValue = 0.85f;
            bSo.FindProperty("_prologueStartMonologue").stringValue = "阳光和黄风车真让人安心……沿着石板路走到风车前看看吧。";
            bSo.FindProperty("_prologueHijackMonologue").stringValue = "那是什么？！别碰我——（后续将在此切入第一幕卧室场景）";
            bSo.FindProperty("_enablePlaceholderAudio").boolValue = true;
            bSo.ApplyModifiedPropertiesWithoutUndo();

            FinalizeScene(scene, Scene00Path);
        }

        [MenuItem("Tools/Build Standalone Scenes/02 - Hallway & Living Room (Act 2)")]
        public static void BuildScene02Act2HallwayLivingRoom()
        {
            SharedAssets assets = PrepareNewScene(out Scene scene, out int interactableLayer);

            SetupBaseLighting(
                new Color(0.022f, 0.032f, 0.048f),
                new Color(0.02f, 0.028f, 0.04f),
                0.068f);

            BuildGameDirector(StoryStage.Stage05_FakeJumpscareAndStatue, 0.45f);
            BuildSanityVolumeController(assets.Ps1RetroMat, VisualPreset.DarkHouse);
            BuildEventSystem();
            BuildUiCanvas(assets.ChineseFont, includeEndingPanel: false, out ClueReaderUI clueReaderUI, out _);

            GameObject root = new GameObject("Zone2_Hallway_And_LivingRoom");
            GameObject cctvRoot = new GameObject("CCTV_System");
            List<HorrorGame.Player.SecurityCameraFeed> feeds = new List<HorrorGame.Player.SecurityCameraFeed>();

            // 1. 门外封闭过道 (x: -1.8..+1.8, z: -1.5..+2.0)
            CreateBox("Hallway_Floor", root.transform, new Vector3(0f, -0.1f, 0.25f), new Vector3(3.8f, 0.2f, 3.6f), assets.FloorMat);
            CreateBox("Hallway_Ceiling", root.transform, new Vector3(0f, 3.1f, 0.25f), new Vector3(4.0f, 0.2f, 3.8f), assets.WallMat);
            CreateBox("Hallway_WallSouth", root.transform, new Vector3(0f, 1.5f, -1.5f), new Vector3(3.8f, 3f, 0.2f), assets.WallMat);
            CreateBox("Hallway_WallEast", root.transform, new Vector3(1.8f, 1.5f, 0.25f), new Vector3(0.2f, 3f, 3.6f), assets.WallMat);

            // 西墙暗窗与假贴脸壁龛 (z = 0.5)
            CreateBox("Hallway_WallWest_S", root.transform, new Vector3(-1.8f, 1.5f, -0.8f), new Vector3(0.2f, 3f, 1.4f), assets.WallMat);
            CreateBox("Hallway_WallWest_N", root.transform, new Vector3(-1.8f, 1.5f, 1.55f), new Vector3(0.2f, 3f, 0.9f), assets.WallMat);
            CreateBox("Hallway_WallWest_Below", root.transform, new Vector3(-1.8f, 0.55f, 0.5f), new Vector3(0.2f, 1.1f, 1.2f), assets.WallMat);
            CreateBox("Hallway_WallWest_Above", root.transform, new Vector3(-1.8f, 2.5f, 0.5f), new Vector3(0.2f, 1.0f, 1.2f), assets.WallMat);

            GameObject winGlass = CreateBox("Hallway_WindowGlass", root.transform, new Vector3(-1.8f, 1.55f, 0.5f), new Vector3(0.04f, 0.9f, 1.2f), assets.FrostedGlassMat);
            UnityEngine.Object.DestroyImmediate(winGlass.GetComponent<Collider>());
            Renderer winR = winGlass.GetComponent<Renderer>();
            if (winR != null) winR.shadowCastingMode = ShadowCastingMode.Off;

            CreateBox("WindowAlcove_Back", root.transform, new Vector3(-2.9f, 1.5f, 0.5f), new Vector3(0.2f, 3f, 2.6f), assets.WallMat);
            CreateBox("WindowAlcove_Floor", root.transform, new Vector3(-2.35f, -0.1f, 0.5f), new Vector3(1.2f, 0.2f, 2.6f), assets.FloorMat);
            CreateBox("WindowAlcove_Ceiling", root.transform, new Vector3(-2.35f, 3.1f, 0.5f), new Vector3(1.2f, 0.2f, 2.6f), assets.WallMat);
            CreatePointLight("Light_Hallway_Cold", root.transform, new Vector3(0f, 2.5f, 0.2f), new Color(0.50f, 0.72f, 0.92f), 8.5f, 3.2f);

            // 7岁小侄子窗外假贴脸 (0.15s)
            GameObject nephewShadow = CreateNephewShadowFigure("Shadow_Nephew_WindowFlash", root.transform, new Vector3(-2.25f, 0f, 0.5f), Quaternion.Euler(0f, 90f, 0f), assets.ShadowMat);
            nephewShadow.SetActive(false);
            Transform flashAnchor = CreateAnchor("Anchor_WindowFlash", root.transform, new Vector3(-2.20f, 0f, 0.5f), Quaternion.Euler(0f, 90f, 0f));

            GameObject flashTriggerObj = new GameObject("Trigger_WindowFakeJumpscare");
            flashTriggerObj.transform.SetParent(root.transform, false);
            flashTriggerObj.transform.position = new Vector3(0f, 1.2f, 0.5f);
            BoxCollider flashCol = flashTriggerObj.AddComponent<BoxCollider>();
            flashCol.isTrigger = true;
            flashCol.size = new Vector3(3.2f, 2.4f, 1.2f);

            FakeJumpscareTrigger fakeJumpscare = flashTriggerObj.AddComponent<FakeJumpscareTrigger>();
            SerializedObject flashSo = new SerializedObject(fakeJumpscare);
            flashSo.FindProperty("_shadowObject").objectReferenceValue = nephewShadow;
            flashSo.FindProperty("_spawnAnchor").objectReferenceValue = flashAnchor;
            flashSo.FindProperty("_facePlayerCameraOnSpawn").boolValue = true;
            flashSo.FindProperty("_hideShadowOnAwake").boolValue = true;
            flashSo.FindProperty("_flashDuration").floatValue = 0.15f;
            flashSo.FindProperty("_destroyShadowAfterFlash").boolValue = true;
            flashSo.FindProperty("_triggerOnce").boolValue = true;
            flashSo.FindProperty("_gizmoColor").colorValue = new Color(1f, 0.2f, 0.2f, 0.30f);
            flashSo.ApplyModifiedPropertiesWithoutUndo();

            // 2. 完整封闭客厅 (x: -4.5..+4.5, z: 2.0..12.0, y: 0..3.1)
            CreateBox("Living_Floor", root.transform, new Vector3(0f, -0.1f, 7.0f), new Vector3(9.2f, 0.2f, 10.2f), assets.FloorMat);
            CreateBox("Living_Ceiling", root.transform, new Vector3(0f, 3.2f, 7.0f), new Vector3(9.4f, 0.2f, 10.4f), assets.WallMat);
            CreateBox("Living_PartitionL", root.transform, new Vector3(-3.15f, 1.55f, 2.0f), new Vector3(2.9f, 3.1f, 0.2f), assets.WallMat);
            CreateBox("Living_PartitionR", root.transform, new Vector3(3.15f, 1.55f, 2.0f), new Vector3(2.9f, 3.1f, 0.2f), assets.WallMat);
            CreateBox("Living_WallWest", root.transform, new Vector3(-4.5f, 1.55f, 7.0f), new Vector3(0.2f, 3.1f, 10.2f), assets.WallMat);
            CreateBox("Living_WallNorth", root.transform, new Vector3(0f, 1.55f, 12.0f), new Vector3(9.2f, 3.1f, 0.2f), assets.WallMat);

            // 东墙出口门洞 (z: 9.3..10.7) + 封闭玄关提示区
            CreateBox("Living_WallEast_S", root.transform, new Vector3(4.5f, 1.55f, 5.6f), new Vector3(0.2f, 3.1f, 7.4f), assets.WallMat);
            CreateBox("Living_WallEast_N", root.transform, new Vector3(4.5f, 1.55f, 11.4f), new Vector3(0.2f, 3.1f, 1.4f), assets.WallMat);
            CreateBox("Living_WallEast_Lintel", root.transform, new Vector3(4.5f, 2.70f, 10.0f), new Vector3(0.2f, 0.8f, 1.4f), assets.WallMat);

            CreateBox("Vestibule_Floor", root.transform, new Vector3(5.8f, -0.1f, 10.0f), new Vector3(2.6f, 0.2f, 2.4f), assets.FloorMat);
            CreateBox("Vestibule_Ceiling", root.transform, new Vector3(5.8f, 3.1f, 10.0f), new Vector3(2.6f, 0.2f, 2.4f), assets.WallMat);
            CreateBox("Vestibule_WallN", root.transform, new Vector3(5.8f, 1.5f, 11.1f), new Vector3(2.6f, 3f, 0.2f), assets.WallMat);
            CreateBox("Vestibule_WallS", root.transform, new Vector3(5.8f, 1.5f, 8.9f), new Vector3(2.6f, 3f, 0.2f), assets.WallMat);
            CreateBox("Vestibule_EndDoor", root.transform, new Vector3(7.0f, 1.5f, 10.0f), new Vector3(0.2f, 3f, 2.4f), assets.WoodMat);

            // 客厅家具与 Clue04 / Clue05
            CreateBox("Living_SofaBase", root.transform, new Vector3(-2.6f, 0.25f, 6.0f), new Vector3(1.1f, 0.50f, 2.6f), assets.FabricMat);
            CreateBox("Living_SofaBack", root.transform, new Vector3(-3.05f, 0.58f, 6.0f), new Vector3(0.22f, 0.70f, 2.6f), assets.FabricMat);
            CreateBox("Living_CoffeeTable", root.transform, new Vector3(-1.0f, 0.22f, 6.0f), new Vector3(0.95f, 0.44f, 1.5f), assets.WoodMat);

            CreateBox("Living_Sideboard", root.transform, new Vector3(1.8f, 0.38f, 4.7f), new Vector3(1.4f, 0.76f, 0.65f), assets.WoodMat);
            CreateBox("Living_FloorLampPole", root.transform, new Vector3(3.4f, 0.9f, 6.7f), new Vector3(0.12f, 1.8f, 0.12f), assets.WoodMat);
            CreateBox("Living_FloorLampShade", root.transform, new Vector3(3.4f, 1.9f, 6.7f), new Vector3(0.35f, 0.28f, 0.35f), assets.LampShadeMat);
            CreatePointLight("Light_LivingRoom_Dim", root.transform, new Vector3(0.5f, 2.5f, 6.3f), new Color(0.58f, 0.76f, 0.94f), 11.5f, 4.2f);

            GameObject clue04Obj = CreateClueInteractableRoot(
                "ClueItem_04_ExpressWaybill", root.transform, new Vector3(-1.0f, 0.44f, 6.0f), Quaternion.Euler(0f, 18f, 0f),
                new Vector3(0f, 0.14f, 0f), new Vector3(0.46f, 0.30f, 0.46f), interactableLayer, assets.Clues[3], clueReaderUI);
            GameObject c4Vis = CreateBox("Waybill_Visual", clue04Obj.transform, new Vector3(0f, 0.01f, 0f), new Vector3(0.26f, 0.02f, 0.34f), assets.PaperMat);
            UnityEngine.Object.DestroyImmediate(c4Vis.GetComponent<Collider>());

            GameObject clue05Obj = CreateClueInteractableRoot(
                "ClueItem_05_PhotoAlbum", root.transform, new Vector3(1.8f, 0.76f, 4.7f), Quaternion.Euler(0f, -15f, 0f),
                new Vector3(0f, 0.14f, 0f), new Vector3(0.48f, 0.32f, 0.48f), interactableLayer, assets.Clues[4], clueReaderUI);
            GameObject c5Vis = CreateBox("Album_Visual", clue05Obj.transform, new Vector3(0f, 0.03f, 0f), new Vector3(0.32f, 0.06f, 0.24f), assets.FabricMat);
            UnityEngine.Object.DestroyImmediate(c5Vis.GetComponent<Collider>());

            // 亲哥哥一二三木头人
            GameObject brotherStatue = CreateBrotherShadowFigure("Shadow_Brother_WeepingStatue", root.transform, new Vector3(2.4f, 0f, 10.5f), Quaternion.Euler(0f, 180f, 0f), assets.ShadowMat, assets.MetalMat, out _);
            CapsuleCollider statueCol = brotherStatue.AddComponent<CapsuleCollider>();
            statueCol.center = new Vector3(0f, 1.0f, 0f);
            statueCol.radius = 0.28f;
            statueCol.height = 2.0f;

            Transform wp0 = CreateAnchor("WP_Brother_0", root.transform, new Vector3(1.4f, 0f, 8.7f), Quaternion.identity);
            Transform wp1 = CreateAnchor("WP_Brother_1", root.transform, new Vector3(-0.4f, 0f, 6.7f), Quaternion.identity);
            Transform wp2 = CreateAnchor("WP_Brother_2", root.transform, new Vector3(-0.2f, 0f, 4.3f), Quaternion.identity);

            WeepingShadow weepingShadow = brotherStatue.AddComponent<WeepingShadow>();
            SerializedObject wsSo = new SerializedObject(weepingShadow);
            wsSo.FindProperty("_activeOnStart").boolValue = true;
            wsSo.FindProperty("_autoActivateOnStage").boolValue = true;
            wsSo.FindProperty("_activationStage").enumValueIndex = GetEnumPropertyIndex(
                wsSo.FindProperty("_activationStage"),
                StoryStage.Stage05_FakeJumpscareAndStatue.ToString());
            wsSo.FindProperty("_requireFlashlightOnToFreeze").boolValue = true;
            wsSo.FindProperty("_viewHalfAngleDegrees").floatValue = 42f;
            wsSo.FindProperty("_maxDetectionDistance").floatValue = 28f;
            wsSo.FindProperty("_moveSpeed").floatValue = 3.1f;
            wsSo.FindProperty("_catchDistance").floatValue = 1.15f;
            SerializedProperty wpProp = wsSo.FindProperty("_waypoints");
            wpProp.arraySize = 3;
            wpProp.GetArrayElementAtIndex(0).objectReferenceValue = wp0;
            wpProp.GetArrayElementAtIndex(1).objectReferenceValue = wp1;
            wpProp.GetArrayElementAtIndex(2).objectReferenceValue = wp2;
            wsSo.ApplyModifiedPropertiesWithoutUndo();

            // 出口衔接预留触发区
            GameObject exitObj = new GameObject("Trigger_Act2_ExitReserved");
            exitObj.transform.SetParent(root.transform, false);
            exitObj.transform.position = new Vector3(5.8f, 1.2f, 10.0f);
            BoxCollider exitCol = exitObj.AddComponent<BoxCollider>();
            exitCol.isTrigger = true;
            exitCol.size = new Vector3(1.8f, 2.4f, 2.0f);
            StageTriggerZone exitTrig = exitObj.AddComponent<StageTriggerZone>();
            SerializedObject exitSo = new SerializedObject(exitTrig);
            exitSo.FindProperty("_requireSpecificStage").boolValue = false;
            exitSo.FindProperty("_advanceStageOnTrigger").boolValue = false;
            exitSo.FindProperty("_triggerOnce").boolValue = true;
            exitSo.FindProperty("_monologueText").stringValue = "第二幕测试通关！后续将从这扇门衔接至【第三幕：P.T. 无限循环走廊】。";
            exitSo.FindProperty("_monologueDuration").floatValue = 5.0f;
            exitSo.FindProperty("_gizmoColor").colorValue = new Color(0.25f, 0.95f, 0.45f, 0.28f);
            exitSo.ApplyModifiedPropertiesWithoutUndo();

            AddCctvFeed(cctvRoot.transform, "CAM_01_Hallway", new Vector3(1.5f, 2.65f, 1.6f), new Vector3(-0.2f, 0.9f, -0.4f), "CAM_01", "门外过道", assets.MonitorRt, feeds);
            AddCctvFeed(cctvRoot.transform, "CAM_02_LivingRoom", new Vector3(-4.0f, 2.75f, 11.2f), new Vector3(0.4f, 0.8f, 6.0f), "CAM_02", "客厅", assets.MonitorRt, feeds);

            Transform spawn = CreateAnchor("Spawn_Act2_Hallway", root.transform, new Vector3(0f, 0f, -0.8f), Quaternion.identity);
            Transform safeReset = CreateAnchor("Reset_Act2_SafeHallway", root.transform, new Vector3(0f, 0f, 1.2f), Quaternion.identity);

            BuildPlayerRig(spawn, interactableLayer, assets, feeds, weepingShadow, null, out FirstPersonController fpc, out PhoneMonitorController phone, out MainGameHUD mainHud);
            BindPhoneToClueReader(clueReaderUI, phone);
            BindBasicMainHudLabels(mainHud);

            GameObject bridgeObj = new GameObject("Act2Bridge");
            FullGameDirectorBridge bridge = bridgeObj.AddComponent<FullGameDirectorBridge>();
            SerializedObject bSo = new SerializedObject(bridge);
            bSo.FindProperty("_playerController").objectReferenceValue = fpc;
            bSo.FindProperty("_weepingShadow").objectReferenceValue = weepingShadow;
            bSo.FindProperty("_fakeJumpscare").objectReferenceValue = fakeJumpscare;
            bSo.FindProperty("_livingRoomSafeResetAnchor").objectReferenceValue = safeReset;
            bSo.FindProperty("_weepingCaughtMonologue").stringValue = "手电筒移开时它扑过来了！已退回过道安全点重整状态。";
            bSo.FindProperty("_enablePlaceholderAudio").boolValue = true;
            bSo.ApplyModifiedPropertiesWithoutUndo();

            FinalizeScene(scene, Scene02Path);
        }

        [MenuItem("Tools/Build Standalone Scenes/03 - P.T. Loop Corridor (Act 3)")]
        public static void BuildScene03Act3PtLoopCorridor()
        {
            SharedAssets assets = PrepareNewScene(out Scene scene, out int interactableLayer);

            SetupBaseLighting(
                new Color(0.022f, 0.032f, 0.048f),
                new Color(0.02f, 0.028f, 0.04f),
                0.068f);

            BuildGameDirector(StoryStage.Stage06_PTLoopCorridor, 0.68f);
            BuildSanityVolumeController(assets.Ps1RetroMat, VisualPreset.DarkHouse);
            BuildEventSystem();
            BuildUiCanvas(assets.ChineseFont, includeEndingPanel: false, out ClueReaderUI clueReaderUI, out _);

            GameObject root = new GameObject("Zone3_PTLoopCorridor");
            GameObject cctvRoot = new GameObject("CCTV_System");
            List<HorrorGame.Player.SecurityCameraFeed> feeds = new List<HorrorGame.Player.SecurityCameraFeed>();

            // 沿 +Z 笔直循环走廊 (x: -1.8..+1.8, z: -3.0..+16.5)
            CreateBox("PT_Floor", root.transform, new Vector3(0f, -0.1f, 6.75f), new Vector3(3.8f, 0.2f, 19.8f), assets.FloorMat);
            CreateBox("PT_Ceiling", root.transform, new Vector3(0f, 3.1f, 6.75f), new Vector3(3.8f, 0.2f, 19.8f), assets.WallMat);
            CreateBox("PT_WallWest", root.transform, new Vector3(-1.8f, 1.5f, 6.75f), new Vector3(0.2f, 3.0f, 19.8f), assets.WallMat);
            CreateBox("PT_WallEast", root.transform, new Vector3(1.8f, 1.5f, 6.75f), new Vector3(0.2f, 3.0f, 19.8f), assets.WallMat);
            CreateBox("PT_WallSouth", root.transform, new Vector3(0f, 1.5f, -3.0f), new Vector3(3.8f, 3.0f, 0.2f), assets.WallMat);

            // 北端出口门框 (z = 16.5) + 解锁后的出口小玄关
            CreateBox("PT_WallNorth_L", root.transform, new Vector3(-1.25f, 1.5f, 16.5f), new Vector3(1.1f, 3.0f, 0.2f), assets.WallMat);
            CreateBox("PT_WallNorth_R", root.transform, new Vector3(1.25f, 1.5f, 16.5f), new Vector3(1.1f, 3.0f, 0.2f), assets.WallMat);
            CreateBox("PT_WallNorth_Lintel", root.transform, new Vector3(0f, 2.65f, 16.5f), new Vector3(1.4f, 0.7f, 0.2f), assets.WallMat);

            GameObject lockedExitDoor = CreateBox("Loop_LockedDoorBlocker", root.transform, new Vector3(0f, 1.15f, 16.5f), new Vector3(1.4f, 2.3f, 0.12f), assets.WoodMat);

            CreateBox("ExitVestibule_Floor", root.transform, new Vector3(0f, -0.1f, 17.8f), new Vector3(2.8f, 0.2f, 2.6f), assets.FloorMat);
            CreateBox("ExitVestibule_Ceiling", root.transform, new Vector3(0f, 3.1f, 17.8f), new Vector3(2.8f, 0.2f, 2.6f), assets.WallMat);
            CreateBox("ExitVestibule_WallW", root.transform, new Vector3(-1.3f, 1.5f, 17.8f), new Vector3(0.2f, 3f, 2.6f), assets.WallMat);
            CreateBox("ExitVestibule_WallE", root.transform, new Vector3(1.3f, 1.5f, 17.8f), new Vector3(0.2f, 3f, 2.6f), assets.WallMat);
            CreateBox("ExitVestibule_WallN", root.transform, new Vector3(0f, 1.5f, 19.0f), new Vector3(2.8f, 3f, 0.2f), assets.WoodMat);

            CreatePointLight("Light_PT_1", root.transform, new Vector3(0f, 2.65f, 1.0f), new Color(0.50f, 0.72f, 0.90f), 8.5f, 2.8f);
            CreatePointLight("Light_PT_2", root.transform, new Vector3(0f, 2.65f, 7.5f), new Color(0.50f, 0.72f, 0.90f), 8.5f, 2.8f);
            CreatePointLight("Light_PT_3", root.transform, new Vector3(0f, 2.65f, 14.0f), new Color(0.50f, 0.72f, 0.90f), 8.5f, 2.8f);

            // 异变道具：东墙相框、红灯、西侧边桌 + Clue06、尽头伏地狗影
            GameObject photoFrame = CreateBox("Loop_PhotoFrame", root.transform, new Vector3(1.66f, 1.65f, 7.5f), new Vector3(0.06f, 0.85f, 1.1f), assets.LoopFrameNormMat);
            Renderer photoRenderer = photoFrame.GetComponent<Renderer>();

            GameObject redAnomalyLight = new GameObject("Loop_RedAnomalyLight");
            redAnomalyLight.transform.SetParent(root.transform, false);
            redAnomalyLight.transform.position = new Vector3(0.8f, 2.5f, 7.5f);
            Light redLight = redAnomalyLight.AddComponent<Light>();
            redLight.type = LightType.Point;
            redLight.color = new Color(0.95f, 0.14f, 0.12f);
            redLight.range = 8.0f;
            redLight.intensity = 4.2f;
            redAnomalyLight.SetActive(false);

            CreateBox("PT_SideTable", root.transform, new Vector3(-1.25f, 0.35f, 9.0f), new Vector3(0.6f, 0.70f, 0.9f), assets.WoodMat);
            GameObject clue06Obj = CreateClueInteractableRoot(
                "ClueItem_06_VoiceMessage", root.transform, new Vector3(-1.25f, 0.70f, 9.0f), Quaternion.Euler(0f, 12f, 0f),
                new Vector3(0f, 0.14f, 0f), new Vector3(0.48f, 0.32f, 0.48f), interactableLayer, assets.Clues[5], clueReaderUI);
            GameObject c6Vis = CreateBox("VoiceNote_Visual", clue06Obj.transform, new Vector3(0f, 0.01f, 0f), new Vector3(0.20f, 0.02f, 0.28f), assets.PaperMat);
            UnityEngine.Object.DestroyImmediate(c6Vis.GetComponent<Collider>());
            clue06Obj.SetActive(false);

            GameObject endDogShadow = CreateLowDogShadowFigure("Loop_EndCorridorDogShadow", root.transform, new Vector3(0f, 0f, 15.3f), Quaternion.Euler(0f, 180f, 0f), assets.ShadowMat);
            endDogShadow.SetActive(false);

            // 起点与传送门
            Transform corridorStartAnchor = CreateAnchor("CorridorStartAnchor", root.transform, Vector3.zero, Quaternion.identity);

            GameObject portalObj = new GameObject("LoopCorridorPortal");
            portalObj.transform.SetParent(root.transform, false);
            portalObj.transform.SetPositionAndRotation(new Vector3(0f, 0f, 14.0f), Quaternion.identity);
            BoxCollider portalCol = portalObj.AddComponent<BoxCollider>();
            portalCol.isTrigger = true;
            portalCol.center = new Vector3(0f, 1.5f, 0f);
            portalCol.size = new Vector3(3.6f, 3.0f, 1.4f);

            LoopCorridorPortal loopPortal = portalObj.AddComponent<LoopCorridorPortal>();
            SerializedObject portalSo = new SerializedObject(loopPortal);
            portalSo.FindProperty("_corridorStartAnchor").objectReferenceValue = corridorStartAnchor;
            portalSo.FindProperty("_portalEntryAnchor").objectReferenceValue = portalObj.transform;
            portalSo.FindProperty("_preserveLateralOffset").boolValue = true;
            portalSo.FindProperty("_preserveVerticalOffset").boolValue = false;
            portalSo.FindProperty("_retriggerCooldown").floatValue = 0.5f;
            portalSo.FindProperty("_requiredLoopCount").intValue = 3;
            portalSo.FindProperty("_stopLoopingAfterUnlock").boolValue = true;
            portalSo.FindProperty("_lockedDoorBlocker").objectReferenceValue = lockedExitDoor;
            portalSo.FindProperty("_requireSpecificStage").boolValue = false;
            portalSo.FindProperty("_advanceStageOnUnlock").boolValue = false;

            SerializedProperty variantsProp = portalSo.FindProperty("_loopVariants");
            variantsProp.arraySize = 3;

            SerializedProperty v1 = variantsProp.GetArrayElementAtIndex(0);
            v1.FindPropertyRelative("triggerAtLoopCount").intValue = 1;
            v1.FindPropertyRelative("targetRenderer").objectReferenceValue = photoRenderer;
            v1.FindPropertyRelative("materialIndex").intValue = 0;
            v1.FindPropertyRelative("replacementMaterial").objectReferenceValue = assets.LoopFrameWarnMat;
            SerializedProperty v1En = v1.FindPropertyRelative("objectsToEnable");
            v1En.arraySize = 1;
            v1En.GetArrayElementAtIndex(0).objectReferenceValue = redAnomalyLight;

            SerializedProperty v2 = variantsProp.GetArrayElementAtIndex(1);
            v2.FindPropertyRelative("triggerAtLoopCount").intValue = 2;
            v2.FindPropertyRelative("targetRenderer").objectReferenceValue = photoRenderer;
            v2.FindPropertyRelative("materialIndex").intValue = 0;
            v2.FindPropertyRelative("replacementMaterial").objectReferenceValue = assets.LoopFrameBloodMat;
            SerializedProperty v2En = v2.FindPropertyRelative("objectsToEnable");
            v2En.arraySize = 2;
            v2En.GetArrayElementAtIndex(0).objectReferenceValue = endDogShadow;
            v2En.GetArrayElementAtIndex(1).objectReferenceValue = clue06Obj;

            SerializedProperty v3 = variantsProp.GetArrayElementAtIndex(2);
            v3.FindPropertyRelative("triggerAtLoopCount").intValue = 3;
            SerializedProperty v3Dis = v3.FindPropertyRelative("objectsToDisable");
            v3Dis.arraySize = 1;
            v3Dis.GetArrayElementAtIndex(0).objectReferenceValue = endDogShadow;
            portalSo.ApplyModifiedPropertiesWithoutUndo();

            GameObject exitObj = new GameObject("Trigger_Act3_ExitReserved");
            exitObj.transform.SetParent(root.transform, false);
            exitObj.transform.position = new Vector3(0f, 1.2f, 17.6f);
            BoxCollider exitCol = exitObj.AddComponent<BoxCollider>();
            exitCol.isTrigger = true;
            exitCol.size = new Vector3(2.2f, 2.4f, 1.8f);
            StageTriggerZone exitTrig = exitObj.AddComponent<StageTriggerZone>();
            SerializedObject exitSo = new SerializedObject(exitTrig);
            exitSo.FindProperty("_requireSpecificStage").boolValue = false;
            exitSo.FindProperty("_advanceStageOnTrigger").boolValue = false;
            exitSo.FindProperty("_triggerOnce").boolValue = true;
            exitSo.FindProperty("_monologueText").stringValue = "第三幕测试通关！后续将从这里衔接至【终幕：15 秒撞门双结局博弈】。";
            exitSo.FindProperty("_monologueDuration").floatValue = 5.0f;
            exitSo.FindProperty("_gizmoColor").colorValue = new Color(0.25f, 0.95f, 0.45f, 0.28f);
            exitSo.ApplyModifiedPropertiesWithoutUndo();

            AddCctvFeed(cctvRoot.transform, "CAM_01_LoopCorridor", new Vector3(-1.35f, 2.65f, 15.2f), new Vector3(0.1f, 0.8f, 4.0f), "CAM_01", "循环走廊", assets.MonitorRt, feeds);

            BuildPlayerRig(corridorStartAnchor, interactableLayer, assets, feeds, null, null, out FirstPersonController fpc, out PhoneMonitorController phone, out MainGameHUD mainHud);
            BindPhoneToClueReader(clueReaderUI, phone);
            BindBasicMainHudLabels(mainHud);

            GameObject bridgeObj = new GameObject("Act3Bridge");
            FullGameDirectorBridge bridge = bridgeObj.AddComponent<FullGameDirectorBridge>();
            SerializedObject bSo = new SerializedObject(bridge);
            bSo.FindProperty("_playerController").objectReferenceValue = fpc;
            bSo.FindProperty("_loopPortal").objectReferenceValue = loopPortal;
            SerializedProperty loopMsgsProp = bSo.FindProperty("_loopMonologues");
            loopMsgsProp.arraySize = 3;
            loopMsgsProp.GetArrayElementAtIndex(0).stringValue = "墙上的画怎么变红了……我又走回了走廊起点？";
            loopMsgsProp.GetArrayElementAtIndex(1).stringValue = "边桌上多了一张纸条，前面好像还有黑影……快捡起线索继续往前！";
            loopMsgsProp.GetArrayElementAtIndex(2).stringValue = "尽头的房门好像解锁了，快走向出口！";
            bSo.FindProperty("_ptUnlockedMonologue").stringValue = "循环已打破，尽头房门解锁。";
            bSo.FindProperty("_enablePlaceholderAudio").boolValue = true;
            bSo.ApplyModifiedPropertiesWithoutUndo();

            FinalizeScene(scene, Scene03Path);
        }

        [MenuItem("Tools/Build Standalone Scenes/04 - Finale Bedroom & Endings")]
        public static void BuildScene04FinaleBedroom()
        {
            SharedAssets assets = PrepareNewScene(out Scene scene, out int interactableLayer);

            SetupBaseLighting(
                new Color(0.022f, 0.032f, 0.048f),
                new Color(0.02f, 0.028f, 0.04f),
                0.068f);

            // 起始设为 Stage06，玩家向前走 2 步进入触发区立即触发 Stage07_Finale 15s 撞门博弈（也可直接按 7 测试）
            BuildGameDirector(StoryStage.Stage06_PTLoopCorridor, 0.90f);
            SanityVolumeController sanityController = BuildSanityVolumeController(assets.Ps1RetroMat, VisualPreset.DarkHouse);
            BuildEventSystem();
            BuildUiCanvas(assets.ChineseFont, includeEndingPanel: true, out ClueReaderUI clueReaderUI, out EndingPanelUI endingPanelUI);

            GameObject root = new GameObject("Zone4_Finale_Bedroom");

            // 终幕卧室 (x: -3.0..+3.0, z: -3.0..+3.0, y: 0..3.0)
            CreateBox("Finale_Floor", root.transform, new Vector3(0f, -0.1f, 0f), new Vector3(6.2f, 0.2f, 6.2f), assets.FloorMat);
            CreateBox("Finale_Ceiling", root.transform, new Vector3(0f, 3.1f, 0f), new Vector3(6.4f, 0.2f, 6.4f), assets.WallMat);
            CreateBox("Finale_WallWest", root.transform, new Vector3(-3.0f, 1.5f, 0f), new Vector3(0.2f, 3.0f, 6.2f), assets.WallMat);
            CreateBox("Finale_WallEast", root.transform, new Vector3(3.0f, 1.5f, 0f), new Vector3(0.2f, 3.0f, 6.2f), assets.WallMat);
            CreateBox("Finale_WallSouth", root.transform, new Vector3(0f, 1.5f, -3.0f), new Vector3(6.2f, 3.0f, 0.2f), assets.WallMat);

            // 北墙门洞 (x: -0.7..+0.7, z = 3.0) + 门外明亮/过渡过道 (z: 3.0..6.5)
            CreateBox("Finale_WallNorth_L", root.transform, new Vector3(-1.85f, 1.5f, 3.0f), new Vector3(2.3f, 3.0f, 0.2f), assets.WallMat);
            CreateBox("Finale_WallNorth_R", root.transform, new Vector3(1.85f, 1.5f, 3.0f), new Vector3(2.3f, 3.0f, 0.2f), assets.WallMat);
            CreateBox("Finale_WallNorth_Lintel", root.transform, new Vector3(0f, 2.65f, 3.0f), new Vector3(1.4f, 0.7f, 0.2f), assets.WallMat);

            CreateBox("Outside_Floor", root.transform, new Vector3(0f, -0.1f, 4.8f), new Vector3(4.0f, 0.2f, 3.8f), assets.FloorMat);
            CreateBox("Outside_Ceiling", root.transform, new Vector3(0f, 3.1f, 4.8f), new Vector3(4.0f, 0.2f, 3.8f), assets.WallMat);
            CreateBox("Outside_WallW", root.transform, new Vector3(-1.9f, 1.5f, 4.8f), new Vector3(0.2f, 3.0f, 3.8f), assets.WallMat);
            CreateBox("Outside_WallE", root.transform, new Vector3(1.9f, 1.5f, 4.8f), new Vector3(0.2f, 3.0f, 3.8f), assets.WallMat);
            CreateBox("Outside_WallN", root.transform, new Vector3(0f, 1.5f, 6.6f), new Vector3(4.0f, 3.0f, 0.2f), assets.WallMat);

            // 带磨砂玻璃的终局房门
            GameObject finaleClosedDoor = new GameObject("Finale_ClosedDoor");
            finaleClosedDoor.transform.SetParent(root.transform, false);
            finaleClosedDoor.transform.position = new Vector3(0f, 0f, 3.0f);
            CreateBox("FinaleDoor_Bottom", finaleClosedDoor.transform, new Vector3(0f, 0.72f, 0f), new Vector3(1.38f, 1.44f, 0.08f), assets.WoodMat);
            CreateBox("FinaleDoor_Top", finaleClosedDoor.transform, new Vector3(0f, 2.10f, 0f), new Vector3(1.38f, 0.40f, 0.08f), assets.WoodMat);
            CreateBox("FinaleDoor_StileL", finaleClosedDoor.transform, new Vector3(-0.52f, 1.66f, 0f), new Vector3(0.34f, 0.48f, 0.08f), assets.WoodMat);
            CreateBox("FinaleDoor_StileR", finaleClosedDoor.transform, new Vector3(0.52f, 1.66f, 0f), new Vector3(0.34f, 0.48f, 0.08f), assets.WoodMat);
            GameObject fGlass = CreateBox("FinaleDoor_Glass", finaleClosedDoor.transform, new Vector3(0f, 1.66f, 0f), new Vector3(0.70f, 0.48f, 0.03f), assets.FrostedGlassMat);
            Renderer fGlassR = fGlass.GetComponent<Renderer>();
            if (fGlassR != null) fGlassR.shadowCastingMode = ShadowCastingMode.Off;
            finaleClosedDoor.SetActive(false);

            GameObject finaleBrotherShadow = CreateBrotherShadowFigure("Shadow_Brother_FinaleOutside", root.transform, new Vector3(0f, 0f, 3.7f), Quaternion.Euler(0f, 180f, 0f), assets.ShadowMat, assets.MetalMat, out _);
            finaleBrotherShadow.SetActive(false);

            CreatePointLight("Light_Finale_Dim", root.transform, new Vector3(0f, 2.6f, 0f), new Color(0.50f, 0.70f, 0.90f), 8.0f, 2.2f);
            CreatePointLight("Light_Finale_DoorBack", root.transform, new Vector3(0f, 2.1f, 4.3f), new Color(0.65f, 0.85f, 1.0f), 6.5f, 3.8f);

            GameObject sunObj = new GameObject("Light_GoodEnding_WarmSun");
            sunObj.transform.SetParent(root.transform, false);
            sunObj.transform.position = new Vector3(0f, 2.4f, 4.8f);
            Light goodEndingSunLight = sunObj.AddComponent<Light>();
            goodEndingSunLight.type = LightType.Point;
            goodEndingSunLight.color = new Color(1.0f, 0.96f, 0.88f);
            goodEndingSunLight.range = 18f;
            goodEndingSunLight.intensity = 9.0f;
            goodEndingSunLight.enabled = false;

            GameObject trigObj = new GameObject("Trigger_Stage07_Finale");
            trigObj.transform.SetParent(root.transform, false);
            trigObj.transform.position = new Vector3(0f, 1.2f, 0.6f);
            BoxCollider trigCol = trigObj.AddComponent<BoxCollider>();
            trigCol.isTrigger = true;
            trigCol.size = new Vector3(4.8f, 2.4f, 1.6f);

            StageTriggerZone finaleTrigger = trigObj.AddComponent<StageTriggerZone>();
            SerializedObject trigSo = new SerializedObject(finaleTrigger);
            trigSo.FindProperty("_requireSpecificStage").boolValue = true;
            trigSo.FindProperty("_requiredStage").enumValueIndex = GetEnumPropertyIndex(
                trigSo.FindProperty("_requiredStage"),
                StoryStage.Stage06_PTLoopCorridor.ToString());
            trigSo.FindProperty("_advanceStageOnTrigger").boolValue = true;
            trigSo.FindProperty("_useExplicitTargetStage").boolValue = true;
            trigSo.FindProperty("_targetStage").enumValueIndex = GetEnumPropertyIndex(
                trigSo.FindProperty("_targetStage"),
                StoryStage.Stage07_Finale.ToString());
            trigSo.FindProperty("_startFinaleCountdownOnStage07").boolValue = true;
            trigSo.FindProperty("_triggerOnce").boolValue = true;
            trigSo.FindProperty("_gizmoColor").colorValue = new Color(1f, 0.4f, 0.1f, 0.30f);
            trigSo.ApplyModifiedPropertiesWithoutUndo();

            // 门旁可推倒重型衣柜
            GameObject wardrobeObj = CreateBox("Interactable_FinaleWardrobe", root.transform, new Vector3(-1.15f, 1.10f, 2.05f), new Vector3(1.25f, 2.20f, 0.75f), assets.WoodMat);
            wardrobeObj.layer = interactableLayer;

            Rigidbody rb = wardrobeObj.AddComponent<Rigidbody>();
            rb.mass = 80f;
            rb.isKinematic = true;
            rb.useGravity = true;

            Transform pushDirAnchor = CreateAnchor("PushDirectionAnchor", wardrobeObj.transform, new Vector3(-1.15f, 1.10f, 2.05f), Quaternion.Euler(0f, 45f, 0f));

            FinaleWardrobe finaleWardrobe = wardrobeObj.AddComponent<FinaleWardrobe>();
            SerializedObject fwSo = new SerializedObject(finaleWardrobe);
            fwSo.FindProperty("_countdownDuration").floatValue = 15f;
            fwSo.FindProperty("_autoStartOnStage07").boolValue = true;
            fwSo.FindProperty("_pushPromptText").stringValue = "[E] 推倒大衣柜死死堵住房门！";
            fwSo.FindProperty("_wardrobeRigidbody").objectReferenceValue = rb;
            fwSo.FindProperty("_pushDirectionReference").objectReferenceValue = pushDirAnchor;
            fwSo.FindProperty("_pushImpulse").floatValue = 1100f;
            fwSo.FindProperty("_toppleTorque").vector3Value = new Vector3(180f, 0f, 0f);
            fwSo.FindProperty("_sanityVolumeController").objectReferenceValue = sanityController;
            fwSo.FindProperty("_endingPanelUI").objectReferenceValue = endingPanelUI;
            fwSo.FindProperty("_endingPanelDelay").floatValue = 1.8f;
            fwSo.ApplyModifiedPropertiesWithoutUndo();

            Transform spawn = CreateAnchor("Spawn_Finale_Bedroom", root.transform, new Vector3(0f, 0f, -1.6f), Quaternion.identity);
            List<HorrorGame.Player.SecurityCameraFeed> feeds = new List<HorrorGame.Player.SecurityCameraFeed>();
            BuildPlayerRig(spawn, interactableLayer, assets, feeds, null, finaleWardrobe, out FirstPersonController fpc, out PhoneMonitorController phone, out MainGameHUD mainHud);
            BindPhoneToClueReader(clueReaderUI, phone);
            BindBasicMainHudLabels(mainHud);

            GameObject bridgeObj = new GameObject("FinaleBridge");
            FullGameDirectorBridge bridge = bridgeObj.AddComponent<FullGameDirectorBridge>();
            SerializedObject bSo = new SerializedObject(bridge);
            bSo.FindProperty("_playerController").objectReferenceValue = fpc;
            bSo.FindProperty("_finaleWardrobe").objectReferenceValue = finaleWardrobe;
            bSo.FindProperty("_finaleEnterTrigger").objectReferenceValue = finaleTrigger;
            bSo.FindProperty("_finaleClosedDoor").objectReferenceValue = finaleClosedDoor;
            bSo.FindProperty("_finaleBrotherShadow").objectReferenceValue = finaleBrotherShadow;
            bSo.FindProperty("_goodEndingWarmSunLight").objectReferenceValue = goodEndingSunLight;
            bSo.FindProperty("_finaleEnterMonologue").stringValue = "门外那个高大驼背的人影正在疯狂撞门！15 秒内决定：按 [E] 推倒衣柜堵门，还是克制不动？";
            bSo.FindProperty("_enablePlaceholderAudio").boolValue = true;
            bSo.ApplyModifiedPropertiesWithoutUndo();

            FinalizeScene(scene, Scene04Path);
        }

        private struct SharedAssets
        {
            public ClueDataSO[] Clues;
            public Material Ps1RetroMat;
            public TMP_FontAsset ChineseFont;
            public RenderTexture MonitorRt;
            public Texture2D StaticNoiseTex;
            public Material PhoneScreenMat;
            public Material FrostedGlassMat;
            public Material FloorMat;
            public Material WallMat;
            public Material WoodMat;
            public Material FabricMat;
            public Material PaperMat;
            public Material MetalMat;
            public Material ShadowMat;
            public Material PhoneBodyMat;
            public Material LampShadeMat;
            public Material CourtyardGroundMat;
            public Material WindmillWallMat;
            public Material LoopFrameNormMat;
            public Material LoopFrameWarnMat;
            public Material LoopFrameBloodMat;
        }

        private static SharedAssets PrepareNewScene(out Scene scene, out int interactableLayer)
        {
            EnsureFolder(ScenesFolder);
            EnsureFolder(MaterialsFolder);
            EnsureFolder(DataFolder);

            interactableLayer = EnsureLayerExists(InteractableLayerName);
            EnsureLayerExists(HallucinationOnlyLayerName);
            EnsureLayerExists(RealityOnlyLayerName);
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            SharedAssets assets = new SharedAssets
            {
                Clues = LoadOrCreateAllSixClues(),
                Ps1RetroMat = CreateOrUpdatePs1RetroMaterial(),
                ChineseFont = ResolveOrCreateChineseTmpFont(),
                MonitorRt = CreateOrLoadMonitorRenderTexture(),
                StaticNoiseTex = CreateOrLoadStaticNoiseTexture(),
                FrostedGlassMat = CreateOrUpdateFrostedGlassMaterial(),
                FloorMat = CreateOrUpdateLitMaterial("Mat_Act1_Floor", new Color(0.14f, 0.16f, 0.20f)),
                WallMat = CreateOrUpdateLitMaterial("Mat_Act1_Wall", new Color(0.24f, 0.28f, 0.33f)),
                WoodMat = CreateOrUpdateLitMaterial("Mat_Act1_DarkWood", new Color(0.21f, 0.15f, 0.10f)),
                FabricMat = CreateOrUpdateLitMaterial("Mat_Act1_Bedding", new Color(0.21f, 0.27f, 0.34f)),
                PaperMat = CreateOrUpdateLitMaterial("Mat_Act1_Paper", new Color(0.95f, 0.92f, 0.84f)),
                MetalMat = CreateOrUpdateLitMaterial("Mat_Act1_LunchBox", new Color(0.72f, 0.75f, 0.78f)),
                ShadowMat = CreateOrUpdateLitMaterial("Mat_Act1_Shadow", new Color(0.02f, 0.02f, 0.03f)),
                PhoneBodyMat = CreateOrUpdateLitMaterial("Mat_Act1_PhoneBody", new Color(0.07f, 0.07f, 0.09f)),
                LampShadeMat = CreateOrUpdateEmissiveMaterial("Mat_Act1_LampShade", new Color(0.92f, 0.72f, 0.36f), new Color(0.95f, 0.68f, 0.30f) * 0.95f),
                CourtyardGroundMat = CreateOrUpdateLitMaterial("Mat_Prologue_Ground", new Color(0.42f, 0.38f, 0.22f)),
                WindmillWallMat = CreateOrUpdateLitMaterial("Mat_Prologue_Windmill", new Color(0.86f, 0.68f, 0.34f)),
                LoopFrameNormMat = CreateOrUpdateLitMaterial("Mat_Loop_FrameNormal", new Color(0.45f, 0.42f, 0.36f)),
                LoopFrameWarnMat = CreateOrUpdateLitMaterial("Mat_Loop_FrameDistort1", new Color(0.55f, 0.14f, 0.12f)),
                LoopFrameBloodMat = CreateOrUpdateLitMaterial("Mat_Loop_FrameDistort2", new Color(0.18f, 0.02f, 0.03f))
            };
            assets.PhoneScreenMat = CreateOrUpdatePhoneScreenMaterial(assets.MonitorRt);

            EnsureFullScreenPassOnRenderer("Assets/Settings/PC_Renderer.asset", assets.Ps1RetroMat);
            EnsureFullScreenPassOnRenderer("Assets/Settings/Mobile_Renderer.asset", assets.Ps1RetroMat);
            return assets;
        }

        private static void FinalizeScene(Scene scene, string scenePath)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
            EnsureSceneInBuildSettings(scenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            SceneAsset savedAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath);
            if (savedAsset != null)
            {
                EditorGUIUtility.PingObject(savedAsset);
            }

            Debug.Log($"[StandaloneScenesBuilder] 独立场景已生成：{scenePath}");
        }

        private static ClueDataSO[] LoadOrCreateAllSixClues()
        {
            ClueDataSO[] list =
            {
                EnsureClue(DataFolder + "/Clue01_PillBottle.asset", "Clue01_PillBottle", "《撕碎的出院医嘱》",
                    "主治医嘱：患者断药后会出现严重视听扭曲、阅读障碍与被害妄想，常将身边的亲人误看作漆黑怪物，并产生强烈的锁门防卫冲动。",
                    "药瓶底部的手写便签（亲哥哥笔迹）：‘弟，你把备用药忘在疗养院了，哥明早再去取。家里有我和嫂子在，别怕，晚上记得早点睡。’",
                    "[E] 查看床头纸条", "……备用药落在疗养院了？门外那个低矮喘气的黑影，到底是什么东西？", 1001),
                EnsureClue(DataFolder + "/Clue02_Receipt.asset", "Clue02_Receipt", "《门缝塞进的涂鸦纸条》",
                    "歪歪扭扭的蜡笔字画着一个大黑影怪物和几条抓痕：‘锁门！怪物就在门外，不准出来，快滚出去！’",
                    "纸条背面是7岁小侄子稚嫩的字迹与画：‘怪叔叔别怕，大黑狗只是想找你玩，我偷偷把绘本从门缝塞给你，明天陪我拼积木好不好？’",
                    "[E] 捡起门缝下的涂鸦纸条", "门缝下面塞进了怪东西……走廊里有个高挑纤细的黑影正提着铁盒朝卧室走来！快躲进衣柜！", 2002),
                EnsureClue(DataFolder + "/Clue03_LunchBox.asset", "Clue03_LunchBox", "《温热的铁盒》",
                    "那个高挑纤细的黑影推门进屋，环顾一圈后在床头放下沉重铁盒。隔墙隐约传来她压低的争吵声：‘家里住个疯子我天天提心吊胆，什么时候才是个头……’",
                    "压在保温铁盒下的字条（嫂子笔迹）：‘嘴上跟你哥吵了两句别往心里去。知道你怕生，汤给你热在床头了，趁热喝完早点休息。’",
                    "[E] 查看床头的铁盒", "刚才进屋的……竟然是嫂子？门锁似乎松动了，出去看看（可随时按 [Tab] 重读旧纸条）。", 3003),
                EnsureClue(DataFolder + "/Clue04_ExpressWaybill.asset", "Clue04_ExpressWaybill", "《未拆封的快递单》",
                    "快递面单沾满黑渍，只露出‘林宇（精神观察）’字样，像某种把疯子锁门关押的移交记录。",
                    "副联备注（亲哥哥填写）：‘疗养院加急寄出的抗幻觉备用处方药，请务必今晚送达，我弟弟断药撑不住。’",
                    "[E] 查看茶几快递单", "这是哥哥替我联系疗养院加急寄来的药……", 4004),
                EnsureClue(DataFolder + "/Clue05_PhotoAlbum.asset", "Clue05_PhotoAlbum", "《残缺的家庭相册》",
                    "照片里几个高矮不一的人影脸部模糊发黑，背后是疗养院外那座高耸的黄色风车，宛如一群盯着我的怪物。",
                    "相纸背面（亲哥哥笔迹）：‘接弟弟出院全家福——我和嫂子、小宝，还有家门口等你的大黑狗。风车镇只是疗养院外的小院，回家吧。’",
                    "[E] 翻看边柜相册", "高个驼背的是哥哥、高挑的是嫂子、矮小的是小侄子、伏地的是大黑狗……按 [Tab] 重读先前的线索吧。", 5005),
                EnsureClue(DataFolder + "/Clue06_VoiceMessage.asset", "Clue06_VoiceMessage", "《未接语音转写》",
                    "凌晨 00:03 语音片段：‘你别锁门，我是怪物吗？快开开门，别躲着我了，我马上撞门进来了……’",
                    "完整语音转写（亲哥哥急促喘息声）：‘弟！哥冒雨回疗养院拿到药了！你断药产生幻觉了，哥不是怪物，别推衣柜堵门，开开门让我把药给你！’",
                    "[E] 查看语音转写纸条", "门外拼命撞门想进来的……是连夜去给我取药的亲哥哥！", 6006)
            };

            AssetDatabase.SaveAssets();
            return new[]
            {
                AssetDatabase.LoadAssetAtPath<ClueDataSO>(DataFolder + "/Clue01_PillBottle.asset"),
                AssetDatabase.LoadAssetAtPath<ClueDataSO>(DataFolder + "/Clue02_Receipt.asset"),
                AssetDatabase.LoadAssetAtPath<ClueDataSO>(DataFolder + "/Clue03_LunchBox.asset"),
                AssetDatabase.LoadAssetAtPath<ClueDataSO>(DataFolder + "/Clue04_ExpressWaybill.asset"),
                AssetDatabase.LoadAssetAtPath<ClueDataSO>(DataFolder + "/Clue05_PhotoAlbum.asset"),
                AssetDatabase.LoadAssetAtPath<ClueDataSO>(DataFolder + "/Clue06_VoiceMessage.asset")
            };
        }

        private static ClueDataSO EnsureClue(
            string path, string clueId, string title, string surfaceText, string backText,
            string promptOverride, string monologue, int glitchSeed)
        {
            ClueDataSO asset = AssetDatabase.LoadAssetAtPath<ClueDataSO>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<ClueDataSO>();
                AssetDatabase.CreateAsset(asset, path);
            }

            SerializedObject so = new SerializedObject(asset);
            so.FindProperty("_clueId").stringValue = clueId;
            so.FindProperty("_clueTitle").stringValue = title;
            so.FindProperty("_countsAsCoreClue").boolValue = true;
            so.FindProperty("_surfaceHorrorText").stringValue = surfaceText;
            so.FindProperty("_backTruthText").stringValue = backText;
            so.FindProperty("_glitchSeed").intValue = glitchSeed;
            so.FindProperty("_interactionPromptOverride").stringValue = promptOverride;
            so.FindProperty("_onReadMonologue").stringValue = monologue;
            so.FindProperty("_onReadMonologueDuration").floatValue = 4.8f;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static void SetupBaseLighting(Color ambientColor, Color fogColor, float fogDensity)
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = ambientColor;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;

            GameObject dirLightObj = new GameObject("Directional Light");
            Light dirLight = dirLightObj.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.enabled = false;
            dirLightObj.SetActive(false);
        }

        private static void BuildGameDirector(StoryStage initialStage, float initialClarity)
        {
            GameObject directorObj = new GameObject("GameDirector");
            GameDirector director = directorObj.AddComponent<GameDirector>();
            directorObj.AddComponent<SimpleInventory>();

            GameObject respawnObj = new GameObject("Respawn_BedroomBed");
            respawnObj.transform.SetPositionAndRotation(new Vector3(0f, 0f, -0.8f), Quaternion.identity);

            SerializedObject so = new SerializedObject(director);
            so.FindProperty("_initialStage").enumValueIndex = GetEnumPropertyIndex(
                so.FindProperty("_initialStage"),
                initialStage.ToString());
            so.FindProperty("_persistAcrossScenes").boolValue = false;
            so.FindProperty("_initialReadingClarity").floatValue = initialClarity;
            so.FindProperty("_finaleCountdownDuration").floatValue = 15f;
            so.FindProperty("_bedroomRespawnAnchor").objectReferenceValue = respawnObj.transform;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static SanityVolumeController BuildSanityVolumeController(Material ps1RetroMat, VisualPreset initialPreset)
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
                initialPreset.ToString());
            so.ApplyModifiedPropertiesWithoutUndo();
            return controller;
        }

        private static void BuildUiCanvas(
            TMP_FontAsset chineseFont,
            bool includeEndingPanel,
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

            // 1. 底部内心独白字幕条
            GameObject subRoot = new GameObject("SubtitlesUI");
            subRoot.transform.SetParent(canvasObj.transform, false);
            SetAnchoredRect(subRoot.AddComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 68f), new Vector2(1240f, 110f));
            CanvasGroup subGroup = subRoot.AddComponent<CanvasGroup>();

            GameObject subBg = CreateUiPanel("Background", subRoot.transform, new Color(0.02f, 0.03f, 0.05f, 0.86f));
            StretchFull(subBg.GetComponent<RectTransform>());
            TMP_Text subText = CreateTmpText("SubtitleText", subBg.transform, chineseFont, 30, TextAlignmentOptions.Center, Color.white);
            StretchFull(subText.rectTransform);
            subText.rectTransform.offsetMin = new Vector2(30f, 12f);
            subText.rectTransform.offsetMax = new Vector2(-30f, -12f);

            SubtitlesUI subtitlesUI = subRoot.AddComponent<SubtitlesUI>();
            SerializedObject subSo = new SerializedObject(subtitlesUI);
            subSo.FindProperty("_canvasGroup").objectReferenceValue = subGroup;
            subSo.FindProperty("_subtitleText").objectReferenceValue = subText;
            subSo.FindProperty("_backgroundRoot").objectReferenceValue = subBg;
            subSo.FindProperty("_enableTypewriter").boolValue = true;
            subSo.FindProperty("_charactersPerSecond").floatValue = 28f;
            subSo.ApplyModifiedPropertiesWithoutUndo();

            // 2. 双面线索阅读器与左侧清单（含动态乱码解码与 Tab 重读）
            GameObject readerObj = new GameObject("ClueReaderUI");
            readerObj.transform.SetParent(canvasObj.transform, false);
            StretchFull(readerObj.AddComponent<RectTransform>());

            GameObject readerPanel = CreateUiPanel("ReaderPanel", readerObj.transform, new Color(0.03f, 0.03f, 0.05f, 0.92f));
            SetAnchoredRect(readerPanel.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1160f, 640f));
            CanvasGroup readerGroup = readerPanel.AddComponent<CanvasGroup>();

            GameObject archivePanel = CreateUiPanel("ArchivePanel", readerPanel.transform, new Color(0.06f, 0.07f, 0.09f, 0.96f));
            SetAnchoredRect(archivePanel.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(310f, 0f));

            TMP_Text archiveHeaderText = CreateTmpText("ArchiveHeaderText", archivePanel.transform, chineseFont, 22, TextAlignmentOptions.MidlineLeft, new Color(0.85f, 0.90f, 0.95f));
            SetAnchoredRect(archiveHeaderText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(-28f, 34f));

            GameObject clueListObj = new GameObject("ClueListContainer");
            clueListObj.transform.SetParent(archivePanel.transform, false);
            RectTransform clueListRect = clueListObj.AddComponent<RectTransform>();
            StretchFull(clueListRect);
            clueListRect.offsetMin = new Vector2(0f, 12f);
            clueListRect.offsetMax = new Vector2(0f, -58f);

            VerticalLayoutGroup listLayout = clueListObj.AddComponent<VerticalLayoutGroup>();
            listLayout.spacing = 8f;
            listLayout.padding = new RectOffset(12, 12, 10, 10);
            listLayout.childControlWidth = true;
            listLayout.childControlHeight = false;
            listLayout.childForceExpandWidth = true;
            listLayout.childForceExpandHeight = false;

            Button listItemTemplate = CreateUiButton("ClueListItemTemplate", clueListObj.transform, chineseFont, "线索条目", new Color(0.11f, 0.13f, 0.16f, 0.92f), out TMP_Text templateLabel);
            LayoutElement templateLayout = listItemTemplate.gameObject.AddComponent<LayoutElement>();
            templateLayout.preferredHeight = 52f;
            templateLayout.minHeight = 52f;
            templateLabel.fontSize = 19;
            templateLabel.alignment = TextAlignmentOptions.MidlineLeft;
            templateLabel.margin = new Vector4(12f, 4f, 12f, 4f);
            listItemTemplate.gameObject.SetActive(false);

            GameObject contentArea = new GameObject("ContentArea");
            contentArea.transform.SetParent(readerPanel.transform, false);
            RectTransform contentRect = contentArea.AddComponent<RectTransform>();
            StretchFull(contentRect);
            contentRect.offsetMin = new Vector2(324f, 0f);

            TMP_Text clarityText = CreateTmpText("ClarityText", contentArea.transform, chineseFont, 22, TextAlignmentOptions.TopRight, new Color(0.55f, 0.92f, 1f));
            SetAnchoredRect(clarityText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-34f, -24f), new Vector2(260f, 36f));

            TMP_Text titleText = CreateTmpText("TitleText", contentArea.transform, chineseFont, 30, TextAlignmentOptions.TopLeft, new Color(1f, 0.90f, 0.58f));
            titleText.rectTransform.anchorMin = new Vector2(0f, 1f);
            titleText.rectTransform.anchorMax = new Vector2(1f, 1f);
            titleText.rectTransform.offsetMin = new Vector2(34f, -68f);
            titleText.rectTransform.offsetMax = new Vector2(-300f, -20f);

            TMP_Text sideText = CreateTmpText("SideIndicatorText", contentArea.transform, chineseFont, 19, TextAlignmentOptions.MidlineLeft, new Color(0.75f, 0.85f, 0.95f));
            sideText.rectTransform.anchorMin = new Vector2(0f, 1f);
            sideText.rectTransform.anchorMax = new Vector2(1f, 1f);
            sideText.rectTransform.offsetMin = new Vector2(34f, -98f);
            sideText.rectTransform.offsetMax = new Vector2(-34f, -68f);

            TMP_Text bodyText = CreateTmpText("BodyText", contentArea.transform, chineseFont, 26, TextAlignmentOptions.TopLeft, Color.white);
            StretchFull(bodyText.rectTransform);
            bodyText.rectTransform.offsetMin = new Vector2(34f, 102f);
            bodyText.rectTransform.offsetMax = new Vector2(-34f, -110f);

            Button flipBtn = CreateUiButton("FlipButton", contentArea.transform, chineseFont, "[F] 翻看背面", new Color(0.20f, 0.25f, 0.30f, 1f), out TMP_Text flipLabel);
            SetAnchoredRect(flipBtn.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(34f, 26f), new Vector2(220f, 52f));

            Button closeBtn = CreateUiButton("CloseButton", contentArea.transform, chineseFont, "[Esc / Tab] 关闭", new Color(0.30f, 0.16f, 0.16f, 1f), out TMP_Text _);
            SetAnchoredRect(closeBtn.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-34f, 26f), new Vector2(220f, 52f));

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
            readerSo.FindProperty("_frontSideLabel").stringValue = "正面 · 第一印象";
            readerSo.FindProperty("_backSideLabel").stringValue = "背面 · 隐藏真相";
            readerSo.FindProperty("_flipToBackLabel").stringValue = "[F] 翻看背面";
            readerSo.FindProperty("_flipToFrontLabel").stringValue = "[F] 返回正面";
            readerSo.FindProperty("_clarityText").objectReferenceValue = clarityText;
            readerSo.FindProperty("_archivePanelRoot").objectReferenceValue = archivePanel;
            readerSo.FindProperty("_archiveHeaderText").objectReferenceValue = archiveHeaderText;
            readerSo.FindProperty("_clueListContainer").objectReferenceValue = clueListObj.transform;
            readerSo.FindProperty("_clueListItemTemplate").objectReferenceValue = listItemTemplate;
            readerSo.FindProperty("_clarityFormat").stringValue = "[认知清晰度: {0}%]";
            readerSo.FindProperty("_archiveHeaderFormat").stringValue = "已收集线索 ({0})";
            readerSo.FindProperty("_emptyArchiveTitle").stringValue = "暂未收集任何线索";
            readerSo.FindProperty("_emptyArchiveBody").stringValue = "探索房间并按 [E] 拾取纸条或物品后，可随时按 [Tab] 打开此列表重读。\n随着阶段推进与线索增多，文字清晰度会逐步提升。";
            readerSo.FindProperty("_enableDynamicGlitchDecoding").boolValue = true;
            readerSo.ApplyModifiedPropertiesWithoutUndo();

            endingPanelUI = null;
            if (includeEndingPanel)
            {
                GameObject endingObj = new GameObject("EndingPanelUI");
                endingObj.transform.SetParent(canvasObj.transform, false);
                StretchFull(endingObj.AddComponent<RectTransform>());

                GameObject endingPanel = CreateUiPanel("EndingPanel", endingObj.transform, new Color(0.02f, 0.02f, 0.03f, 0.92f));
                StretchFull(endingPanel.GetComponent<RectTransform>());
                CanvasGroup endingGroup = endingPanel.AddComponent<CanvasGroup>();

                TMP_Text endTitle = CreateTmpText("EndingTitleText", endingPanel.transform, chineseFont, 48, TextAlignmentOptions.Center, new Color(1f, 0.92f, 0.65f));
                SetAnchoredRect(endTitle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 180f), new Vector2(960f, 80f));

                TMP_Text endDesc = CreateTmpText("EndingDescriptionText", endingPanel.transform, chineseFont, 28, TextAlignmentOptions.Center, Color.white);
                SetAnchoredRect(endDesc.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(940f, 220f));

                TMP_Text endClues = CreateTmpText("ClueProgressText", endingPanel.transform, chineseFont, 26, TextAlignmentOptions.Center, new Color(0.65f, 0.90f, 1f));
                SetAnchoredRect(endClues.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -120f), new Vector2(640f, 52f));

                Button replayBtn = CreateUiButton("ReplayButton", endingPanel.transform, chineseFont, "重玩本幕", new Color(0.20f, 0.34f, 0.24f, 1f), out TMP_Text _);
                SetAnchoredRect(replayBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-130f, -210f), new Vector2(210f, 58f));

                Button quitBtn = CreateUiButton("QuitButton", endingPanel.transform, chineseFont, "退出游戏", new Color(0.32f, 0.16f, 0.16f, 1f), out TMP_Text _);
                SetAnchoredRect(quitBtn.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(130f, -210f), new Vector2(210f, 58f));

                endingPanelUI = endingObj.AddComponent<EndingPanelUI>();
                SerializedObject endSo = new SerializedObject(endingPanelUI);
                endSo.FindProperty("_panelRoot").objectReferenceValue = endingPanel;
                endSo.FindProperty("_canvasGroup").objectReferenceValue = endingGroup;
                endSo.FindProperty("_endingTitleText").objectReferenceValue = endTitle;
                endSo.FindProperty("_endingDescriptionText").objectReferenceValue = endDesc;
                endSo.FindProperty("_clueProgressText").objectReferenceValue = endClues;
                endSo.FindProperty("_replayButton").objectReferenceValue = replayBtn;
                endSo.FindProperty("_quitButton").objectReferenceValue = quitBtn;
                endSo.FindProperty("_badEndingTitle").stringValue = "坏结局 · 永驻风车镇";
                endSo.FindProperty("_badEndingDescription").stringValue = "你倾尽全力推倒大衣柜堵死了门。\n世界重新跌回那片温柔泛黄的旧光景——你把哥哥连同他手中淋雨取回的药一起关在了门外。";
                endSo.FindProperty("_goodEndingTitle").stringValue = "真结局 · 门外的光";
                endSo.FindProperty("_goodEndingDescription").stringValue = "你克制住了把门堵死的冲动。\n房门被撞开的瞬间，暖白晨光倾泻进房间——门外没有怪物，只有浑身湿透、握着药瓶喘息的哥哥，以及客厅里担忧等待的嫂子、小侄子与大黑狗。";
                endSo.FindProperty("_totalCoreClues").intValue = 6;
                endSo.FindProperty("_clueProgressFormat").stringValue = "本局收集真相线索：{0} / {1}";
                endSo.FindProperty("_autoShowOnDirectorEnding").boolValue = false;
                endSo.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void BuildPlayerRig(
            Transform spawnAnchor,
            int interactableLayer,
            SharedAssets assets,
            List<HorrorGame.Player.SecurityCameraFeed> cameraFeeds,
            WeepingShadow weepingShadow,
            FinaleWardrobe finaleWardrobe,
            out FirstPersonController fpc,
            out PhoneMonitorController phoneController,
            out MainGameHUD mainHud)
        {
            GameObject playerObj = new GameObject("Player");
            playerObj.tag = "Player";
            playerObj.transform.SetPositionAndRotation(spawnAnchor.position, spawnAnchor.rotation);

            CharacterController cc = playerObj.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.28f;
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

            UniversalAdditionalCameraData urpCamData = mainCamObj.AddComponent<UniversalAdditionalCameraData>();
            urpCamData.renderPostProcessing = true;

            int hallucinationLayer = LayerMask.NameToLayer(HallucinationOnlyLayerName);
            if (hallucinationLayer >= 0)
            {
                mainCam.cullingMask &= ~(1 << hallucinationLayer);
            }

            GameObject flashObj = new GameObject("FlashlightSpot");
            flashObj.transform.SetParent(mainCamObj.transform, false);
            flashObj.transform.localPosition = new Vector3(0.14f, -0.10f, 0.08f);
            Light flashlightSpot = flashObj.AddComponent<Light>();
            flashlightSpot.type = LightType.Spot;
            flashlightSpot.color = new Color(1f, 0.94f, 0.82f);
            flashlightSpot.range = 18f;
            flashlightSpot.spotAngle = 56f;
            flashlightSpot.innerSpotAngle = 28f;
            flashlightSpot.intensity = 8.0f;
            flashlightSpot.shadows = LightShadows.Soft;

            FlashlightController flashlight = playerObj.AddComponent<FlashlightController>();
            SerializedObject flashSo = new SerializedObject(flashlight);
            flashSo.FindProperty("_flashlight").objectReferenceValue = flashlightSpot;
            flashSo.FindProperty("_startOn").boolValue = true;
            flashSo.ApplyModifiedPropertiesWithoutUndo();

            if (weepingShadow != null)
            {
                SerializedObject wsSo = new SerializedObject(weepingShadow);
                wsSo.FindProperty("_playerCamera").objectReferenceValue = mainCam;
                wsSo.FindProperty("_playerFlashlight").objectReferenceValue = flashlightSpot;
                wsSo.FindProperty("_playerTarget").objectReferenceValue = playerObj.transform;
                wsSo.ApplyModifiedPropertiesWithoutUndo();
            }

            if (finaleWardrobe != null)
            {
                SerializedObject fwSo = new SerializedObject(finaleWardrobe);
                fwSo.FindProperty("_cameraShakeTarget").objectReferenceValue = mainCamObj.transform;
                fwSo.ApplyModifiedPropertiesWithoutUndo();
            }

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
            phoneBody.GetComponent<Renderer>().sharedMaterial = assets.PhoneBodyMat;

            GameObject phoneScreen = GameObject.CreatePrimitive(PrimitiveType.Quad);
            phoneScreen.name = "PhoneScreen";
            phoneScreen.transform.SetParent(phoneRoot.transform, false);
            phoneScreen.transform.localPosition = new Vector3(0f, 0.004f, -0.007f);
            phoneScreen.transform.localScale = new Vector3(0.096f, 0.155f, 1f);
            UnityEngine.Object.DestroyImmediate(phoneScreen.GetComponent<Collider>());
            Renderer screenRenderer = phoneScreen.GetComponent<Renderer>();
            screenRenderer.sharedMaterial = assets.PhoneScreenMat;

            GameObject screenLightObj = new GameObject("PhoneScreenLight");
            screenLightObj.transform.SetParent(phoneRoot.transform, false);
            screenLightObj.transform.localPosition = new Vector3(0f, 0f, -0.06f);
            Light screenLight = screenLightObj.AddComponent<Light>();
            screenLight.type = LightType.Point;
            screenLight.range = 1.6f;
            screenLight.intensity = 0.45f;
            screenLight.color = new Color(0.72f, 0.90f, 1f);
            screenLight.enabled = false;

            fpc = playerObj.AddComponent<FirstPersonController>();
            SerializedObject fpcSo = new SerializedObject(fpc);
            fpcSo.FindProperty("_cameraPivot").objectReferenceValue = cameraPivot.transform;
            fpcSo.ApplyModifiedPropertiesWithoutUndo();

            phoneController = playerObj.AddComponent<PhoneMonitorController>();
            SerializedObject phoneSo = new SerializedObject(phoneController);
            phoneSo.FindProperty("_phoneModelRoot").objectReferenceValue = phoneRoot.transform;
            phoneSo.FindProperty("_loweredAnchor").objectReferenceValue = loweredAnchor.transform;
            phoneSo.FindProperty("_raisedAnchor").objectReferenceValue = raisedAnchor.transform;
            phoneSo.FindProperty("_phoneScreenLight").objectReferenceValue = screenLight;
            phoneSo.FindProperty("_monitorRenderTexture").objectReferenceValue = assets.MonitorRt;
            phoneSo.FindProperty("_phoneScreenRenderer").objectReferenceValue = screenRenderer;
            phoneSo.FindProperty("_noSignalFallbackTexture").objectReferenceValue = assets.StaticNoiseTex;
            phoneSo.FindProperty("_staticNoiseTexture").objectReferenceValue = assets.StaticNoiseTex;
            phoneSo.FindProperty("_playerController").objectReferenceValue = fpc;

            SerializedProperty feedsProp = phoneSo.FindProperty("_cameraFeeds");
            feedsProp.arraySize = cameraFeeds.Count;
            for (int i = 0; i < cameraFeeds.Count; i++)
            {
                SerializedProperty elem = feedsProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("cameraId").stringValue = cameraFeeds[i].cameraId;
                elem.FindPropertyRelative("displayName").stringValue = cameraFeeds[i].displayName;
                elem.FindPropertyRelative("feedCamera").objectReferenceValue = cameraFeeds[i].feedCamera;
                elem.FindPropertyRelative("feedComponent").objectReferenceValue = cameraFeeds[i].feedComponent;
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

            mainHud = playerObj.AddComponent<MainGameHUD>();
            SerializedObject hudSo = new SerializedObject(mainHud);
            hudSo.FindProperty("_playerInteraction").objectReferenceValue = interaction;
            hudSo.FindProperty("_phoneMonitor").objectReferenceValue = phoneController;
            hudSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BindPhoneToClueReader(ClueReaderUI clueReaderUI, PhoneMonitorController phoneController)
        {
            if (clueReaderUI == null || phoneController == null) return;
            SerializedObject so = new SerializedObject(clueReaderUI);
            so.FindProperty("_phoneMonitor").objectReferenceValue = phoneController;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BindBasicMainHudLabels(MainGameHUD mainHud)
        {
            if (mainHud == null) return;
            SerializedObject hudSo = new SerializedObject(mainHud);
            hudSo.FindProperty("_hideCountdownFormat").stringValue = "危机警告：快躲进衣柜！({0:F1}s)";
            hudSo.FindProperty("_closetControlsHint").stringValue = "[长按 Space] 屏息   |   [鼠标] 门缝偷看   |   [E] 离开衣柜";
            hudSo.FindProperty("_phoneControlsFormat").stringValue = "{0}   |   [Q/E] 切换机位   |   [R] 刷新信号   |   [右键] 收起";
            hudSo.FindProperty("_controlsReminder").stringValue = "[WASD] 移动  [Shift] 疾跑  [C] 蹲伏  [E] 交互  [F] 手电  [右键] 手机  [Tab] 线索";
            hudSo.FindProperty("_clarityHudFormat").stringValue = "[认知清晰度: {0}%]";
            hudSo.FindProperty("_finaleCountdownFormat").stringValue = "撞门倒计时 {0:F1}s — [E] 推衣柜堵门 / 克制不动等开门！";
            hudSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddCctvFeed(
            Transform parent, string objName, Vector3 pos, Vector3 lookTarget,
            string cameraId, string displayName, RenderTexture monitorRt,
            List<HorrorGame.Player.SecurityCameraFeed> feedsList)
        {
            GameObject camObj = new GameObject(objName);
            camObj.transform.SetParent(parent, false);
            camObj.transform.position = pos;
            camObj.transform.LookAt(lookTarget);

            Camera cam = camObj.AddComponent<Camera>();
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.fieldOfView = 66f;
            cam.nearClipPlane = 0.1f;

            UniversalAdditionalCameraData cctvUrpData = camObj.AddComponent<UniversalAdditionalCameraData>();
            cctvUrpData.renderPostProcessing = false;

            GameObject irLightObj = new GameObject("IR_NightVisionLight");
            irLightObj.transform.SetParent(camObj.transform, false);
            Light irLight = irLightObj.AddComponent<Light>();
            irLight.type = LightType.Spot;
            irLight.color = new Color(0.75f, 0.96f, 0.84f);
            irLight.range = 15f;
            irLight.spotAngle = 96f;
            irLight.innerSpotAngle = 56f;
            irLight.intensity = 22.0f;
            irLight.shadows = LightShadows.None;
            irLight.enabled = false;

            HorrorGame.Rendering.SecurityCameraFeed feed = camObj.AddComponent<HorrorGame.Rendering.SecurityCameraFeed>();
            SerializedObject so = new SerializedObject(feed);
            so.FindProperty("_cameraId").stringValue = cameraId;
            so.FindProperty("_displayName").stringValue = displayName;
            so.FindProperty("_targetRenderTexture").objectReferenceValue = monitorRt;
            so.FindProperty("_renderInterval").floatValue = 0.08f;
            so.FindProperty("_isUnlocked").boolValue = true;
            so.FindProperty("_hasSignal").boolValue = true;
            so.FindProperty("_nightVisionLight").objectReferenceValue = irLight;
            so.ApplyModifiedPropertiesWithoutUndo();

            feedsList.Add(new HorrorGame.Player.SecurityCameraFeed
            {
                cameraId = cameraId,
                displayName = displayName,
                feedCamera = feed.FeedCamera,
                feedComponent = feed,
                isUnlocked = true,
                hasSignal = true
            });
        }

        private static GameObject CreateClueInteractableRoot(
            string name, Transform parent, Vector3 worldPos, Quaternion worldRot,
            Vector3 triggerCenter, Vector3 triggerSize, int interactableLayer,
            ClueDataSO clueData, ClueReaderUI clueReaderUI)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(worldPos, worldRot);
            root.layer = interactableLayer;

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.center = triggerCenter;
            col.size = triggerSize;

            ClueItem clueItem = root.AddComponent<ClueItem>();
            SerializedObject so = new SerializedObject(clueItem);
            so.FindProperty("_clueData").objectReferenceValue = clueData;
            so.FindProperty("_clueReaderUI").objectReferenceValue = clueReaderUI;
            so.ApplyModifiedPropertiesWithoutUndo();

            return root;
        }

        private static GameObject CreateLowDogShadowFigure(string name, Transform parent, Vector3 worldPos, Quaternion worldRot, Material shadowMat)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(worldPos, worldRot);

            GameObject body = CreateBox("DogBody", root.transform, new Vector3(0f, 0.34f, 0f), new Vector3(0.42f, 0.48f, 0.92f), shadowMat);
            UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>());
            GameObject head = CreateBox("DogHead", root.transform, new Vector3(0f, 0.48f, 0.50f), new Vector3(0.28f, 0.28f, 0.36f), shadowMat);
            UnityEngine.Object.DestroyImmediate(head.GetComponent<Collider>());

            Vector3[] legs =
            {
                new Vector3(-0.15f, 0.14f, 0.30f),
                new Vector3(0.15f, 0.14f, 0.30f),
                new Vector3(-0.15f, 0.14f, -0.32f),
                new Vector3(0.15f, 0.14f, -0.32f)
            };
            for (int i = 0; i < legs.Length; i++)
            {
                GameObject leg = CreateBox($"DogLeg_{i}", root.transform, legs[i], new Vector3(0.10f, 0.28f, 0.10f), shadowMat);
                UnityEngine.Object.DestroyImmediate(leg.GetComponent<Collider>());
            }

            return root;
        }

        private static GameObject CreateNephewShadowFigure(string name, Transform parent, Vector3 worldPos, Quaternion worldRot, Material shadowMat)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(worldPos, worldRot);

            GameObject torso = CreateBox("Body", root.transform, new Vector3(0f, 0.62f, 0f), new Vector3(0.32f, 0.95f, 0.20f), shadowMat);
            torso.transform.localRotation = Quaternion.Euler(0f, 0f, 12f);
            UnityEngine.Object.DestroyImmediate(torso.GetComponent<Collider>());

            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            head.transform.SetParent(root.transform, false);
            head.transform.localPosition = new Vector3(-0.08f, 1.24f, 0f);
            head.transform.localScale = new Vector3(0.28f, 0.28f, 0.28f);
            UnityEngine.Object.DestroyImmediate(head.GetComponent<Collider>());
            head.GetComponent<Renderer>().sharedMaterial = shadowMat;

            return root;
        }

        private static GameObject CreateBrotherShadowFigure(
            string name, Transform parent, Vector3 worldPos, Quaternion worldRot,
            Material shadowMat, Material bagMat, out GameObject bagVisual)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(worldPos, worldRot);

            GameObject torso = CreateBox("Body", root.transform, new Vector3(0f, 0.96f, 0.04f), new Vector3(0.62f, 1.62f, 0.34f), shadowMat);
            torso.transform.localRotation = Quaternion.Euler(11f, 0f, 0f);
            UnityEngine.Object.DestroyImmediate(torso.GetComponent<Collider>());

            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            head.transform.SetParent(root.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.88f, 0.16f);
            head.transform.localScale = new Vector3(0.30f, 0.34f, 0.30f);
            UnityEngine.Object.DestroyImmediate(head.GetComponent<Collider>());
            head.GetComponent<Renderer>().sharedMaterial = shadowMat;

            bagVisual = null;
            if (bagMat != null)
            {
                bagVisual = CreateBox("MedicineBag", root.transform, new Vector3(0.32f, 0.72f, 0.16f), new Vector3(0.14f, 0.24f, 0.22f), bagMat);
                UnityEngine.Object.DestroyImmediate(bagVisual.GetComponent<Collider>());
            }

            return root;
        }

        private static void EnsureSceneInBuildSettings(string scenePath)
        {
            EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes;
            for (int i = 0; i < existing.Length; i++)
            {
                if (string.Equals(existing[i].path, scenePath, System.StringComparison.OrdinalIgnoreCase))
                {
                    existing[i].enabled = true;
                    EditorBuildSettings.scenes = existing;
                    return;
                }
            }

            List<EditorBuildSettingsScene> updated = new List<EditorBuildSettingsScene>(existing)
            {
                new EditorBuildSettingsScene(scenePath, true)
            };
            EditorBuildSettings.scenes = updated.ToArray();
        }

        private static TMP_FontAsset ResolveOrCreateChineseTmpFont()
        {
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ChineseFontPath);
            if (existing != null) return existing;

            string[] candidateFontPaths =
            {
                @"C:\Windows\Fonts\msyh.ttc",
                @"C:\Windows\Fonts\simhei.ttf",
                @"C:\Windows\Fonts\Deng.ttf",
                @"C:\Windows\Fonts\simsun.ttc"
            };

            for (int i = 0; i < candidateFontPaths.Length; i++)
            {
                if (!File.Exists(candidateFontPaths[i])) continue;

                TMP_FontAsset cjkFont = TMP_FontAsset.CreateFontAsset(candidateFontPaths[i], 0, 36, 4, GlyphRenderMode.SDFAA, 1024, 1024);
                if (cjkFont == null) continue;

                cjkFont.name = "Font_ChineseDynamicSDF";
                cjkFont.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                cjkFont.isMultiAtlasTexturesEnabled = true;

                AssetDatabase.CreateAsset(cjkFont, ChineseFontPath);
                if (cjkFont.material != null)
                {
                    cjkFont.material.name = "Font_ChineseDynamicSDF_Mat";
                    AssetDatabase.AddObjectToAsset(cjkFont.material, cjkFont);
                }
                if (cjkFont.atlasTexture != null)
                {
                    cjkFont.atlasTexture.name = "Font_ChineseDynamicSDF_Atlas";
                    AssetDatabase.AddObjectToAsset(cjkFont.atlasTexture, cjkFont);
                }

                EditorUtility.SetDirty(cjkFont);
                AssetDatabase.SaveAssets();
                return cjkFont;
            }

            if (Resources.Load<TMP_Settings>("TMP Settings") != null && TMP_Settings.defaultFontAsset != null)
            {
                return TMP_Settings.defaultFontAsset;
            }

            return null;
        }

        private static Transform CreateAnchor(string name, Transform parent, Vector3 worldPos, Quaternion worldRot)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(worldPos, worldRot);
            return go.transform;
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 localOrWorldPos, Vector3 scale, Material material)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = localOrWorldPos;
            box.transform.localScale = scale;
            if (material != null) box.GetComponent<Renderer>().sharedMaterial = material;
            return box;
        }

        private static void CreatePointLight(
            string name, Transform parent, Vector3 pos, Color color,
            float range, float intensity, LightShadows shadows = LightShadows.None)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = shadows;
        }

        private static Material CreateOrUpdatePs1RetroMaterial()
        {
            Shader shader = Shader.Find(Ps1ShaderName);
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");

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
            if (mat.HasProperty("_VignetteIntensity")) mat.SetFloat("_VignetteIntensity", 0.36f);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureFullScreenPassOnRenderer(string rendererAssetPath, Material passMaterial)
        {
            UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererAssetPath);
            if (rendererData == null) return;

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

        private static RenderTexture CreateOrLoadMonitorRenderTexture()
        {
            RenderTexture existing = AssetDatabase.LoadAssetAtPath<RenderTexture>(RenderTexturePath);
            if (existing != null) return existing;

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
            if (existing != null) return existing;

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
                if (shader == null) shader = Shader.Find("Unlit/Texture");
                mat = new Material(shader) { name = "Mat_PhoneScreen" };
                AssetDatabase.CreateAsset(mat, PhoneScreenMaterialPath);
            }

            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", monitorRt);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", monitorRt);
            Color screenTint = new Color(1.55f, 1.85f, 1.70f, 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", screenTint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", screenTint);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateFrostedGlassMaterial()
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(FrostedGlassMaterialPath);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                mat = new Material(shader) { name = "Mat_Act1_FrostedGlass" };
                AssetDatabase.CreateAsset(mat, FrostedGlassMaterialPath);
            }

            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;

            Color glassColor = new Color(0.55f, 0.72f, 0.84f, 0.36f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", glassColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", glassColor);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.65f);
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
                if (shader == null) shader = Shader.Find("Standard");
                mat = new Material(shader) { name = assetName };
                AssetDatabase.CreateAsset(mat, path);
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateEmissiveMaterial(string assetName, Color color, Color emissionColor)
        {
            Material mat = CreateOrUpdateLitMaterial(assetName, color);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissionColor);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void BuildEventSystem()
        {
            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<InputSystemUIInputModule>();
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

        private static TMP_Text CreateTmpText(string name, Transform parent, TMP_FontAsset font, float fontSize, TextAlignmentOptions alignment, Color color)
        {
            GameObject go = new GameObject(name);
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.fontSize = fontSize;
            tmp.alignment = alignment;
            tmp.color = color;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            go.SetActive(true);
            return tmp;
        }

        private static Button CreateUiButton(string name, Transform parent, TMP_FontAsset font, string label, Color bgColor, out TMP_Text labelTmp)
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

        private static void SetAnchoredRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = sizeDelta;
        }

        private static int EnsureLayerExists(string layerName)
        {
            int existing = LayerMask.NameToLayer(layerName);
            if (existing >= 0) return existing;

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
                            layerProp.stringValue = layerName;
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
            if (AssetDatabase.IsValidFolder(targetFolder)) return;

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
