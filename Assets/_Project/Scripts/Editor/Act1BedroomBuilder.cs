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
    /// 第一幕：卧室惊魂（阶段 01~03）一键生成工具：
    /// 菜单路径：Tools/Build Act 1 - Bedroom
    /// 自动创建 6 份全流程中文线索 ClueDataSO、中文动态 SDF 字体、5m×6m×3m 封闭主卧与门外过道/客厅预览区、
    /// 双路低帧率监控、以及阶段 01~03 完整线性交互编排。
    /// </summary>
    public static class Act1BedroomBuilder
    {
        private const string ScenesFolder = "Assets/_Project/Scenes";
        private const string MaterialsFolder = "Assets/_Project/Materials";
        private const string DataFolder = "Assets/_Project/ScriptableObjects";
        private const string MainScenePath = ScenesFolder + "/MainGame.unity";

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

        [MenuItem("Tools/Build Act 1 - Bedroom")]
        public static void BuildAct1Bedroom()
        {
            EnsureFolder(ScenesFolder);
            EnsureFolder(MaterialsFolder);
            EnsureFolder(DataFolder);

            int interactableLayer = EnsureLayerExists(InteractableLayerName);
            int hallucinationLayer = EnsureLayerExists(HallucinationOnlyLayerName);
            int realityOnlyLayer = EnsureLayerExists(RealityOnlyLayerName);

            // 先新建空场景（NewScene 内部会卸载未引用资产），再创建/加载 ClueDataSO 与材质等持久化资源
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. 自动创建/更新全部 6 份中文双面线索资产
            ClueDataSO clue01 = CreateOrUpdateAllSixClues(out ClueDataSO clue02, out ClueDataSO clue03);

            // 2. 准备 PS1 后处理、动态中文字体与基础低模材质
            Material ps1RetroMat = CreateOrUpdatePs1RetroMaterial();
            EnsureFullScreenPassOnRenderer("Assets/Settings/PC_Renderer.asset", ps1RetroMat);
            EnsureFullScreenPassOnRenderer("Assets/Settings/Mobile_Renderer.asset", ps1RetroMat);

            TMP_FontAsset chineseFont = ResolveOrCreateChineseTmpFont();

            RenderTexture monitorRt = CreateOrLoadMonitorRenderTexture();
            Texture2D staticNoiseTex = CreateOrLoadStaticNoiseTexture();
            Material phoneScreenMat = CreateOrUpdatePhoneScreenMaterial(monitorRt);

            Material floorMat = CreateOrUpdateLitMaterial("Mat_Act1_Floor", new Color(0.14f, 0.16f, 0.20f));
            Material wallMat = CreateOrUpdateLitMaterial("Mat_Act1_Wall", new Color(0.24f, 0.28f, 0.33f));
            Material woodMat = CreateOrUpdateLitMaterial("Mat_Act1_DarkWood", new Color(0.21f, 0.15f, 0.10f));
            Material fabricMat = CreateOrUpdateLitMaterial("Mat_Act1_Bedding", new Color(0.21f, 0.27f, 0.34f));
            Material paperMat = CreateOrUpdateLitMaterial("Mat_Act1_Paper", new Color(0.95f, 0.92f, 0.84f));
            Material metalMat = CreateOrUpdateLitMaterial("Mat_Act1_LunchBox", new Color(0.72f, 0.75f, 0.78f));
            Material lampShadeMat = CreateOrUpdateLitMaterial("Mat_Act1_LampShade", new Color(0.92f, 0.72f, 0.36f));
            lampShadeMat.EnableKeyword("_EMISSION");
            if (lampShadeMat.HasProperty("_EmissionColor"))
            {
                lampShadeMat.SetColor("_EmissionColor", new Color(0.95f, 0.68f, 0.30f) * 0.95f);
            }
            EditorUtility.SetDirty(lampShadeMat);
            Material shadowMat = CreateOrUpdateLitMaterial("Mat_Act1_Shadow", new Color(0.02f, 0.02f, 0.03f));
            Material phoneBodyMat = CreateOrUpdateLitMaterial("Mat_Act1_PhoneBody", new Color(0.07f, 0.07f, 0.09f));
            Material brassMat = CreateOrUpdateLitMaterial("Mat_Act1_Brass", new Color(0.84f, 0.68f, 0.24f));
            Material waterCupMat = CreateOrUpdateLitMaterial("Mat_Act1_WaterCup", new Color(0.66f, 0.84f, 0.94f));
            Material blackMudMat = CreateOrUpdateLitMaterial("Mat_Act1_BlackMud", new Color(0.05f, 0.04f, 0.06f));
            Material hallucinationAuraMat = CreateOrUpdateLitMaterial("Mat_Act1_HallucinationAura", new Color(0.58f, 0.07f, 0.12f));
            hallucinationAuraMat.EnableKeyword("_EMISSION");
            if (hallucinationAuraMat.HasProperty("_EmissionColor"))
            {
                hallucinationAuraMat.SetColor("_EmissionColor", new Color(0.72f, 0.08f, 0.12f) * 0.85f);
            }
            EditorUtility.SetDirty(hallucinationAuraMat);
            Material frostedGlassMat = CreateOrUpdateFrostedGlassMaterial();

            // 3. 搭建 MainGame.unity 封闭白模场景与流程对象

            SetupHorrorLighting();
            BuildGameDirector(realityOnlyLayer, hallucinationLayer, waterCupMat, blackMudMat);
            BuildSanityVolumeController(ps1RetroMat);

            BuildBedroomAndHallwayShell(floorMat, wallMat, woodMat, frostedGlassMat, out Transform bedroomDoorPivot);
            BuildBedroomFurniture(
                interactableLayer,
                woodMat,
                fabricMat,
                lampShadeMat,
                out ClosetHideSpot closetHideSpot,
                out AudioSource closetBreathSource,
                out AudioSource closetHeartSource);
            BuildLivingRoomPreviewFurniture(woodMat, fabricMat, lampShadeMat);

            List<HorrorGame.Player.SecurityCameraFeed> cameraFeeds = BuildCctvCameras(monitorRt);

            BuildEventSystem();
            BuildUiCanvas(chineseFont, out ClueReaderUI clueReaderUI);

            BuildPlayerRig(
                interactableLayer,
                monitorRt,
                staticNoiseTex,
                phoneScreenMat,
                phoneBodyMat,
                cameraFeeds,
                out PhoneMonitorController phoneController,
                out MainGameHUD mainHud);

            BindPhoneToClueReader(clueReaderUI, phoneController);

            BuildAct1PropsAndSequence(
                interactableLayer,
                hallucinationLayer,
                paperMat,
                metalMat,
                brassMat,
                woodMat,
                shadowMat,
                hallucinationAuraMat,
                clue01,
                clue02,
                clue03,
                clueReaderUI,
                phoneController,
                closetHideSpot,
                bedroomDoorPivot,
                out Act1BedroomSequence act1Sequence,
                out AudioSource doorDogBreathSource);

            BindMainHudReferences(mainHud, closetHideSpot, act1Sequence, closetBreathSource, closetHeartSource, doorDogBreathSource);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, MainScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            SceneAsset savedAsset = AssetDatabase.LoadAssetAtPath<SceneAsset>(MainScenePath);
            if (savedAsset != null)
            {
                EditorGUIUtility.PingObject(savedAsset);
            }

            Debug.Log($"[Act1BedroomBuilder] 第一幕场景已生成完毕：{MainScenePath}，共创建 6 份中文线索资源。");
        }

        private static ClueDataSO CreateOrUpdateAllSixClues(out ClueDataSO clue02, out ClueDataSO clue03)
        {
            ClueDataSO clue01 = CreateOrUpdateClueAsset(
                DataFolder + "/Clue01_PillBottle.asset",
                "Clue01_PillBottle",
                "《撕碎的出院医嘱》",
                "主治医嘱：患者断药后会出现严重视听扭曲、阅读障碍与被害妄想，常将身边的亲人误看作漆黑怪物，并产生强烈的锁门防卫冲动。",
                "药瓶底部的手写便签（亲哥哥笔迹）：‘弟，你把备用药忘在疗养院了，哥明早再去取。家里有我和嫂子在，别怕，晚上记得早点睡。’",
                "[E] 查看床头纸条",
                "……备用药落在疗养院了？门外那个低矮喘气的黑影，到底是什么东西？",
                1001);

            clue02 = CreateOrUpdateClueAsset(
                DataFolder + "/Clue02_Receipt.asset",
                "Clue02_Receipt",
                "《门缝塞进的涂鸦纸条》",
                "歪歪扭扭的蜡笔字画着一个大黑影怪物和几条抓痕：‘锁门！怪物就在门外，不准出来，快滚出去！’",
                "纸条背面是7岁小侄子稚嫩的字迹与画：‘怪叔叔别怕，大黑狗只是想找你玩，我偷偷把绘本从门缝塞给你，明天陪我拼积木好不好？’",
                "[E] 捡起门缝下的涂鸦纸条",
                "门缝下面塞进了怪东西……走廊里有个高挑纤细的黑影正提着铁盒朝卧室走来！快躲进衣柜！",
                2002);

            clue03 = CreateOrUpdateClueAsset(
                DataFolder + "/Clue03_LunchBox.asset",
                "Clue03_LunchBox",
                "《温热的铁盒》",
                "那个高挑纤细的黑影推门进屋，环顾一圈后在床头放下沉重铁盒。隔墙隐约传来她压低的争吵声：‘家里住个疯子我天天提心吊胆，什么时候才是个头……’",
                "压在保温铁盒下的字条（嫂子笔迹）：‘嘴上跟你哥吵了两句别往心里去。知道你怕生，汤给你热在床头了，趁热喝完早点休息。’",
                "[E] 查看床头的铁盒",
                "刚才进屋的……竟然是嫂子？按 [Tab] 随时重读旧纸条，看清之前到底发生了什么。",
                3003);

            CreateOrUpdateClueAsset(
                DataFolder + "/Clue04_ExpressWaybill.asset",
                "Clue04_ExpressWaybill",
                "《未拆封的快递单》",
                "快递面单沾满黑渍，只露出‘林宇（精神观察）’字样，像某种把疯子锁门关押的移交记录。",
                "副联备注（亲哥哥填写）：‘疗养院加急寄出的抗幻觉备用处方药，请务必今晚送达，我弟弟断药撑不住。’",
                "[E] 查看快递单",
                "这是哥哥替我联系疗养院加急寄来的药……",
                4004);

            CreateOrUpdateClueAsset(
                DataFolder + "/Clue05_PhotoAlbum.asset",
                "Clue05_PhotoAlbum",
                "《残缺的家庭相册》",
                "照片里几个高矮不一的人影脸部模糊发黑，背后是疗养院外那座高耸的黄色风车，宛如一群盯着我的怪物。",
                "相纸背面（亲哥哥笔迹）：‘接弟弟出院全家福——我和嫂子、小宝，还有家门口等你的大黑狗。风车镇只是疗养院外的小院，回家吧。’",
                "[E] 翻看家庭相册",
                "高个驼背的是哥哥、高挑的是嫂子、矮小的是小侄子、伏地的是大黑狗……",
                5005);

            CreateOrUpdateClueAsset(
                DataFolder + "/Clue06_VoiceMessage.asset",
                "Clue06_VoiceMessage",
                "《未接语音转写》",
                "凌晨 00:03 语音片段：‘你别锁门，我是怪物吗？快开开门，别躲着我了，我马上撞门进来了……’",
                "完整语音转写（亲哥哥急促喘息声）：‘弟！哥冒雨回疗养院拿到药了！你断药产生幻觉了，哥不是怪物，别推衣柜堵门，开开门让我把药给你！’",
                "[E] 查看语音转写",
                "门外拼命撞门想进来的……是连夜去给我取药的亲哥哥！",
                6006);

            AssetDatabase.SaveAssets();

            clue01 = AssetDatabase.LoadAssetAtPath<ClueDataSO>(DataFolder + "/Clue01_PillBottle.asset");
            clue02 = AssetDatabase.LoadAssetAtPath<ClueDataSO>(DataFolder + "/Clue02_Receipt.asset");
            clue03 = AssetDatabase.LoadAssetAtPath<ClueDataSO>(DataFolder + "/Clue03_LunchBox.asset");

            if (clue01 == null || clue02 == null || clue03 == null)
            {
                Debug.LogError("[Act1BedroomBuilder] 线索资产重新加载失败，请检查 Assets/_Project/ScriptableObjects 目录。");
            }

            return clue01;
        }

        private static ClueDataSO CreateOrUpdateClueAsset(
            string path,
            string clueId,
            string title,
            string surfaceText,
            string backText,
            string promptOverride,
            string monologue,
            int glitchSeed)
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

        private static void SetupHorrorLighting()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.022f, 0.032f, 0.048f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.02f, 0.028f, 0.04f);
            RenderSettings.fogDensity = 0.068f;

            // 禁用默认天光（Directional Light）
            GameObject dirLightObj = new GameObject("Directional Light");
            Light dirLight = dirLightObj.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.enabled = false;
            dirLightObj.SetActive(false);

            // 卧室内微弱冷蓝环境补光，保证家具与墙体轮廓清晰可见
            CreatePointLight("Light_Bedroom_ColdFill", new Vector3(0.2f, 2.75f, 0.4f), new Color(0.42f, 0.62f, 0.86f), 6.5f, 0.95f);
            // 门外过道冷青顶灯（开启软阴影，背光照亮门外过道与磨砂门窗后的黑影剪影）
            CreatePointLight("Light_Hallway_Cold", new Vector3(0f, 2.45f, 4.35f), new Color(0.50f, 0.72f, 0.92f), 9.5f, 5.2f, LightShadows.Soft);

            // 门缝定向聚光灯：穿过 8cm 门缝在卧室地板打出光带，触发黑影后立即被截断形成门缝阴影
            GameObject doorBeamObj = new GameObject("Light_DoorCrack_Beam");
            doorBeamObj.transform.position = new Vector3(0f, 0.34f, 4.45f);
            doorBeamObj.transform.LookAt(new Vector3(0f, 0f, 1.90f));
            Light doorBeam = doorBeamObj.AddComponent<Light>();
            doorBeam.type = LightType.Spot;
            doorBeam.color = new Color(0.58f, 0.84f, 1.0f);
            doorBeam.range = 7.0f;
            doorBeam.spotAngle = 58f;
            doorBeam.innerSpotAngle = 32f;
            doorBeam.intensity = 11.0f;
            doorBeam.shadows = LightShadows.Hard;

            // 客厅预览区落地灯（供第 2 路监控清晰查看）
            CreatePointLight("Light_LivingRoom_Dim", new Vector3(1.6f, 2.2f, 9.2f), new Color(0.58f, 0.76f, 0.94f), 9.5f, 3.8f);
        }

        private static void BuildGameDirector(
            int realityOnlyLayer,
            int hallucinationLayer,
            Material waterCupMat,
            Material blackMudMat)
        {
            GameObject directorObj = new GameObject("GameDirector");
            GameDirector director = directorObj.AddComponent<GameDirector>();
            directorObj.AddComponent<SimpleInventory>();

            GameObject respawnObj = new GameObject("Respawn_BedroomBed");
            respawnObj.transform.SetPositionAndRotation(new Vector3(0f, 0f, -0.8f), Quaternion.identity);

            // 被抓重置后在床头柜浮现的水杯虚实对照（主视角看清澈水杯，玩具手机看黑泥幻觉）
            Vector3 waterCupPos = new Vector3(-2.14f, 0.70f, 0.07f);
            GameObject waterCupReal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            waterCupReal.name = "Respawn_WaterCup_Real";
            waterCupReal.transform.SetPositionAndRotation(waterCupPos + new Vector3(0f, 0.055f, 0f), Quaternion.identity);
            waterCupReal.transform.localScale = new Vector3(0.08f, 0.055f, 0.08f);
            UnityEngine.Object.DestroyImmediate(waterCupReal.GetComponent<Collider>());
            waterCupReal.GetComponent<Renderer>().sharedMaterial = waterCupMat;
            SetLayerRecursively(waterCupReal, realityOnlyLayer);
            waterCupReal.SetActive(false);

            GameObject waterCupBlackMud = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            waterCupBlackMud.name = "Respawn_WaterCup_BlackMud";
            waterCupBlackMud.transform.SetPositionAndRotation(waterCupPos + new Vector3(0f, 0.065f, 0f), Quaternion.identity);
            waterCupBlackMud.transform.localScale = new Vector3(0.095f, 0.065f, 0.095f);
            UnityEngine.Object.DestroyImmediate(waterCupBlackMud.GetComponent<Collider>());
            waterCupBlackMud.GetComponent<Renderer>().sharedMaterial = blackMudMat;
            SetLayerRecursively(waterCupBlackMud, hallucinationLayer);
            waterCupBlackMud.SetActive(false);

            SerializedObject so = new SerializedObject(director);
            so.FindProperty("_initialStage").enumValueIndex = GetEnumPropertyIndex(
                so.FindProperty("_initialStage"),
                StoryStage.Stage01_WakeUp.ToString());
            so.FindProperty("_persistAcrossScenes").boolValue = false;
            so.FindProperty("_bedroomRespawnAnchor").objectReferenceValue = respawnObj.transform;
            so.FindProperty("_respawnWaterCupRealObject").objectReferenceValue = waterCupReal;
            so.FindProperty("_respawnWaterCupHallucinationObject").objectReferenceValue = waterCupBlackMud;
            so.FindProperty("_wakeUpAfterCaughtMonologue").stringValue = "又是那个噩梦……刚才一切只是幻觉吗？床头柜上好像多了一杯水。";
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
                VisualPreset.DarkHouse.ToString());
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildBedroomAndHallwayShell(
            Material floorMat,
            Material wallMat,
            Material woodMat,
            Material frostedGlassMat,
            out Transform bedroomDoorPivot)
        {
            GameObject envRoot = new GameObject("Environment_Act1");

            // 1. 封闭 5m × 6m × 3m 主卧 (x: -2.5..+2.5, z: -3.0..+3.0, y: 0..3.0)
            GameObject bedroomRoot = new GameObject("MasterBedroom_5x6x3");
            bedroomRoot.transform.SetParent(envRoot.transform, false);

            CreateBox("Bedroom_Floor", bedroomRoot.transform, new Vector3(0f, -0.1f, 0f), new Vector3(5.2f, 0.2f, 6.2f), floorMat);
            CreateBox("Bedroom_Ceiling", bedroomRoot.transform, new Vector3(0f, 3.1f, 0f), new Vector3(5.4f, 0.2f, 6.4f), wallMat);
            CreateBox("Bedroom_WallWest", bedroomRoot.transform, new Vector3(-2.6f, 1.5f, 0f), new Vector3(0.2f, 3f, 6.2f), wallMat);
            CreateBox("Bedroom_WallEast", bedroomRoot.transform, new Vector3(2.6f, 1.5f, 0f), new Vector3(0.2f, 3f, 6.2f), wallMat);
            CreateBox("Bedroom_WallSouth", bedroomRoot.transform, new Vector3(0f, 1.5f, -3.1f), new Vector3(5.4f, 3f, 0.2f), wallMat);

            // 北墙 + 居中门洞 (门洞宽 1.1m, 高 2.3m)
            CreateBox("Bedroom_WallNorthL", bedroomRoot.transform, new Vector3(-1.55f, 1.5f, 3.05f), new Vector3(2.0f, 3f, 0.2f), wallMat);
            CreateBox("Bedroom_WallNorthR", bedroomRoot.transform, new Vector3(1.55f, 1.5f, 3.05f), new Vector3(2.0f, 3f, 0.2f), wallMat);
            CreateBox("Bedroom_WallNorthLintel", bedroomRoot.transform, new Vector3(0f, 2.65f, 3.05f), new Vector3(1.1f, 0.7f, 0.2f), wallMat);

            // 带 8cm 底部门缝 + 上半部半透明磨砂玻璃窗的卧室门（绕左侧门轴旋转）
            GameObject doorPivotObj = new GameObject("BedroomDoor_Pivot");
            doorPivotObj.transform.SetParent(bedroomRoot.transform, false);
            doorPivotObj.transform.position = new Vector3(-0.55f, 0f, 3.05f);
            bedroomDoorPivot = doorPivotObj.transform;

            CreateBox("BedroomDoor_Bottom", bedroomDoorPivot, new Vector3(0.55f, 0.75f, 0f), new Vector3(1.08f, 1.34f, 0.06f), woodMat);
            CreateBox("BedroomDoor_Top", bedroomDoorPivot, new Vector3(0.55f, 2.10f, 0f), new Vector3(1.08f, 0.40f, 0.06f), woodMat);
            CreateBox("BedroomDoor_LeftStile", bedroomDoorPivot, new Vector3(0.14f, 1.66f, 0f), new Vector3(0.26f, 0.48f, 0.06f), woodMat);
            CreateBox("BedroomDoor_RightStile", bedroomDoorPivot, new Vector3(0.96f, 1.66f, 0f), new Vector3(0.26f, 0.48f, 0.06f), woodMat);

            GameObject doorGlass = CreateBox("BedroomDoor_FrostedGlass", bedroomDoorPivot, new Vector3(0.55f, 1.66f, 0f), new Vector3(0.56f, 0.48f, 0.02f), frostedGlassMat);
            Renderer doorGlassRenderer = doorGlass.GetComponent<Renderer>();
            if (doorGlassRenderer != null)
            {
                doorGlassRenderer.shadowCastingMode = ShadowCastingMode.Off;
            }

            // 2. 封闭门外过道 + 客厅预览区 (z: 3.15..11.5)
            GameObject outsideRoot = new GameObject("OutsideHallway_And_LivingRoom");
            outsideRoot.transform.SetParent(envRoot.transform, false);

            CreateBox("Hallway_Floor", outsideRoot.transform, new Vector3(0f, -0.1f, 7.35f), new Vector3(7.0f, 0.2f, 8.5f), floorMat);
            CreateBox("Hallway_Ceiling", outsideRoot.transform, new Vector3(0f, 3.1f, 7.35f), new Vector3(7.2f, 0.2f, 8.5f), wallMat);

            // 狭长门外过道墙体 (z: 3.15..6.5)
            CreateBox("Hallway_WallWest", outsideRoot.transform, new Vector3(-1.8f, 1.5f, 4.8f), new Vector3(0.2f, 3f, 3.4f), wallMat);
            CreateBox("Hallway_WallEast", outsideRoot.transform, new Vector3(1.8f, 1.5f, 4.8f), new Vector3(0.2f, 3f, 3.4f), wallMat);

            // 客厅预览区墙体 (x: -3.4..+3.4, z: 6.5..11.5)
            CreateBox("Living_PartitionL", outsideRoot.transform, new Vector3(-2.6f, 1.5f, 6.5f), new Vector3(1.8f, 3f, 0.2f), wallMat);
            CreateBox("Living_PartitionR", outsideRoot.transform, new Vector3(2.6f, 1.5f, 6.5f), new Vector3(1.8f, 3f, 0.2f), wallMat);
            CreateBox("Living_WallWest", outsideRoot.transform, new Vector3(-3.4f, 1.5f, 9.0f), new Vector3(0.2f, 3f, 5.2f), wallMat);
            CreateBox("Living_WallEast", outsideRoot.transform, new Vector3(3.4f, 1.5f, 9.0f), new Vector3(0.2f, 3f, 5.2f), wallMat);
            CreateBox("Living_WallNorth", outsideRoot.transform, new Vector3(0f, 1.5f, 11.5f), new Vector3(7.0f, 3f, 0.2f), wallMat);
        }

        private static void BuildBedroomFurniture(
            int interactableLayer,
            Material woodMat,
            Material fabricMat,
            Material lampShadeMat,
            out ClosetHideSpot closetHideSpot,
            out AudioSource closetBreathSource,
            out AudioSource closetHeartSource)
        {
            GameObject furnRoot = new GameObject("Bedroom_Furniture");

            // 1. 双人床（西南角）
            CreateBox("Bed_Frame", furnRoot.transform, new Vector3(-1.60f, 0.22f, -1.75f), new Vector3(1.50f, 0.44f, 2.15f), woodMat);
            CreateBox("Bed_Mattress", furnRoot.transform, new Vector3(-1.60f, 0.48f, -1.75f), new Vector3(1.42f, 0.14f, 2.05f), fabricMat);
            CreateBox("Bed_Pillow", furnRoot.transform, new Vector3(-1.60f, 0.59f, -2.42f), new Vector3(0.85f, 0.10f, 0.40f), lampShadeMat);

            // 2. 床头柜 + 微弱暖黄台灯
            CreateBox("Nightstand", furnRoot.transform, new Vector3(-1.95f, 0.35f, -0.15f), new Vector3(0.65f, 0.70f, 0.65f), woodMat);
            CreateBox("TableLamp_Base", furnRoot.transform, new Vector3(-2.08f, 0.78f, -0.32f), new Vector3(0.14f, 0.16f, 0.14f), woodMat);
            CreateBox("TableLamp_Shade", furnRoot.transform, new Vector3(-2.08f, 0.94f, -0.32f), new Vector3(0.22f, 0.18f, 0.22f), lampShadeMat);
            CreatePointLight("TableLamp_PointLight", new Vector3(-1.90f, 1.12f, -0.20f), new Color(1f, 0.74f, 0.42f), 5.8f, 2.8f);

            // 3. 书桌与椅子（东南角）
            CreateBox("Desk_Top", furnRoot.transform, new Vector3(1.75f, 0.74f, -2.15f), new Vector3(1.30f, 0.08f, 0.72f), woodMat);
            CreateBox("Desk_LegL", furnRoot.transform, new Vector3(1.16f, 0.35f, -2.15f), new Vector3(0.08f, 0.70f, 0.66f), woodMat);
            CreateBox("Desk_LegR", furnRoot.transform, new Vector3(2.34f, 0.35f, -2.15f), new Vector3(0.08f, 0.70f, 0.66f), woodMat);
            CreateBox("Desk_Chair", furnRoot.transform, new Vector3(1.75f, 0.24f, -1.42f), new Vector3(0.46f, 0.48f, 0.46f), fabricMat);

            // 4. 双门可躲藏衣柜（东北角沿东墙，门缝斜向正对卧室门与床头柜）
            GameObject wardrobeRoot = new GameObject("Wardrobe_Hideable");
            wardrobeRoot.transform.SetParent(furnRoot.transform, false);

            CreateBox("Wardrobe_Back", wardrobeRoot.transform, new Vector3(2.42f, 1.15f, 1.70f), new Vector3(0.12f, 2.30f, 1.60f), woodMat);
            CreateBox("Wardrobe_SideN", wardrobeRoot.transform, new Vector3(2.00f, 1.15f, 2.44f), new Vector3(0.88f, 2.30f, 0.12f), woodMat);
            CreateBox("Wardrobe_SideS", wardrobeRoot.transform, new Vector3(2.00f, 1.15f, 0.96f), new Vector3(0.88f, 2.30f, 0.12f), woodMat);
            CreateBox("Wardrobe_Roof", wardrobeRoot.transform, new Vector3(2.00f, 2.34f, 1.70f), new Vector3(0.94f, 0.12f, 1.60f), woodMat);
            CreateBox("Wardrobe_DoorS", wardrobeRoot.transform, new Vector3(1.58f, 1.15f, 1.33f), new Vector3(0.08f, 2.30f, 0.64f), woodMat);
            CreateBox("Wardrobe_DoorN", wardrobeRoot.transform, new Vector3(1.58f, 1.15f, 2.07f), new Vector3(0.08f, 2.30f, 0.64f), woodMat);

            GameObject peekAnchor = new GameObject("Wardrobe_PeekAnchor");
            peekAnchor.transform.SetParent(wardrobeRoot.transform, false);
            peekAnchor.transform.position = new Vector3(1.92f, 0f, 1.70f);
            peekAnchor.transform.rotation = Quaternion.Euler(0f, -98f, 0f);

            GameObject exitAnchor = new GameObject("Wardrobe_ExitAnchor");
            exitAnchor.transform.SetParent(wardrobeRoot.transform, false);
            exitAnchor.transform.position = new Vector3(0.95f, 0f, 1.70f);
            exitAnchor.transform.rotation = Quaternion.Euler(0f, -90f, 0f);

            GameObject interactZone = new GameObject("Interactable_ClosetHideSpot");
            interactZone.transform.SetParent(wardrobeRoot.transform, false);
            interactZone.transform.position = new Vector3(1.54f, 1.15f, 1.70f);
            interactZone.layer = interactableLayer;

            BoxCollider closetCol = interactZone.AddComponent<BoxCollider>();
            closetCol.isTrigger = true;
            closetCol.size = new Vector3(0.32f, 2.20f, 1.40f);

            closetBreathSource = interactZone.AddComponent<AudioSource>();
            closetBreathSource.playOnAwake = false;
            closetBreathSource.loop = true;

            closetHeartSource = interactZone.AddComponent<AudioSource>();
            closetHeartSource.playOnAwake = false;
            closetHeartSource.loop = true;

            closetHideSpot = interactZone.AddComponent<ClosetHideSpot>();
            SerializedObject closetSo = new SerializedObject(closetHideSpot);
            closetSo.FindProperty("_enterPromptText").stringValue = "[E] 躲入衣柜";
            closetSo.FindProperty("_insidePeekAnchor").objectReferenceValue = peekAnchor.transform;
            closetSo.FindProperty("_exitAnchor").objectReferenceValue = exitAnchor.transform;
            closetSo.FindProperty("_minRelativeYaw").floatValue = -10f;
            closetSo.FindProperty("_maxRelativeYaw").floatValue = 10f;
            closetSo.FindProperty("_maxHoldBreathDuration").floatValue = 5f;
            closetSo.FindProperty("_breathingAudio").objectReferenceValue = closetBreathSource;
            closetSo.FindProperty("_heartbeatAudio").objectReferenceValue = closetHeartSource;
            closetSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildLivingRoomPreviewFurniture(Material woodMat, Material fabricMat, Material lampShadeMat)
        {
            GameObject livingRoot = new GameObject("LivingRoom_PreviewFurniture");

            CreateBox("Living_SofaBase", livingRoot.transform, new Vector3(-1.4f, 0.25f, 8.8f), new Vector3(1.1f, 0.50f, 2.4f), fabricMat);
            CreateBox("Living_SofaBack", livingRoot.transform, new Vector3(-1.85f, 0.55f, 8.8f), new Vector3(0.22f, 0.65f, 2.4f), fabricMat);
            CreateBox("Living_CoffeeTable", livingRoot.transform, new Vector3(0.2f, 0.22f, 8.8f), new Vector3(0.95f, 0.44f, 1.4f), woodMat);
            CreateBox("Living_FloorLamp", livingRoot.transform, new Vector3(2.2f, 0.9f, 10.4f), new Vector3(0.12f, 1.8f, 0.12f), woodMat);
            CreateBox("Living_FloorLampShade", livingRoot.transform, new Vector3(2.2f, 1.9f, 10.4f), new Vector3(0.35f, 0.28f, 0.35f), lampShadeMat);
        }

        private static List<HorrorGame.Player.SecurityCameraFeed> BuildCctvCameras(RenderTexture monitorRt)
        {
            GameObject cctvRoot = new GameObject("CCTV_System");
            List<HorrorGame.Player.SecurityCameraFeed> feeds = new List<HorrorGame.Player.SecurityCameraFeed>();

            HorrorGame.Rendering.SecurityCameraFeed feed1 = CreateSecurityCameraFeed(
                "CAM_01_Hallway",
                cctvRoot.transform,
                new Vector3(1.50f, 2.65f, 5.95f),
                new Vector3(0f, 0.50f, 3.88f),
                "CAM_01",
                "门外过道",
                monitorRt);

            feeds.Add(new HorrorGame.Player.SecurityCameraFeed
            {
                cameraId = "CAM_01",
                displayName = "门外过道",
                feedCamera = feed1.FeedCamera,
                feedComponent = feed1,
                isUnlocked = true,
                hasSignal = true
            });

            HorrorGame.Rendering.SecurityCameraFeed feed2 = CreateSecurityCameraFeed(
                "CAM_02_LivingRoom",
                cctvRoot.transform,
                new Vector3(-2.90f, 2.68f, 11.05f),
                new Vector3(0.1f, 0.7f, 8.4f),
                "CAM_02",
                "客厅预览",
                monitorRt);

            feeds.Add(new HorrorGame.Player.SecurityCameraFeed
            {
                cameraId = "CAM_02",
                displayName = "客厅预览",
                feedCamera = feed2.FeedCamera,
                feedComponent = feed2,
                isUnlocked = true,
                hasSignal = true
            });

            return feeds;
        }

        private static HorrorGame.Rendering.SecurityCameraFeed CreateSecurityCameraFeed(
            string objectName,
            Transform parent,
            Vector3 position,
            Vector3 lookTarget,
            string cameraId,
            string displayName,
            RenderTexture monitorRt)
        {
            GameObject camObj = new GameObject(objectName);
            camObj.transform.SetParent(parent, false);
            camObj.transform.position = position;
            camObj.transform.LookAt(lookTarget);

            Camera cam = camObj.AddComponent<Camera>();
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.fieldOfView = 66f;
            cam.nearClipPlane = 0.1f;

            // 监控纹理不再叠加主场景暗黑后处理，避免手机屏幕二次压暗
            UniversalAdditionalCameraData cctvUrpData = camObj.AddComponent<UniversalAdditionalCameraData>();
            cctvUrpData.renderPostProcessing = false;

            // 仅在抓帧瞬间点亮的夜视红外补光灯，不影响玩家肉眼看到的走廊亮度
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
            so.FindProperty("_enforceHallucinationLayerIsolation").boolValue = true;
            so.FindProperty("_nightVisionLight").objectReferenceValue = irLight;
            so.ApplyModifiedPropertiesWithoutUndo();

            return feed;
        }

        private static void BuildEventSystem()
        {
            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<InputSystemUIInputModule>();
        }

        private static void BuildUiCanvas(TMP_FontAsset chineseFont, out ClueReaderUI clueReaderUI)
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
            RectTransform subRootRect = subRoot.AddComponent<RectTransform>();
            SetAnchoredRect(subRootRect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 68f), new Vector2(1240f, 110f));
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

            // 2. 双面线索阅读器与左侧已收集清单面板（支持按 Tab 随时重读 + 动态清晰度解码）
            GameObject readerObj = new GameObject("ClueReaderUI");
            readerObj.transform.SetParent(canvasObj.transform, false);
            StretchFull(readerObj.AddComponent<RectTransform>());

            GameObject readerPanel = CreateUiPanel("ReaderPanel", readerObj.transform, new Color(0.03f, 0.03f, 0.05f, 0.92f));
            SetAnchoredRect(readerPanel.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1160f, 640f));
            CanvasGroup readerGroup = readerPanel.AddComponent<CanvasGroup>();

            // 左侧：已收集线索列表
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

            // 右侧：线索正文、认知清晰度提示与翻面/关闭按钮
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
            readerSo.FindProperty("_emptyArchiveBody").stringValue = "探索卧室并按 [E] 拾取纸条或物品后，可随时按 [Tab] 打开此列表重读。\n随着阶段推进与线索增多，文字清晰度会逐步提升。";
            readerSo.FindProperty("_enableDynamicGlitchDecoding").boolValue = true;
            readerSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildPlayerRig(
            int interactableLayer,
            RenderTexture monitorRt,
            Texture2D staticNoiseTex,
            Material phoneScreenMat,
            Material phoneBodyMat,
            List<HorrorGame.Player.SecurityCameraFeed> cameraFeeds,
            out PhoneMonitorController phoneController,
            out MainGameHUD mainHud)
        {
            GameObject playerObj = new GameObject("Player");
            playerObj.tag = "Player";
            playerObj.transform.position = new Vector3(0f, 0f, -0.8f);
            playerObj.transform.rotation = Quaternion.identity;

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

            // 玩具手机自身镜头（CAM_00）：从玩家视角渲染 HallucinationOnly 幻觉叠加层，跳过近处手机本体
            HorrorGame.Rendering.SecurityCameraFeed toyLensFeed = CreateSecurityCameraFeed(
                "CAM_00_ToyLens",
                mainCamObj.transform,
                Vector3.zero,
                Vector3.forward,
                "CAM_00",
                "玩具镜片 · 实景",
                monitorRt);
            toyLensFeed.transform.localPosition = Vector3.zero;
            toyLensFeed.transform.localRotation = Quaternion.identity;
            if (toyLensFeed.FeedCamera != null)
            {
                toyLensFeed.FeedCamera.nearClipPlane = 0.48f;
                toyLensFeed.FeedCamera.fieldOfView = 58f;
            }

            List<HorrorGame.Player.SecurityCameraFeed> allFeeds = new List<HorrorGame.Player.SecurityCameraFeed>
            {
                new HorrorGame.Player.SecurityCameraFeed
                {
                    cameraId = "CAM_00",
                    displayName = "玩具镜片 · 实景",
                    feedCamera = toyLensFeed.FeedCamera,
                    feedComponent = toyLensFeed,
                    isUnlocked = true,
                    hasSignal = true
                }
            };
            if (cameraFeeds != null)
            {
                allFeeds.AddRange(cameraFeeds);
            }

            // 手电筒 SpotLight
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
            screenLight.range = 1.6f;
            screenLight.intensity = 0.45f;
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
            feedsProp.arraySize = allFeeds.Count;
            for (int i = 0; i < allFeeds.Count; i++)
            {
                SerializedProperty elem = feedsProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("cameraId").stringValue = allFeeds[i].cameraId;
                elem.FindPropertyRelative("displayName").stringValue = allFeeds[i].displayName;
                elem.FindPropertyRelative("feedCamera").objectReferenceValue = allFeeds[i].feedCamera;
                elem.FindPropertyRelative("feedComponent").objectReferenceValue = allFeeds[i].feedComponent;
                elem.FindPropertyRelative("isUnlocked").boolValue = allFeeds[i].isUnlocked;
                elem.FindPropertyRelative("hasSignal").boolValue = allFeeds[i].hasSignal;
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
            hudSo.FindProperty("_hideCountdownFormat").stringValue = "危机警告：快躲进衣柜！({0:F1}s)";
            hudSo.FindProperty("_closetControlsHint").stringValue = "[长按 Space] 屏息   |   [鼠标] 门缝偷看   |   [E] 离开衣柜";
            hudSo.FindProperty("_phoneControlsFormat").stringValue = "{0}   |   [Q/E] 切换机位   |   [R] 刷新信号   |   [右键] 收起";
            hudSo.FindProperty("_controlsReminder").stringValue = "[WASD] 移动  [Shift] 疾跑  [C] 蹲伏  [E] 交互  [F] 手电  [右键] 手机  [Tab] 线索";
            hudSo.FindProperty("_act1CompletedBanner").stringValue = "第一幕完成 · 已收集真相线索";
            hudSo.FindProperty("_clarityHudFormat").stringValue = "[认知清晰度: {0}%]";
            hudSo.FindProperty("_itemPickupToastFormat").stringValue = "已获得：{0}";
            hudSo.FindProperty("_itemConsumedToastFormat").stringValue = "已使用：{0}";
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

        private static void BuildAct1PropsAndSequence(
            int interactableLayer,
            int hallucinationLayer,
            Material paperMat,
            Material metalMat,
            Material brassMat,
            Material woodMat,
            Material shadowMat,
            Material hallucinationAuraMat,
            ClueDataSO clue01,
            ClueDataSO clue02,
            ClueDataSO clue03,
            ClueReaderUI clueReaderUI,
            PhoneMonitorController phoneController,
            ClosetHideSpot closetHideSpot,
            Transform bedroomDoorPivot,
            out Act1BedroomSequence sequence,
            out AudioSource doorDogBreathSource)
        {
            GameObject act1Root = new GameObject("Act1_GameplaySequence");

            // 1. 阶段 01：床头柜上的 Clue01_PillBottle
            GameObject clue01Obj = CreateClueInteractableRoot(
                "ClueItem_01_PillBottle",
                act1Root.transform,
                new Vector3(-1.82f, 0.70f, -0.05f),
                Quaternion.Euler(0f, 16f, 0f),
                new Vector3(0f, 0.12f, 0f),
                new Vector3(0.44f, 0.28f, 0.44f),
                interactableLayer,
                clue01,
                clueReaderUI);

            GameObject noteVisual = CreateBox("Note_Visual", clue01Obj.transform, new Vector3(0f, 0.01f, 0f), new Vector3(0.24f, 0.02f, 0.18f), paperMat);
            UnityEngine.Object.DestroyImmediate(noteVisual.GetComponent<Collider>());

            GameObject pillBottleVisual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pillBottleVisual.name = "PillBottle_Visual";
            pillBottleVisual.transform.SetParent(clue01Obj.transform, false);
            pillBottleVisual.transform.localPosition = new Vector3(0.11f, 0.06f, 0.04f);
            pillBottleVisual.transform.localScale = new Vector3(0.055f, 0.06f, 0.055f);
            UnityEngine.Object.DestroyImmediate(pillBottleVisual.GetComponent<Collider>());
            pillBottleVisual.GetComponent<Renderer>().sharedMaterial = metalMat;

            // 2. 阶段 01 触发区：玩家靠近卧室门触发门外黑影 + 门缝阴影
            GameObject doorTriggerObj = new GameObject("Trigger_Stage01_DoorApproach");
            doorTriggerObj.transform.SetParent(act1Root.transform, false);
            doorTriggerObj.transform.position = new Vector3(0f, 1.2f, 2.15f);
            BoxCollider doorTriggerCol = doorTriggerObj.AddComponent<BoxCollider>();
            doorTriggerCol.isTrigger = true;
            doorTriggerCol.size = new Vector3(2.2f, 2.4f, 1.3f);

            StageTriggerZone doorTriggerZone = doorTriggerObj.AddComponent<StageTriggerZone>();
            SerializedObject trigSo = new SerializedObject(doorTriggerZone);
            trigSo.FindProperty("_requireSpecificStage").boolValue = true;
            trigSo.FindProperty("_requiredStage").enumValueIndex = GetEnumPropertyIndex(
                trigSo.FindProperty("_requiredStage"),
                StoryStage.Stage01_WakeUp.ToString());
            trigSo.FindProperty("_advanceStageOnTrigger").boolValue = false;
            trigSo.FindProperty("_triggerOnce").boolValue = true;
            trigSo.FindProperty("_gizmoColor").colorValue = new Color(0.2f, 0.85f, 1f, 0.25f);
            trigSo.ApplyModifiedPropertiesWithoutUndo();

            // 门外过道伏地黑影（大黑狗）剪影 + 3D 喘息声源 + 玩具手机专见扭曲怪物幻觉轮廓 + 门缝底部阴影遮挡条
            GameObject hallwayShadow = CreateLowDogShadowFigure(
                "Shadow_HallwayBlackDog",
                act1Root.transform,
                new Vector3(0f, 0f, 3.88f),
                Quaternion.Euler(0f, 180f, 0f),
                shadowMat,
                hallucinationAuraMat,
                hallucinationLayer,
                out doorDogBreathSource);
            hallwayShadow.SetActive(false);

            // 客卧黄铜钥匙微谜题：椅子上的黄铜钥匙 -> 书桌上的上锁木盒
            BuildBedroomKeyMicroPuzzle(
                act1Root.transform,
                interactableLayer,
                brassMat,
                woodMat,
                paperMat);

            GameObject doorCrackShadow = CreateBox("DoorCrack_ShadowBlocker", act1Root.transform, new Vector3(0f, 0.08f, 3.22f), new Vector3(0.62f, 0.16f, 0.14f), shadowMat);
            UnityEngine.Object.DestroyImmediate(doorCrackShadow.GetComponent<Collider>());
            doorCrackShadow.SetActive(false);

            // 3. 阶段 02：刷新手机信号后门缝下出现 Clue02_Receipt
            GameObject clue02Obj = CreateClueInteractableRoot(
                "ClueItem_02_Receipt",
                act1Root.transform,
                new Vector3(0.05f, 0f, 2.78f),
                Quaternion.Euler(0f, -12f, 0f),
                new Vector3(0f, 0.15f, 0f),
                new Vector3(0.50f, 0.30f, 0.50f),
                interactableLayer,
                clue02,
                clueReaderUI);

            GameObject receiptVisual = CreateBox("Receipt_Visual", clue02Obj.transform, new Vector3(0f, 0.01f, 0f), new Vector3(0.24f, 0.016f, 0.32f), paperMat);
            UnityEngine.Object.DestroyImmediate(receiptVisual.GetComponent<Collider>());
            clue02Obj.SetActive(false);

            // 4. 阶段 03：手持铁盒进屋的黑影 + 路径点 + 床头柜 Clue03_LunchBox
            GameObject shadowLunchbox = CreateShadowFigure("Shadow_WithLunchbox", act1Root.transform, new Vector3(0f, 0f, 7.2f), Quaternion.Euler(0f, 180f, 0f), shadowMat, metalMat, out GameObject heldBoxVisual);
            shadowLunchbox.SetActive(false);

            Transform approachStart = CreateAnchor("WP_HallwayApproachStart", act1Root.transform, new Vector3(0f, 0f, 7.2f), Quaternion.Euler(0f, 180f, 0f));
            Transform approachDoorStop = CreateAnchor("WP_HallwayDoorStop", act1Root.transform, new Vector3(0f, 0f, 3.55f), Quaternion.Euler(0f, 180f, 0f));

            Transform enterWp0 = CreateAnchor("WP_EnterBedroom_0", act1Root.transform, new Vector3(0f, 0f, 2.15f), Quaternion.Euler(0f, 180f, 0f));
            Transform enterWp1 = CreateAnchor("WP_EnterBedroom_1_Nightstand", act1Root.transform, new Vector3(-0.98f, 0f, 0.25f), Quaternion.Euler(0f, -125f, 0f));

            Transform exitWp0 = CreateAnchor("WP_ExitBedroom_0", act1Root.transform, new Vector3(0f, 0f, 2.25f), Quaternion.identity);
            Transform exitWp1 = CreateAnchor("WP_ExitBedroom_1", act1Root.transform, new Vector3(0f, 0f, 4.90f), Quaternion.identity);

            GameObject clue03Obj = CreateClueInteractableRoot(
                "ClueItem_03_LunchBox",
                act1Root.transform,
                new Vector3(-1.82f, 0.70f, -0.26f),
                Quaternion.identity,
                new Vector3(0f, 0.14f, 0f),
                new Vector3(0.44f, 0.32f, 0.44f),
                interactableLayer,
                clue03,
                clueReaderUI);

            GameObject lunchBoxVisual = CreateBox("LunchBox_Visual", clue03Obj.transform, new Vector3(0f, 0.07f, 0f), new Vector3(0.24f, 0.14f, 0.18f), metalMat);
            UnityEngine.Object.DestroyImmediate(lunchBoxVisual.GetComponent<Collider>());
            clue03Obj.SetActive(false);

            // 5. 绑定 Act1BedroomSequence
            sequence = act1Root.AddComponent<Act1BedroomSequence>();
            SerializedObject seqSo = new SerializedObject(sequence);
            seqSo.FindProperty("_phoneMonitor").objectReferenceValue = phoneController;
            seqSo.FindProperty("_clueReaderUI").objectReferenceValue = clueReaderUI;
            seqSo.FindProperty("_closetHideSpot").objectReferenceValue = closetHideSpot;
            seqSo.FindProperty("_doorApproachTrigger").objectReferenceValue = doorTriggerZone;

            seqSo.FindProperty("_clue02Id").stringValue = clue02.ClueId;
            seqSo.FindProperty("_clue03Id").stringValue = clue03.ClueId;
            seqSo.FindProperty("_clue01PillBottleObject").objectReferenceValue = clue01Obj;
            seqSo.FindProperty("_clue02ReceiptObject").objectReferenceValue = clue02Obj;
            seqSo.FindProperty("_clue03LunchBoxObject").objectReferenceValue = clue03Obj;

            seqSo.FindProperty("_hallwayShadow").objectReferenceValue = hallwayShadow;
            seqSo.FindProperty("_doorCrackShadow").objectReferenceValue = doorCrackShadow;
            seqSo.FindProperty("_bedroomDoorPivot").objectReferenceValue = bedroomDoorPivot;
            seqSo.FindProperty("_doorClosedLocalEuler").vector3Value = Vector3.zero;
            seqSo.FindProperty("_doorOpenLocalEuler").vector3Value = new Vector3(0f, 84f, 0f);

            seqSo.FindProperty("_hideCountdownDuration").floatValue = 10f;
            seqSo.FindProperty("_shadowWithLunchbox").objectReferenceValue = shadowLunchbox;
            seqSo.FindProperty("_shadowHeldLunchboxVisual").objectReferenceValue = heldBoxVisual;
            seqSo.FindProperty("_hallwayApproachStartAnchor").objectReferenceValue = approachStart;
            seqSo.FindProperty("_hallwayDoorStopAnchor").objectReferenceValue = approachDoorStop;

            SerializedProperty enterProp = seqSo.FindProperty("_enterBedroomWaypoints");
            enterProp.arraySize = 2;
            enterProp.GetArrayElementAtIndex(0).objectReferenceValue = enterWp0;
            enterProp.GetArrayElementAtIndex(1).objectReferenceValue = enterWp1;

            SerializedProperty exitProp = seqSo.FindProperty("_exitBedroomWaypoints");
            exitProp.arraySize = 2;
            exitProp.GetArrayElementAtIndex(0).objectReferenceValue = exitWp0;
            exitProp.GetArrayElementAtIndex(1).objectReferenceValue = exitWp1;

            seqSo.FindProperty("_wakeUpMonologue").stringValue = "头好沉……门外好像有沉重的喘息声，先去看看床头柜上的纸条吧。";
            seqSo.FindProperty("_wakeUpMonologueDelay").floatValue = 0.4f;
            seqSo.FindProperty("_stage01DoorMonologue").stringValue = "门缝底下蹲着个低矮伏地的黑影……举起手机 [右键] 按 [R] 刷新过道监控看看！";
            seqSo.FindProperty("_stage02ReceiptMonologue").stringValue = "门外低矮的黑影退走了——等等，门缝下面刚被塞进来一张涂鸦纸条？";
            seqSo.FindProperty("_stage03WarningMonologue").stringValue = "走廊尽头出现一个高挑纤细的黑影，正提着铁盒走过来！10 秒内躲进衣柜 [E] 并按住 [空格] 屏息！";
            seqSo.FindProperty("_notHiddenRetryMonologue").stringValue = "差点被进屋的人影发现！趁她退回走廊，快躲进衣柜 [E]！";
            seqSo.FindProperty("_shadowLeftMonologue").stringValue = "高跟步声走远了，隔墙还能听见压低的争吵声……她在床头放下了铁盒，出去看看（可按 [Tab] 重读旧纸条）。";
            seqSo.FindProperty("_act1CompleteMonologue").stringValue = "原来门外都是家人和大黑狗……认知在慢慢恢复，按 [Tab] 重读先前的线索能看清更多字。";

            seqSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BindMainHudReferences(
            MainGameHUD mainHud,
            ClosetHideSpot closetHideSpot,
            Act1BedroomSequence sequence,
            AudioSource closetBreathSource,
            AudioSource closetHeartSource,
            AudioSource doorDogBreathSource)
        {
            if (mainHud == null)
            {
                return;
            }

            SerializedObject so = new SerializedObject(mainHud);
            so.FindProperty("_closetSpot").objectReferenceValue = closetHideSpot;
            so.FindProperty("_act1Sequence").objectReferenceValue = sequence;
            so.FindProperty("_closetBreathSource").objectReferenceValue = closetBreathSource;
            so.FindProperty("_closetHeartSource").objectReferenceValue = closetHeartSource;
            so.FindProperty("_doorDogBreathSource").objectReferenceValue = doorDogBreathSource;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject CreateClueInteractableRoot(
            string name,
            Transform parent,
            Vector3 worldPos,
            Quaternion worldRot,
            Vector3 triggerCenter,
            Vector3 triggerSize,
            int interactableLayer,
            ClueDataSO clueData,
            ClueReaderUI clueReaderUI)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(worldPos, worldRot);
            root.layer = interactableLayer;

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.center = triggerCenter;
            col.size = triggerSize;

            BindClueItem(root, clueData, clueReaderUI);
            return root;
        }

        private static void BindClueItem(GameObject itemObj, ClueDataSO clueData, ClueReaderUI clueReaderUI)
        {
            if (clueData == null)
            {
                Debug.LogError($"[Act1BedroomBuilder] ClueDataSO is null when binding '{itemObj.name}'!", itemObj);
            }

            ClueItem clueItem = itemObj.AddComponent<ClueItem>();
            SerializedObject so = new SerializedObject(clueItem);
            so.FindProperty("_clueData").objectReferenceValue = clueData;
            so.FindProperty("_clueReaderUI").objectReferenceValue = clueReaderUI;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildBedroomKeyMicroPuzzle(
            Transform parent,
            int interactableLayer,
            Material brassMat,
            Material woodMat,
            Material paperMat)
        {
            // 1. 书桌椅座面上的客卧黄铜钥匙
            GameObject keyObj = new GameObject("Collectible_BrassKey");
            keyObj.transform.SetParent(parent, false);
            keyObj.transform.SetPositionAndRotation(new Vector3(1.75f, 0.485f, -1.42f), Quaternion.Euler(0f, 28f, 0f));
            keyObj.layer = interactableLayer;

            BoxCollider keyCol = keyObj.AddComponent<BoxCollider>();
            keyCol.isTrigger = true;
            keyCol.center = new Vector3(0f, 0.08f, 0f);
            keyCol.size = new Vector3(0.36f, 0.26f, 0.36f);

            GameObject keyBow = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            keyBow.name = "Key_Bow";
            keyBow.transform.SetParent(keyObj.transform, false);
            keyBow.transform.localPosition = new Vector3(0f, 0.012f, -0.045f);
            keyBow.transform.localScale = new Vector3(0.046f, 0.008f, 0.046f);
            UnityEngine.Object.DestroyImmediate(keyBow.GetComponent<Collider>());
            keyBow.GetComponent<Renderer>().sharedMaterial = brassMat;

            GameObject keyBlade = CreateBox("Key_Blade", keyObj.transform, new Vector3(0f, 0.012f, 0.025f), new Vector3(0.014f, 0.012f, 0.11f), brassMat);
            UnityEngine.Object.DestroyImmediate(keyBlade.GetComponent<Collider>());

            CollectibleKeyItem keyItem = keyObj.AddComponent<CollectibleKeyItem>();
            SerializedObject keySo = new SerializedObject(keyItem);
            keySo.FindProperty("_itemId").stringValue = "Key_BedroomBrass";
            keySo.FindProperty("_itemDisplayName").stringValue = "客卧黄铜钥匙";
            keySo.FindProperty("_promptText").stringValue = "[E] 拾取客卧黄铜钥匙";
            keySo.FindProperty("_pickupMonologue").stringValue = "一把小小的旧黄铜钥匙……也许能打开书桌上的上锁木盒。";
            keySo.ApplyModifiedPropertiesWithoutUndo();

            // 2. 书桌上的上锁木盒
            GameObject boxObj = new GameObject("Locked_DeskKeepsakeBox");
            boxObj.transform.SetParent(parent, false);
            boxObj.transform.SetPositionAndRotation(new Vector3(1.75f, 0.78f, -2.15f), Quaternion.identity);
            boxObj.layer = interactableLayer;

            BoxCollider boxCol = boxObj.AddComponent<BoxCollider>();
            boxCol.isTrigger = true;
            boxCol.center = new Vector3(0f, 0.12f, 0f);
            boxCol.size = new Vector3(0.50f, 0.34f, 0.46f);

            GameObject boxBody = CreateBox("KeepsakeBox_Body", boxObj.transform, new Vector3(0f, 0.065f, 0f), new Vector3(0.32f, 0.13f, 0.24f), woodMat);
            UnityEngine.Object.DestroyImmediate(boxBody.GetComponent<Collider>());

            GameObject clasp = CreateBox("KeepsakeBox_Clasp", boxObj.transform, new Vector3(0f, 0.12f, 0.125f), new Vector3(0.05f, 0.04f, 0.018f), brassMat);
            UnityEngine.Object.DestroyImmediate(clasp.GetComponent<Collider>());

            GameObject lidPivot = new GameObject("KeepsakeBox_LidPivot");
            lidPivot.transform.SetParent(boxObj.transform, false);
            lidPivot.transform.localPosition = new Vector3(0f, 0.13f, -0.12f);

            GameObject lidVisual = CreateBox("KeepsakeBox_Lid", lidPivot.transform, new Vector3(0f, 0.018f, 0.12f), new Vector3(0.33f, 0.036f, 0.25f), woodMat);
            UnityEngine.Object.DestroyImmediate(lidVisual.GetComponent<Collider>());

            GameObject innerNote = CreateBox("KeepsakeBox_FamilyNote", boxObj.transform, new Vector3(0f, 0.132f, 0f), new Vector3(0.20f, 0.008f, 0.14f), paperMat);
            UnityEngine.Object.DestroyImmediate(innerNote.GetComponent<Collider>());
            innerNote.SetActive(false);

            LockedDoorOrGate lockedBox = boxObj.AddComponent<LockedDoorOrGate>();
            SerializedObject boxSo = new SerializedObject(lockedBox);
            boxSo.FindProperty("_interactionType").enumValueIndex = GetEnumPropertyIndex(
                boxSo.FindProperty("_interactionType"),
                LockInteractionType.KeyUnlock.ToString());
            boxSo.FindProperty("_requiredItemId").stringValue = "Key_BedroomBrass";
            boxSo.FindProperty("_consumeItemOnUse").boolValue = true;
            boxSo.FindProperty("_lockedPromptText").stringValue = "[E] 打开上锁木盒（需要钥匙）";
            boxSo.FindProperty("_unlockWithItemPromptText").stringValue = "[E] 用客卧黄铜钥匙打开木盒";
            boxSo.FindProperty("_missingItemMonologue").stringValue = "书桌上的小木盒锁着，旁边的椅子附近说不定能找到铜钥匙。";
            boxSo.FindProperty("_unlockedMonologue").stringValue = "盒盖弹开了……里面压着一张哥哥留下的备忘条：‘小宇，这间客卧一直给你留着，别怕。’";
            boxSo.FindProperty("_doorPivot").objectReferenceValue = lidPivot.transform;
            boxSo.FindProperty("_openLocalEuler").vector3Value = new Vector3(-95f, 0f, 0f);
            SerializedProperty enableProp = boxSo.FindProperty("_objectsToEnableOnUnlock");
            enableProp.arraySize = 1;
            enableProp.GetArrayElementAtIndex(0).objectReferenceValue = innerNote;
            boxSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject CreateLowDogShadowFigure(
            string name,
            Transform parent,
            Vector3 worldPos,
            Quaternion worldRot,
            Material shadowMat,
            Material hallucinationAuraMat,
            int hallucinationLayer,
            out AudioSource breathSource)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(worldPos, worldRot);

            GameObject body = CreateBox("DogBody", root.transform, new Vector3(0f, 0.34f, 0f), new Vector3(0.42f, 0.48f, 0.92f), shadowMat);
            UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>());

            GameObject head = CreateBox("DogHead", root.transform, new Vector3(0f, 0.48f, 0.50f), new Vector3(0.28f, 0.28f, 0.36f), shadowMat);
            UnityEngine.Object.DestroyImmediate(head.GetComponent<Collider>());

            Vector3[] legPositions =
            {
                new Vector3(-0.15f, 0.14f, 0.30f),
                new Vector3(0.15f, 0.14f, 0.30f),
                new Vector3(-0.15f, 0.14f, -0.32f),
                new Vector3(0.15f, 0.14f, -0.32f)
            };

            for (int i = 0; i < legPositions.Length; i++)
            {
                GameObject leg = CreateBox($"DogLeg_{i}", root.transform, legPositions[i], new Vector3(0.10f, 0.28f, 0.10f), shadowMat);
                UnityEngine.Object.DestroyImmediate(leg.GetComponent<Collider>());
            }

            // 仅玩具手机渲染的扭曲怪物轮廓（HallucinationOnly 层，主视角不可见）
            GameObject auraRoot = new GameObject("Hallucination_TwistedAura");
            auraRoot.transform.SetParent(root.transform, false);
            GameObject hornL = CreateBox("MonsterHorn_L", auraRoot.transform, new Vector3(-0.18f, 0.78f, 0.44f), new Vector3(0.08f, 0.52f, 0.08f), hallucinationAuraMat);
            hornL.transform.localRotation = Quaternion.Euler(20f, 0f, 22f);
            UnityEngine.Object.DestroyImmediate(hornL.GetComponent<Collider>());

            GameObject hornR = CreateBox("MonsterHorn_R", auraRoot.transform, new Vector3(0.18f, 0.78f, 0.44f), new Vector3(0.08f, 0.52f, 0.08f), hallucinationAuraMat);
            hornR.transform.localRotation = Quaternion.Euler(20f, 0f, -22f);
            UnityEngine.Object.DestroyImmediate(hornR.GetComponent<Collider>());

            GameObject spineSpike = CreateBox("MonsterSpine", auraRoot.transform, new Vector3(0f, 0.74f, -0.10f), new Vector3(0.16f, 0.44f, 0.72f), hallucinationAuraMat);
            UnityEngine.Object.DestroyImmediate(spineSpike.GetComponent<Collider>());

            SetLayerRecursively(auraRoot, hallucinationLayer);

            breathSource = root.AddComponent<AudioSource>();
            breathSource.spatialBlend = 1f;
            breathSource.rolloffMode = AudioRolloffMode.Linear;
            breathSource.minDistance = 1.2f;
            breathSource.maxDistance = 7.5f;
            breathSource.loop = true;
            breathSource.playOnAwake = true;
            breathSource.volume = 0.72f;

            return root;
        }

        private static void SetLayerRecursively(GameObject target, int layer)
        {
            if (target == null || layer < 0)
            {
                return;
            }

            target.layer = layer;
            Transform t = target.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                SetLayerRecursively(t.GetChild(i).gameObject, layer);
            }
        }

        private static GameObject CreateShadowFigure(
            string name,
            Transform parent,
            Vector3 worldPos,
            Quaternion worldRot,
            Material shadowMat,
            Material heldBoxMat,
            out GameObject heldBoxVisual)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(worldPos, worldRot);

            // 高挑纤细剪影（嫂子造型）
            GameObject torso = CreateBox("Body", root.transform, new Vector3(0f, 0.94f, 0f), new Vector3(0.36f, 1.56f, 0.22f), shadowMat);
            UnityEngine.Object.DestroyImmediate(torso.GetComponent<Collider>());

            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            head.transform.SetParent(root.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.84f, 0f);
            head.transform.localScale = new Vector3(0.24f, 0.28f, 0.24f);
            UnityEngine.Object.DestroyImmediate(head.GetComponent<Collider>());
            head.GetComponent<Renderer>().sharedMaterial = shadowMat;

            heldBoxVisual = null;
            if (heldBoxMat != null)
            {
                heldBoxVisual = CreateBox("HeldLunchBox", root.transform, new Vector3(0f, 0.96f, 0.26f), new Vector3(0.24f, 0.14f, 0.18f), heldBoxMat);
                UnityEngine.Object.DestroyImmediate(heldBoxVisual.GetComponent<Collider>());
            }

            return root;
        }

        private static TMP_FontAsset ResolveOrCreateChineseTmpFont()
        {
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ChineseFontPath);
            if (existing != null)
            {
                return existing;
            }

            string[] candidateFontPaths =
            {
                @"C:\Windows\Fonts\msyh.ttc",
                @"C:\Windows\Fonts\simhei.ttf",
                @"C:\Windows\Fonts\Deng.ttf",
                @"C:\Windows\Fonts\simsun.ttc"
            };

            for (int i = 0; i < candidateFontPaths.Length; i++)
            {
                if (!File.Exists(candidateFontPaths[i]))
                {
                    continue;
                }

                TMP_FontAsset cjkFont = TMP_FontAsset.CreateFontAsset(
                    candidateFontPaths[i],
                    0,
                    36,
                    4,
                    GlyphRenderMode.SDFAA,
                    1024,
                    1024);

                if (cjkFont == null)
                {
                    continue;
                }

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

            Debug.LogWarning("[Act1BedroomBuilder] 未能自动创建中文动态字体，请在 TMP_Text 上手动指定支持中文的 Font Asset。");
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
            if (material != null)
            {
                box.GetComponent<Renderer>().sharedMaterial = material;
            }
            return box;
        }

        private static void CreatePointLight(string name, Vector3 pos, Color color, float range, float intensity, LightShadows shadows = LightShadows.None)
        {
            GameObject go = new GameObject(name);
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
                if (shader == null)
                {
                    shader = Shader.Find("Standard");
                }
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

        private static int EnsureLayerExists(string layerName)
        {
            int existing = LayerMask.NameToLayer(layerName);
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
