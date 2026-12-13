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
    /// 美式双层独栋木屋 + 地下室完整模型一键生成器：
    /// 菜单路径：Tools/Build Complete House Model
    /// 1. 严密分块防重叠：1F/2F/B1 地板按挑高与楼梯洞口切分，所有内外墙门洞/窗洞用四段实体拼接，零穿模零闪面；
    /// 2. 完整三层箱庭空间：B1 地下室（洗衣/杂物/锅炉/保险丝盒）、1F（门廊/玄关狗窝/挑高客厅/开放厨房/兄嫂主卧）、
    ///    2F（主角客卧含可躲衣柜/挑高护栏与 P.T. 长廊/小侄子儿童房含内窗/家庭浴室）；
    /// 3. 保存完整建筑预制体 PF_AmericanWoodenHouse.prefab 与可漫游场景 House_FullModel.unity。
    /// </summary>
    public static class CompleteHouseBuilder
    {
        private const string ScenesFolder = "Assets/_Project/Scenes";
        private const string PrefabsFolder = "Assets/_Project/Prefabs";
        private const string MaterialsFolder = "Assets/_Project/Materials";
        private const string HouseMaterialsFolder = "Assets/_Project/Materials/House";
        private const string HouseMeshesFolder = "Assets/_Project/Materials/House/Meshes";

        private const string HouseScenePath = ScenesFolder + "/House_FullModel.unity";
        private const string HousePrefabPath = PrefabsFolder + "/PF_AmericanWoodenHouse.prefab";

        private const string Ps1ShaderName = "HorrorGame/PostProcess/PS1RetroPostProcess";
        private const string Ps1MaterialPath = MaterialsFolder + "/Mat_PS1Retro.mat";
        private const string Ps1FeatureName = "PS1RetroFullScreenPass";
        private const string ChineseFontPath = MaterialsFolder + "/Font_ChineseDynamicSDF.asset";
        private const string RenderTexturePath = MaterialsFolder + "/RT_PhoneMonitor.renderTexture";
        private const string StaticTexturePath = MaterialsFolder + "/Tex_PhoneStatic.asset";
        private const string PhoneScreenMaterialPath = MaterialsFolder + "/Mat_PhoneScreen.mat";

        private const string InteractableLayerName = "Interactable";
        private const string HallucinationOnlyLayerName = "HallucinationOnly";
        private const string RealityOnlyLayerName = "RealityOnly";

        private const float B1FloorY = -2.80f;
        private const float F1FloorY = 0.00f;
        private const float F2FloorY = 3.20f;
        private const float CeilingBottomY = 6.20f;
        private const float RidgeY = 8.95f;
        private const float SlabThickness = 0.20f;
        private const float ExtWallThickness = 0.20f;
        private const float IntWallThickness = 0.14f;

        private sealed class HousePalette
        {
            public Material ExteriorSidingMat;
            public Material TrimWhiteMat;
            public Material RoofShingleMat;
            public Material InteriorWallMat;
            public Material BedroomWallMat;
            public Material KidsWallMat;
            public Material BathTileMat;
            public Material WoodFloorMat;
            public Material DarkWoodMat;
            public Material StairWoodMat;
            public Material ConcreteMat;
            public Material BrickMat;
            public Material BeddingBlueMat;
            public Material BeddingRedMat;
            public Material KidsGreenMat;
            public Material MetalMat;
            public Material ApplianceWhiteMat;
            public Material DarkFabricMat;
            public Material LampGlowMat;
            public Material FireGlowMat;
            public Material TvScreenMat;
            public Material GrassYardMat;
            public Material StonePathMat;
            public Material PineLeafMat;
            public Material WindowGlassMat;
            public Material FrostedGlassMat;
            public Material PaperMat;
            public Material MirrorMat;
        }

        [MenuItem("Tools/Build Complete House Model")]
        public static void BuildCompleteHouseModel()
        {
            EnsureFolder(ScenesFolder);
            EnsureFolder(PrefabsFolder);
            EnsureFolder(MaterialsFolder);
            EnsureFolder(HouseMaterialsFolder);
            EnsureFolder(HouseMeshesFolder);

            int interactableLayer = EnsureLayerExists(InteractableLayerName);
            EnsureLayerExists(HallucinationOnlyLayerName);
            EnsureLayerExists(RealityOnlyLayerName);

            // 先新建空场景再加载/创建资产，防止 NewScene 清理未引用内存资源
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Material ps1RetroMat = CreateOrUpdatePs1RetroMaterial();
            EnsureFullScreenPassOnRenderer("Assets/Settings/PC_Renderer.asset", ps1RetroMat);
            EnsureFullScreenPassOnRenderer("Assets/Settings/Mobile_Renderer.asset", ps1RetroMat);

            TMP_FontAsset chineseFont = ResolveOrCreateChineseTmpFont();
            RenderTexture monitorRt = CreateOrLoadMonitorRenderTexture();
            Texture2D staticNoiseTex = CreateOrLoadStaticNoiseTexture();
            Material phoneScreenMat = CreateOrUpdatePhoneScreenMaterial(monitorRt);
            Material phoneBodyMat = CreateLitMaterial(MaterialsFolder + "/Mat_Act1_PhoneBody.mat", new Color(0.07f, 0.07f, 0.09f));

            HousePalette pal = BuildHousePalette();
            SetupHouseLighting();

            // 创建整栋房屋预制体根节点
            GameObject houseRoot = new GameObject("AmericanWoodenHouse_Full");
            Transform exteriorRoot = CreateChildRoot("Exterior_Shell", houseRoot.transform).transform;
            Transform basementRoot = CreateChildRoot("Floor_B1_Basement", houseRoot.transform).transform;
            Transform f1Root = CreateChildRoot("Floor_1F_Downstairs", houseRoot.transform).transform;
            Transform f2Root = CreateChildRoot("Floor_2F_Upstairs", houseRoot.transform).transform;
            Transform stairsRoot = CreateChildRoot("Staircases", houseRoot.transform).transform;
            Transform doorsRoot = CreateChildRoot("Doors", houseRoot.transform).transform;
            Transform lightingRoot = CreateChildRoot("Lighting", houseRoot.transform).transform;
            Transform anchorsRoot = CreateChildRoot("Anchors", houseRoot.transform).transform;

            BuildExteriorShellAndYard(exteriorRoot, doorsRoot, pal, interactableLayer);
            BuildBasementStructureAndProps(basementRoot, doorsRoot, pal, interactableLayer);
            BuildFirstFloorStructureAndProps(f1Root, doorsRoot, pal, interactableLayer);
            BuildSecondFloorStructureAndProps(f2Root, doorsRoot, pal, interactableLayer, out ClosetHideSpot closetHideSpot, out AudioSource closetBreath, out AudioSource closetHeart);
            BuildStaircases(stairsRoot, pal);
            BuildInteriorLighting(lightingRoot);

            Transform playerSpawn = CreateAnchor("Anchor_2F_BedroomSpawn", anchorsRoot, new Vector3(-4.20f, F2FloorY, -2.55f), Quaternion.Euler(0f, 90f, 0f));
            CreateHouseAnchors(anchorsRoot);

            // 保存为整栋木屋 Prefab，并保持与场景实例关联
            GameObject housePrefabInstance = PrefabUtility.SaveAsPrefabAssetAndConnect(houseRoot, HousePrefabPath, InteractionMode.AutomatedAction);

            // 装配完整可漫游场景系统（GameDirector / 玩具手机多路监控 / 玩家 / UI）
            BuildGameDirector(playerSpawn);
            BuildSanityVolumeController(ps1RetroMat);
            List<HorrorGame.Player.SecurityCameraFeed> cctvFeeds = BuildHouseCctvFeeds(monitorRt);
            BuildEventSystem();
            BuildUiCanvas(chineseFont, out ClueReaderUI clueReaderUI);
            BuildPlayerRig(
                playerSpawn,
                interactableLayer,
                monitorRt,
                staticNoiseTex,
                phoneScreenMat,
                phoneBodyMat,
                cctvFeeds,
                out PhoneMonitorController phoneController,
                out MainGameHUD mainHud);

            BindPhoneToClueReader(clueReaderUI, phoneController);
            BindMainHudReferences(mainHud, closetHideSpot, closetBreath, closetHeart);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, HouseScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (housePrefabInstance != null)
            {
                EditorGUIUtility.PingObject(housePrefabInstance);
            }

            Debug.Log($"[CompleteHouseBuilder] 完整三层美式独栋木屋模型已生成：\nPrefab: {HousePrefabPath}\nScene: {HouseScenePath}");
        }

        private static HousePalette BuildHousePalette()
        {
            return new HousePalette
            {
                ExteriorSidingMat = CreateLitMaterial(HouseMaterialsFolder + "/Mat_House_ExteriorSiding.mat", new Color(0.27f, 0.29f, 0.32f)),
                TrimWhiteMat = CreateLitMaterial(HouseMaterialsFolder + "/Mat_House_TrimWood.mat", new Color(0.72f, 0.72f, 0.68f)),
                RoofShingleMat = CreateLitMaterial(HouseMaterialsFolder + "/Mat_House_RoofShingle.mat", new Color(0.14f, 0.13f, 0.15f)),
                InteriorWallMat = CreateLitMaterial(HouseMaterialsFolder + "/Mat_House_InteriorWall.mat", new Color(0.56f, 0.54f, 0.49f)),
                BedroomWallMat = CreateLitMaterial(HouseMaterialsFolder + "/Mat_House_BedroomWall.mat", new Color(0.42f, 0.47f, 0.50f)),
                KidsWallMat = CreateLitMaterial(HouseMaterialsFolder + "/Mat_House_KidsWall.mat", new Color(0.62f, 0.57f, 0.41f)),
                BathTileMat = CreateLitMaterial(HouseMaterialsFolder + "/Mat_House_BathTile.mat", new Color(0.58f, 0.68f, 0.70f)),
                WoodFloorMat = CreateLitMaterial(HouseMaterialsFolder + "/Mat_House_WoodFloor.mat", new Color(0.30f, 0.21f, 0.14f)),
                DarkWoodMat = CreateLitMaterial(HouseMaterialsFolder + "/Mat_House_DarkWood.mat", new Color(0.20f, 0.14f, 0.10f)),
                StairWoodMat = CreateLitMaterial(HouseMaterialsFolder + "/Mat_House_StairWood.mat", new Color(0.26f, 0.17f, 0.11f)),
                ConcreteMat = CreateLitMaterial(HouseMaterialsFolder + "/Mat_House_Concrete.mat", new Color(0.24f, 0.25f, 0.26f)),
                BrickMat = CreateLitMaterial(HouseMaterialsFolder + "/Mat_House_Brick.mat", new Color(0.38f, 0.18f, 0.14f)),
                BeddingBlueMat = CreateLitMaterial(HouseMaterialsFolder + "/Mat_House_BeddingBlue.mat", new Color(0.20f, 0.29f, 0.38f)),
                BeddingRedMat = CreateLitMaterial(HouseMaterialsFolder + "/Mat_House_BeddingRed.mat", new Color(0.42f, 0.19f, 0.20f)),
                KidsGreenMat = CreateLitMaterial(HouseMaterialsFolder + "/Mat_House_KidsGreen.mat", new Color(0.26f, 0.46f, 0.30f)),
                MetalMat = CreateLitMaterial(HouseMaterialsFolder + "/Mat_House_Metal.mat", new Color(0.54f, 0.57f, 0.60f)),
                ApplianceWhiteMat = CreateLitMaterial(HouseMaterialsFolder + "/Mat_House_ApplianceWhite.mat", new Color(0.76f, 0.78f, 0.79f)),
                DarkFabricMat = CreateLitMaterial(HouseMaterialsFolder + "/Mat_House_DarkFabric.mat", new Color(0.18f, 0.19f, 0.22f)),
                LampGlowMat = CreateEmissiveMaterial(HouseMaterialsFolder + "/Mat_House_LampGlow.mat", new Color(0.95f, 0.76f, 0.42f), new Color(1.0f, 0.74f, 0.36f) * 1.15f),
                FireGlowMat = CreateEmissiveMaterial(HouseMaterialsFolder + "/Mat_House_FireGlow.mat", new Color(0.96f, 0.42f, 0.14f), new Color(1.0f, 0.38f, 0.10f) * 1.45f),
                TvScreenMat = CreateEmissiveMaterial(HouseMaterialsFolder + "/Mat_House_TvScreen.mat", new Color(0.16f, 0.22f, 0.28f), new Color(0.20f, 0.30f, 0.38f) * 0.6f),
                GrassYardMat = CreateLitMaterial(HouseMaterialsFolder + "/Mat_House_GrassYard.mat", new Color(0.08f, 0.12f, 0.09f)),
                StonePathMat = CreateLitMaterial(HouseMaterialsFolder + "/Mat_House_StonePath.mat", new Color(0.28f, 0.28f, 0.30f)),
                PineLeafMat = CreateLitMaterial(HouseMaterialsFolder + "/Mat_House_PineLeaf.mat", new Color(0.07f, 0.14f, 0.10f)),
                WindowGlassMat = CreateTransparentMaterial(HouseMaterialsFolder + "/Mat_House_WindowGlass.mat", new Color(0.45f, 0.62f, 0.76f, 0.28f)),
                FrostedGlassMat = CreateTransparentMaterial(HouseMaterialsFolder + "/Mat_House_FrostedGlass.mat", new Color(0.68f, 0.80f, 0.90f, 0.42f)),
                PaperMat = CreateLitMaterial(HouseMaterialsFolder + "/Mat_House_Paper.mat", new Color(0.92f, 0.89f, 0.80f)),
                MirrorMat = CreateLitMaterial(HouseMaterialsFolder + "/Mat_House_Mirror.mat", new Color(0.66f, 0.76f, 0.82f))
            };
        }

        private static void SetupHouseLighting()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.032f, 0.045f, 0.068f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.02f, 0.03f, 0.045f);
            RenderSettings.fogDensity = 0.042f;

            // 月夜微弱平行光仅照亮室外轮廓与树影，室内仍依赖真实灯光与手电筒
            GameObject moonLightObj = new GameObject("Moon_DirectionalLight");
            moonLightObj.transform.rotation = Quaternion.Euler(46f, -35f, 0f);
            Light moon = moonLightObj.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.55f, 0.72f, 0.95f);
            moon.intensity = 0.24f;
            moon.shadows = LightShadows.Soft;
        }

        private static void BuildExteriorShellAndYard(Transform parent, Transform doorsRoot, HousePalette pal, int interactableLayer)
        {
            // 1. 庭院草地、石板路与基础台基
            CreateBox("Exterior_YardGrass", parent, new Vector3(0f, -0.40f, 0f), new Vector3(60f, 0.20f, 60f), pal.GrassYardMat);
            CreateBox("Exterior_FoundationPlinth", parent, new Vector3(0f, -0.25f, 0f), new Vector3(14.16f, 0.14f, 11.16f), pal.ConcreteMat);
            CreateBox("Exterior_FrontWalkway", parent, new Vector3(0f, -0.295f, -15.5f), new Vector3(1.80f, 0.03f, 15.0f), pal.StonePathMat);

            // 2. 四角外墙白色竖木角柱与层间腰线
            float[] cornerX = { -6.96f, 6.96f };
            float[] cornerZ = { -5.46f, 5.46f };
            for (int ix = 0; ix < cornerX.Length; ix++)
            {
                for (int iz = 0; iz < cornerZ.Length; iz++)
                {
                    CreateBox($"CornerTrim_{ix}_{iz}", parent, new Vector3(cornerX[ix], 3.10f, cornerZ[iz]), new Vector3(0.16f, 6.40f, 0.16f), pal.TrimWhiteMat);
                }
            }
            CreateBox("BeltTrim_North", parent, new Vector3(0f, F2FloorY - 0.10f, 5.52f), new Vector3(14.08f, 0.14f, 0.06f), pal.TrimWhiteMat);
            CreateBox("BeltTrim_South", parent, new Vector3(0f, F2FloorY - 0.10f, -5.52f), new Vector3(14.08f, 0.14f, 0.06f), pal.TrimWhiteMat);
            CreateBox("BeltTrim_West", parent, new Vector3(-7.02f, F2FloorY - 0.10f, 0f), new Vector3(0.06f, 0.14f, 11.08f), pal.TrimWhiteMat);
            CreateBox("BeltTrim_East", parent, new Vector3(7.02f, F2FloorY - 0.10f, 0f), new Vector3(0.06f, 0.14f, 11.08f), pal.TrimWhiteMat);

            // 3. 一楼与二楼四面外墙（所有门窗均采用四段实心墙体留洞，绝不叠片）
            // 南外墙 Z = -5.40 (1F: 门厅入户大门 + 客厅/主卧南窗; 2F: 客卧/走廊/儿童房南窗)
            BuildWallZWithOpenings("ExtWall_1F_South", parent, -5.40f, F1FloorY, 3.00f, -7.0f, 7.0f, ExtWallThickness, pal.ExteriorSidingMat, pal.TrimWhiteMat, pal.WindowGlassMat, new[]
            {
                WallOpening.Window(-4.40f, 1.50f, 0.85f, 2.25f),
                WallOpening.Door(0.00f, 1.16f, 2.25f),
                WallOpening.Window(4.50f, 1.50f, 0.85f, 2.25f)
            });
            BuildWallZWithOpenings("ExtWall_2F_South", parent, -5.40f, F2FloorY, 3.00f, -7.0f, 7.0f, ExtWallThickness, pal.ExteriorSidingMat, pal.TrimWhiteMat, pal.WindowGlassMat, new[]
            {
                WallOpening.Window(-4.40f, 1.40f, 0.85f, 2.25f),
                WallOpening.Window(-0.20f, 1.40f, 0.85f, 2.25f),
                WallOpening.Window(4.30f, 1.40f, 0.85f, 2.25f)
            });

            // 入户大门（Z = -5.40，门轴在左 X = -0.56，向屋内开避免撞门廊）
            CreateHingedDoor(
                "Door_1F_FrontEntrance",
                doorsRoot,
                new Vector3(-0.56f, F1FloorY, -5.40f),
                1.12f,
                2.22f,
                0.08f,
                true,
                new Vector3(0f, -88f, 0f),
                "[E] 打开入户大门",
                "[E] 关上入户大门",
                pal.DarkWoodMat,
                pal.MetalMat,
                interactableLayer);

            // 北外墙 Z = +5.40 (1F: 厨房大窗 + 门洞外墙体; 2F: 浴室窗 + 楼梯采光高窗)
            BuildWallZWithOpenings("ExtWall_1F_North", parent, 5.40f, F1FloorY, 3.00f, -7.0f, 7.0f, ExtWallThickness, pal.ExteriorSidingMat, pal.TrimWhiteMat, pal.WindowGlassMat, new[]
            {
                WallOpening.Window(-3.80f, 1.60f, 1.05f, 2.30f)
            });
            BuildWallZWithOpenings("ExtWall_2F_North", parent, 5.40f, F2FloorY, 3.00f, -7.0f, 7.0f, ExtWallThickness, pal.ExteriorSidingMat, pal.TrimWhiteMat, pal.WindowGlassMat, new[]
            {
                WallOpening.Window(-4.40f, 1.20f, 1.15f, 2.25f),
                WallOpening.Window(2.80f, 1.50f, 0.85f, 2.35f)
            });

            // 西外墙 X = -6.90 (1F: 壁炉两侧对称窄窗; 2F: 客卧与浴室侧窗)
            BuildWallXWithOpenings("ExtWall_1F_West", parent, -6.90f, F1FloorY, 3.00f, -5.30f, 5.30f, ExtWallThickness, pal.ExteriorSidingMat, pal.TrimWhiteMat, pal.WindowGlassMat, new[]
            {
                WallOpening.Window(-2.60f, 1.10f, 0.90f, 2.25f),
                WallOpening.Window(3.30f, 1.25f, 1.00f, 2.25f)
            });
            BuildWallXWithOpenings("ExtWall_2F_West", parent, -6.90f, F2FloorY, 3.00f, -5.30f, 5.30f, ExtWallThickness, pal.ExteriorSidingMat, pal.TrimWhiteMat, pal.WindowGlassMat, new[]
            {
                WallOpening.Window(-3.30f, 1.20f, 0.85f, 2.25f),
                WallOpening.Window(3.60f, 1.10f, 1.10f, 2.25f)
            });

            // 东外墙 X = +6.90 (1F: 兄嫂主卧东窗; 2F: 儿童房东窗)
            BuildWallXWithOpenings("ExtWall_1F_East", parent, 6.90f, F1FloorY, 3.00f, -5.30f, 5.30f, ExtWallThickness, pal.ExteriorSidingMat, pal.TrimWhiteMat, pal.WindowGlassMat, new[]
            {
                WallOpening.Window(-1.80f, 1.40f, 0.85f, 2.25f)
            });
            BuildWallXWithOpenings("ExtWall_2F_East", parent, 6.90f, F2FloorY, 3.00f, -5.30f, 5.30f, ExtWallThickness, pal.ExteriorSidingMat, pal.TrimWhiteMat, pal.WindowGlassMat, new[]
            {
                WallOpening.Window(-1.80f, 1.40f, 0.85f, 2.25f)
            });

            // 4. 南侧带顶木门廊 (X ∈ [-4.4, +4.4], Z ∈ [-7.6, -5.5])
            GameObject porch = CreateChildRoot("South_FrontPorch", parent);
            CreateBox("Porch_Deck", porch.transform, new Vector3(0f, -0.10f, -6.55f), new Vector3(8.80f, 0.20f, 2.10f), pal.WoodFloorMat);
            CreateBox("Porch_StepUpper", porch.transform, new Vector3(0f, -0.18f, -7.78f), new Vector3(2.20f, 0.16f, 0.36f), pal.StairWoodMat);
            CreateBox("Porch_StepLower", porch.transform, new Vector3(0f, -0.26f, -8.14f), new Vector3(2.20f, 0.12f, 0.36f), pal.StairWoodMat);

            float[] postXs = { -4.20f, -1.25f, 1.25f, 4.20f };
            for (int i = 0; i < postXs.Length; i++)
            {
                CreateBox($"Porch_Post_{i}", porch.transform, new Vector3(postXs[i], 1.45f, -7.45f), new Vector3(0.16f, 2.90f, 0.16f), pal.TrimWhiteMat);
            }

            // 门廊护栏（左右两段，中间留台阶通道）
            BuildRailingSegment("Porch_RailLeft", porch.transform, new Vector3(-4.20f, 0f, -7.45f), new Vector3(-1.25f, 0f, -7.45f), 0.88f, pal.TrimWhiteMat, 5);
            BuildRailingSegment("Porch_RailRight", porch.transform, new Vector3(1.25f, 0f, -7.45f), new Vector3(4.20f, 0f, -7.45f), 0.88f, pal.TrimWhiteMat, 5);
            BuildRailingSegment("Porch_RailSideW", porch.transform, new Vector3(-4.20f, 0f, -7.45f), new Vector3(-4.20f, 0f, -5.50f), 0.88f, pal.TrimWhiteMat, 4);
            BuildRailingSegment("Porch_RailSideE", porch.transform, new Vector3(4.20f, 0f, -7.45f), new Vector3(4.20f, 0f, -5.50f), 0.88f, pal.TrimWhiteMat, 4);

            // 门廊斜顶
            GameObject porchRoof = CreateBox("Porch_SlopedRoof", porch.transform, new Vector3(0f, 2.98f, -6.58f), new Vector3(9.10f, 0.14f, 2.40f), pal.RoofShingleMat);
            porchRoof.transform.localRotation = Quaternion.Euler(10f, 0f, 0f);
            CreatePointLight("Light_Porch_Lantern", porch.transform, new Vector3(0.85f, 2.48f, -5.78f), new Color(1f, 0.78f, 0.44f), 8.5f, 2.2f);
            CreateBox("Porch_LanternBody", porch.transform, new Vector3(0.85f, 2.52f, -5.56f), new Vector3(0.14f, 0.24f, 0.14f), pal.LampGlowMat);

            // 5. 顶层天棚板 + 人字坡主屋顶 + 东西山墙 + 砖砌烟囱
            CreateBox("Attic_CeilingSlab", parent, new Vector3(0f, CeilingBottomY + 0.10f, 0f), new Vector3(14.0f, 0.20f, 11.0f), pal.InteriorWallMat);

            // 南北两片斜屋面（对称在 X 轴铺开，绕 X 轴倾角 24.5°）
            float halfSpanZ = 6.05f;
            float roofRise = RidgeY - CeilingBottomY;
            float slopeAngle = Mathf.Atan2(roofRise, halfSpanZ) * Mathf.Rad2Deg;
            float slopeLen = Mathf.Sqrt(halfSpanZ * halfSpanZ + roofRise * roofRise) + 0.15f;
            float midY = CeilingBottomY + roofRise * 0.5f + 0.08f;

            GameObject roofSouth = CreateBox("MainRoof_SouthSlope", parent, new Vector3(0f, midY, -halfSpanZ * 0.5f), new Vector3(15.10f, 0.18f, slopeLen), pal.RoofShingleMat);
            roofSouth.transform.localRotation = Quaternion.Euler(-slopeAngle, 0f, 0f);

            GameObject roofNorth = CreateBox("MainRoof_NorthSlope", parent, new Vector3(0f, midY, halfSpanZ * 0.5f), new Vector3(15.10f, 0.18f, slopeLen), pal.RoofShingleMat);
            roofNorth.transform.localRotation = Quaternion.Euler(slopeAngle, 0f, 0f);

            CreateBox("MainRoof_RidgeBeam", parent, new Vector3(0f, RidgeY + 0.06f, 0f), new Vector3(15.16f, 0.16f, 0.24f), pal.TrimWhiteMat);

            // 东西两侧三角形山墙（持久化 Mesh 资产防止 Prefab 丢失）
            CreateGableWallMeshObject("MainRoof_WestGable", parent, new Vector3(-6.90f, CeilingBottomY, 0f), 11.0f, roofRise, ExtWallThickness, pal.ExteriorSidingMat, HouseMeshesFolder + "/Mesh_WestGable.asset");
            CreateGableWallMeshObject("MainRoof_EastGable", parent, new Vector3(6.90f, CeilingBottomY, 0f), 11.0f, roofRise, ExtWallThickness, pal.ExteriorSidingMat, HouseMeshesFolder + "/Mesh_EastGable.asset");

            // 西墙壁炉外延砖砌烟囱（贯通 1F~屋顶）
            CreateBox("Exterior_ChimneyStack", parent, new Vector3(-7.22f, 4.90f, 0.20f), new Vector3(0.56f, 9.80f, 1.30f), pal.BrickMat);
            CreateBox("Exterior_ChimneyCap", parent, new Vector3(-7.22f, 9.88f, 0.20f), new Vector3(0.68f, 0.16f, 1.42f), pal.ConcreteMat);

            // 6. 室外木栅栏与低模冷杉松树剪影
            BuildYardTreesAndFence(parent, pal);
        }

        private static void BuildYardTreesAndFence(Transform parent, HousePalette pal)
        {
            GameObject yardRoot = CreateChildRoot("Yard_Details", parent);
            BuildRailingSegment("Fence_FrontW", yardRoot.transform, new Vector3(-16f, -0.30f, -15f), new Vector3(-1.4f, -0.30f, -15f), 0.95f, pal.DarkWoodMat, 12);
            BuildRailingSegment("Fence_FrontE", yardRoot.transform, new Vector3(1.4f, -0.30f, -15f), new Vector3(16f, -0.30f, -15f), 0.95f, pal.DarkWoodMat, 12);

            Vector3[] treePositions =
            {
                new Vector3(-11.5f, -0.30f, -9.5f),
                new Vector3(-13.0f, -0.30f, 2.5f),
                new Vector3(-10.5f, -0.30f, 11.5f),
                new Vector3(11.8f, -0.30f, -8.8f),
                new Vector3(13.5f, -0.30f, 4.0f),
                new Vector3(10.8f, -0.30f, 12.0f),
                new Vector3(0f, -0.30f, 14.5f)
            };

            for (int i = 0; i < treePositions.Length; i++)
            {
                GameObject tree = new GameObject($"PineTree_{i}");
                tree.transform.SetParent(yardRoot.transform, false);
                tree.transform.position = treePositions[i];

                CreateBox("Trunk", tree.transform, new Vector3(0f, 1.1f, 0f), new Vector3(0.32f, 2.2f, 0.32f), pal.DarkWoodMat);
                CreateBox("Canopy_Low", tree.transform, new Vector3(0f, 2.4f, 0f), new Vector3(2.4f, 1.2f, 2.4f), pal.PineLeafMat);
                CreateBox("Canopy_Mid", tree.transform, new Vector3(0f, 3.6f, 0f), new Vector3(1.8f, 1.2f, 1.8f), pal.PineLeafMat);
                CreateBox("Canopy_Top", tree.transform, new Vector3(0f, 4.7f, 0f), new Vector3(1.1f, 1.1f, 1.1f), pal.PineLeafMat);
            }
        }

        private static void BuildBasementStructureAndProps(Transform parent, Transform doorsRoot, HousePalette pal, int interactableLayer)
        {
            // 地下室区域：X ∈ [-2.0, +7.0], Z ∈ [-5.5, +5.5], 地板顶 Y = -2.80, 顶棚底 Y = -0.20 (净高 2.60m)
            CreateBox("Slab_B1_Floor", parent, new Vector3(2.50f, B1FloorY - 0.10f, 0f), new Vector3(9.0f, SlabThickness, 11.0f), pal.ConcreteMat);

            float wallHeight = 2.60f;
            float wallCenterY = B1FloorY + wallHeight * 0.5f;
            CreateBox("B1_FoundationWall_West", parent, new Vector3(-2.0f, wallCenterY, 0f), new Vector3(ExtWallThickness, wallHeight, 11.0f), pal.ConcreteMat);
            CreateBox("B1_FoundationWall_East", parent, new Vector3(6.90f, wallCenterY, 0f), new Vector3(ExtWallThickness, wallHeight, 11.0f), pal.ConcreteMat);
            CreateBox("B1_FoundationWall_South", parent, new Vector3(2.50f, wallCenterY, -5.40f), new Vector3(8.80f, wallHeight, ExtWallThickness), pal.ConcreteMat);
            CreateBox("B1_FoundationWall_North", parent, new Vector3(2.50f, wallCenterY, 5.40f), new Vector3(8.80f, wallHeight, ExtWallThickness), pal.ConcreteMat);

            // 地下室外露顶梁（挂在 1F 地板底部 Y = -0.28）
            for (int i = 0; i < 4; i++)
            {
                float bx = -0.5f + i * 2.1f;
                CreateBox($"B1_CeilingBeam_{i}", parent, new Vector3(bx, -0.28f, -1.6f), new Vector3(0.18f, 0.16f, 7.2f), pal.DarkWoodMat);
            }

            // 地下室中间承重隔断与通道 (X = +2.4 沿 Z 分开西侧杂物/洗衣区 与 东侧锅炉/电闸区)
            BuildWallZWithOpenings("B1_MidPartition_South", parent, 0.40f, B1FloorY, wallHeight, -1.90f, 6.80f, IntWallThickness, pal.ConcreteMat, pal.DarkWoodMat, pal.FrostedGlassMat, new[]
            {
                WallOpening.Door(0.20f, 1.35f, 2.20f),
                WallOpening.Door(4.20f, 1.35f, 2.20f)
            });

            // 1. 西南角洗衣区 (洗衣机 + 烘干机 + 洗衣篮 + 货架)
            CreateBox("B1_Washer", parent, new Vector3(-1.35f, B1FloorY + 0.45f, -4.50f), new Vector3(0.75f, 0.90f, 0.75f), pal.ApplianceWhiteMat);
            CreateBox("B1_WasherDrum", parent, new Vector3(-0.97f, B1FloorY + 0.48f, -4.50f), new Vector3(0.04f, 0.42f, 0.42f), pal.WindowGlassMat);
            CreateBox("B1_Dryer", parent, new Vector3(-1.35f, B1FloorY + 0.45f, -3.65f), new Vector3(0.75f, 0.90f, 0.75f), pal.ApplianceWhiteMat);
            CreateBox("B1_LaundryBasket", parent, new Vector3(-1.35f, B1FloorY + 0.22f, -2.85f), new Vector3(0.46f, 0.44f, 0.46f), pal.BeddingBlueMat);

            // 2. 南侧储物货架与杂物箱
            CreateStorageRack("B1_StorageRack_South", parent, new Vector3(1.60f, B1FloorY, -4.85f), pal.DarkWoodMat, pal.PaperMat);
            CreateBox("B1_CardboardBox1", parent, new Vector3(3.40f, B1FloorY + 0.28f, -4.60f), new Vector3(0.62f, 0.56f, 0.56f), pal.StairWoodMat);
            CreateBox("B1_CardboardBox2", parent, new Vector3(4.15f, B1FloorY + 0.22f, -4.65f), new Vector3(0.50f, 0.44f, 0.50f), pal.StairWoodMat);
            CreateBox("B1_CardboardBox3", parent, new Vector3(3.75f, B1FloorY + 0.72f, -4.62f), new Vector3(0.44f, 0.34f, 0.44f), pal.PaperMat);

            // 3. 东北侧供暖锅炉与裸露铜管
            CreateBox("B1_BoilerBody", parent, new Vector3(5.65f, B1FloorY + 0.90f, 4.45f), new Vector3(1.10f, 1.80f, 1.00f), pal.MetalMat);
            CreateBox("B1_BoilerFurnaceGlow", parent, new Vector3(5.09f, B1FloorY + 0.48f, 4.45f), new Vector3(0.04f, 0.34f, 0.34f), pal.FireGlowMat);
            CreateBox("B1_BoilerPipeV", parent, new Vector3(5.65f, B1FloorY + 2.15f, 4.45f), new Vector3(0.20f, 0.75f, 0.20f), pal.MetalMat);
            CreateBox("B1_BoilerPipeH", parent, new Vector3(4.10f, B1FloorY + 2.38f, 4.45f), new Vector3(3.20f, 0.14f, 0.14f), pal.MetalMat);

            // 4. 东墙电闸保险丝盒（带有小拉门面板）
            CreateBox("B1_FuseBoxBody", parent, new Vector3(6.70f, B1FloorY + 1.40f, -1.50f), new Vector3(0.18f, 0.62f, 0.46f), pal.MetalMat);
            CreateHingedDoor(
                "Door_B1_FusePanel",
                doorsRoot,
                new Vector3(6.60f, B1FloorY + 1.12f, -1.72f),
                0.44f,
                0.56f,
                0.03f,
                false,
                new Vector3(0f, -105f, 0f),
                "[E] 打开电闸保险丝箱",
                "[E] 关上保险丝箱",
                pal.MetalMat,
                pal.BrickMat,
                interactableLayer,
                alwaysPushAway: false);
        }

        private static void BuildFirstFloorStructureAndProps(Transform parent, Transform doorsRoot, HousePalette pal, int interactableLayer)
        {
            // 1. 1F 严密分割地板块（为 B1 楼梯开口留出 X ∈ [+2.0, +6.0], Z ∈ [+2.1, +3.5]）
            CreateBox("Slab_1F_West", parent, new Vector3(-2.50f, F1FloorY - 0.10f, 0f), new Vector3(9.0f, SlabThickness, 11.0f), pal.WoodFloorMat);
            CreateBox("Slab_1F_SouthEast", parent, new Vector3(4.50f, F1FloorY - 0.10f, -1.70f), new Vector3(5.0f, SlabThickness, 7.6f), pal.WoodFloorMat);
            CreateBox("Slab_1F_NorthEast", parent, new Vector3(4.50f, F1FloorY - 0.10f, 4.50f), new Vector3(5.0f, SlabThickness, 2.0f), pal.WoodFloorMat);
            CreateBox("Slab_1F_EastLanding", parent, new Vector3(6.50f, F1FloorY - 0.10f, 2.80f), new Vector3(1.0f, SlabThickness, 1.4f), pal.WoodFloorMat);

            // 2. 1F 内部隔墙：
            // (a) 兄嫂主卧西墙 (X = +2.0, Z ∈ [-5.3, +2.0], 门在 Z = -0.50, 门向东开启进入主卧)
            BuildWallXWithOpenings("IntWall_1F_MasterWest", parent, 2.00f, F1FloorY, 3.00f, -5.30f, 2.00f, IntWallThickness, pal.InteriorWallMat, pal.TrimWhiteMat, pal.FrostedGlassMat, new[]
            {
                WallOpening.Door(-0.50f, 1.00f, 2.20f)
            });
            CreateHingedDoor(
                "Door_1F_MasterBedroom",
                doorsRoot,
                new Vector3(2.00f, F1FloorY, -1.00f),
                0.98f,
                2.16f,
                0.06f,
                false,
                new Vector3(0f, -86f, 0f),
                "[E] 打开兄嫂主卧门",
                "[E] 关上兄嫂主卧门",
                pal.DarkWoodMat,
                pal.MetalMat,
                interactableLayer);

            // (b) B1 地下室入口西墙与门 (X = +2.0, Z ∈ [+2.0, +3.60], 门在 Z = +2.80, 向西开进门厅)
            BuildWallXWithOpenings("IntWall_1F_BasementEntry", parent, 2.00f, F1FloorY, 3.00f, 2.00f, 3.60f, IntWallThickness, pal.InteriorWallMat, pal.TrimWhiteMat, pal.FrostedGlassMat, new[]
            {
                WallOpening.Door(2.80f, 1.00f, 2.20f)
            });
            CreateHingedDoor(
                "Door_1F_BasementStairs",
                doorsRoot,
                new Vector3(2.00f, F1FloorY, 2.30f),
                0.98f,
                2.16f,
                0.06f,
                false,
                new Vector3(0f, 88f, 0f),
                "[E] 打开通往地下室的门",
                "[E] 关上地下室门",
                pal.DarkWoodMat,
                pal.MetalMat,
                interactableLayer);

            // (c) 兄嫂主卧北墙 & B1/1F主楼梯中间隔墙 (Z = +2.00 与 Z = +3.60 沿 X = +2.0..+6.8)
            CreateBox("IntWall_1F_MasterNorth", parent, new Vector3(4.40f, F1FloorY + 1.50f, 2.00f), new Vector3(4.80f, 3.00f, IntWallThickness), pal.InteriorWallMat);
            CreateBox("IntWall_1F_StairDivider", parent, new Vector3(4.40f, F1FloorY + 1.50f, 3.60f), new Vector3(4.80f, 3.00f, IntWallThickness), pal.InteriorWallMat);

            // 3. 1F 家具陈设 —— 玄关区 (X ∈ [-1.5, +1.8], Z ∈ [-5.2, -3.2])
            CreateBox("1F_Entry_ShoeRack", parent, new Vector3(-1.35f, 0.38f, -4.95f), new Vector3(0.95f, 0.76f, 0.36f), pal.DarkWoodMat);
            // 大黑狗窝与食盆（玄关东南角落）
            CreateBox("1F_DogBed_Base", parent, new Vector3(1.38f, 0.08f, -4.65f), new Vector3(0.92f, 0.16f, 0.78f), pal.DarkFabricMat);
            CreateBox("1F_DogBed_RimN", parent, new Vector3(1.38f, 0.18f, -4.30f), new Vector3(0.92f, 0.12f, 0.10f), pal.BeddingRedMat);
            CreateBox("1F_DogBowl", parent, new Vector3(1.38f, 0.06f, -3.95f), new Vector3(0.24f, 0.12f, 0.24f), pal.MetalMat);

            // 4. 挑高客厅家具 (X ∈ [-6.8, -1.6], Z ∈ [-5.2, +1.6])
            // 西墙壁炉 + 发光炭火 + 墙上全家福
            CreateBox("1F_Fireplace_Base", parent, new Vector3(-6.45f, 0.65f, 0.20f), new Vector3(0.70f, 1.30f, 1.65f), pal.BrickMat);
            CreateBox("1F_Fireplace_Mantel", parent, new Vector3(-6.36f, 1.35f, 0.20f), new Vector3(0.86f, 0.12f, 1.80f), pal.DarkWoodMat);
            CreateBox("1F_Fireplace_HearthGlow", parent, new Vector3(-6.10f, 0.36f, 0.20f), new Vector3(0.08f, 0.56f, 0.85f), pal.FireGlowMat);
            CreateBox("1F_Fireplace_ChimneyBreast", parent, new Vector3(-6.55f, 3.80f, 0.20f), new Vector3(0.50f, 4.80f, 1.25f), pal.BrickMat);
            CreateBox("1F_FamilyPortrait_Frame", parent, new Vector3(-6.28f, 1.95f, 0.20f), new Vector3(0.05f, 0.54f, 0.74f), pal.DarkWoodMat);
            CreateBox("1F_FamilyPortrait_Photo", parent, new Vector3(-6.24f, 1.95f, 0.20f), new Vector3(0.02f, 0.44f, 0.64f), pal.PaperMat);

            // 客厅 L 型沙发 + 茶几 + 复古电视柜
            CreateBox("1F_Living_SofaMain", parent, new Vector3(-3.80f, 0.26f, -1.60f), new Vector3(2.40f, 0.52f, 0.92f), pal.DarkFabricMat);
            CreateBox("1F_Living_SofaBack", parent, new Vector3(-3.80f, 0.58f, -2.00f), new Vector3(2.40f, 0.64f, 0.16f), pal.DarkFabricMat);
            CreateBox("1F_Living_CoffeeTable", parent, new Vector3(-3.80f, 0.22f, -0.40f), new Vector3(1.30f, 0.44f, 0.76f), pal.DarkWoodMat);
            CreateBox("1F_Living_TvStand", parent, new Vector3(-4.10f, 0.30f, 1.15f), new Vector3(1.50f, 0.60f, 0.50f), pal.DarkWoodMat);
            CreateBox("1F_Living_CRT", parent, new Vector3(-4.10f, 0.82f, 1.15f), new Vector3(0.68f, 0.52f, 0.48f), pal.ConcreteMat);
            CreateBox("1F_Living_CRTScreen", parent, new Vector3(-4.10f, 0.84f, 0.90f), new Vector3(0.54f, 0.40f, 0.02f), pal.TvScreenMat);
            CreateBox("1F_Living_FloorLampPole", parent, new Vector3(-2.30f, 0.90f, -1.95f), new Vector3(0.10f, 1.80f, 0.10f), pal.DarkWoodMat);
            CreateBox("1F_Living_FloorLampShade", parent, new Vector3(-2.30f, 1.86f, -1.95f), new Vector3(0.36f, 0.30f, 0.36f), pal.LampGlowMat);

            // 客厅北侧总电闸箱
            CreateBox("1F_MainBreakerBox", parent, new Vector3(-1.30f, 1.48f, 1.85f), new Vector3(0.46f, 0.62f, 0.14f), pal.MetalMat);

            // 5. 开放式厨房与餐区 (X ∈ [-6.8, +0.2], Z ∈ [+2.2, +5.3])
            CreateBox("1F_Kitchen_CounterN", parent, new Vector3(-4.30f, 0.45f, 4.92f), new Vector3(4.60f, 0.90f, 0.72f), pal.ApplianceWhiteMat);
            CreateBox("1F_Kitchen_CounterTopN", parent, new Vector3(-4.30f, 0.92f, 4.92f), new Vector3(4.66f, 0.06f, 0.76f), pal.ConcreteMat);
            CreateBox("1F_Kitchen_CounterW", parent, new Vector3(-6.44f, 0.45f, 3.60f), new Vector3(0.72f, 0.90f, 2.00f), pal.ApplianceWhiteMat);
            CreateBox("1F_Kitchen_StoveTop", parent, new Vector3(-6.40f, 0.94f, 3.55f), new Vector3(0.54f, 0.05f, 0.66f), pal.ConcreteMat);
            CreateBox("1F_Kitchen_SoupPot", parent, new Vector3(-6.40f, 1.07f, 3.55f), new Vector3(0.28f, 0.22f, 0.28f), pal.MetalMat);

            // 高立冰箱 + 便利贴
            CreateBox("1F_Kitchen_Fridge", parent, new Vector3(-1.55f, 0.98f, 4.82f), new Vector3(0.86f, 1.96f, 0.80f), pal.ApplianceWhiteMat);
            CreateBox("1F_Kitchen_FridgeNote", parent, new Vector3(-1.55f, 1.38f, 4.41f), new Vector3(0.18f, 0.20f, 0.01f), pal.LampGlowMat);

            // 中岛台（预留生排骨/狗粮诱饵位） + 餐桌椅
            CreateBox("1F_Kitchen_Island", parent, new Vector3(-4.10f, 0.45f, 3.30f), new Vector3(1.85f, 0.90f, 0.90f), pal.DarkWoodMat);
            CreateBox("1F_Kitchen_IslandTop", parent, new Vector3(-4.10f, 0.92f, 3.30f), new Vector3(1.94f, 0.06f, 0.98f), pal.PaperMat);
            CreateBox("1F_Dining_TableTop", parent, new Vector3(-0.30f, 0.74f, 3.45f), new Vector3(1.40f, 0.08f, 0.92f), pal.DarkWoodMat);
            CreateBox("1F_Dining_ChairA", parent, new Vector3(-0.30f, 0.24f, 2.82f), new Vector3(0.42f, 0.48f, 0.42f), pal.StairWoodMat);
            CreateBox("1F_Dining_ChairB", parent, new Vector3(-0.30f, 0.24f, 4.08f), new Vector3(0.42f, 0.48f, 0.42f), pal.StairWoodMat);

            // 6. 兄嫂主卧 (X ∈ [+2.1, +6.8], Z ∈ [-5.3, +1.9])
            CreateBox("1F_Master_BedFrame", parent, new Vector3(5.65f, 0.22f, -3.65f), new Vector3(1.85f, 0.44f, 2.20f), pal.DarkWoodMat);
            CreateBox("1F_Master_Mattress", parent, new Vector3(5.65f, 0.48f, -3.65f), new Vector3(1.75f, 0.14f, 2.08f), pal.BeddingRedMat);
            CreateBox("1F_Master_PillowL", parent, new Vector3(5.25f, 0.59f, -4.40f), new Vector3(0.62f, 0.10f, 0.38f), pal.PaperMat);
            CreateBox("1F_Master_PillowR", parent, new Vector3(6.05f, 0.59f, -4.40f), new Vector3(0.62f, 0.10f, 0.38f), pal.PaperMat);
            CreateBox("1F_Master_NightstandL", parent, new Vector3(4.32f, 0.32f, -4.85f), new Vector3(0.56f, 0.64f, 0.52f), pal.DarkWoodMat);
            CreateBox("1F_Master_Lamp", parent, new Vector3(4.32f, 0.80f, -4.85f), new Vector3(0.20f, 0.28f, 0.20f), pal.LampGlowMat);

            // 争吵残迹：歪倒椅子与散落文件/书桌
            GameObject tippedChair = CreateBox("1F_Master_TippedChair", parent, new Vector3(4.10f, 0.22f, -1.95f), new Vector3(0.42f, 0.46f, 0.42f), pal.StairWoodMat);
            tippedChair.transform.localRotation = Quaternion.Euler(78f, 26f, 12f);

            CreateBox("1F_Master_Desk", parent, new Vector3(5.65f, 0.40f, 1.38f), new Vector3(1.50f, 0.80f, 0.70f), pal.DarkWoodMat);
            CreateBox("1F_Master_GuaranteeFolder", parent, new Vector3(5.65f, 0.82f, 1.38f), new Vector3(0.32f, 0.04f, 0.24f), pal.PaperMat);
            CreateBox("1F_Master_Wardrobe", parent, new Vector3(6.38f, 1.15f, -0.35f), new Vector3(0.74f, 2.30f, 1.70f), pal.DarkWoodMat);
        }

        private static void BuildSecondFloorStructureAndProps(
            Transform parent,
            Transform doorsRoot,
            HousePalette pal,
            int interactableLayer,
            out ClosetHideSpot closetHideSpot,
            out AudioSource closetBreathSource,
            out AudioSource closetHeartSource)
        {
            // 1. 2F 严密分割的 6 块地板（留出西中客厅挑高与东北楼梯洞口）
            CreateBox("Slab_2F_South", parent, new Vector3(0f, F2FloorY - 0.10f, -3.35f), new Vector3(14.0f, SlabThickness, 4.30f), pal.WoodFloorMat);
            CreateBox("Slab_2F_MidEast", parent, new Vector3(2.60f, F2FloorY - 0.10f, 0.30f), new Vector3(8.80f, SlabThickness, 3.00f), pal.WoodFloorMat);
            CreateBox("Slab_2F_HallStrip", parent, new Vector3(2.60f, F2FloorY - 0.10f, 2.75f), new Vector3(8.80f, SlabThickness, 1.90f), pal.WoodFloorMat);
            CreateBox("Slab_2F_Bathroom", parent, new Vector3(-4.40f, F2FloorY - 0.10f, 3.65f), new Vector3(5.20f, SlabThickness, 3.70f), pal.BathTileMat);
            CreateBox("Slab_2F_NorthWestLanding", parent, new Vector3(-0.50f, F2FloorY - 0.10f, 4.60f), new Vector3(2.60f, SlabThickness, 1.80f), pal.WoodFloorMat);
            CreateBox("Slab_2F_NorthEastLanding", parent, new Vector3(6.20f, F2FloorY - 0.10f, 4.60f), new Vector3(1.60f, SlabThickness, 1.80f), pal.WoodFloorMat);

            // 2. 2F 内部隔墙：
            // (a) 主角客卧 (X ∈ [-6.8, -1.8], Z ∈ [-5.3, -1.2])
            CreateBox("IntWall_2F_GuestNorth", parent, new Vector3(-4.30f, F2FloorY + 1.50f, -1.20f), new Vector3(5.00f, 3.00f, IntWallThickness), pal.BedroomWallMat);
            BuildWallXWithOpenings("IntWall_2F_GuestEast", parent, -1.80f, F2FloorY, 3.00f, -5.30f, -1.20f, IntWallThickness, pal.BedroomWallMat, pal.TrimWhiteMat, pal.FrostedGlassMat, new[]
            {
                WallOpening.Door(-2.20f, 1.00f, 2.20f)
            });
            CreateHingedDoor(
                "Door_2F_GuestBedroom",
                doorsRoot,
                new Vector3(-1.80f, F2FloorY, -2.70f),
                0.98f,
                2.10f,
                0.06f,
                false,
                new Vector3(0f, 86f, 0f),
                "[E] 打开主角客卧门",
                "[E] 关上主角客卧门",
                pal.DarkWoodMat,
                pal.MetalMat,
                interactableLayer);

            // 主角客卧家具 + 可躲衣柜（挂 ClosetHideSpot [-10°, +10°]）
            CreateBox("2F_Guest_BedFrame", parent, new Vector3(-5.65f, F2FloorY + 0.22f, -4.00f), new Vector3(1.50f, 0.44f, 2.10f), pal.DarkWoodMat);
            CreateBox("2F_Guest_Mattress", parent, new Vector3(-5.65f, F2FloorY + 0.48f, -4.00f), new Vector3(1.42f, 0.14f, 2.00f), pal.BeddingBlueMat);
            CreateBox("2F_Guest_Pillow", parent, new Vector3(-5.65f, F2FloorY + 0.59f, -4.75f), new Vector3(0.85f, 0.10f, 0.40f), pal.PaperMat);
            CreateBox("2F_Guest_Nightstand", parent, new Vector3(-6.20f, F2FloorY + 0.35f, -2.42f), new Vector3(0.65f, 0.70f, 0.65f), pal.DarkWoodMat);
            CreateBox("2F_Guest_LampBase", parent, new Vector3(-6.32f, F2FloorY + 0.78f, -2.55f), new Vector3(0.14f, 0.16f, 0.14f), pal.DarkWoodMat);
            CreateBox("2F_Guest_LampShade", parent, new Vector3(-6.32f, F2FloorY + 0.94f, -2.55f), new Vector3(0.22f, 0.18f, 0.22f), pal.LampGlowMat);
            CreateBox("2F_Guest_Desk", parent, new Vector3(-3.30f, F2FloorY + 0.40f, -4.85f), new Vector3(1.30f, 0.80f, 0.70f), pal.DarkWoodMat);
            CreateBox("2F_Guest_Chair", parent, new Vector3(-3.30f, F2FloorY + 0.24f, -4.15f), new Vector3(0.46f, 0.48f, 0.46f), pal.DarkFabricMat);

            BuildGuestHideableWardrobe(
                parent,
                interactableLayer,
                pal.DarkWoodMat,
                out closetHideSpot,
                out closetBreathSource,
                out closetHeartSource);

            // (b) 家庭浴室 (X ∈ [-6.8, -1.8], Z ∈ [+1.8, +5.3])
            CreateBox("IntWall_2F_BathSouth", parent, new Vector3(-4.30f, F2FloorY + 1.50f, 1.80f), new Vector3(5.00f, 3.00f, IntWallThickness), pal.BathTileMat);
            BuildWallXWithOpenings("IntWall_2F_BathEast", parent, -1.80f, F2FloorY, 3.00f, 1.80f, 5.30f, IntWallThickness, pal.BathTileMat, pal.TrimWhiteMat, pal.FrostedGlassMat, new[]
            {
                WallOpening.Door(2.75f, 0.96f, 2.20f)
            });
            CreateHingedDoor(
                "Door_2F_Bathroom",
                doorsRoot,
                new Vector3(-1.80f, F2FloorY, 2.27f),
                0.94f,
                2.16f,
                0.06f,
                false,
                new Vector3(0f, 86f, 0f),
                "[E] 打开家庭浴室门",
                "[E] 关上浴室门",
                pal.TrimWhiteMat,
                pal.MetalMat,
                interactableLayer);

            CreateBox("2F_Bath_TubOuter", parent, new Vector3(-5.60f, F2FloorY + 0.30f, 4.72f), new Vector3(1.90f, 0.60f, 0.92f), pal.ApplianceWhiteMat);
            CreateBox("2F_Bath_Vanity", parent, new Vector3(-3.30f, F2FloorY + 0.42f, 4.88f), new Vector3(1.20f, 0.84f, 0.62f), pal.TrimWhiteMat);
            CreateBox("2F_Bath_Mirror", parent, new Vector3(-3.30f, F2FloorY + 1.48f, 5.24f), new Vector3(0.95f, 0.78f, 0.04f), pal.MirrorMat);
            CreateBox("2F_Bath_Toilet", parent, new Vector3(-6.32f, F2FloorY + 0.38f, 2.55f), new Vector3(0.56f, 0.76f, 0.64f), pal.ApplianceWhiteMat);

            // (c) 小侄子儿童房 (X ∈ [+1.4, +6.8], Z ∈ [-5.3, +1.8])
            // 西墙留门进走廊，北墙留内窗对 P.T. 走廊（方便走廊与儿童房互相窥视与假贴脸）
            BuildWallXWithOpenings("IntWall_2F_KidsWest", parent, 1.40f, F2FloorY, 3.00f, -5.30f, 1.80f, IntWallThickness, pal.KidsWallMat, pal.TrimWhiteMat, pal.FrostedGlassMat, new[]
            {
                WallOpening.Door(0.40f, 1.00f, 2.20f)
            });
            BuildWallZWithOpenings("IntWall_2F_KidsNorth", parent, 1.80f, F2FloorY, 3.00f, 1.40f, 6.80f, IntWallThickness, pal.KidsWallMat, pal.TrimWhiteMat, pal.WindowGlassMat, new[]
            {
                WallOpening.Window(3.80f, 1.25f, 1.00f, 2.10f)
            });
            CreateHingedDoor(
                "Door_2F_KidsRoom",
                doorsRoot,
                new Vector3(1.40f, F2FloorY, -0.10f),
                0.98f,
                2.16f,
                0.06f,
                false,
                new Vector3(0f, -86f, 0f),
                "[E] 打开儿童房门",
                "[E] 关上儿童房门",
                pal.TrimWhiteMat,
                pal.MetalMat,
                interactableLayer);

            CreateBox("2F_Kids_BedFrame", parent, new Vector3(5.65f, F2FloorY + 0.20f, -3.95f), new Vector3(1.15f, 0.40f, 1.95f), pal.DarkWoodMat);
            CreateBox("2F_Kids_Blanket", parent, new Vector3(5.65f, F2FloorY + 0.44f, -3.95f), new Vector3(1.08f, 0.12f, 1.85f), pal.KidsGreenMat);
            CreateBox("2F_Kids_Desk", parent, new Vector3(2.85f, F2FloorY + 0.36f, -4.85f), new Vector3(1.20f, 0.72f, 0.64f), pal.TrimWhiteMat);
            CreateBox("2F_Kids_CrayonDrawing", parent, new Vector3(2.85f, F2FloorY + 0.73f, -4.85f), new Vector3(0.40f, 0.02f, 0.30f), pal.PaperMat);
            CreateBox("2F_Kids_ToyChest", parent, new Vector3(6.25f, F2FloorY + 0.28f, -0.45f), new Vector3(0.62f, 0.56f, 1.10f), pal.KidsGreenMat);
            CreateBox("2F_Kids_PlushMonsterA", parent, new Vector3(5.50f, F2FloorY + 0.68f, -4.60f), new Vector3(0.28f, 0.36f, 0.24f), pal.BeddingRedMat);
            CreateBox("2F_Kids_PlushMonsterB", parent, new Vector3(6.15f, F2FloorY + 0.72f, -0.40f), new Vector3(0.32f, 0.32f, 0.32f), pal.KidsGreenMat);

            // (d) 二楼挑高客厅俯瞰护栏 (X = -1.80, Z ∈ [-1.2, +1.8]) + 主楼梯井 2F 安全护栏
            BuildRailingSegment("2F_Atrium_Balustrade", parent, new Vector3(-1.80f, F2FloorY, -1.20f), new Vector3(-1.80f, F2FloorY, 1.80f), 0.96f, pal.StairWoodMat, 11);
            BuildRailingSegment("2F_Stairwell_RailSouth", parent, new Vector3(0.80f, F2FloorY, 3.70f), new Vector3(5.40f, F2FloorY, 3.70f), 0.96f, pal.StairWoodMat, 16);
            BuildRailingSegment("2F_Stairwell_RailWest", parent, new Vector3(0.80f, F2FloorY, 3.70f), new Vector3(0.80f, F2FloorY, 5.30f), 0.96f, pal.StairWoodMat, 6);

            // 二楼走廊挂画与壁灯摆设
            CreateBox("2F_Hall_WallFrame1", parent, new Vector3(2.40f, F2FloorY + 1.55f, 1.88f), new Vector3(0.60f, 0.75f, 0.04f), pal.DarkWoodMat);
            CreateBox("2F_Hall_WallFrame2", parent, new Vector3(5.20f, F2FloorY + 1.55f, 1.88f), new Vector3(0.60f, 0.75f, 0.04f), pal.DarkWoodMat);
        }

        private static void BuildGuestHideableWardrobe(
            Transform parent,
            int interactableLayer,
            Material woodMat,
            out ClosetHideSpot closetHideSpot,
            out AudioSource closetBreathSource,
            out AudioSource closetHeartSource)
        {
            GameObject wardrobe = CreateChildRoot("2F_Guest_HideableWardrobe", parent);
            wardrobe.transform.position = new Vector3(-4.40f, F2FloorY, -1.82f);

            // 靠北墙面南摆放：背板在局部 Z = +0.40，双门在局部 Z = -0.40，留出窄缝 [-10°, +10°]
            CreateBox("Wardrobe_Back", wardrobe.transform, new Vector3(0f, 1.15f, 0.42f), new Vector3(1.56f, 2.30f, 0.12f), woodMat);
            CreateBox("Wardrobe_SideW", wardrobe.transform, new Vector3(-0.72f, 1.15f, 0f), new Vector3(0.12f, 2.30f, 0.88f), woodMat);
            CreateBox("Wardrobe_SideE", wardrobe.transform, new Vector3(0.72f, 1.15f, 0f), new Vector3(0.12f, 2.30f, 0.88f), woodMat);
            CreateBox("Wardrobe_Roof", wardrobe.transform, new Vector3(0f, 2.34f, 0f), new Vector3(1.56f, 0.12f, 0.88f), woodMat);
            CreateBox("Wardrobe_DoorL", wardrobe.transform, new Vector3(-0.37f, 1.15f, -0.40f), new Vector3(0.62f, 2.30f, 0.08f), woodMat);
            CreateBox("Wardrobe_DoorR", wardrobe.transform, new Vector3(0.37f, 1.15f, -0.40f), new Vector3(0.62f, 2.30f, 0.08f), woodMat);

            Transform peekAnchor = CreateAnchor("Wardrobe_PeekAnchor", wardrobe.transform, new Vector3(-4.40f, F2FloorY, -1.82f), Quaternion.Euler(0f, 180f, 0f));
            Transform exitAnchor = CreateAnchor("Wardrobe_ExitAnchor", wardrobe.transform, new Vector3(-4.40f, F2FloorY, -2.85f), Quaternion.Euler(0f, 180f, 0f));

            GameObject interactZone = new GameObject("Interactable_ClosetHideSpot");
            interactZone.transform.SetParent(wardrobe.transform, false);
            interactZone.transform.localPosition = new Vector3(0f, 1.15f, -0.42f);
            interactZone.layer = interactableLayer;

            BoxCollider col = interactZone.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(1.40f, 2.20f, 0.34f);

            closetBreathSource = interactZone.AddComponent<AudioSource>();
            closetBreathSource.playOnAwake = false;
            closetBreathSource.loop = true;

            closetHeartSource = interactZone.AddComponent<AudioSource>();
            closetHeartSource.playOnAwake = false;
            closetHeartSource.loop = true;

            closetHideSpot = interactZone.AddComponent<ClosetHideSpot>();
            SerializedObject so = new SerializedObject(closetHideSpot);
            so.FindProperty("_enterPromptText").stringValue = "[E] 躲入衣柜";
            so.FindProperty("_insidePeekAnchor").objectReferenceValue = peekAnchor;
            so.FindProperty("_exitAnchor").objectReferenceValue = exitAnchor;
            so.FindProperty("_minRelativeYaw").floatValue = -10f;
            so.FindProperty("_maxRelativeYaw").floatValue = 10f;
            so.FindProperty("_maxHoldBreathDuration").floatValue = 5f;
            so.FindProperty("_breathingAudio").objectReferenceValue = closetBreathSource;
            so.FindProperty("_heartbeatAudio").objectReferenceValue = closetHeartSource;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildStaircases(Transform parent, HousePalette pal)
        {
            // 1. 1F -> 2F 主木楼梯: Z = 4.55 (宽 1.50m), X = +1.00 (Y = 0.00) 升至 X = +5.40 (Y = 3.20)
            BuildStraightStaircase(
                "Stair_1F_To_2F",
                parent,
                new Vector3(1.00f, F1FloorY, 4.55f),
                new Vector3(5.40f, F2FloorY, 4.55f),
                1.50f,
                16,
                pal.StairWoodMat,
                pal.DarkWoodMat,
                addNorthRail: false,
                addSouthRail: true);

            // 2. 1F -> B1 地下室木楼梯: Z = 2.80 (宽 1.36m), X = +2.10 (Y = 0.00) 降至 X = +5.90 (Y = -2.80)
            BuildStraightStaircase(
                "Stair_1F_To_B1",
                parent,
                new Vector3(2.10f, F1FloorY, 2.80f),
                new Vector3(5.90f, B1FloorY, 2.80f),
                1.36f,
                14,
                pal.ConcreteMat,
                pal.DarkWoodMat,
                addNorthRail: true,
                addSouthRail: true);
        }

        private static void BuildStraightStaircase(
            string name,
            Transform parent,
            Vector3 startBottom,
            Vector3 endTop,
            float width,
            int stepCount,
            Material treadMat,
            Material railMat,
            bool addNorthRail,
            bool addSouthRail)
        {
            GameObject stairRoot = CreateChildRoot(name, parent);

            Vector3 delta = endTop - startBottom;
            float runLen = new Vector2(delta.x, delta.z).magnitude;
            float riseHeight = delta.y;
            float absRise = Mathf.Abs(riseHeight);
            float stepRun = runLen / stepCount;
            float stepRise = riseHeight / stepCount;

            Vector3 forwardXZ = new Vector3(delta.x, 0f, delta.z).normalized;
            Quaternion facing = Quaternion.LookRotation(forwardXZ, Vector3.up);

            // 视觉踏步（移除单格 BoxCollider，改用整段光滑斜坡碰撞体）
            for (int i = 0; i < stepCount; i++)
            {
                float dist = (i + 0.5f) * stepRun;
                float topY = startBottom.y + (i + (riseHeight >= 0f ? 1f : 0f)) * stepRise;
                float blockH = Mathf.Abs(stepRise) + 0.06f;
                Vector3 pos = new Vector3(startBottom.x, topY - blockH * 0.5f, startBottom.z) + forwardXZ * dist;

                GameObject tread = CreateBox($"Step_{i:00}", stairRoot.transform, pos, new Vector3(width, blockH, stepRun + 0.02f), treadMat);
                tread.transform.rotation = facing;
                UnityEngine.Object.DestroyImmediate(tread.GetComponent<Collider>());
            }

            // 平滑斜坡 Collider，CharacterController 可零卡顿上下
            float slopeLength = Mathf.Sqrt(runLen * runLen + absRise * absRise);
            float pitchDeg = -Mathf.Atan2(riseHeight, runLen) * Mathf.Rad2Deg;
            GameObject colliderRamp = new GameObject("Stair_SmoothRampCollider");
            colliderRamp.transform.SetParent(stairRoot.transform, false);
            colliderRamp.transform.position = (startBottom + endTop) * 0.5f - new Vector3(0f, 0.08f, 0f);
            colliderRamp.transform.rotation = facing * Quaternion.Euler(pitchDeg, 0f, 0f);
            BoxCollider rampCol = colliderRamp.AddComponent<BoxCollider>();
            rampCol.size = new Vector3(width, 0.16f, slopeLength + 0.25f);

            // 斜坡两侧木扶手
            float halfW = width * 0.5f - 0.05f;
            Vector3 rightVec = facing * Vector3.right;
            if (addSouthRail)
            {
                Vector3 offset = -rightVec * halfW;
                BuildRailingSegment(name + "_RailS", stairRoot.transform, startBottom + offset, endTop + offset, 0.90f, railMat, 8);
            }
            if (addNorthRail)
            {
                Vector3 offset = rightVec * halfW;
                BuildRailingSegment(name + "_RailN", stairRoot.transform, startBottom + offset, endTop + offset, 0.90f, railMat, 8);
            }
        }

        private static void BuildInteriorLighting(Transform parent)
        {
            // B1 地下室冷灰与炉火点光
            CreatePointLight("Light_B1_WashArea", parent, new Vector3(0f, B1FloorY + 2.25f, -2.5f), new Color(0.68f, 0.78f, 0.88f), 8.5f, 1.6f);
            CreatePointLight("Light_B1_BoilerFire", parent, new Vector3(4.3f, B1FloorY + 1.0f, 4.1f), new Color(1.0f, 0.48f, 0.22f), 6.5f, 1.4f);

            // 1F 玄关、挑高客厅壁炉暖光、厨房冷青、主卧微光
            CreatePointLight("Light_1F_Entry", parent, new Vector3(0f, F1FloorY + 2.65f, -3.8f), new Color(0.75f, 0.84f, 0.96f), 8.5f, 1.5f);
            CreatePointLight("Light_1F_FireplaceWarm", parent, new Vector3(-5.2f, F1FloorY + 0.95f, 0.2f), new Color(1.0f, 0.62f, 0.34f), 9.0f, 2.2f);
            CreatePointLight("Light_1F_Kitchen", parent, new Vector3(-3.8f, F1FloorY + 2.65f, 3.6f), new Color(0.64f, 0.82f, 0.96f), 8.5f, 1.6f);
            CreatePointLight("Light_1F_MasterBedroom", parent, new Vector3(4.6f, F1FloorY + 2.40f, -2.0f), new Color(0.88f, 0.72f, 0.50f), 8.0f, 1.3f);

            // 2F 客卧台灯、狭长木走廊冷青壁灯、儿童房夜灯、浴室白青光
            CreatePointLight("Light_2F_GuestLamp", parent, new Vector3(-6.0f, F2FloorY + 1.15f, -2.4f), new Color(1.0f, 0.74f, 0.42f), 6.5f, 2.4f);
            CreatePointLight("Light_2F_Hallway", parent, new Vector3(2.2f, F2FloorY + 2.65f, 2.75f), new Color(0.58f, 0.78f, 0.96f), 11.0f, 1.8f);
            CreatePointLight("Light_2F_KidsRoom", parent, new Vector3(4.2f, F2FloorY + 2.45f, -1.8f), new Color(0.70f, 0.90f, 0.76f), 8.0f, 1.4f);
            CreatePointLight("Light_2F_Bathroom", parent, new Vector3(-4.2f, F2FloorY + 2.55f, 3.5f), new Color(0.74f, 0.90f, 0.96f), 7.5f, 1.6f);
        }

        private static void CreateHouseAnchors(Transform parent)
        {
            CreateAnchor("Anchor_2F_ClosetPeek", parent, new Vector3(-4.40f, F2FloorY, -1.82f), Quaternion.Euler(0f, 180f, 0f));
            CreateAnchor("Anchor_2F_PTLoopStart", parent, new Vector3(5.60f, F2FloorY, 2.75f), Quaternion.Euler(0f, -90f, 0f));
            CreateAnchor("Anchor_2F_KidsInnerWindowJumpscare", parent, new Vector3(3.80f, F2FloorY, 1.25f), Quaternion.identity);
            CreateAnchor("Anchor_1F_BrotherWeepingShadow", parent, new Vector3(-3.00f, F1FloorY, 0.40f), Quaternion.Euler(0f, 160f, 0f));
            CreateAnchor("Anchor_1F_KitchenBaitIsland", parent, new Vector3(-4.10f, F1FloorY + 0.95f, 3.30f), Quaternion.identity);
            CreateAnchor("Anchor_1F_MasterGuaranteeDoc", parent, new Vector3(5.65f, F1FloorY + 0.85f, 1.38f), Quaternion.identity);
            CreateAnchor("Anchor_B1_FuseBox", parent, new Vector3(6.35f, B1FloorY, -1.50f), Quaternion.Euler(0f, 90f, 0f));
            CreateAnchor("Anchor_Exterior_PorchExit", parent, new Vector3(0f, F1FloorY, -6.40f), Quaternion.Euler(0f, 180f, 0f));
        }

        private static List<HorrorGame.Player.SecurityCameraFeed> BuildHouseCctvFeeds(RenderTexture monitorRt)
        {
            GameObject cctvRoot = new GameObject("CCTV_System");
            List<HorrorGame.Player.SecurityCameraFeed> feeds = new List<HorrorGame.Player.SecurityCameraFeed>();

            AddCctvFeed(cctvRoot.transform, "CAM_01_2FHallway", new Vector3(6.30f, F2FloorY + 2.65f, 2.75f), new Vector3(0.50f, F2FloorY + 0.90f, 2.75f), "CAM_01", "二楼木走廊", monitorRt, feeds);
            AddCctvFeed(cctvRoot.transform, "CAM_02_1FLiving", new Vector3(-6.40f, F1FloorY + 4.80f, -4.90f), new Vector3(-3.40f, F1FloorY + 0.80f, 0.20f), "CAM_02", "一楼挑高客厅", monitorRt, feeds);
            AddCctvFeed(cctvRoot.transform, "CAM_03_1FKitchen", new Vector3(-0.20f, F1FloorY + 2.65f, 5.10f), new Vector3(-4.60f, F1FloorY + 0.90f, 3.40f), "CAM_03", "开放式厨房", monitorRt, feeds);
            AddCctvFeed(cctvRoot.transform, "CAM_04_B1Boiler", new Vector3(-1.40f, B1FloorY + 2.35f, 4.90f), new Vector3(4.50f, B1FloorY + 1.00f, 3.50f), "CAM_04", "地下室锅炉房", monitorRt, feeds);

            return feeds;
        }

        private static void AddCctvFeed(
            Transform parent,
            string objName,
            Vector3 pos,
            Vector3 lookTarget,
            string cameraId,
            string displayName,
            RenderTexture monitorRt,
            List<HorrorGame.Player.SecurityCameraFeed> feeds)
        {
            HorrorGame.Rendering.SecurityCameraFeed feed = CreateSecurityCameraFeed(objName, parent, pos, lookTarget, cameraId, displayName, monitorRt, 0.1f);
            feeds.Add(new HorrorGame.Player.SecurityCameraFeed
            {
                cameraId = cameraId,
                displayName = displayName,
                feedCamera = feed.FeedCamera,
                feedComponent = feed,
                isUnlocked = true,
                hasSignal = true
            });
        }

        private static HorrorGame.Rendering.SecurityCameraFeed CreateSecurityCameraFeed(
            string objectName,
            Transform parent,
            Vector3 pos,
            Vector3 lookTarget,
            string cameraId,
            string displayName,
            RenderTexture monitorRt,
            float nearClipPlane)
        {
            GameObject camObj = new GameObject(objectName);
            camObj.transform.SetParent(parent, false);
            camObj.transform.position = pos;
            camObj.transform.LookAt(lookTarget);

            Camera cam = camObj.AddComponent<Camera>();
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.fieldOfView = 66f;
            cam.nearClipPlane = nearClipPlane;

            UniversalAdditionalCameraData cctvUrpData = camObj.AddComponent<UniversalAdditionalCameraData>();
            cctvUrpData.renderPostProcessing = false;

            GameObject irLightObj = new GameObject("IR_NightVisionLight");
            irLightObj.transform.SetParent(camObj.transform, false);
            Light irLight = irLightObj.AddComponent<Light>();
            irLight.type = LightType.Spot;
            irLight.color = new Color(0.75f, 0.96f, 0.84f);
            irLight.range = 16f;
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

        private struct WallOpening
        {
            public bool IsDoor;
            public float CenterCoord;
            public float Width;
            public float BottomOffset;
            public float TopOffset;

            public static WallOpening Door(float center, float width, float height)
            {
                return new WallOpening { IsDoor = true, CenterCoord = center, Width = width, BottomOffset = 0f, TopOffset = height };
            }

            public static WallOpening Window(float center, float width, float bottomOffset, float topOffset)
            {
                return new WallOpening { IsDoor = false, CenterCoord = center, Width = width, BottomOffset = bottomOffset, TopOffset = topOffset };
            }
        }

        private static void BuildWallZWithOpenings(
            string prefix,
            Transform parent,
            float wallZ,
            float baseY,
            float wallHeight,
            float startX,
            float endX,
            float thickness,
            Material wallMat,
            Material trimMat,
            Material glassMat,
            WallOpening[] openings)
        {
            List<WallOpening> sorted = new List<WallOpening>(openings);
            sorted.Sort((a, b) => a.CenterCoord.CompareTo(b.CenterCoord));

            float cursorX = startX;
            for (int i = 0; i < sorted.Count; i++)
            {
                WallOpening op = sorted[i];
                float minX = Mathf.Max(cursorX, op.CenterCoord - op.Width * 0.5f);
                float maxX = Mathf.Min(endX, op.CenterCoord + op.Width * 0.5f);

                if (minX - cursorX > 0.02f)
                {
                    float segW = minX - cursorX;
                    CreateBox($"{prefix}_Seg_{i}", parent, new Vector3((cursorX + minX) * 0.5f, baseY + wallHeight * 0.5f, wallZ), new Vector3(segW, wallHeight, thickness), wallMat);
                }

                float opW = maxX - minX;
                if (opW > 0.05f)
                {
                    if (op.BottomOffset > 0.02f)
                    {
                        CreateBox($"{prefix}_SillWall_{i}", parent, new Vector3((minX + maxX) * 0.5f, baseY + op.BottomOffset * 0.5f, wallZ), new Vector3(opW, op.BottomOffset, thickness), wallMat);
                    }
                    if (wallHeight - op.TopOffset > 0.02f)
                    {
                        float topH = wallHeight - op.TopOffset;
                        CreateBox($"{prefix}_HeaderWall_{i}", parent, new Vector3((minX + maxX) * 0.5f, baseY + op.TopOffset + topH * 0.5f, wallZ), new Vector3(opW, topH, thickness), wallMat);
                    }

                    if (!op.IsDoor)
                    {
                        CreateWindowUnitZ($"{prefix}_Window_{i}", parent, (minX + maxX) * 0.5f, baseY + op.BottomOffset, opW, op.TopOffset - op.BottomOffset, thickness, wallZ, trimMat, glassMat);
                    }
                }

                cursorX = maxX;
            }

            if (endX - cursorX > 0.02f)
            {
                float tailW = endX - cursorX;
                CreateBox($"{prefix}_Tail", parent, new Vector3((cursorX + endX) * 0.5f, baseY + wallHeight * 0.5f, wallZ), new Vector3(tailW, wallHeight, thickness), wallMat);
            }
        }

        private static void BuildWallXWithOpenings(
            string prefix,
            Transform parent,
            float wallX,
            float baseY,
            float wallHeight,
            float startZ,
            float endZ,
            float thickness,
            Material wallMat,
            Material trimMat,
            Material glassMat,
            WallOpening[] openings)
        {
            List<WallOpening> sorted = new List<WallOpening>(openings);
            sorted.Sort((a, b) => a.CenterCoord.CompareTo(b.CenterCoord));

            float cursorZ = startZ;
            for (int i = 0; i < sorted.Count; i++)
            {
                WallOpening op = sorted[i];
                float minZ = Mathf.Max(cursorZ, op.CenterCoord - op.Width * 0.5f);
                float maxZ = Mathf.Min(endZ, op.CenterCoord + op.Width * 0.5f);

                if (minZ - cursorZ > 0.02f)
                {
                    float segLen = minZ - cursorZ;
                    CreateBox($"{prefix}_Seg_{i}", parent, new Vector3(wallX, baseY + wallHeight * 0.5f, (cursorZ + minZ) * 0.5f), new Vector3(thickness, wallHeight, segLen), wallMat);
                }

                float opLen = maxZ - minZ;
                if (opLen > 0.05f)
                {
                    if (op.BottomOffset > 0.02f)
                    {
                        CreateBox($"{prefix}_SillWall_{i}", parent, new Vector3(wallX, baseY + op.BottomOffset * 0.5f, (minZ + maxZ) * 0.5f), new Vector3(thickness, op.BottomOffset, opLen), wallMat);
                    }
                    if (wallHeight - op.TopOffset > 0.02f)
                    {
                        float topH = wallHeight - op.TopOffset;
                        CreateBox($"{prefix}_HeaderWall_{i}", parent, new Vector3(wallX, baseY + op.TopOffset + topH * 0.5f, (minZ + maxZ) * 0.5f), new Vector3(thickness, topH, opLen), wallMat);
                    }

                    if (!op.IsDoor)
                    {
                        CreateWindowUnitX($"{prefix}_Window_{i}", parent, wallX, baseY + op.BottomOffset, opLen, op.TopOffset - op.BottomOffset, thickness, (minZ + maxZ) * 0.5f, trimMat, glassMat);
                    }
                }

                cursorZ = maxZ;
            }

            if (endZ - cursorZ > 0.02f)
            {
                float tailLen = endZ - cursorZ;
                CreateBox($"{prefix}_Tail", parent, new Vector3(wallX, baseY + wallHeight * 0.5f, (cursorZ + endZ) * 0.5f), new Vector3(thickness, wallHeight, tailLen), wallMat);
            }
        }

        private static void CreateWindowUnitZ(string name, Transform parent, float cx, float bottomY, float w, float h, float wallThickness, float wz, Material trimMat, Material glassMat)
        {
            GameObject win = CreateChildRoot(name, parent);
            float cy = bottomY + h * 0.5f;
            float ft = 0.06f;

            CreateBox("Frame_Bottom", win.transform, new Vector3(cx, bottomY + ft * 0.5f, wz), new Vector3(w, ft, wallThickness + 0.04f), trimMat);
            CreateBox("Frame_Top", win.transform, new Vector3(cx, bottomY + h - ft * 0.5f, wz), new Vector3(w, ft, wallThickness + 0.04f), trimMat);
            CreateBox("Frame_Left", win.transform, new Vector3(cx - w * 0.5f + ft * 0.5f, cy, wz), new Vector3(ft, h - ft * 2f, wallThickness + 0.02f), trimMat);
            CreateBox("Frame_Right", win.transform, new Vector3(cx + w * 0.5f - ft * 0.5f, cy, wz), new Vector3(ft, h - ft * 2f, wallThickness + 0.02f), trimMat);
            CreateBox("Mullion_H", win.transform, new Vector3(cx, cy, wz), new Vector3(w - ft * 2f, 0.03f, 0.04f), trimMat);
            CreateBox("Mullion_V", win.transform, new Vector3(cx, cy, wz), new Vector3(0.03f, h - ft * 2f, 0.04f), trimMat);

            GameObject glass = CreateBox("Glass", win.transform, new Vector3(cx, cy, wz), new Vector3(w - ft * 2f, h - ft * 2f, 0.02f), glassMat);
            Renderer r = glass.GetComponent<Renderer>();
            if (r != null) r.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void CreateWindowUnitX(string name, Transform parent, float wx, float bottomY, float lenZ, float h, float wallThickness, float cz, Material trimMat, Material glassMat)
        {
            GameObject win = CreateChildRoot(name, parent);
            float cy = bottomY + h * 0.5f;
            float ft = 0.06f;

            CreateBox("Frame_Bottom", win.transform, new Vector3(wx, bottomY + ft * 0.5f, cz), new Vector3(wallThickness + 0.04f, ft, lenZ), trimMat);
            CreateBox("Frame_Top", win.transform, new Vector3(wx, bottomY + h - ft * 0.5f, cz), new Vector3(wallThickness + 0.04f, ft, lenZ), trimMat);
            CreateBox("Frame_South", win.transform, new Vector3(wx, cy, cz - lenZ * 0.5f + ft * 0.5f), new Vector3(wallThickness + 0.02f, h - ft * 2f, ft), trimMat);
            CreateBox("Frame_North", win.transform, new Vector3(wx, cy, cz + lenZ * 0.5f - ft * 0.5f), new Vector3(wallThickness + 0.02f, h - ft * 2f, ft), trimMat);
            CreateBox("Mullion_H", win.transform, new Vector3(wx, cy, cz), new Vector3(0.04f, 0.03f, lenZ - ft * 2f), trimMat);
            CreateBox("Mullion_V", win.transform, new Vector3(wx, cy, cz), new Vector3(0.04f, h - ft * 2f, 0.03f), trimMat);

            GameObject glass = CreateBox("Glass", win.transform, new Vector3(wx, cy, cz), new Vector3(0.02f, h - ft * 2f, lenZ - ft * 2f), glassMat);
            Renderer r = glass.GetComponent<Renderer>();
            if (r != null) r.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void CreateHingedDoor(
            string name,
            Transform parent,
            Vector3 hingeWorldPos,
            float width,
            float height,
            float thickness,
            bool spanAlongX,
            Vector3 openEuler,
            string openPrompt,
            string closePrompt,
            Material leafMat,
            Material handleMat,
            int interactableLayer,
            bool alwaysPushAway = true)
        {
            GameObject pivot = new GameObject(name + "_Pivot");
            pivot.transform.SetParent(parent, false);
            pivot.transform.position = hingeWorldPos;

            Vector3 leafLocalCenter = spanAlongX
                ? new Vector3(width * 0.5f, height * 0.5f, 0f)
                : new Vector3(0f, height * 0.5f, width * 0.5f);
            Vector3 leafSize = spanAlongX
                ? new Vector3(width, height, thickness)
                : new Vector3(thickness, height, width);

            GameObject leaf = CreateBox("DoorLeaf", pivot.transform, leafLocalCenter, leafSize, leafMat);
            leaf.layer = interactableLayer;

            Vector3 knobLocalPos = spanAlongX
                ? new Vector3(width - 0.12f, 1.00f, 0f)
                : new Vector3(0f, 1.00f, width - 0.12f);
            Vector3 knobSize = spanAlongX
                ? new Vector3(0.08f, 0.06f, thickness + 0.07f)
                : new Vector3(thickness + 0.07f, 0.06f, 0.08f);
            GameObject handle = CreateBox("Handle", pivot.transform, knobLocalPos, knobSize, handleMat);
            UnityEngine.Object.DestroyImmediate(handle.GetComponent<Collider>());

            SimpleHingedDoor doorComp = leaf.AddComponent<SimpleHingedDoor>();
            SerializedObject so = new SerializedObject(doorComp);
            so.FindProperty("_doorPivot").objectReferenceValue = pivot.transform;
            so.FindProperty("_closedLocalEuler").vector3Value = Vector3.zero;
            so.FindProperty("_openLocalEuler").vector3Value = openEuler;
            so.FindProperty("_swingDuration").floatValue = 0.45f;
            so.FindProperty("_alwaysPushAwayFromPlayer").boolValue = alwaysPushAway;
            so.FindProperty("_openPromptText").stringValue = openPrompt;
            so.FindProperty("_closePromptText").stringValue = closePrompt;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildRailingSegment(string name, Transform parent, Vector3 startBottom, Vector3 endBottom, float height, Material mat, int balusterCount)
        {
            GameObject railRoot = CreateChildRoot(name, parent);
            Vector3 delta = endBottom - startBottom;
            float len = delta.magnitude;
            if (len < 0.05f) return;

            Quaternion dirRot = Quaternion.LookRotation(new Vector3(delta.x, 0f, delta.z).normalized, Vector3.up);
            float pitch = -Mathf.Atan2(delta.y, new Vector2(delta.x, delta.z).magnitude) * Mathf.Rad2Deg;

            GameObject topBar = CreateBox("TopRail", railRoot.transform, (startBottom + endBottom) * 0.5f + Vector3.up * height, new Vector3(0.08f, 0.07f, len), mat);
            topBar.transform.rotation = dirRot * Quaternion.Euler(pitch, 0f, 0f);

            GameObject bottomBar = CreateBox("BottomRail", railRoot.transform, (startBottom + endBottom) * 0.5f + Vector3.up * 0.10f, new Vector3(0.06f, 0.06f, len), mat);
            bottomBar.transform.rotation = dirRot * Quaternion.Euler(pitch, 0f, 0f);

            int count = Mathf.Max(2, balusterCount);
            for (int i = 0; i <= count; i++)
            {
                float t = (float)i / count;
                Vector3 basePos = Vector3.Lerp(startBottom, endBottom, t);
                GameObject post = CreateBox($"Post_{i:00}", railRoot.transform, basePos + Vector3.up * (height * 0.5f), new Vector3(0.05f, height, 0.05f), mat);
                UnityEngine.Object.DestroyImmediate(post.GetComponent<Collider>());
            }
        }

        private static void CreateStorageRack(string name, Transform parent, Vector3 basePos, Material woodMat, Material boxMat)
        {
            GameObject rack = CreateChildRoot(name, parent);
            rack.transform.position = basePos;

            float[] postOffsets = { -0.75f, 0.75f };
            float[] zOffsets = { -0.25f, 0.25f };
            for (int ix = 0; ix < 2; ix++)
            {
                for (int iz = 0; iz < 2; iz++)
                {
                    CreateBox($"Post_{ix}_{iz}", rack.transform, new Vector3(postOffsets[ix], 0.90f, zOffsets[iz]), new Vector3(0.06f, 1.80f, 0.06f), woodMat);
                }
            }

            CreateBox("Shelf_0", rack.transform, new Vector3(0f, 0.20f, 0f), new Vector3(1.56f, 0.05f, 0.56f), woodMat);
            CreateBox("Shelf_1", rack.transform, new Vector3(0f, 0.95f, 0f), new Vector3(1.56f, 0.05f, 0.56f), woodMat);
            CreateBox("Shelf_2", rack.transform, new Vector3(0f, 1.70f, 0f), new Vector3(1.56f, 0.05f, 0.56f), woodMat);
            CreateBox("Crate_A", rack.transform, new Vector3(-0.32f, 1.15f, 0f), new Vector3(0.42f, 0.34f, 0.40f), boxMat);
        }

        private static void CreateGableWallMeshObject(
            string name,
            Transform parent,
            Vector3 bottomCenter,
            float spanZ,
            float heightY,
            float thicknessX,
            Material mat,
            string meshAssetPath)
        {
            float hx = thicknessX * 0.5f;
            float hz = spanZ * 0.5f;

            Vector3[] verts =
            {
                new Vector3(-hx, 0f, -hz),
                new Vector3(-hx, 0f,  hz),
                new Vector3(-hx, heightY, 0f),
                new Vector3( hx, 0f, -hz),
                new Vector3( hx, 0f,  hz),
                new Vector3( hx, heightY, 0f)
            };

            int[] tris =
            {
                0, 2, 1,
                3, 4, 5,
                0, 3, 5, 0, 5, 2,
                1, 2, 5, 1, 5, 4,
                0, 1, 4, 0, 4, 3
            };

            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshAssetPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = name + "_Mesh" };
                AssetDatabase.CreateAsset(mesh, meshAssetPath);
            }

            mesh.Clear();
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = bottomCenter;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        private static void BuildGameDirector(Transform spawnAnchor)
        {
            GameObject directorObj = new GameObject("GameDirector");
            GameDirector director = directorObj.AddComponent<GameDirector>();
            directorObj.AddComponent<SimpleInventory>();

            SerializedObject so = new SerializedObject(director);
            so.FindProperty("_initialStage").enumValueIndex = GetEnumPropertyIndex(
                so.FindProperty("_initialStage"),
                StoryStage.Stage01_WakeUp.ToString());
            so.FindProperty("_persistAcrossScenes").boolValue = false;
            so.FindProperty("_bedroomRespawnAnchor").objectReferenceValue = spawnAnchor;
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

            GameObject subRoot = new GameObject("SubtitlesUI");
            subRoot.transform.SetParent(canvasObj.transform, false);
            SetAnchoredRect(subRoot.AddComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 68f), new Vector2(1240f, 110f));
            CanvasGroup subGroup = subRoot.AddComponent<CanvasGroup>();
            GameObject subBg = CreateUiPanel("Background", subRoot.transform, new Color(0.02f, 0.03f, 0.05f, 0.86f));
            StretchFull(subBg.GetComponent<RectTransform>());
            TMP_Text subText = CreateTmpText("SubtitleText", subBg.transform, chineseFont, 30, TextAlignmentOptions.Center, Color.white);
            StretchFull(subText.rectTransform);

            SubtitlesUI subtitlesUI = subRoot.AddComponent<SubtitlesUI>();
            SerializedObject subSo = new SerializedObject(subtitlesUI);
            subSo.FindProperty("_subtitleText").objectReferenceValue = subText;
            subSo.FindProperty("_canvasGroup").objectReferenceValue = subGroup;
            subSo.FindProperty("_backgroundRoot").objectReferenceValue = subBg;
            subSo.ApplyModifiedPropertiesWithoutUndo();

            GameObject readerObj = new GameObject("ClueReaderUI");
            readerObj.transform.SetParent(canvasObj.transform, false);
            StretchFull(readerObj.AddComponent<RectTransform>());
            GameObject readerPanel = CreateUiPanel("ReaderPanel", readerObj.transform, new Color(0.03f, 0.03f, 0.04f, 0.92f));
            SetAnchoredRect(readerPanel.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1180f, 700f));
            CanvasGroup readerGroup = readerPanel.AddComponent<CanvasGroup>();

            GameObject archivePanel = CreateUiPanel("ArchiveListPanel", readerPanel.transform, new Color(0.05f, 0.06f, 0.08f, 0.95f));
            RectTransform archiveRect = archivePanel.GetComponent<RectTransform>();
            archiveRect.anchorMin = new Vector2(0f, 0f);
            archiveRect.anchorMax = new Vector2(0f, 1f);
            archiveRect.pivot = new Vector2(0f, 0.5f);
            archiveRect.anchoredPosition = Vector2.zero;
            archiveRect.sizeDelta = new Vector2(320f, 0f);

            TMP_Text archiveHeaderText = CreateTmpText("ArchiveHeaderText", archivePanel.transform, chineseFont, 22, TextAlignmentOptions.MidlineLeft, new Color(1f, 0.90f, 0.58f));
            SetAnchoredRect(archiveHeaderText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(-32f, 44f));

            GameObject clueListObj = new GameObject("ClueListContainer");
            clueListObj.transform.SetParent(archivePanel.transform, false);
            RectTransform listRect = clueListObj.AddComponent<RectTransform>();
            StretchFull(listRect);
            listRect.offsetMin = new Vector2(14f, 20f);
            listRect.offsetMax = new Vector2(-14f, -72f);
            VerticalLayoutGroup vlg = clueListObj.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            Button listItemTemplate = CreateUiButton("ClueListItemTemplate", clueListObj.transform, chineseFont, "线索模板", new Color(0.14f, 0.17f, 0.22f, 1f), out TMP_Text templateLabel);
            LayoutElement templateLayout = listItemTemplate.gameObject.AddComponent<LayoutElement>();
            templateLayout.preferredHeight = 52f;
            templateLayout.minHeight = 52f;
            templateLabel.fontSize = 19;
            listItemTemplate.gameObject.SetActive(false);

            GameObject contentArea = new GameObject("ContentArea");
            contentArea.transform.SetParent(readerPanel.transform, false);
            RectTransform contentRect = contentArea.AddComponent<RectTransform>();
            StretchFull(contentRect);
            contentRect.offsetMin = new Vector2(324f, 0f);

            TMP_Text clarityText = CreateTmpText("ClarityText", contentArea.transform, chineseFont, 22, TextAlignmentOptions.TopRight, new Color(0.55f, 0.92f, 1f));
            SetAnchoredRect(clarityText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-34f, -24f), new Vector2(260f, 36f));

            TMP_Text titleText = CreateTmpText("TitleText", contentArea.transform, chineseFont, 30, TextAlignmentOptions.TopLeft, new Color(1f, 0.90f, 0.58f));
            SetAnchoredRect(titleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(34f, -20f), new Vector2(-334f, 48f));

            TMP_Text sideText = CreateTmpText("SideIndicatorText", contentArea.transform, chineseFont, 19, TextAlignmentOptions.MidlineLeft, new Color(0.75f, 0.85f, 0.95f));
            SetAnchoredRect(sideText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(34f, -68f), new Vector2(-68f, 30f));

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
            readerSo.FindProperty("_emptyArchiveBody").stringValue = "全屋模型已就绪，请自由探索地下室、一楼客厅厨房主卧与二楼各房间！";
            readerSo.FindProperty("_enableDynamicGlitchDecoding").boolValue = true;
            readerSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildPlayerRig(
            Transform spawnAnchor,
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
            playerObj.transform.SetPositionAndRotation(spawnAnchor.position, spawnAnchor.rotation);

            CharacterController cc = playerObj.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.28f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.35f;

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

            HorrorGame.Rendering.SecurityCameraFeed toyLensFeed = CreateSecurityCameraFeed(
                "CAM_00_ToyLens",
                mainCamObj.transform,
                Vector3.zero,
                Vector3.forward,
                "CAM_00",
                "玩具镜片 · 实景",
                monitorRt,
                0.48f);
            toyLensFeed.transform.localPosition = Vector3.zero;
            toyLensFeed.transform.localRotation = Quaternion.identity;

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
            if (cameraFeeds != null) allFeeds.AddRange(cameraFeeds);

            GameObject flashObj = new GameObject("FlashlightSpot");
            flashObj.transform.SetParent(mainCamObj.transform, false);
            flashObj.transform.localPosition = new Vector3(0.14f, -0.10f, 0.08f);
            Light flashlightSpot = flashObj.AddComponent<Light>();
            flashlightSpot.type = LightType.Spot;
            flashlightSpot.color = new Color(1f, 0.94f, 0.82f);
            flashlightSpot.range = 20f;
            flashlightSpot.spotAngle = 58f;
            flashlightSpot.innerSpotAngle = 30f;
            flashlightSpot.intensity = 9.0f;
            flashlightSpot.shadows = LightShadows.Soft;

            FlashlightController flashlight = playerObj.AddComponent<FlashlightController>();
            SerializedObject flashSo = new SerializedObject(flashlight);
            flashSo.FindProperty("_flashlight").objectReferenceValue = flashlightSpot;
            flashSo.FindProperty("_startOn").boolValue = true;
            flashSo.ApplyModifiedPropertiesWithoutUndo();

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
            hudSo.FindProperty("_controlsReminder").stringValue = "[WASD] 移动  [Shift] 疾跑  [C] 蹲伏  [E] 开关门/交互  [F] 手电  [右键] 手机";
            hudSo.FindProperty("_clarityHudFormat").stringValue = "[认知清晰度: {0}%]";
            hudSo.FindProperty("_itemPickupToastFormat").stringValue = "已获得：{0}";
            hudSo.FindProperty("_itemConsumedToastFormat").stringValue = "已使用：{0}";
            hudSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BindPhoneToClueReader(ClueReaderUI clueReaderUI, PhoneMonitorController phoneController)
        {
            if (clueReaderUI == null || phoneController == null) return;
            SerializedObject so = new SerializedObject(clueReaderUI);
            so.FindProperty("_phoneMonitor").objectReferenceValue = phoneController;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BindMainHudReferences(
            MainGameHUD mainHud,
            ClosetHideSpot closetHideSpot,
            AudioSource closetBreathSource,
            AudioSource closetHeartSource)
        {
            if (mainHud == null) return;
            SerializedObject so = new SerializedObject(mainHud);
            so.FindProperty("_closetSpot").objectReferenceValue = closetHideSpot;
            so.FindProperty("_closetBreathSource").objectReferenceValue = closetBreathSource;
            so.FindProperty("_closetHeartSource").objectReferenceValue = closetHeartSource;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject CreateChildRoot(string name, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        private static Transform CreateAnchor(string name, Transform parent, Vector3 worldPos, Quaternion worldRot)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(worldPos, worldRot);
            return go.transform;
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = pos;
            box.transform.localScale = scale;
            if (mat != null) box.GetComponent<Renderer>().sharedMaterial = mat;
            return box;
        }

        private static void CreatePointLight(string name, Transform parent, Vector3 pos, Color color, float range, float intensity)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
        }

        private static Material CreateLitMaterial(string assetPath, Color color)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (mat == null)
            {
                mat = new Material(litShader) { name = Path.GetFileNameWithoutExtension(assetPath) };
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else if (litShader != null && mat.shader != litShader)
            {
                mat.shader = litShader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.14f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateEmissiveMaterial(string assetPath, Color baseColor, Color emissionColor)
        {
            Material mat = CreateLitMaterial(assetPath, baseColor);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissionColor);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateTransparentMaterial(string assetPath, Color baseColor)
        {
            Material mat = CreateLitMaterial(assetPath, baseColor);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdatePs1RetroMaterial()
        {
            Shader shader = Shader.Find(Ps1ShaderName) ?? Shader.Find("Universal Render Pipeline/Unlit");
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
            for (int i = 0; i < rendererData.rendererFeatures.Count; i++)
            {
                if (rendererData.rendererFeatures[i] is FullScreenPassRendererFeature f && f.name == Ps1FeatureName)
                {
                    existingFeature = f;
                    break;
                }
            }

            if (existingFeature == null)
            {
                existingFeature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                existingFeature.name = Ps1FeatureName;
                AssetDatabase.AddObjectToAsset(existingFeature, rendererData);
                rendererData.rendererFeatures.Add(existingFeature);
            }

            existingFeature.passMaterial = passMaterial;
            existingFeature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing;
            existingFeature.fetchColorBuffer = true;
            existingFeature.SetActive(true);
            EditorUtility.SetDirty(existingFeature);
            EditorUtility.SetDirty(rendererData);
            rendererData.SetDirty();
        }

        private static RenderTexture CreateOrLoadMonitorRenderTexture()
        {
            RenderTexture rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(RenderTexturePath);
            if (rt == null)
            {
                rt = new RenderTexture(160, 120, 16, RenderTextureFormat.ARGB32) { name = "RT_PhoneMonitor", filterMode = FilterMode.Point };
                AssetDatabase.CreateAsset(rt, RenderTexturePath);
            }
            rt.filterMode = FilterMode.Point;
            EditorUtility.SetDirty(rt);
            return rt;
        }

        private static Texture2D CreateOrLoadStaticNoiseTexture()
        {
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(StaticTexturePath);
            if (existing != null) return existing;

            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Tex_PhoneStatic", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            System.Random rng = new System.Random(1998);
            Color32[] pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                byte v = (byte)rng.Next(20, 215);
                pixels[i] = new Color32(v, (byte)Mathf.Min(255, v + 12), v, 255);
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            AssetDatabase.CreateAsset(tex, StaticTexturePath);
            EditorUtility.SetDirty(tex);
            return tex;
        }

        private static Material CreateOrUpdatePhoneScreenMaterial(RenderTexture rt)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(PhoneScreenMaterialPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "Mat_PhoneScreen" };
                AssetDatabase.CreateAsset(mat, PhoneScreenMaterialPath);
            }
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", rt);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", rt);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(mat);
            return mat;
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
                return cjkFont;
            }

            return Resources.Load<TMP_Settings>("TMP Settings") != null ? TMP_Settings.defaultFontAsset : null;
        }

        private static GameObject CreateUiPanel(string name, Transform parent, Color bgColor)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            go.AddComponent<Image>().color = bgColor;
            return go;
        }

        private static TMP_Text CreateTmpText(string name, Transform parent, TMP_FontAsset font, float size, TextAlignmentOptions align, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            TextMeshProUGUI txt = go.AddComponent<TextMeshProUGUI>();
            if (font != null) txt.font = font;
            txt.fontSize = size;
            txt.alignment = align;
            txt.color = color;
            txt.textWrappingMode = TextWrappingModes.Normal;
            return txt;
        }

        private static Button CreateUiButton(string name, Transform parent, TMP_FontAsset font, string caption, Color bgColor, out TMP_Text label)
        {
            GameObject go = CreateUiPanel(name, parent, bgColor);
            Button btn = go.AddComponent<Button>();
            label = CreateTmpText("Label", go.transform, font, 22, TextAlignmentOptions.Center, Color.white);
            label.text = caption;
            StretchFull(label.rectTransform);
            return btn;
        }

        private static void SetAnchoredRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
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
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        private static int GetEnumPropertyIndex(SerializedProperty enumProp, string enumName)
        {
            string[] names = enumProp.enumNames;
            for (int i = 0; i < names.Length; i++)
            {
                if (string.Equals(names[i], enumName, System.StringComparison.Ordinal)) return i;
            }
            return 0;
        }
    }
}
