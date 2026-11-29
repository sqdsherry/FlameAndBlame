using System.Collections.Generic;
using System.IO;
using FlameAndBlame.Core;
using FlameAndBlame.Fire;
using FlameAndBlame.Hydrant;
using FlameAndBlame.Juice;
using FlameAndBlame.Player;
using FlameAndBlame.Props;
using FlameAndBlame.Rescue;
using FlameAndBlame.Tools;
using FlameAndBlame.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Zenject;
using Zenject.Internal;

namespace FlameAndBlame.Editor
{
    public static class MainSceneBuilderWindow
    {
        private const string SoFolder = "Assets/_Project/ScriptableObjects";
        private const string MatFolder = "Assets/_Project/Materials";
        private const string SceneFolder = "Assets/_Project/Scenes";
        private const string ScenePath = "Assets/_Project/Scenes/MainGameScene.unity";

        private struct MaterialPalette
        {
            public Material Floor;
            public Material Wall;
            public Material Beam;
            public Material Counter;
            public Material Wood;
            public Material Metal;
            public Material Screen;
            public Material HydrantRed;
            public Material Brass;
            public Material HoseRubber;
            public Material CanisterRed;
            public Material JacketOrange;
            public Material HelmetYellow;
            public Material VisorDark;
            public Material WaterStream;
            public Material SoftParticle;
            public Material Asphalt;
            public Material TrampolineBlue;
            public Material EvacPadYellow;
            public Material BreakableWood;
            public Material BurnableWall;
            public Material BurnableFloor;
            public Material BeaconRed;
            public Material BeaconBlue;
            public Material CatOrange;
            public Material CatTuxedo;
            public Material ChildShirt;
            public Material AdultCoat;
            public Material SkinTone;
            public Material RescueOutline;
        }

        [MenuItem("Tools/FlameAndBlame/Build MainGameScene")]
        public static void BuildMainGameScene()
        {
            EnsureFolders();
            SetupLayersAndCollisionMatrix();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameConfigsInstaller configsInstaller = CreateOrLoadConfigs();
            MaterialPalette palette = CreateMaterials();

            BuildLighting();
            GameObject envRoot = BuildEnvironment(palette, out Transform truckHoseAnchor);
            BuildLadder(palette);
            BuildTrampoline(palette);
            BuildSafetyBoundaries(envRoot.transform);

            FirstPersonMotor playerMotor = BuildPlayer(
                palette,
                out CameraJuiceController cameraJuice,
                out RescueHighlightTracker highlightTracker,
                out HoseInteractor hoseInteractor,
                out Transform holdPivot);
            HydrantNozzle nozzle = BuildHydrantNozzle(palette, holdPivot, truckHoseAnchor);
            WireInitialNozzle(hoseInteractor, nozzle);

            BuildPropsAndCanisters(palette);
            BuildBarricades(envRoot.transform, palette);
            BuildFires(palette);
            BuildRescueTargets(palette);
            GameHudPresenter hudPresenter = BuildHud();

            BuildSceneContext(configsInstaller, playerMotor, cameraJuice, hudPresenter, highlightTracker);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            SetBuildSettingsScene();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[FlameAndBlame] MainGameScene built and saved successfully at " + ScenePath);
        }

        public static void BuildAndValidate()
        {
            BuildMainGameScene();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            ZenUnityEditorUtil.ValidateCurrentSceneSetup();
            int count = ZenUnityEditorUtil.ValidateAllActiveScenes();
            Debug.Log($"[FlameAndBlame] Zenject validation passed! Validated {count} active scene(s).");
        }

        private static void EnsureFolders()
        {
            EnsureFolder("Assets", "_Project");
            EnsureFolder("Assets/_Project", "ScriptableObjects");
            EnsureFolder("Assets/_Project", "Materials");
            EnsureFolder("Assets/_Project", "Scenes");
        }

        private static void EnsureFolder(string parent, string child)
        {
            string full = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(full))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }

        private static void SetupLayersAndCollisionMatrix()
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets != null && assets.Length > 0)
            {
                SerializedObject tagManager = new SerializedObject(assets[0]);
                SerializedProperty layersProp = tagManager.FindProperty("layers");
                SetLayerName(layersProp, GameLayers.Environment, "Environment");
                SetLayerName(layersProp, GameLayers.Player, "Player");
                SetLayerName(layersProp, GameLayers.Teammate, "Teammate");
                SetLayerName(layersProp, GameLayers.InteractableProp, "InteractableProp");
                SetLayerName(layersProp, GameLayers.Fire, "Fire");
                SetLayerName(layersProp, GameLayers.WaterIgnore, "WaterIgnore");
                tagManager.ApplyModifiedPropertiesWithoutUndo();
            }

            GameLayers.ApplyCollisionMatrix();
        }

        private static void SetLayerName(SerializedProperty layersProp, int index, string layerName)
        {
            if (layersProp == null || index < 0 || index >= layersProp.arraySize)
            {
                return;
            }

            SerializedProperty elem = layersProp.GetArrayElementAtIndex(index);
            if (elem != null && elem.stringValue != layerName)
            {
                elem.stringValue = layerName;
            }
        }

        private static GameConfigsInstaller CreateOrLoadConfigs()
        {
            PlayerMovementConfig playerCfg = CreateOrLoadAsset<PlayerMovementConfig>($"{SoFolder}/PlayerMovementConfig.asset");
            playerCfg.airDrag = 0.85f;
            playerCfg.climbSpeed = 5.5f;
            playerCfg.hardLandingSpeedThreshold = 9.5f;
            EditorUtility.SetDirty(playerCfg);

            HydrantConfig hydrantCfg = CreateOrLoadAsset<HydrantConfig>($"{SoFolder}/HydrantConfig.asset");
            hydrantCfg.playerRecoilAccel = 18.5f;
            hydrantCfg.airRecoilMultiplier = 2.4f;
            hydrantCfg.maxUpwardRecoilSpeed = 13.5f;
            hydrantCfg.pressureBuildSpeed = 0.18f;
            EditorUtility.SetDirty(hydrantCfg);

            FireConfig fireCfg = CreateOrLoadAsset<FireConfig>($"{SoFolder}/FireConfig.asset");
            fireCfg.maxActiveFires = 14;
            fireCfg.heatTransferRadius = 4.6f;
            fireCfg.heatTransferInterval = 0.75f;
            fireCfg.heatPerSecondToNeighbors = 0.11f;
            fireCfg.waterCoolingRate = 1.0f;
            fireCfg.passiveCoolingRate = 0.04f;
            fireCfg.extinguishedImmunityDuration = 40f;
            EditorUtility.SetDirty(fireCfg);
            AxeConfig axeCfg = CreateOrLoadAsset<AxeConfig>($"{SoFolder}/AxeConfig.asset");
            EditorUtility.SetDirty(axeCfg);
            JuiceConfig juiceCfg = CreateOrLoadAsset<JuiceConfig>($"{SoFolder}/JuiceConfig.asset");
            RescueConfig rescueCfg = CreateOrLoadAsset<RescueConfig>($"{SoFolder}/RescueConfig.asset");
            EditorUtility.SetDirty(rescueCfg);

            GameConfigsInstaller installer = CreateOrLoadAsset<GameConfigsInstaller>($"{SoFolder}/GameConfigsInstaller.asset");
            installer.playerMovementConfig = playerCfg;
            installer.hydrantConfig = hydrantCfg;
            installer.fireConfig = fireCfg;
            installer.axeConfig = axeCfg;
            installer.juiceConfig = juiceCfg;
            installer.rescueConfig = rescueCfg;
            installer.inputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            EditorUtility.SetDirty(installer);
            AssetDatabase.SaveAssets();
            return installer;
        }

        private static T CreateOrLoadAsset<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }

        private static MaterialPalette CreateMaterials()
        {
            Texture2D softCircle = CreateOrLoadSoftCircleTexture($"{MatFolder}/SoftCircle64.png");

            MaterialPalette p = new MaterialPalette
            {
                Floor = CreateUrpLitMat("Mat_Floor", new Color(0.76f, 0.74f, 0.69f)),
                Wall = CreateUrpLitMat("Mat_Wall", new Color(0.92f, 0.90f, 0.85f)),
                Beam = CreateUrpLitMat("Mat_Beam", new Color(0.25f, 0.27f, 0.31f)),
                Counter = CreateOrLoadLitMatWithSmoothness("Mat_Counter", new Color(0.55f, 0.37f, 0.23f), 0.35f),
                Wood = CreateOrLoadLitMatWithSmoothness("Mat_FurnitureWood", new Color(0.67f, 0.45f, 0.28f), 0.3f),
                Metal = CreateOrLoadLitMatWithSmoothness("Mat_FurnitureMetal", new Color(0.38f, 0.42f, 0.46f), 0.65f),
                Screen = CreateUrpLitMat("Mat_MonitorScreen", new Color(0.12f, 0.22f, 0.35f)),
                HydrantRed = CreateOrLoadLitMatWithSmoothness("Mat_HydrantRed", new Color(0.86f, 0.16f, 0.16f), 0.55f),
                Brass = CreateOrLoadLitMatWithSmoothness("Mat_NozzleBrass", new Color(0.88f, 0.68f, 0.22f), 0.78f),
                HoseRubber = CreateUrpLitMat("Mat_HoseRubber", new Color(0.16f, 0.17f, 0.20f)),
                CanisterRed = CreateOrLoadLitMatWithSmoothness("Mat_GasCanisterRed", new Color(0.90f, 0.14f, 0.14f), 0.6f),
                JacketOrange = CreateUrpLitMat("Mat_TeammateJacket", new Color(1.0f, 0.46f, 0.08f)),
                HelmetYellow = CreateOrLoadLitMatWithSmoothness("Mat_TeammateHelmet", new Color(1.0f, 0.83f, 0.12f), 0.6f),
                VisorDark = CreateUrpLitMat("Mat_TeammateVisor", new Color(0.15f, 0.18f, 0.22f)),
                WaterStream = CreateWaterStreamMat("Mat_WaterStream", softCircle),
                SoftParticle = CreateParticleMat("Mat_SoftParticle", softCircle),
                Asphalt = CreateUrpLitMat("Mat_Asphalt", new Color(0.24f, 0.25f, 0.28f)),
                TrampolineBlue = CreateOrLoadLitMatWithSmoothness("Mat_TrampolineBlue", new Color(0.14f, 0.62f, 0.94f), 0.55f),
                EvacPadYellow = CreateUrpLitMat("Mat_EvacPadYellow", new Color(0.88f, 0.82f, 0.16f)),
                BreakableWood = CreateEmissiveLitMat("Mat_BreakableWood", new Color(0.62f, 0.44f, 0.27f), 0.22f),
                BurnableWall = CreateEmissiveLitMat("Mat_BurnableWall", new Color(0.92f, 0.90f, 0.85f), 0.25f),
                BurnableFloor = CreateEmissiveLitMat("Mat_BurnableFloor", new Color(0.76f, 0.74f, 0.69f), 0.25f),
                BeaconRed = CreateEmissiveLitMat("Mat_BeaconRed", new Color(0.95f, 0.12f, 0.12f), 0.75f),
                BeaconBlue = CreateEmissiveLitMat("Mat_BeaconBlue", new Color(0.18f, 0.48f, 1.0f), 0.75f),
                CatOrange = CreateEmissiveLitMat("Mat_CatOrange", new Color(0.96f, 0.54f, 0.16f), 0.35f),
                CatTuxedo = CreateEmissiveLitMat("Mat_CatTuxedo", new Color(0.18f, 0.20f, 0.25f), 0.35f),
                ChildShirt = CreateEmissiveLitMat("Mat_ChildShirt", new Color(0.22f, 0.72f, 0.95f), 0.3f),
                AdultCoat = CreateEmissiveLitMat("Mat_AdultCoat", new Color(0.46f, 0.30f, 0.62f), 0.28f),
                SkinTone = CreateEmissiveLitMat("Mat_RescueSkin", new Color(0.94f, 0.76f, 0.64f), 0.25f),
                RescueOutline = CreateOutlineUnlitMat("Mat_RescueOutline", new Color(0.24f, 0.96f, 0.78f, 1f))
            };
            return p;
        }

        private static Material CreateEmissiveLitMat(string name, Color color, float smoothness)
        {
            Material mat = CreateOrLoadLitMatWithSmoothness(name, color, smoothness);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            mat.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOutlineUnlitMat(string name, Color color)
        {
            string path = $"{MatFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Cull"))
            {
                mat.SetFloat("_Cull", 1f);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D CreateOrLoadSoftCircleTexture(string assetPath)
        {
            string fullPath = Path.GetFullPath(assetPath);
            if (!File.Exists(fullPath))
            {
                const int size = 64;
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
                float maxRadius = size * 0.5f;

                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x, y), center) / maxRadius;
                        float alpha = Mathf.Clamp01(1f - d);
                        alpha = alpha * alpha * (3f - 2f * alpha);
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                    }
                }
                tex.Apply();
                File.WriteAllBytes(fullPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            }

            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Material CreateUrpLitMat(string name, Color color)
        {
            return CreateOrLoadLitMatWithSmoothness(name, color, 0.25f);
        }

        private static Material CreateOrLoadLitMatWithSmoothness(string name, Color color, float smoothness)
        {
            string path = $"{MatFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateWaterStreamMat(string name, Texture2D tex)
        {
            string path = $"{MatFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            }

            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", new Color(0.32f, 0.85f, 1.0f, 0.88f));
            if (tex != null && mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", tex);
            }
            ConfigureTransparentUrpMaterial(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateParticleMat(string name, Texture2D tex)
        {
            string path = $"{MatFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Unlit");
            }

            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", Color.white);
            if (tex != null && mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", tex);
            }
            ConfigureTransparentUrpMaterial(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void ConfigureTransparentUrpMaterial(Material mat)
        {
            if (mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1f);
            }
            if (mat.HasProperty("_Blend"))
            {
                mat.SetFloat("_Blend", 0f);
            }
            if (mat.HasProperty("_ZWrite"))
            {
                mat.SetFloat("_ZWrite", 0f);
            }
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }

        private static void BuildLighting()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.22f, 0.25f, 0.36f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.11f, 0.13f, 0.19f, 1f);
            RenderSettings.fogDensity = 0.015f;

            GameObject sunGo = new GameObject("MoonDirectionalLight");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(0.64f, 0.74f, 0.96f);
            sun.intensity = 0.85f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(46f, -35f, 0f);

            Vector3[] lightPositions =
            {
                // Floor 1 warm emergency lights
                new Vector3(-5.0f, 3.55f, 1.5f),
                new Vector3(0.0f, 7.2f, 2.2f),   // Atrium high pendant
                new Vector3(8.5f, 3.55f, 1.5f),
                // Floor 2 warm emergency lights
                new Vector3(-5.5f, 7.45f, 2.5f),
                new Vector3(4.0f, 7.45f, 2.5f),
                new Vector3(8.5f, 7.45f, 6.5f)
            };

            for (int i = 0; i < lightPositions.Length; i++)
            {
                GameObject ptGo = new GameObject($"InteriorLight_{i + 1}");
                ptGo.transform.position = lightPositions[i];
                Light pt = ptGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = new Color(1.0f, 0.78f, 0.50f);
                pt.intensity = 10.5f;
                pt.range = 14f;
                pt.shadows = LightShadows.None;
            }

            // Warm spotlight over EvacuationZonePad so rescue zone is clearly readable at dusk
            GameObject evacLightGo = new GameObject("EvacPadFloodLight");
            evacLightGo.transform.position = new Vector3(-1.2f, 4.2f, -13.2f);
            Light evacLight = evacLightGo.AddComponent<Light>();
            evacLight.type = LightType.Point;
            evacLight.color = new Color(1.0f, 0.92f, 0.68f);
            evacLight.intensity = 14f;
            evacLight.range = 10f;
            evacLight.shadows = LightShadows.None;
        }

        private static GameObject BuildEnvironment(MaterialPalette p, out Transform truckHoseAnchor)
        {
            GameObject root = new GameObject("Environment");
            root.layer = GameLayers.Environment;

            // 1. Evening Yard & Perimeter Fence
            CreateStaticBox(root.transform, "YardGround", new Vector3(0f, -0.25f, -12.0f), new Vector3(28.5f, 0.5f, 14.0f), p.Asphalt);
            CreateStaticBox(root.transform, "YardGround_West", new Vector3(-12.0f, -0.25f, 2.5f), new Vector3(5.0f, 0.5f, 15.0f), p.Asphalt);
            CreateStaticBox(root.transform, "YardGround_East", new Vector3(12.75f, -0.25f, 2.5f), new Vector3(3.0f, 0.5f, 15.0f), p.Asphalt);

            CreateStaticBox(root.transform, "Fence_West", new Vector3(-14.2f, 0.5f, -4.5f), new Vector3(0.35f, 1.0f, 29.0f), p.Beam);
            CreateStaticBox(root.transform, "Fence_East", new Vector3(14.2f, 0.5f, -4.5f), new Vector3(0.35f, 1.0f, 29.0f), p.Beam);
            CreateStaticBox(root.transform, "Fence_South", new Vector3(0f, 0.5f, -18.8f), new Vector3(28.5f, 1.0f, 0.35f), p.Beam);

            // 2. FireTruck & EvacuationZonePad
            truckHoseAnchor = BuildFireTruck(root.transform, p);
            BuildEvacuationZonePad(p);

            // 3. L-Shaped House Base Floors & Roofs
            // Main Wing: X = -9.5..+5.5, Z = -5.0..+9.5
            CreateStaticBox(root.transform, "Floor1_Main", new Vector3(-2.0f, -0.25f, 2.25f), new Vector3(15.0f, 0.5f, 14.5f), p.Floor);
            CreateStaticBox(root.transform, "Roof_Main", new Vector3(-2.0f, 8.25f, 2.25f), new Vector3(15.6f, 0.5f, 15.1f), p.Beam);

            // Protruding East Wing: X = +5.5..+11.5, Z = -2.0..+9.5
            CreateStaticBox(root.transform, "Floor1_EastWing", new Vector3(8.5f, -0.25f, 3.75f), new Vector3(6.0f, 0.5f, 11.5f), p.Floor);
            CreateStaticBox(root.transform, "Roof_EastWing", new Vector3(8.5f, 8.25f, 3.75f), new Vector3(6.4f, 0.5f, 12.1f), p.Beam);

            // West 1-Story Bay Extension (Erker with Terrace): X = -12.0..-9.5, Z = 0.0..+6.5
            CreateStaticBox(root.transform, "Floor1_WestBay", new Vector3(-10.75f, -0.25f, 3.25f), new Vector3(2.5f, 0.5f, 6.5f), p.Floor);
            CreateStaticBox(root.transform, "WestTerrace_Slab", new Vector3(-10.75f, 3.9f, 3.25f), new Vector3(2.5f, 0.2f, 6.5f), p.Floor);
            CreateStaticBox(root.transform, "WestBay_WallS", new Vector3(-10.75f, 2.0f, 0.15f), new Vector3(2.5f, 4.0f, 0.3f), p.Wall);
            CreateStaticBox(root.transform, "WestBay_WallN", new Vector3(-10.75f, 2.0f, 6.35f), new Vector3(2.5f, 4.0f, 0.3f), p.Wall);
            CreateStaticBox(root.transform, "WestBay_WallW", new Vector3(-11.85f, 2.0f, 3.25f), new Vector3(0.3f, 4.0f, 6.0f), p.Wall);
            // Terrace low parapet
            CreateStaticBox(root.transform, "WestTerrace_RailS", new Vector3(-10.75f, 4.35f, 0.1f), new Vector3(2.5f, 0.7f, 0.18f), p.Beam);
            CreateStaticBox(root.transform, "WestTerrace_RailN", new Vector3(-10.75f, 4.35f, 6.4f), new Vector3(2.5f, 0.7f, 0.18f), p.Beam);

            // 4. Exterior / Partitioned North Wall (Z = 9.75, Z: [9.525..9.975]) with exact edge-to-edge passages
            // 1F: open passage at X = -7.0..-4.8 (Kitchen->North) and X = 5.2..7.2 (Boiler door)
            CreateStaticBox(root.transform, "Wall_North_1F_W", new Vector3(-9.5f, 1.9f, 9.75f), new Vector3(5.0f, 3.8f, 0.45f), p.Wall);
            CreateStaticBox(root.transform, "Wall_North_1F_KitchenLintel", new Vector3(-5.9f, 3.2f, 9.75f), new Vector3(2.2f, 1.2f, 0.45f), p.Wall);
            CreateStaticBox(root.transform, "Wall_North_1F_Pillar", new Vector3(-4.6f, 1.9f, 9.75f), new Vector3(0.4f, 3.8f, 0.45f), p.Beam);
            BuildBurnableStructureBlock(root.transform, "BurnableWall_North1F_W", StructureBlockKind.PartitionWall, false, new Vector3(-2.8f, 1.9f, 9.75f), new Vector3(3.2f, 3.8f, 0.45f), 1200, "Breached North Wall", p);
            BuildBurnableStructureBlock(root.transform, "BurnableWall_North1F_Mid", StructureBlockKind.PartitionWall, false, new Vector3(0.4f, 1.9f, 9.75f), new Vector3(3.2f, 3.8f, 0.45f), 1200, "Breached North Wall", p);
            BuildBurnableStructureBlock(root.transform, "BurnableWall_North1F_E", StructureBlockKind.PartitionWall, false, new Vector3(3.6f, 1.9f, 9.75f), new Vector3(3.2f, 3.8f, 0.45f), 1200, "Breached North Wall", p);
            CreateStaticBox(root.transform, "Wall_North_1F_BoilerLintel", new Vector3(6.2f, 3.2f, 9.75f), new Vector3(2.0f, 1.2f, 0.45f), p.Wall);
            CreateStaticBox(root.transform, "Wall_North_1F_E", new Vector3(10.6f, 1.9f, 9.75f), new Vector3(6.8f, 3.8f, 0.45f), p.Wall);
            // 2F: Study doorway at X = -2.2..-0.2 (BurnableDoor_Study)
            CreateStaticBox(root.transform, "Wall_North_2F_W", new Vector3(-7.1f, 6.0f, 9.75f), new Vector3(9.8f, 4.0f, 0.45f), p.Wall);
            CreateStaticBox(root.transform, "Wall_North_2F_StudyLintel", new Vector3(-1.2f, 7.3f, 9.75f), new Vector3(2.0f, 1.4f, 0.45f), p.Wall);
            CreateStaticBox(root.transform, "Wall_North_2F_E", new Vector3(6.9f, 6.0f, 9.75f), new Vector3(14.2f, 4.0f, 0.45f), p.Wall);

            // West Main Wall (X = -9.5): F1 open arch into WestBay (Z = 1.5..5.0), F2 open window onto WestTerrace (Z = 1.8..4.8)
            CreateStaticBox(root.transform, "Wall_West_F1_S", new Vector3(-9.5f, 2.0f, -1.75f), new Vector3(0.45f, 4.0f, 6.5f), p.Wall);
            CreateStaticBox(root.transform, "Wall_West_F1_N", new Vector3(-9.5f, 2.0f, 7.25f), new Vector3(0.45f, 4.0f, 4.5f), p.Wall);
            CreateStaticBox(root.transform, "Wall_West_F1_ArchHead", new Vector3(-9.5f, 3.4f, 3.25f), new Vector3(0.45f, 1.2f, 3.5f), p.Wall);

            CreateStaticBox(root.transform, "Wall_West_F2_S", new Vector3(-9.5f, 6.0f, -1.6f), new Vector3(0.45f, 4.0f, 6.8f), p.Wall);
            CreateStaticBox(root.transform, "Wall_West_F2_N", new Vector3(-9.5f, 6.0f, 7.15f), new Vector3(0.45f, 4.0f, 4.7f), p.Wall);
            CreateStaticBox(root.transform, "Wall_West_F2_Sill", new Vector3(-9.5f, 4.2f, 3.3f), new Vector3(0.45f, 0.4f, 3.0f), p.Wall);
            CreateStaticBox(root.transform, "Wall_West_F2_Head", new Vector3(-9.5f, 7.45f, 3.3f), new Vector3(0.45f, 1.1f, 3.0f), p.Wall);

            // East Wing Outer Walls (X = +11.5, Z = -2.0..+9.5 & South Face of East Wing Z = -2.0, X = +5.5..+11.5)
            CreateStaticBox(root.transform, "Wall_EastWing_F1", new Vector3(11.5f, 2.0f, 3.75f), new Vector3(0.45f, 4.0f, 11.5f), p.Wall);
            CreateStaticBox(root.transform, "Wall_EastWing_F2_S", new Vector3(11.5f, 6.0f, -0.1f), new Vector3(0.45f, 4.0f, 3.8f), p.Wall);
            CreateStaticBox(root.transform, "Wall_EastWing_F2_N", new Vector3(11.5f, 6.0f, 7.15f), new Vector3(0.45f, 4.0f, 4.7f), p.Wall);
            CreateStaticBox(root.transform, "Wall_EastWing_F2_Sill", new Vector3(11.5f, 4.25f, 3.3f), new Vector3(0.45f, 0.5f, 3.0f), p.Wall);
            CreateStaticBox(root.transform, "Wall_EastWing_F2_Head", new Vector3(11.5f, 7.4f, 3.3f), new Vector3(0.45f, 1.2f, 3.0f), p.Wall);

            // East Wing Stepped South Wall (Z = -2.0, X = +5.5..+11.5) with F1 side window & F2 window
            CreateStaticBox(root.transform, "Wall_EastWing_South_F1", new Vector3(8.5f, 2.0f, -2.0f), new Vector3(6.0f, 4.0f, 0.45f), p.Wall);
            CreateStaticBox(root.transform, "Wall_EastWing_South_F2_L", new Vector3(6.6f, 6.0f, -2.0f), new Vector3(2.2f, 4.0f, 0.45f), p.Wall);
            CreateStaticBox(root.transform, "Wall_EastWing_South_F2_R", new Vector3(10.4f, 6.0f, -2.0f), new Vector3(2.2f, 4.0f, 0.45f), p.Wall);
            CreateStaticBox(root.transform, "Wall_EastWing_South_F2_Sill", new Vector3(8.5f, 4.25f, -2.0f), new Vector3(1.6f, 0.5f, 0.45f), p.Wall);
            CreateStaticBox(root.transform, "Wall_EastWing_South_F2_Head", new Vector3(8.5f, 7.4f, -2.0f), new Vector3(1.6f, 1.2f, 0.45f), p.Wall);

            // Connector Wall between Main Wing & East Wing (X = +5.5, Z = -5.0..-2.0)
            CreateStaticBox(root.transform, "Wall_StepConnector_F1", new Vector3(5.5f, 2.0f, -3.5f), new Vector3(0.45f, 4.0f, 3.0f), p.Wall);
            CreateStaticBox(root.transform, "Wall_StepConnector_F2", new Vector3(5.5f, 6.0f, -3.5f), new Vector3(0.45f, 4.0f, 3.0f), p.Wall);

            // South Main Facade (Z = -5.0, X = -9.5..+5.5):
            // F1 Main Doorway X = -1.6..+1.6
            CreateStaticBox(root.transform, "Wall_South_F1_L", new Vector3(-5.55f, 2.0f, -5.0f), new Vector3(7.9f, 4.0f, 0.45f), p.Wall);
            CreateStaticBox(root.transform, "Wall_South_F1_R", new Vector3(3.55f, 2.0f, -5.0f), new Vector3(3.9f, 4.0f, 0.45f), p.Wall);
            CreateStaticBox(root.transform, "Wall_South_F1_Lintel", new Vector3(0f, 3.55f, -5.0f), new Vector3(3.2f, 0.9f, 0.45f), p.Wall);

            // F2 South Facade: West Window (X = -6.8..-3.8), Balcony Doorway (X = +2.4..+5.0)
            CreateStaticBox(root.transform, "Wall_South_F2_FarW", new Vector3(-8.15f, 6.0f, -5.0f), new Vector3(2.7f, 4.0f, 0.45f), p.Wall);
            CreateStaticBox(root.transform, "Wall_South_F2_WinW_Sill", new Vector3(-5.3f, 4.3f, -5.0f), new Vector3(3.0f, 0.6f, 0.45f), p.Wall);
            CreateStaticBox(root.transform, "Wall_South_F2_WinW_Head", new Vector3(-5.3f, 7.4f, -5.0f), new Vector3(3.0f, 1.2f, 0.45f), p.Wall);
            CreateStaticBox(root.transform, "Wall_South_F2_Center", new Vector3(-0.7f, 6.0f, -5.0f), new Vector3(6.2f, 4.0f, 0.45f), p.Wall);
            CreateStaticBox(root.transform, "Wall_South_F2_BalconyHead", new Vector3(3.7f, 7.4f, -5.0f), new Vector3(2.6f, 1.2f, 0.45f), p.Wall);
            CreateStaticBox(root.transform, "Wall_South_F2_FarE", new Vector3(5.25f, 6.0f, -5.0f), new Vector3(0.5f, 4.0f, 0.45f), p.Wall);

            // Protruding South Balcony / Canopy (X = +1.8..+6.6, Z = -7.2..-5.0, Y = 3.9) above Trampoline
            CreateStaticBox(root.transform, "SouthBalcony_Slab", new Vector3(4.2f, 3.9f, -6.1f), new Vector3(4.8f, 0.2f, 2.2f), p.Floor);
            CreateStaticBox(root.transform, "SouthBalcony_RailW", new Vector3(1.88f, 4.35f, -6.1f), new Vector3(0.16f, 0.7f, 2.2f), p.Beam);
            CreateStaticBox(root.transform, "SouthBalcony_RailE", new Vector3(6.52f, 4.35f, -6.1f), new Vector3(0.16f, 0.7f, 2.2f), p.Beam);
            CreateStaticBox(root.transform, "SouthBalcony_CurbS", new Vector3(4.2f, 4.12f, -7.12f), new Vector3(4.8f, 0.24f, 0.16f), p.Beam);
            CreateStaticBox(root.transform, "SouthBalcony_PostW", new Vector3(2.0f, 1.95f, -7.0f), new Vector3(0.24f, 3.9f, 0.24f), p.Beam);
            CreateStaticBox(root.transform, "SouthBalcony_PostE", new Vector3(6.4f, 1.95f, -7.0f), new Vector3(0.24f, 3.9f, 0.24f), p.Beam);

            // 5. Interior Arches, Atrium Columns & Half-Partitions
            CreateStaticBox(root.transform, "Atrium_Col_SW", new Vector3(-2.5f, 2.0f, -0.5f), new Vector3(0.36f, 4.0f, 0.36f), p.Beam);
            CreateStaticBox(root.transform, "Atrium_Col_SE", new Vector3(2.5f, 2.0f, -0.5f), new Vector3(0.36f, 4.0f, 0.36f), p.Beam);
            CreateStaticBox(root.transform, "Atrium_Col_NW", new Vector3(-2.5f, 2.0f, 5.5f), new Vector3(0.36f, 4.0f, 0.36f), p.Beam);
            CreateStaticBox(root.transform, "Atrium_Col_NE", new Vector3(2.5f, 2.0f, 5.5f), new Vector3(0.36f, 4.0f, 0.36f), p.Beam);

            // Interior Wing Arch Divider (X = +5.5, Z = -2.0..+9.5) with wide arches
            CreateStaticBox(root.transform, "WingArch_Pillar_S", new Vector3(5.5f, 2.0f, -1.0f), new Vector3(0.35f, 4.0f, 2.0f), p.Wall);
            CreateStaticBox(root.transform, "WingArch_Pillar_Mid", new Vector3(5.5f, 2.0f, 4.5f), new Vector3(0.35f, 4.0f, 3.0f), p.Wall);
            CreateStaticBox(root.transform, "WingArch_Lintel_S", new Vector3(5.5f, 3.45f, 1.5f), new Vector3(0.35f, 1.1f, 3.0f), p.Wall);
            CreateStaticBox(root.transform, "WingArch_Lintel_N", new Vector3(5.5f, 3.45f, 7.75f), new Vector3(0.35f, 1.1f, 3.5f), p.Wall);

            // Low half-partition on F1
            CreateStaticBox(root.transform, "HalfPartition_Living", new Vector3(-4.2f, 0.65f, -0.5f), new Vector3(3.0f, 1.3f, 0.25f), p.Wood);

            // 6. Floor 2 Structural Beams (strictly below floor slabs: Y = 3.54..3.80, zero Z-fighting) & Modular Burnable Floor Grid (Y = 3.80..4.00)
            CreateStaticBox(root.transform, "Floor2_Beam_SouthEdge", new Vector3(-2.0f, 3.67f, -0.5f), new Vector3(14.5f, 0.26f, 0.26f), p.Beam);
            CreateStaticBox(root.transform, "Floor2_Beam_NorthEdge", new Vector3(-2.0f, 3.67f, 5.5f), new Vector3(14.5f, 0.26f, 0.26f), p.Beam);
            CreateStaticBox(root.transform, "Floor2_Beam_AtriumW", new Vector3(-2.5f, 3.67f, 2.5f), new Vector3(0.26f, 0.26f, 14.0f), p.Beam);
            CreateStaticBox(root.transform, "Floor2_Beam_AtriumE", new Vector3(2.5f, 3.67f, 2.5f), new Vector3(0.26f, 0.26f, 14.0f), p.Beam);
            CreateStaticBox(root.transform, "Floor2_Beam_WestMid", new Vector3(-6.0f, 3.67f, 2.5f), new Vector3(0.26f, 0.26f, 14.0f), p.Beam);
            CreateStaticBox(root.transform, "Floor2_Beam_NorthWing_Mid", new Vector3(-4.0f, 3.67f, 13.5f), new Vector3(15.5f, 0.26f, 0.26f), p.Beam);
            CreateStaticBox(root.transform, "Floor2_Beam_NorthWing_Study", new Vector3(0.0f, 3.67f, 13.5f), new Vector3(0.26f, 0.26f, 7.5f), p.Beam);

            // South Band (Z = -5.0..-0.5, 5 modular burnable panels)
            for (int col = 0; col < 5; col++)
            {
                float x = -8.0f + col * 3.0f;
                BuildBurnableStructureBlock(root.transform, $"Floor2_South_{col + 1}", StructureBlockKind.FloorPanel, false, new Vector3(x, 3.9f, -2.75f), new Vector3(3.0f, 0.2f, 4.5f), 1800, "Collapsed South Floor", p);
            }

            // Middle Band (Z = -0.5..+5.5)
            CreateStaticBox(root.transform, "Floor2_Mid_FarW", new Vector3(-8.5f, 3.9f, 2.5f), new Vector3(2.0f, 0.2f, 6.0f), p.Floor);
            CreateStaticBox(root.transform, "Floor2_Mid_W_South", new Vector3(-6.0f, 3.9f, 0.25f), new Vector3(3.0f, 0.2f, 1.5f), p.Floor);
            CreateStaticBox(root.transform, "Floor2_Mid_W_North", new Vector3(-6.0f, 3.9f, 4.75f), new Vector3(3.0f, 0.2f, 1.5f), p.Floor);
            BuildBurnableStructureBlock(root.transform, "Floor2_AtriumWalk_W_S", StructureBlockKind.FloorPanel, false, new Vector3(-3.5f, 3.9f, 1.0f), new Vector3(2.0f, 0.2f, 3.0f), 1600, "Collapsed Atrium Walk", p);
            BuildBurnableStructureBlock(root.transform, "Floor2_AtriumWalk_W_N", StructureBlockKind.FloorPanel, false, new Vector3(-3.5f, 3.9f, 4.0f), new Vector3(2.0f, 0.2f, 3.0f), 1600, "Collapsed Atrium Walk", p);
            CreateStaticBox(root.transform, "Floor2_BridgeFlank_W", new Vector3(-2.0f, 3.9f, 2.4f), new Vector3(1.0f, 0.2f, 2.8f), p.Floor);
            CreateStaticBox(root.transform, "Floor2_BridgeFlank_E", new Vector3(2.0f, 3.9f, 2.4f), new Vector3(1.0f, 0.2f, 2.8f), p.Floor);
            BuildBurnableStructureBlock(root.transform, "Floor2_AtriumWalk_E_S", StructureBlockKind.FloorPanel, false, new Vector3(4.0f, 3.9f, 1.0f), new Vector3(3.0f, 0.2f, 3.0f), 1600, "Collapsed Atrium Walk", p);
            BuildBurnableStructureBlock(root.transform, "Floor2_AtriumWalk_E_N", StructureBlockKind.FloorPanel, false, new Vector3(4.0f, 3.9f, 4.0f), new Vector3(3.0f, 0.2f, 3.0f), 1600, "Collapsed Atrium Walk", p);

            // Atrium railings along bridge & edges (visual + low guard)
            CreateStaticBox(root.transform, "BridgeRail_S_L", new Vector3(-2.0f, 4.35f, 1.05f), new Vector3(1.0f, 0.7f, 0.1f), p.Beam);
            CreateStaticBox(root.transform, "BridgeRail_S_R", new Vector3(2.0f, 4.35f, 1.05f), new Vector3(1.0f, 0.7f, 0.1f), p.Beam);
            CreateStaticBox(root.transform, "BridgeRail_N_L", new Vector3(-2.0f, 4.35f, 3.75f), new Vector3(1.0f, 0.7f, 0.1f), p.Beam);
            CreateStaticBox(root.transform, "BridgeRail_N_R", new Vector3(2.0f, 4.35f, 3.75f), new Vector3(1.0f, 0.7f, 0.1f), p.Beam);

            // North Band (Z = +5.5..+9.5, 5 modular burnable panels)
            for (int col = 0; col < 5; col++)
            {
                float x = -8.0f + col * 3.0f;
                BuildBurnableStructureBlock(root.transform, $"Floor2_North_{col + 1}", StructureBlockKind.FloorPanel, false, new Vector3(x, 3.9f, 7.5f), new Vector3(3.0f, 0.2f, 4.0f), 1800, "Collapsed North Gallery", p);
            }

            // East Wing Floor 2 (X = +5.5..+11.5, Z = -2.0..+9.5)
            CreateStaticBox(root.transform, "Floor2_EastWing_S", new Vector3(8.5f, 3.9f, -0.5f), new Vector3(6.0f, 0.2f, 3.0f), p.Floor);
            BuildBurnableStructureBlock(root.transform, "Floor2_EastWing_HoleS", StructureBlockKind.FloorPanel, false, new Vector3(7.0f, 3.9f, 1.75f), new Vector3(3.0f, 0.2f, 1.5f), 1400, "Collapsed Bedroom Floor", p);
            BuildBurnableStructureBlock(root.transform, "Floor2_EastWing_HoleN", StructureBlockKind.FloorPanel, false, new Vector3(7.0f, 3.9f, 5.95f), new Vector3(3.0f, 0.2f, 0.9f), 1400, "Collapsed Bedroom Floor", p);
            CreateStaticBox(root.transform, "Floor2_EastWing_Landing", new Vector3(8.5f, 3.9f, 7.95f), new Vector3(6.0f, 0.2f, 3.1f), p.Floor);

            // 7. 4 BreakableFloorSections inside real floor openings (Atrium bridge supports Hydro-Parkour breach)
            BuildBurnableStructureBlock(root.transform, "BreakableBridge_Atrium", StructureBlockKind.BridgePlank, true, new Vector3(0.0f, 3.9f, 2.4f), new Vector3(3.0f, 0.2f, 2.8f), 2200, "Collapsed Atrium Bridge", p);
            BuildBurnableStructureBlock(root.transform, "BreakableFloor_KidsRoom", StructureBlockKind.FloorPanel, false, new Vector3(-6.0f, 3.9f, 2.5f), new Vector3(3.0f, 0.2f, 3.0f), 2400, "Collapsed Kids Room Floor", p);
            BuildBurnableStructureBlock(root.transform, "BreakableFloor_MasterBedroom", StructureBlockKind.FloorPanel, false, new Vector3(7.0f, 3.9f, 4.0f), new Vector3(3.0f, 0.2f, 3.0f), 2400, "Collapsed Bedroom Floor", p);
            BuildBurnableStructureBlock(root.transform, "BreakableFloor_StudyToBoiler", StructureBlockKind.FloorPanel, false, new Vector3(5.5f, 3.9f, 13.5f), new Vector3(3.0f, 0.2f, 3.0f), 2600, "Collapsed Study Floor", p);

            // North Expansion Wing (Z = 9.5 .. 17.5, X = -12.0 .. +14.0): Expanded Kitchen/Boiler on 1F, Study + Loft Mezzanine on 2F
            CreateStaticBox(root.transform, "Floor1_NorthWing", new Vector3(1.0f, -0.25f, 13.5f), new Vector3(26.0f, 0.5f, 8.0f), p.Floor);
            CreateStaticBox(root.transform, "Floor2_NorthWing_FarW", new Vector3(-8.0f, 3.9f, 13.5f), new Vector3(8.0f, 0.2f, 8.0f), p.Floor);
            BuildBurnableStructureBlock(root.transform, "Floor2_NorthWing_StudySW", StructureBlockKind.FloorPanel, false, new Vector3(-2.0f, 3.9f, 11.5f), new Vector3(4.0f, 0.2f, 4.0f), 1800, "Collapsed Study Floor", p);
            BuildBurnableStructureBlock(root.transform, "Floor2_NorthWing_StudyNW", StructureBlockKind.FloorPanel, false, new Vector3(-2.0f, 3.9f, 15.5f), new Vector3(4.0f, 0.2f, 4.0f), 1800, "Collapsed Study Floor", p);
            BuildBurnableStructureBlock(root.transform, "Floor2_NorthWing_StudySE", StructureBlockKind.FloorPanel, false, new Vector3(2.0f, 3.9f, 11.5f), new Vector3(4.0f, 0.2f, 4.0f), 1800, "Collapsed Study Floor", p);
            BuildBurnableStructureBlock(root.transform, "Floor2_NorthWing_StudyNE", StructureBlockKind.FloorPanel, false, new Vector3(2.0f, 3.9f, 15.5f), new Vector3(4.0f, 0.2f, 4.0f), 1800, "Collapsed Study Floor", p);
            CreateStaticBox(root.transform, "Floor2_NorthWing_N", new Vector3(5.5f, 3.9f, 16.25f), new Vector3(3.0f, 0.2f, 2.5f), p.Floor);
            CreateStaticBox(root.transform, "Floor2_NorthWing_S", new Vector3(5.5f, 3.9f, 10.75f), new Vector3(3.0f, 0.2f, 2.5f), p.Floor);
            CreateStaticBox(root.transform, "Roof_NorthWing", new Vector3(1.0f, 8.25f, 13.5f), new Vector3(26.4f, 0.5f, 8.4f), p.Beam);
            CreateStaticBox(root.transform, "Wall_NorthWing_N", new Vector3(1.0f, 4.0f, 17.6f), new Vector3(26.4f, 8.0f, 0.45f), p.Wall);
            CreateStaticBox(root.transform, "Wall_NorthWing_W", new Vector3(-12.0f, 4.0f, 13.5f), new Vector3(0.45f, 8.0f, 8.2f), p.Wall);
            CreateStaticBox(root.transform, "Wall_NorthWing_E", new Vector3(14.0f, 4.0f, 13.5f), new Vector3(0.45f, 8.0f, 8.2f), p.Wall);
            // Side Loft Mezzanine over Boiler Room (Y = 5.3 -> top 5.4, 2.6m ceiling clearance) + wide ramp
            CreateStaticBox(root.transform, "Loft_Mezzanine_Slab", new Vector3(10.5f, 5.3f, 14.5f), new Vector3(6.2f, 0.2f, 5.2f), p.Floor);
            CreateStaticBox(root.transform, "Loft_Mezzanine_Rail", new Vector3(7.5f, 5.8f, 13.2f), new Vector3(0.18f, 0.9f, 2.6f), p.Beam);
            GameObject loftRamp = CreateStaticBox(root.transform, "Loft_Access_Ramp", new Vector3(6.0f, 4.65f, 15.6f), new Vector3(3.2f, 0.2f, 2.2f), p.BreakableWood);
            loftRamp.transform.localRotation = Quaternion.Euler(0f, 0f, 26f);

            // 8. Interior Stairs Ramp in East Wing (X = 10.0, Z = 0.8..6.2, Y = 0.0..4.0)
            GameObject ramp = CreateStaticBox(root.transform, "InteriorStairsRamp", new Vector3(10.0f, 1.90f, 3.57f), new Vector3(2.4f, 0.25f, 6.75f), p.Counter);
            ramp.transform.localRotation = Quaternion.Euler(-36.53f, 0f, 0f);
            for (int s = 0; s < 12; s++)
            {
                float frac = (s + 0.5f) / 12f;
                GameObject step = GameObject.CreatePrimitive(PrimitiveType.Cube);
                step.name = $"StairTread_{s + 1}";
                Object.DestroyImmediate(step.GetComponent<Collider>());
                step.transform.SetParent(root.transform, false);
                step.transform.localPosition = new Vector3(10.0f, frac * 4.0f - 0.1f, 0.8f + frac * 5.4f);
                step.transform.localScale = new Vector3(2.35f, 0.18f, 0.45f);
                step.GetComponent<Renderer>().sharedMaterial = p.Wood;
                step.isStatic = true;
            }
            CreateStaticBox(root.transform, "StairwellRailing", new Vector3(8.55f, 4.45f, 3.5f), new Vector3(0.14f, 0.9f, 5.4f), p.Beam);

            // Roof beams
            CreateStaticBox(root.transform, "RoofBeam_1", new Vector3(-2.0f, 7.8f, -1.5f), new Vector3(14.5f, 0.36f, 0.36f), p.Beam);
            CreateStaticBox(root.transform, "RoofBeam_2", new Vector3(-2.0f, 7.8f, 5.5f), new Vector3(14.5f, 0.36f, 0.36f), p.Beam);

            // Fixed kitchen counter on Floor 1 West
            CreateStaticBox(root.transform, "KitchenCounter_Main", new Vector3(-6.8f, 0.55f, 4.2f), new Vector3(3.6f, 1.1f, 1.0f), p.Counter);

            SetLayerRecursiveKeepProps(root, GameLayers.Environment);
            return root;
        }

        private static Transform BuildFireTruck(Transform envParent, MaterialPalette p)
        {
            GameObject truck = new GameObject("FireTruck");
            truck.transform.SetParent(envParent, false);
            truck.transform.position = new Vector3(-6.2f, 0f, -13.2f);
            truck.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            CreateStaticBox(truck.transform, "TruckBody", new Vector3(0f, 1.15f, -0.4f), new Vector3(2.4f, 1.65f, 4.6f), p.HydrantRed);
            CreateStaticBox(truck.transform, "TruckCab", new Vector3(0f, 1.05f, 2.8f), new Vector3(2.3f, 1.45f, 1.7f), p.HydrantRed);
            CreateStaticBox(truck.transform, "TruckWindshield", new Vector3(0f, 1.3f, 3.66f), new Vector3(2.0f, 0.65f, 0.08f), p.VisorDark);
            CreateStaticBox(truck.transform, "TruckBumper", new Vector3(0f, 0.42f, 3.75f), new Vector3(2.45f, 0.25f, 0.22f), p.Metal);

            // Roof ladder on truck
            CreateStaticBox(truck.transform, "TruckRoofLadder_L", new Vector3(-0.35f, 2.06f, -0.4f), new Vector3(0.08f, 0.12f, 4.2f), p.Metal);
            CreateStaticBox(truck.transform, "TruckRoofLadder_R", new Vector3(0.35f, 2.06f, -0.4f), new Vector3(0.08f, 0.12f, 4.2f), p.Metal);

            // Lightbar beacons + Point Lights + FireTruckBeaconFlasher
            GameObject beaconRedGo = CreateStaticBox(truck.transform, "Beacon_Red", new Vector3(-0.55f, 1.88f, 2.8f), new Vector3(0.45f, 0.22f, 0.35f), p.BeaconRed);
            GameObject beaconBlueGo = CreateStaticBox(truck.transform, "Beacon_Blue", new Vector3(0.55f, 1.88f, 2.8f), new Vector3(0.45f, 0.22f, 0.35f), p.BeaconBlue);

            GameObject redLightGo = new GameObject("BeaconLight_Red");
            redLightGo.transform.SetParent(truck.transform, false);
            redLightGo.transform.localPosition = new Vector3(-0.55f, 2.25f, 2.8f);
            Light redLight = redLightGo.AddComponent<Light>();
            redLight.type = LightType.Point;
            redLight.color = new Color(1.0f, 0.16f, 0.14f);
            redLight.intensity = 6f;
            redLight.range = 10f;
            redLight.shadows = LightShadows.None;

            GameObject blueLightGo = new GameObject("BeaconLight_Blue");
            blueLightGo.transform.SetParent(truck.transform, false);
            blueLightGo.transform.localPosition = new Vector3(0.55f, 2.25f, 2.8f);
            Light blueLight = blueLightGo.AddComponent<Light>();
            blueLight.type = LightType.Point;
            blueLight.color = new Color(0.18f, 0.48f, 1.0f);
            blueLight.intensity = 6f;
            blueLight.range = 10f;
            blueLight.shadows = LightShadows.None;

            FireTruckBeaconFlasher flasher = truck.AddComponent<FireTruckBeaconFlasher>();
            flasher.SetReferences(
                redLight,
                blueLight,
                beaconRedGo.GetComponent<Renderer>(),
                beaconBlueGo.GetComponent<Renderer>());

            // Wheels
            Vector3[] wheelOffsets =
            {
                new Vector3(-1.18f, 0.45f, -1.8f),
                new Vector3(1.18f, 0.45f, -1.8f),
                new Vector3(-1.18f, 0.45f, 2.4f),
                new Vector3(1.18f, 0.45f, 2.4f)
            };
            for (int i = 0; i < wheelOffsets.Length; i++)
            {
                GameObject wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                wheel.name = $"Wheel_{i + 1}";
                wheel.transform.SetParent(truck.transform, false);
                wheel.transform.localPosition = wheelOffsets[i];
                wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                wheel.transform.localScale = new Vector3(0.9f, 0.16f, 0.9f);
                wheel.GetComponent<Renderer>().sharedMaterial = p.HoseRubber;
                wheel.isStatic = true;
            }

            // Hose reel & anchor on north-facing side of truck
            GameObject reel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            reel.name = "HoseReelOutlet";
            reel.transform.SetParent(truck.transform, false);
            reel.transform.localPosition = new Vector3(-1.28f, 0.95f, 0.4f);
            reel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            reel.transform.localScale = new Vector3(0.42f, 0.16f, 0.42f);
            reel.GetComponent<Renderer>().sharedMaterial = p.Brass;
            reel.isStatic = true;

            GameObject anchor = new GameObject("TruckHoseAnchor");
            anchor.transform.SetParent(truck.transform, false);
            anchor.transform.localPosition = new Vector3(-1.46f, 0.95f, 0.4f);
            return anchor.transform;
        }

        private static void BuildEvacuationZonePad(MaterialPalette p)
        {
            GameObject pad = new GameObject("EvacuationZonePad");
            pad.transform.position = new Vector3(-1.2f, 0.015f, -13.2f);
            pad.AddComponent<EvacuationZonePad>();

            CreateVisualTrim(pad.transform, "PadBase", Vector3.zero, new Vector3(3.8f, 0.02f, 3.8f), p.Asphalt);
            CreateVisualTrim(pad.transform, "Border_N", new Vector3(0f, 0.012f, 1.82f), new Vector3(3.8f, 0.02f, 0.16f), p.EvacPadYellow);
            CreateVisualTrim(pad.transform, "Border_S", new Vector3(0f, 0.012f, -1.82f), new Vector3(3.8f, 0.02f, 0.16f), p.EvacPadYellow);
            CreateVisualTrim(pad.transform, "Border_W", new Vector3(-1.82f, 0.012f, 0f), new Vector3(0.16f, 0.02f, 3.8f), p.EvacPadYellow);
            CreateVisualTrim(pad.transform, "Border_E", new Vector3(1.82f, 0.012f, 0f), new Vector3(0.16f, 0.02f, 3.8f), p.EvacPadYellow);
            CreateVisualTrim(pad.transform, "Cross_H", new Vector3(0f, 0.014f, 0f), new Vector3(1.6f, 0.02f, 0.35f), p.EvacPadYellow);
            CreateVisualTrim(pad.transform, "Cross_V", new Vector3(0f, 0.014f, 0f), new Vector3(0.35f, 0.02f, 1.6f), p.EvacPadYellow);

            GameObject triggerGo = new GameObject("EvacTrigger");
            triggerGo.layer = GameLayers.Default;
            triggerGo.transform.SetParent(pad.transform, false);
            triggerGo.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            BoxCollider trig = triggerGo.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.size = new Vector3(3.8f, 2.2f, 3.8f);
            triggerGo.AddComponent<TriggerZoneRelay>();
        }

        private static void BuildBurnableStructureBlock(
            Transform envParent,
            string name,
            StructureBlockKind kind,
            bool waterCanBreakIntact,
            Vector3 pos,
            Vector3 size,
            int blameDollars,
            string blameLabel,
            MaterialPalette p)
        {
            GameObject blockGo = new GameObject(name);
            blockGo.layer = GameLayers.Environment;
            blockGo.transform.SetParent(envParent, false);
            blockGo.transform.position = pos;

            BoxCollider col = blockGo.AddComponent<BoxCollider>();
            col.size = size;

            Material intactMat = kind == StructureBlockKind.PartitionWall
                ? p.BurnableWall
                : (kind == StructureBlockKind.FloorPanel || kind == StructureBlockKind.BridgePlank)
                    ? p.BurnableFloor
                    : p.BreakableWood;

            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = "IntactPanel";
            Object.DestroyImmediate(visual.GetComponent<Collider>());
            visual.transform.SetParent(blockGo.transform, false);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localScale = size;
            MeshRenderer rend = visual.GetComponent<Renderer>() as MeshRenderer;
            rend.sharedMaterial = intactMat;
            visual.layer = GameLayers.Environment;

            ParticleSystem charSmokePs = CreateParticleSystem(
                blockGo.transform,
                "CharSmoke",
                Vector3.zero,
                p.SoftParticle,
                new Color(0.20f, 0.18f, 0.18f, 0.55f),
                0.45f,
                0.95f,
                1.2f,
                1.4f,
                14f,
                10f,
                playOnAwake: false,
                loop: true);
            var charMain = charSmokePs.main;
            charMain.maxParticles = 36;
            var charShape = charSmokePs.shape;
            charShape.enabled = true;
            charShape.shapeType = ParticleSystemShapeType.Box;
            charShape.scale = new Vector3(
                Mathf.Max(0.45f, size.x * 0.85f),
                Mathf.Max(0.25f, size.y * 0.65f),
                Mathf.Max(0.45f, size.z * 0.85f));

            ParticleSystem blockFirePs = CreateParticleSystem(
                blockGo.transform,
                "BlockFire",
                new Vector3(0f, Mathf.Min(0.35f, size.y * 0.15f), 0f),
                p.SoftParticle,
                new Color(1.0f, 0.45f, 0.08f, 0.90f),
                0.42f,
                0.85f,
                1.9f,
                0.55f,
                26f,
                26f,
                playOnAwake: false,
                loop: true);
            var fireMain = blockFirePs.main;
            fireMain.maxParticles = 48;
            var fireShape = blockFirePs.shape;
            fireShape.enabled = true;
            fireShape.shapeType = ParticleSystemShapeType.Box;
            fireShape.scale = new Vector3(
                Mathf.Max(0.45f, size.x * 0.85f),
                Mathf.Max(0.25f, size.y * 0.65f),
                Mathf.Max(0.45f, size.z * 0.85f));

            ParticleSystem breakPs = CreateParticleSystem(
                blockGo.transform,
                "BreakSplinters",
                Vector3.zero,
                p.SoftParticle,
                new Color(0.75f, 0.54f, 0.32f, 0.95f),
                0.15f,
                0.35f,
                4.5f,
                0.6f,
                85f,
                45f,
                playOnAwake: false,
                loop: false);

            var emission = breakPs.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 20) });

            Rigidbody[] debris = new Rigidbody[3];
            for (int i = 0; i < debris.Length; i++)
            {
                GameObject plank = GameObject.CreatePrimitive(PrimitiveType.Cube);
                plank.name = $"Debris_{i + 1}";
                plank.layer = GameLayers.InteractableProp;
                plank.transform.SetParent(blockGo.transform, false);
                float ox = ((i % 2) == 0 ? -0.22f : 0.22f) * Mathf.Max(0.4f, size.x);
                float oz = (i < 2 ? -0.22f : 0.22f) * Mathf.Max(0.4f, size.z);
                plank.transform.localPosition = new Vector3(ox, 0f, oz);
                plank.transform.localScale = new Vector3(
                    Mathf.Clamp(size.x * 0.38f, 0.18f, 0.85f),
                    Mathf.Clamp(size.y * 0.38f, 0.12f, 0.65f),
                    Mathf.Clamp(size.z * 0.38f, 0.18f, 0.85f));
                plank.GetComponent<Renderer>().sharedMaterial = p.BreakableWood;

                Rigidbody rb = plank.AddComponent<Rigidbody>();
                rb.mass = 5f;
                rb.isKinematic = false;
                rb.useGravity = true;
                plank.SetActive(false);
                debris[i] = rb;
            }

            GameObject emberPile = new GameObject("FallenEmberPile");
            emberPile.layer = GameLayers.Fire;
            emberPile.transform.SetParent(blockGo.transform, false);
            SphereCollider emberCollider = emberPile.AddComponent<SphereCollider>();
            emberCollider.isTrigger = true;
            emberCollider.radius = 1.25f;
            emberCollider.enabled = false;
            for (int e = 0; e < 3; e++)
            {
                GameObject chunk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                chunk.name = $"EmberChunk_{e + 1}";
                Object.DestroyImmediate(chunk.GetComponent<Collider>());
                chunk.layer = GameLayers.WaterIgnore;
                chunk.transform.SetParent(emberPile.transform, false);
                float angle = e * 120f * Mathf.Deg2Rad;
                chunk.transform.localPosition = new Vector3(Mathf.Cos(angle) * 0.22f, 0.04f, Mathf.Sin(angle) * 0.22f);
                chunk.transform.localRotation = Quaternion.Euler(10f * e, 35f * e, 8f);
                chunk.transform.localScale = new Vector3(0.45f, 0.14f, 0.28f);
                chunk.GetComponent<Renderer>().sharedMaterial = p.BreakableWood;
            }
            emberPile.SetActive(false);

            float intactHealth = (kind == StructureBlockKind.PartitionWall || kind == StructureBlockKind.FloorPanel)
                ? 220f
                : 110f;

            BurnableStructureBlock block = blockGo.AddComponent<BurnableStructureBlock>();
            block.ConfigureEditor(
                kind,
                waterCanBreakIntact,
                intactHealth,
                blameDollars,
                blameLabel,
                col,
                new[] { rend },
                debris,
                charSmokePs,
                breakPs,
                blockFirePs,
                emberPile,
                emberCollider);
        }

        private static void BuildLadder(MaterialPalette p)
        {
            // External ladder leaning onto West Terrace (X = -12.0, Y = 4.0)
            GameObject ladderGo = new GameObject("ClimbableLadder_West");
            ladderGo.transform.position = new Vector3(-12.22f, 0f, 3.25f);
            ladderGo.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            GameObject visualRoot = new GameObject("VisualRoot");
            visualRoot.layer = GameLayers.Environment;
            visualRoot.transform.SetParent(ladderGo.transform, false);

            CreateStaticBox(visualRoot.transform, "Rail_L", new Vector3(-0.42f, 2.25f, 0f), new Vector3(0.09f, 4.5f, 0.09f), p.Metal);
            CreateStaticBox(visualRoot.transform, "Rail_R", new Vector3(0.42f, 2.25f, 0f), new Vector3(0.09f, 4.5f, 0.09f), p.Metal);

            for (int r = 0; r < 10; r++)
            {
                float y = 0.4f + r * 0.42f;
                CreateVisualTrim(visualRoot.transform, $"Rung_{r + 1}", new Vector3(0f, y, 0f), new Vector3(0.84f, 0.06f, 0.06f), p.Brass);
            }
            SetLayerRecursive(visualRoot, GameLayers.Environment);

            GameObject triggerGo = new GameObject("ClimbTrigger");
            triggerGo.layer = GameLayers.Default;
            triggerGo.transform.SetParent(ladderGo.transform, false);
            triggerGo.transform.localPosition = new Vector3(0f, 2.65f, -0.35f);
            BoxCollider trig = triggerGo.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.size = new Vector3(1.25f, 5.1f, 0.9f);
            triggerGo.AddComponent<TriggerZoneRelay>();

            ClimbableLadder ladder = ladderGo.AddComponent<ClimbableLadder>();
            SerializedObject so = new SerializedObject(ladder);
            so.FindProperty("visualRoot").objectReferenceValue = visualRoot.transform;
            so.FindProperty("exitNormalLocal").vector3Value = Vector3.back;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildTrampoline(MaterialPalette p)
        {
            GameObject trampGo = new GameObject("TrampolineBouncePad");
            trampGo.transform.position = new Vector3(4.2f, 0f, -8.8f);

            GameObject frame = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            frame.name = "TrampolineFrame";
            frame.layer = GameLayers.Environment;
            frame.transform.SetParent(trampGo.transform, false);
            frame.transform.localPosition = new Vector3(0f, 0.18f, 0f);
            frame.transform.localScale = new Vector3(2.45f, 0.18f, 2.45f);
            frame.GetComponent<Renderer>().sharedMaterial = p.Metal;

            GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pad.name = "PadVisual";
            pad.layer = GameLayers.Environment;
            pad.transform.SetParent(trampGo.transform, false);
            pad.transform.localPosition = new Vector3(0f, 0.36f, 0f);
            pad.transform.localScale = new Vector3(2.15f, 0.09f, 2.15f);
            pad.GetComponent<Renderer>().sharedMaterial = p.TrampolineBlue;

            GameObject triggerGo = new GameObject("BounceTrigger");
            triggerGo.layer = GameLayers.Default;
            triggerGo.transform.SetParent(trampGo.transform, false);
            triggerGo.transform.localPosition = new Vector3(0f, 0.72f, 0f);
            BoxCollider trig = triggerGo.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.size = new Vector3(2.1f, 0.7f, 2.1f);
            triggerGo.AddComponent<TriggerZoneRelay>();

            TrampolineBouncePad bouncePad = trampGo.AddComponent<TrampolineBouncePad>();
            SerializedObject so = new SerializedObject(bouncePad);
            so.FindProperty("padVisual").objectReferenceValue = pad.transform;
            so.FindProperty("bounceTrigger").objectReferenceValue = trig;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateVisualTrim(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static void SetLayerRecursiveKeepProps(GameObject root, int defaultEnvLayer)
        {
            if (root.layer != GameLayers.InteractableProp &&
                root.layer != GameLayers.Fire &&
                root.layer != GameLayers.WaterIgnore)
            {
                root.layer = defaultEnvLayer;
            }
            for (int i = 0; i < root.transform.childCount; i++)
            {
                SetLayerRecursiveKeepProps(root.transform.GetChild(i).gameObject, defaultEnvLayer);
            }
        }

        private static GameObject CreateStaticBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.isStatic = true;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static void BuildSafetyBoundaries(Transform envParent)
        {
            GameObject boundsRoot = new GameObject("SafetyBoundaries");
            boundsRoot.layer = GameLayers.Environment;
            boundsRoot.transform.SetParent(envParent, false);

            CreateInvisibleBoundary(boundsRoot.transform, "SafetyBoundary_N", new Vector3(0f, 9f, 21.0f), new Vector3(48f, 18f, 0.5f));
            CreateInvisibleBoundary(boundsRoot.transform, "SafetyBoundary_S", new Vector3(0f, 9f, -25.0f), new Vector3(48f, 18f, 0.5f));
            CreateInvisibleBoundary(boundsRoot.transform, "SafetyBoundary_E", new Vector3(23.5f, 9f, -2.0f), new Vector3(0.5f, 18f, 47f));
            CreateInvisibleBoundary(boundsRoot.transform, "SafetyBoundary_W", new Vector3(-23.5f, 9f, -2.0f), new Vector3(0.5f, 18f, 47f));
            CreateInvisibleBoundary(boundsRoot.transform, "SafetyBoundary_Ceiling", new Vector3(0f, 18.2f, -2.0f), new Vector3(48f, 0.5f, 47f));
        }

        private static void CreateInvisibleBoundary(Transform parent, string name, Vector3 pos, Vector3 size)
        {
            GameObject go = new GameObject(name);
            go.layer = GameLayers.Environment;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            BoxCollider col = go.AddComponent<BoxCollider>();
            col.size = size;
        }

        private static void CreateGlobalPostProcessVolume()
        {
            EnsureFolder("Assets/_Project", "ScriptableObjects");
            string profilePath = "Assets/_Project/ScriptableObjects/MainGameVolumeProfile.asset";
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
            }

            profile.components.RemoveAll(c => c == null);

            if (!profile.TryGet(out Bloom bloom))
            {
                bloom = profile.Add<Bloom>(true);
            }
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.45f);

            if (!profile.TryGet(out Tonemapping tonemapping))
            {
                tonemapping = profile.Add<Tonemapping>(true);
            }
            tonemapping.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet(out Vignette vignette))
            {
                vignette = profile.Add<Vignette>(true);
            }
            vignette.intensity.Override(0.22f);

            foreach (VolumeComponent comp in profile.components)
            {
                if (comp != null && !EditorUtility.IsPersistent(comp))
                {
                    AssetDatabase.AddObjectToAsset(comp, profile);
                }
            }

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            GameObject volumeGo = new GameObject("Global Volume");
            volumeGo.layer = GameLayers.Default;
            Volume volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.sharedProfile = profile;
        }

        private static FirstPersonMotor BuildPlayer(
            MaterialPalette p,
            out CameraJuiceController cameraJuice,
            out RescueHighlightTracker highlightTracker,
            out HoseInteractor hoseInteractor,
            out Transform holdPivot)
        {
            GameObject playerGo = new GameObject("Player");
            playerGo.layer = GameLayers.Player;
            playerGo.transform.position = new Vector3(0f, 1.0f, -10.0f);
            playerGo.transform.rotation = Quaternion.identity;

            CharacterController cc = playerGo.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = Vector3.zero;
            cc.stepOffset = 0.35f;

            FirstPersonMotor motor = playerGo.AddComponent<FirstPersonMotor>();
            hoseInteractor = playerGo.AddComponent<HoseInteractor>();
            PlayerInteractionController interactionController = playerGo.AddComponent<PlayerInteractionController>();

            GameObject pivotGo = new GameObject("CameraPivot");
            pivotGo.layer = GameLayers.Player;
            pivotGo.transform.SetParent(playerGo.transform, false);
            pivotGo.transform.localPosition = new Vector3(0f, 0.65f, 0f);

            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.layer = GameLayers.Player;
            camGo.transform.SetParent(pivotGo.transform, false);
            camGo.transform.localPosition = Vector3.zero;

            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 120f;
            cam.fieldOfView = 72f;
            UniversalAdditionalCameraData camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.volumeLayerMask |= 1 << GameLayers.Default;
            CreateGlobalPostProcessVolume();
            camGo.AddComponent<AudioListener>();
            cameraJuice = camGo.AddComponent<CameraJuiceController>();
            highlightTracker = camGo.AddComponent<RescueHighlightTracker>();

            GameObject holdGo = new GameObject("HoldPivot");
            holdGo.layer = GameLayers.WaterIgnore;
            holdGo.transform.SetParent(camGo.transform, false);
            holdGo.transform.localPosition = new Vector3(0.34f, -0.26f, 0.62f);
            holdPivot = holdGo.transform;

            GameObject carryGo = new GameObject("CarryHoldPivot");
            carryGo.layer = GameLayers.WaterIgnore;
            carryGo.transform.SetParent(camGo.transform, false);
            carryGo.transform.localPosition = new Vector3(-0.38f, -0.32f, 0.85f);

            SerializedObject motorSo = new SerializedObject(motor);
            motorSo.FindProperty("cameraPivot").objectReferenceValue = pivotGo.transform;
            motorSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject interactorSo = new SerializedObject(hoseInteractor);
            interactorSo.FindProperty("holdPivot").objectReferenceValue = holdPivot;
            interactorSo.FindProperty("cameraTransform").objectReferenceValue = camGo.transform;
            interactorSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject playerInteractSo = new SerializedObject(interactionController);
            playerInteractSo.FindProperty("carryHoldPivot").objectReferenceValue = carryGo.transform;
            playerInteractSo.FindProperty("cameraTransform").objectReferenceValue = camGo.transform;
            playerInteractSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(interactionController);

            // Fire Axe in HoldPivot
            GameObject axeGo = new GameObject("FireAxeTool");
            axeGo.layer = GameLayers.WaterIgnore;
            axeGo.transform.SetParent(holdPivot, false);
            axeGo.transform.localPosition = new Vector3(0.06f, -0.05f, 0.12f);
            axeGo.transform.localRotation = Quaternion.Euler(14f, -12f, 0f);
            FireAxeTool axeTool = axeGo.AddComponent<FireAxeTool>();
            axeTool.ConfigureEditor(camGo.transform, playerGo);

            CreateVisualPart(axeGo.transform, "AxeHandle", PrimitiveType.Cube, new Vector3(0f, 0.12f, 0f), new Vector3(0.045f, 0.56f, 0.045f), Color.white, p.BreakableWood, GameLayers.WaterIgnore, useCustomColor: false);
            CreateVisualPart(axeGo.transform, "AxeHead", PrimitiveType.Cube, new Vector3(0f, 0.36f, 0.08f), new Vector3(0.035f, 0.16f, 0.22f), Color.white, p.VisorDark, GameLayers.WaterIgnore, useCustomColor: false);
            CreateVisualPart(axeGo.transform, "AxeEdge", PrimitiveType.Cube, new Vector3(0f, 0.36f, 0.18f), new Vector3(0.02f, 0.15f, 0.04f), Color.white, p.HydrantRed, GameLayers.WaterIgnore, useCustomColor: false);

            PlayerToolSwitcher switcher = playerGo.AddComponent<PlayerToolSwitcher>();
            switcher.ConfigureEditor(hoseInteractor, axeTool);

            return motor;
        }

        private static HydrantNozzle BuildHydrantNozzle(MaterialPalette p, Transform holdPivot, Transform wallAnchor)
        {
            GameObject nozzleGo = new GameObject("HydrantNozzle");
            nozzleGo.layer = GameLayers.WaterIgnore;
            nozzleGo.transform.position = holdPivot.position;

            CapsuleCollider col = nozzleGo.AddComponent<CapsuleCollider>();
            col.direction = 2;
            col.radius = 0.11f;
            col.height = 0.56f;

            Rigidbody rb = nozzleGo.AddComponent<Rigidbody>();
            rb.mass = 2.5f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            // Nozzle body visual
            GameObject barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            barrel.name = "NozzleBarrel";
            Object.DestroyImmediate(barrel.GetComponent<Collider>());
            barrel.transform.SetParent(nozzleGo.transform, false);
            barrel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            barrel.transform.localScale = new Vector3(0.11f, 0.22f, 0.11f);
            barrel.GetComponent<Renderer>().sharedMaterial = p.HydrantRed;
            barrel.layer = GameLayers.WaterIgnore;

            GameObject brassTip = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            brassTip.name = "NozzleTip";
            Object.DestroyImmediate(brassTip.GetComponent<Collider>());
            brassTip.transform.SetParent(nozzleGo.transform, false);
            brassTip.transform.localPosition = new Vector3(0f, 0f, 0.24f);
            brassTip.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            brassTip.transform.localScale = new Vector3(0.085f, 0.08f, 0.085f);
            brassTip.GetComponent<Renderer>().sharedMaterial = p.Brass;
            brassTip.layer = GameLayers.WaterIgnore;

            GameObject muzzleGo = new GameObject("MuzzlePoint");
            muzzleGo.layer = GameLayers.WaterIgnore;
            muzzleGo.transform.SetParent(nozzleGo.transform, false);
            muzzleGo.transform.localPosition = new Vector3(0f, 0f, 0.34f);

            GameObject backAnchor = new GameObject("HoseBackAnchor");
            backAnchor.layer = GameLayers.WaterIgnore;
            backAnchor.transform.SetParent(nozzleGo.transform, false);
            backAnchor.transform.localPosition = new Vector3(0f, 0f, -0.24f);

            // Water stream line
            GameObject lineGo = new GameObject("WaterStreamLine");
            lineGo.layer = GameLayers.WaterIgnore;
            lineGo.transform.SetParent(nozzleGo.transform, false);
            LineRenderer streamLine = lineGo.AddComponent<LineRenderer>();
            streamLine.sharedMaterial = p.WaterStream;
            streamLine.shadowCastingMode = ShadowCastingMode.Off;
            streamLine.receiveShadows = false;
            streamLine.numCapVertices = 4;

            // Nozzle spray particles
            ParticleSystem nozzlePs = CreateParticleSystem(
                nozzleGo.transform,
                "NozzleDroplets",
                Vector3.forward * 0.34f,
                p.SoftParticle,
                new Color(0.55f, 0.90f, 1f, 0.85f),
                0.08f,
                0.16f,
                6.5f,
                0.35f,
                45f,
                16f,
                playOnAwake: false,
                loop: true);

            // Splash particles at hit point
            ParticleSystem splashPs = CreateParticleSystem(
                nozzleGo.transform,
                "SplashParticles",
                Vector3.zero,
                p.SoftParticle,
                new Color(0.70f, 0.95f, 1f, 0.90f),
                0.14f,
                0.35f,
                3.5f,
                0.35f,
                70f,
                50f,
                playOnAwake: false,
                loop: true);

            WaterStreamEmitter emitter = nozzleGo.AddComponent<WaterStreamEmitter>();
            RogueHoseThruster thruster = nozzleGo.AddComponent<RogueHoseThruster>();
            HydrantNozzle nozzle = nozzleGo.AddComponent<HydrantNozzle>();

            SerializedObject emitterSo = new SerializedObject(emitter);
            emitterSo.FindProperty("muzzlePoint").objectReferenceValue = muzzleGo.transform;
            emitterSo.FindProperty("streamLine").objectReferenceValue = streamLine;
            emitterSo.FindProperty("nozzleParticles").objectReferenceValue = nozzlePs;
            emitterSo.FindProperty("splashParticles").objectReferenceValue = splashPs;
            emitterSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject thrusterSo = new SerializedObject(thruster);
            thrusterSo.FindProperty("muzzlePoint").objectReferenceValue = muzzleGo.transform;
            thrusterSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject nozzleSo = new SerializedObject(nozzle);
            nozzleSo.FindProperty("muzzlePoint").objectReferenceValue = muzzleGo.transform;
            nozzleSo.FindProperty("hoseAttachAnchor").objectReferenceValue = backAnchor.transform;
            nozzleSo.FindProperty("waterEmitter").objectReferenceValue = emitter;
            nozzleSo.FindProperty("rogueThruster").objectReferenceValue = thruster;
            nozzleSo.ApplyModifiedPropertiesWithoutUndo();

            // Hose visual tether from wall hydrant to nozzle back
            GameObject tetherGo = new GameObject("HoseVisualTether");
            LineRenderer tetherLine = tetherGo.AddComponent<LineRenderer>();
            tetherLine.sharedMaterial = p.HoseRubber;
            tetherLine.startWidth = 0.06f;
            tetherLine.endWidth = 0.055f;
            tetherLine.shadowCastingMode = ShadowCastingMode.On;
            HoseVisualTether tether = tetherGo.AddComponent<HoseVisualTether>();
            tether.Configure(wallAnchor, backAnchor.transform, tetherLine);

            return nozzle;
        }

        private static void WireInitialNozzle(HoseInteractor interactor, HydrantNozzle nozzle)
        {
            SerializedObject so = new SerializedObject(interactor);
            so.FindProperty("initialNozzle").objectReferenceValue = nozzle;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildPropsAndCanisters(MaterialPalette p)
        {
            GameObject propsRoot = new GameObject("Props");

            // Large readable landmarks (Sofa, 2 Tables, 2 Cabinets, Stair Barricade Crates, 3 Gas Canisters)
            CreateSofaProp(propsRoot.transform, "Sofa_Living", new Vector3(-2.8f, 0f, -1.8f), 15f, p);
            CreateDeskProp(propsRoot.transform, "Desk_Center", new Vector3(0.4f, 0f, 1.2f), 8f, p);
            CreateDeskProp(propsRoot.transform, "Desk_F2_SouthWest", new Vector3(-6.2f, 4.0f, -2.5f), -12f, p);

            // Filing Cabinets
            CreateBoxProp(propsRoot.transform, "Cabinet_1", new Vector3(-8.4f, 0.75f, -2.0f), new Vector3(0.85f, 1.5f, 0.85f), 26f, 520, p.Metal);
            CreateBoxProp(propsRoot.transform, "Cabinet_F2", new Vector3(-8.4f, 4.75f, 7.6f), new Vector3(0.85f, 1.5f, 0.85f), 26f, 520, p.Metal);

            // Stair Barricade Crates resting on flat landings at bottom/top of East Wing stairs (branch 3 AxeBarricade hook)
            CreateBoxProp(propsRoot.transform, "Crate_Stair_1", new Vector3(9.35f, 0.35f, 0.25f), new Vector3(0.7f, 0.7f, 0.7f), 6f, 160, p.Wood);
            CreateBoxProp(propsRoot.transform, "Crate_Stair_2", new Vector3(10.65f, 0.35f, 0.25f), new Vector3(0.75f, 0.75f, 0.75f), 6.5f, 170, p.Wood);
            CreateBoxProp(propsRoot.transform, "Crate_Stair_3", new Vector3(9.8f, 4.32f, 6.85f), new Vector3(0.8f, 0.6f, 0.6f), 5.5f, 150, p.Wood);

            // 3 Gas Canisters (1 on Floor 1, 2 on Floor 2 near breakable sections)
            CreateGasCanister(propsRoot.transform, "GasCanister_1", new Vector3(1.8f, 0.55f, -1.6f), p);
            CreateGasCanister(propsRoot.transform, "GasCanister_2", new Vector3(-6.0f, 4.55f, 2.5f), p);
            CreateGasCanister(propsRoot.transform, "GasCanister_3", new Vector3(0.9f, 4.55f, 2.0f), p);
        }

        private static void CreateSofaProp(Transform parent, string name, Vector3 floorPos, float yRot, MaterialPalette p)
        {
            GameObject sofa = new GameObject(name);
            sofa.layer = GameLayers.InteractableProp;
            sofa.transform.SetParent(parent, false);
            sofa.transform.position = floorPos + new Vector3(0f, 0.42f, 0f);
            sofa.transform.rotation = Quaternion.Euler(0f, yRot, 0f);

            BoxCollider col = sofa.AddComponent<BoxCollider>();
            col.size = new Vector3(2.4f, 0.82f, 0.95f);

            CreateVisualPart(sofa.transform, "SofaBase", PrimitiveType.Cube, new Vector3(0f, -0.12f, 0f), new Vector3(2.4f, 0.44f, 0.92f), p.AdultCoat, GameLayers.InteractableProp);
            CreateVisualPart(sofa.transform, "SofaBack", PrimitiveType.Cube, new Vector3(0f, 0.24f, -0.35f), new Vector3(2.4f, 0.48f, 0.22f), p.AdultCoat, GameLayers.InteractableProp);
            CreateVisualPart(sofa.transform, "SofaArmL", PrimitiveType.Cube, new Vector3(-1.08f, 0.12f, 0f), new Vector3(0.24f, 0.42f, 0.92f), p.Wood, GameLayers.InteractableProp);
            CreateVisualPart(sofa.transform, "SofaArmR", PrimitiveType.Cube, new Vector3(1.08f, 0.12f, 0f), new Vector3(0.24f, 0.42f, 0.92f), p.Wood, GameLayers.InteractableProp);

            Rigidbody rb = sofa.AddComponent<Rigidbody>();
            rb.mass = 28f;
            AddDamageReporter(sofa, 720);
        }

        private static void CreateDeskProp(Transform parent, string name, Vector3 floorPos, float yRot, MaterialPalette p)
        {
            GameObject desk = GameObject.CreatePrimitive(PrimitiveType.Cube);
            desk.name = name;
            desk.layer = GameLayers.InteractableProp;
            desk.transform.SetParent(parent, false);
            desk.transform.position = floorPos + new Vector3(0f, 0.42f, 0f);
            desk.transform.rotation = Quaternion.Euler(0f, yRot, 0f);
            desk.transform.localScale = new Vector3(1.8f, 0.8f, 0.9f);
            desk.GetComponent<Renderer>().sharedMaterial = p.Wood;

            Rigidbody rb = desk.AddComponent<Rigidbody>();
            rb.mass = 20f;
            AddDamageReporter(desk, 450);
        }

        private static void CreateMonitorProp(Transform parent, string name, Vector3 pos, MaterialPalette p)
        {
            GameObject monitor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            monitor.name = name;
            monitor.layer = GameLayers.InteractableProp;
            monitor.transform.SetParent(parent, false);
            monitor.transform.position = pos + new Vector3(0f, 0.25f, 0f);
            monitor.transform.localScale = new Vector3(0.68f, 0.44f, 0.08f);
            monitor.GetComponent<Renderer>().sharedMaterial = p.Screen;

            Rigidbody rb = monitor.AddComponent<Rigidbody>();
            rb.mass = 4f;
            AddDamageReporter(monitor, 680);
        }

        private static void CreateChairProp(Transform parent, string name, Vector3 floorPos, float yRot, MaterialPalette p)
        {
            GameObject chair = new GameObject(name);
            chair.layer = GameLayers.InteractableProp;
            chair.transform.SetParent(parent, false);
            chair.transform.position = floorPos + new Vector3(0f, 0.45f, 0f);
            chair.transform.rotation = Quaternion.Euler(0f, yRot, 0f);

            BoxCollider col = chair.AddComponent<BoxCollider>();
            col.size = new Vector3(0.6f, 0.9f, 0.6f);

            GameObject seat = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(seat.GetComponent<Collider>());
            seat.transform.SetParent(chair.transform, false);
            seat.transform.localPosition = new Vector3(0f, -0.08f, 0f);
            seat.transform.localScale = new Vector3(0.56f, 0.1f, 0.56f);
            seat.GetComponent<Renderer>().sharedMaterial = p.Metal;
            seat.layer = GameLayers.InteractableProp;

            GameObject back = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(back.GetComponent<Collider>());
            back.transform.SetParent(chair.transform, false);
            back.transform.localPosition = new Vector3(0f, 0.22f, -0.23f);
            back.transform.localScale = new Vector3(0.52f, 0.52f, 0.08f);
            back.GetComponent<Renderer>().sharedMaterial = p.Metal;
            back.layer = GameLayers.InteractableProp;

            GameObject baseCol = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(baseCol.GetComponent<Collider>());
            baseCol.transform.SetParent(chair.transform, false);
            baseCol.transform.localPosition = new Vector3(0f, -0.28f, 0f);
            baseCol.transform.localScale = new Vector3(0.12f, 0.18f, 0.12f);
            baseCol.GetComponent<Renderer>().sharedMaterial = p.HoseRubber;
            baseCol.layer = GameLayers.InteractableProp;

            Rigidbody rb = chair.AddComponent<Rigidbody>();
            rb.mass = 7f;
            AddDamageReporter(chair, 190);
        }

        private static void CreateBoxProp(Transform parent, string name, Vector3 pos, Vector3 scale, float mass, int valueDollars, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = GameLayers.InteractableProp;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;

            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            AddDamageReporter(go, valueDollars);
        }

        private static void CreateGasCanister(Transform parent, string name, Vector3 pos, MaterialPalette p)
        {
            GameObject canister = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            canister.name = name;
            canister.layer = GameLayers.InteractableProp;
            canister.transform.SetParent(parent, false);
            canister.transform.position = pos;
            canister.transform.localScale = new Vector3(0.42f, 0.52f, 0.42f);
            Renderer bodyRend = canister.GetComponent<Renderer>();
            bodyRend.sharedMaterial = p.CanisterRed;

            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(cap.GetComponent<Collider>());
            cap.transform.SetParent(canister.transform, false);
            cap.transform.localPosition = new Vector3(0f, 1.05f, 0f);
            cap.transform.localScale = new Vector3(0.35f, 0.15f, 0.35f);
            cap.GetComponent<Renderer>().sharedMaterial = p.Brass;
            cap.layer = GameLayers.InteractableProp;

            ParticleSystem hissPs = CreateParticleSystem(
                canister.transform,
                "HissParticles",
                new Vector3(0f, 1.15f, 0f),
                p.SoftParticle,
                new Color(1f, 0.92f, 0.55f, 0.9f),
                0.2f,
                0.45f,
                7.5f,
                0.35f,
                18f,
                60f,
                playOnAwake: false,
                loop: true);

            Rigidbody rb = canister.AddComponent<Rigidbody>();
            rb.mass = 8.5f;
            AddDamageReporter(canister, 220);

            GasCanisterProp gasProp = canister.AddComponent<GasCanisterProp>();
            SerializedObject so = new SerializedObject(gasProp);
            so.FindProperty("hissParticles").objectReferenceValue = hissPs;
            so.FindProperty("bodyRenderer").objectReferenceValue = bodyRend;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddDamageReporter(GameObject go, int maxValue)
        {
            PropImpactReporter reporter = go.AddComponent<PropImpactReporter>();
            SerializedObject so = new SerializedObject(reporter);
            so.FindProperty("maxDamageValue").intValue = maxValue;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildFires(MaterialPalette p)
        {
            // Every FireNode and DormantFireSocket is physically parented to a real prop (zero floating fires)
            AttachFireNodeToProp("Desk_Center", "FireNode_1", new Vector3(0f, 0.85f, 0f), p, -5f, dormant: false);
            AttachFireNodeToProp("Kitchen_Island", "FireNode_2", new Vector3(0f, 0.6f, 0f), p, -2f, dormant: false);
            AttachFireNodeToProp("MasterBedroom_Bed", "FireNode_3", new Vector3(0f, 0.5f, 0f), p, 1f, dormant: false);

            AttachFireNodeToProp("LivingRoom_Bookcase", "DormantFireSocket_1", new Vector3(0f, 0.3f, 0f), p, 4f, dormant: true);
            AttachFireNodeToProp("Kids_ToyShelf", "DormantFireSocket_2", new Vector3(0f, 0.3f, 0f), p, 7f, dormant: true);
            AttachFireNodeToProp("Desk_Study", "DormantFireSocket_3", new Vector3(0f, 0.55f, 0f), p, 10f, dormant: true);
            AttachFireNodeToProp("Boiler_HeaterTank", "DormantFireSocket_4", new Vector3(0f, 0.5f, 0f), p, 12.5f, dormant: true);
        }

        private static void AttachFireNodeToProp(string propName, string fireName, Vector3 localPos, MaterialPalette p, float recoveryX, bool dormant)
        {
            GameObject prop = GameObject.Find(propName);
            Transform parent = prop != null ? prop.transform : null;
            Vector3 recoveryPosition = new Vector3(recoveryX, 1.2f, -15.5f);
            CreateFireNode(parent, fireName, localPos, p, dormant, recoveryPosition);
        }

        private static void CreateFireNode(Transform parent, string name, Vector3 pos, MaterialPalette p, bool dormant, Vector3 recoveryPosition)
        {
            GameObject fireGo = new GameObject(name);
            fireGo.layer = GameLayers.Fire;
            if (parent != null)
            {
                fireGo.transform.SetParent(parent, false);
                fireGo.transform.localPosition = pos;
                Vector3 ps = parent.lossyScale;
                fireGo.transform.localScale = new Vector3(
                    ps.x > 0.01f ? 1f / ps.x : 1f,
                    ps.y > 0.01f ? 1f / ps.y : 1f,
                    ps.z > 0.01f ? 1f / ps.z : 1f);
            }
            else
            {
                fireGo.transform.position = pos;
            }

            SphereCollider col = fireGo.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 1.05f;

            ParticleSystem flamePs = CreateParticleSystem(
                fireGo.transform,
                "FireParticles",
                Vector3.zero,
                p.SoftParticle,
                new Color(1.0f, 0.42f, 0.08f, 0.92f),
                0.55f,
                1.0f,
                2.6f,
                0.7f,
                22f,
                28f,
                playOnAwake: true,
                loop: true);

            // Color over lifetime from bright yellow to orange-red
            var colLifetime = flamePs.colorOverLifetime;
            colLifetime.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.92f, 0.35f), 0f),
                    new GradientColorKey(new Color(1f, 0.35f, 0.05f), 0.65f),
                    new GradientColorKey(new Color(0.3f, 0.1f, 0.05f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0.95f, 0f),
                    new GradientAlphaKey(0.8f, 0.6f),
                    new GradientAlphaKey(0f, 1f)
                });
            colLifetime.color = grad;

            ParticleSystem smokePs = CreateParticleSystem(
                fireGo.transform,
                "SmokeParticles",
                new Vector3(0f, 0.55f, 0f),
                p.SoftParticle,
                new Color(0.22f, 0.22f, 0.24f, 0.45f),
                0.65f,
                1.35f,
                1.5f,
                1.6f,
                18f,
                10f,
                playOnAwake: true,
                loop: true);

            ParticleSystem steamPs = CreateParticleSystem(
                fireGo.transform,
                "SteamParticles",
                new Vector3(0f, 0.25f, 0f),
                p.SoftParticle,
                new Color(0.92f, 0.96f, 1.0f, 0.6f),
                0.5f,
                1.1f,
                2.2f,
                0.65f,
                35f,
                24f,
                playOnAwake: false,
                loop: false);

            Light fireLight = null;
            if (!dormant)
            {
                GameObject lightGo = new GameObject("FireLight");
                lightGo.layer = GameLayers.Fire;
                lightGo.transform.SetParent(fireGo.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, 0.6f, 0f);
                fireLight = lightGo.AddComponent<Light>();
                fireLight.type = LightType.Point;
                fireLight.color = new Color(1f, 0.52f, 0.16f);
                fireLight.intensity = 3.5f;
                fireLight.range = 6.5f;
                fireLight.shadows = LightShadows.None;
            }

            FireNode node = fireGo.AddComponent<FireNode>();
            node.ConfigureEditor(flamePs, smokePs, steamPs, fireLight, dormant ? 0f : 1f, 3.5f, dormant, recoveryPosition);
        }

        private static void BuildBarricades(Transform envParent, MaterialPalette p)
        {
            // Burnable Doors, Barricades, and Interior Partitions (exact edge-to-edge fit, no gaps or Z-fighting)
            BuildBurnableStructureBlock(envParent, "BurnableDoor_Kitchen", StructureBlockKind.WoodenDoor, false, new Vector3(-3.6f, 1.3f, 2.225f), new Vector3(0.24f, 2.6f, 2.4f), 850, "Smashed Kitchen Door", p);
            BuildBurnableStructureBlock(envParent, "BurnableBarricade_Stairs", StructureBlockKind.Barricade, false, new Vector3(4.6f, 1.3f, 2.5f), new Vector3(1.8f, 2.6f, 0.24f), 900, "Cleared Stairwell Barricade", p);
            BuildBurnableStructureBlock(envParent, "BurnableDoor_Boiler", StructureBlockKind.WoodenDoor, false, new Vector3(6.2f, 1.3f, 9.75f), new Vector3(2.0f, 2.6f, 0.24f), 950, "Smashed Boiler Door", p);
            BuildBurnableStructureBlock(envParent, "BurnableDoor_Study", StructureBlockKind.WoodenDoor, false, new Vector3(-1.2f, 5.3f, 9.75f), new Vector3(2.0f, 2.6f, 0.24f), 950, "Smashed Study Door", p);

            BuildBurnableStructureBlock(envParent, "BurnablePartition_LivingRoom", StructureBlockKind.PartitionWall, false, new Vector3(-5.21f, 1.9f, 0.2f), new Vector3(2.98f, 3.8f, 0.24f), 1400, "Breached Living Room Wall", p);
            BuildBurnableStructureBlock(envParent, "BurnablePartition_KidsRoom", StructureBlockKind.PartitionWall, false, new Vector3(-3.6f, 6.0f, 1.15f), new Vector3(0.24f, 4.0f, 3.3f), 1400, "Breached Kids Room Wall", p);
            BuildBurnableStructureBlock(envParent, "BurnablePartition_MasterBedroom", StructureBlockKind.PartitionWall, false, new Vector3(3.6f, 6.0f, 1.15f), new Vector3(0.24f, 4.0f, 3.3f), 1400, "Breached Bedroom Wall", p);

            // Modular Burnable Interior Room Partitions (exact fit between floor/ceiling and outer walls)
            GameObject partitions = new GameObject("RoomPartitions");
            partitions.layer = GameLayers.Environment;
            partitions.transform.SetParent(envParent, false);

            // Door lintels above 1F interior doors (Y = 2.60..3.80)
            CreateStaticBox(partitions.transform, "Lintel_1F_KitchenDoor", new Vector3(-3.6f, 3.2f, 2.225f), new Vector3(0.24f, 1.2f, 2.4f), p.Wall);
            CreateStaticBox(partitions.transform, "Lintel_1F_StairBarricade", new Vector3(4.6f, 3.2f, 2.5f), new Vector3(1.8f, 1.2f, 0.24f), p.Wall);

            // 1F Kitchen / Living Room divider (West side, X = -3.6, Z = -4.775..+9.525)
            BuildBurnableStructureBlock(partitions.transform, "Wall_1F_KitchenNorth_S", StructureBlockKind.PartitionWall, false, new Vector3(-3.6f, 1.9f, 4.95f), new Vector3(0.24f, 3.8f, 3.05f), 1100, "Breached Kitchen Wall", p);
            BuildBurnableStructureBlock(partitions.transform, "Wall_1F_KitchenNorth_N", StructureBlockKind.PartitionWall, false, new Vector3(-3.6f, 1.9f, 8.0f), new Vector3(0.24f, 3.8f, 3.05f), 1100, "Breached Kitchen Wall", p);
            BuildBurnableStructureBlock(partitions.transform, "Wall_1F_KitchenSouth_N", StructureBlockKind.PartitionWall, false, new Vector3(-3.6f, 1.9f, -0.425f), new Vector3(0.24f, 3.8f, 2.9f), 1100, "Breached Living Wall", p);
            BuildBurnableStructureBlock(partitions.transform, "Wall_1F_KitchenSouth_S", StructureBlockKind.PartitionWall, false, new Vector3(-3.6f, 1.9f, -3.325f), new Vector3(0.24f, 3.8f, 2.9f), 1100, "Breached Living Wall", p);
            // 1F Stairwell Wing divider (East side, Z = 2.5, X = 2.5..3.7)
            BuildBurnableStructureBlock(partitions.transform, "Wall_1F_StairWest", StructureBlockKind.PartitionWall, false, new Vector3(3.1f, 1.9f, 2.5f), new Vector3(1.2f, 3.8f, 0.24f), 1100, "Breached Stairwell Wall", p);
            // 1F Boiler Room divider (X = 4.2, Z = 9.975..17.375)
            BuildBurnableStructureBlock(partitions.transform, "Wall_1F_BoilerWest_S", StructureBlockKind.PartitionWall, false, new Vector3(4.2f, 1.9f, 11.825f), new Vector3(0.24f, 3.8f, 3.7f), 1200, "Breached Boiler Wall", p);
            BuildBurnableStructureBlock(partitions.transform, "Wall_1F_BoilerWest_N", StructureBlockKind.PartitionWall, false, new Vector3(4.2f, 1.9f, 15.525f), new Vector3(0.24f, 3.8f, 3.7f), 1200, "Breached Boiler Wall", p);
            // 2F Bedroom / Office / Study dividers (Y = 4.00..8.00, Z = 2.8..9.525)
            BuildBurnableStructureBlock(partitions.transform, "Wall_2F_BedroomEast_S", StructureBlockKind.PartitionWall, false, new Vector3(-3.6f, 6.0f, 4.475f), new Vector3(0.24f, 4.0f, 3.35f), 1200, "Breached Kids Wall", p);
            BuildBurnableStructureBlock(partitions.transform, "Wall_2F_BedroomEast_N", StructureBlockKind.PartitionWall, false, new Vector3(-3.6f, 6.0f, 7.8375f), new Vector3(0.24f, 4.0f, 3.375f), 1200, "Breached Kids Wall", p);
            BuildBurnableStructureBlock(partitions.transform, "Wall_2F_OfficeWest_S", StructureBlockKind.PartitionWall, false, new Vector3(3.6f, 6.0f, 4.475f), new Vector3(0.24f, 4.0f, 3.35f), 1200, "Breached Office Wall", p);
            BuildBurnableStructureBlock(partitions.transform, "Wall_2F_OfficeWest_N", StructureBlockKind.PartitionWall, false, new Vector3(3.6f, 6.0f, 7.8375f), new Vector3(0.24f, 4.0f, 3.375f), 1200, "Breached Office Wall", p);

            // Themed room furniture with specific Blame labels
            GameObject furniture = new GameObject("RoomFurniture");
            CreateBlameProp(furniture.transform, "Kitchen_Fridge", new Vector3(-7.6f, 1.05f, 6.8f), new Vector3(1.0f, 2.1f, 0.95f), 55f, BlameCategory.Appliance, "Kitchen Fridge", 420, p.Metal);
            CreateBlameProp(furniture.transform, "Kitchen_Island", new Vector3(-6.4f, 0.55f, 4.2f), new Vector3(1.8f, 1.1f, 1.0f), 45f, BlameCategory.Property, "Kitchen Island", 380, p.BreakableWood);
            CreateBlameProp(furniture.transform, "LivingRoom_TV", new Vector3(-7.5f, 0.45f, -3.2f), new Vector3(0.35f, 0.9f, 1.6f), 25f, BlameCategory.Appliance, "Living Room TV", 650, p.VisorDark);
            CreateBlameProp(furniture.transform, "LivingRoom_Bookcase", new Vector3(-6.2f, 1.0f, -4.1f), new Vector3(1.6f, 2.0f, 0.45f), 38f, BlameCategory.Property, "Living Room Bookcase", 310, p.BreakableWood);
            CreateBlameProp(furniture.transform, "Boiler_HeaterTank", new Vector3(11.5f, 1.1f, 14.2f), new Vector3(1.2f, 2.2f, 1.2f), 75f, BlameCategory.Appliance, "Boiler Tank", 920, p.Metal);
            CreateBlameProp(furniture.transform, "MasterBedroom_Bed", new Vector3(8.5f, 4.425f, 6.5f), new Vector3(2.2f, 0.85f, 2.0f), 50f, BlameCategory.Property, "Master Bed", 540, p.AdultCoat);
            CreateStaticBox(furniture.transform, "Desk_Study", new Vector3(2.5f, 4.41f, 15.2f), new Vector3(1.4f, 0.82f, 1.2f), p.BreakableWood);
            CreateBlameProp(furniture.transform, "Study_Monitor", new Vector3(2.5f, 5.10f, 15.2f), new Vector3(0.25f, 0.55f, 0.85f), 12f, BlameCategory.Appliance, "Study Monitor", 380, p.VisorDark);
            CreateBlameProp(furniture.transform, "Kids_ToyShelf", new Vector3(-7.4f, 4.85f, 6.5f), new Vector3(0.6f, 1.5f, 1.4f), 32f, BlameCategory.Property, "Kids Toy Shelf", 240, p.BreakableWood);
        }

        private static void CreateBlameProp(Transform parent, string name, Vector3 pos, Vector3 size, float mass, BlameCategory cat, string label, int maxDollars, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = GameLayers.InteractableProp;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            PropImpactReporter reporter = go.AddComponent<PropImpactReporter>();
            reporter.ConfigureBlame(cat, label, maxDollars);
        }
        private static void BuildRescueTargets(MaterialPalette p)
        {
            GameObject rescueRoot = new GameObject("RescueTargets");

            // 7 Rescue Targets: 3 Cats, 2 Children, 2 Adults hidden inside rooms behind partitions & doors
            CreateCatRescueTarget(rescueRoot.transform, "Rescue_Cat_Mittens", "Mittens", new Vector3(-8.2f, 0.02f, 6.0f), p.CatOrange, p); // 1F Kitchen behind island
            CreateCatRescueTarget(rescueRoot.transform, "Rescue_Cat_Whiskers", "Whiskers", new Vector3(-10.75f, 4.02f, 3.25f), p.CatTuxedo, p); // 2F West Terrace
            CreateCatRescueTarget(rescueRoot.transform, "Rescue_Cat_Shadow", "Shadow", new Vector3(11.0f, 5.42f, 15.2f), p.CatTuxedo, p); // 2F Loft Mezzanine

            CreateHumanoidRescueTarget(rescueRoot.transform, "Rescue_Child_Timmy", "Timmy", RescueTargetKind.Child, new Vector3(-7.2f, 4.02f, -2.5f), 0.72f, p.ChildShirt, p); // 2F Kids Room
            CreateHumanoidRescueTarget(rescueRoot.transform, "Rescue_Child_Lily", "Lily", RescueTargetKind.Child, new Vector3(2.2f, 4.02f, 14.8f), 0.72f, p.HelmetYellow, p); // 2F Study

            CreateHumanoidRescueTarget(rescueRoot.transform, "Rescue_Adult_Lou", "Uncle Lou", RescueTargetKind.Adult, new Vector3(-7.5f, 0.02f, -3.5f), 1.0f, p.AdultCoat, p); // 1F Living Room behind bookcase
            CreateHumanoidRescueTarget(rescueRoot.transform, "Rescue_Adult_Marco", "Chef Marco", RescueTargetKind.Adult, new Vector3(9.5f, 0.02f, 14.5f), 1.0f, p.JacketOrange, p); // 1F Boiler Room
        }

        private static void CreateCatRescueTarget(Transform parent, string goName, string displayName, Vector3 pos, Material coatMat, MaterialPalette p)
        {
            GameObject cat = new GameObject(goName);
            cat.layer = GameLayers.InteractableProp;
            cat.transform.SetParent(parent, false);
            cat.transform.position = pos;

            BoxCollider rootCol = cat.AddComponent<BoxCollider>();
            rootCol.center = new Vector3(0f, 0.22f, 0f);
            rootCol.size = new Vector3(0.32f, 0.38f, 0.62f);

            GameObject visualRoot = new GameObject("VisualRoot");
            visualRoot.layer = GameLayers.InteractableProp;
            visualRoot.transform.SetParent(cat.transform, false);

            var mainRenderers = new List<Renderer>();
            var outlineShells = new List<GameObject>();

            // 3 segments: Torso, Head, Tail
            GameObject torsoGo = new GameObject("Torso");
            torsoGo.layer = GameLayers.InteractableProp;
            torsoGo.transform.SetParent(visualRoot.transform, false);
            torsoGo.transform.localPosition = new Vector3(0f, 0.22f, 0f);
            BoxCollider torsoCol = torsoGo.AddComponent<BoxCollider>();
            torsoCol.size = new Vector3(0.22f, 0.20f, 0.36f);
            Rigidbody torsoRb = torsoGo.AddComponent<Rigidbody>();
            torsoRb.mass = 2.5f;

            CreateOutlinedPrimitive(torsoGo.transform, "CatBody", PrimitiveType.Capsule, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), new Vector3(0.22f, 0.20f, 0.22f), coatMat, p.RescueOutline, mainRenderers, outlineShells);
            CreateOutlinedPrimitive(torsoGo.transform, "Leg_FL", PrimitiveType.Cylinder, new Vector3(-0.07f, -0.12f, 0.12f), Quaternion.identity, new Vector3(0.06f, 0.08f, 0.06f), coatMat, p.RescueOutline, mainRenderers, outlineShells);
            CreateOutlinedPrimitive(torsoGo.transform, "Leg_FR", PrimitiveType.Cylinder, new Vector3(0.07f, -0.12f, 0.12f), Quaternion.identity, new Vector3(0.06f, 0.08f, 0.06f), coatMat, p.RescueOutline, mainRenderers, outlineShells);
            CreateOutlinedPrimitive(torsoGo.transform, "Leg_BL", PrimitiveType.Cylinder, new Vector3(-0.07f, -0.12f, -0.12f), Quaternion.identity, new Vector3(0.06f, 0.08f, 0.06f), coatMat, p.RescueOutline, mainRenderers, outlineShells);
            CreateOutlinedPrimitive(torsoGo.transform, "Leg_BR", PrimitiveType.Cylinder, new Vector3(0.07f, -0.12f, -0.12f), Quaternion.identity, new Vector3(0.06f, 0.08f, 0.06f), coatMat, p.RescueOutline, mainRenderers, outlineShells);

            GameObject headGo = new GameObject("Head");
            headGo.layer = GameLayers.InteractableProp;
            headGo.transform.SetParent(visualRoot.transform, false);
            headGo.transform.localPosition = new Vector3(0f, 0.31f, 0.32f);
            SphereCollider headCol = headGo.AddComponent<SphereCollider>();
            headCol.radius = 0.10f;
            Rigidbody headRb = headGo.AddComponent<Rigidbody>();
            headRb.mass = 1.2f;
            CharacterJoint headJoint = ConfigureRagdollJoint(headGo, torsoRb, new Vector3(0f, -0.05f, -0.10f), 40f, 40f, 30f);

            CreateOutlinedPrimitive(headGo.transform, "CatHead", PrimitiveType.Sphere, Vector3.zero, Quaternion.identity, new Vector3(0.22f, 0.20f, 0.22f), coatMat, p.RescueOutline, mainRenderers, outlineShells);
            CreateOutlinedPrimitive(headGo.transform, "Ear_L", PrimitiveType.Cube, new Vector3(-0.065f, 0.10f, 0f), Quaternion.Euler(0f, 0f, 18f), new Vector3(0.06f, 0.09f, 0.05f), coatMat, p.RescueOutline, mainRenderers, outlineShells);
            CreateOutlinedPrimitive(headGo.transform, "Ear_R", PrimitiveType.Cube, new Vector3(0.065f, 0.10f, 0f), Quaternion.Euler(0f, 0f, -18f), new Vector3(0.06f, 0.09f, 0.05f), coatMat, p.RescueOutline, mainRenderers, outlineShells);

            GameObject tailGo = new GameObject("Tail");
            tailGo.layer = GameLayers.InteractableProp;
            tailGo.transform.SetParent(visualRoot.transform, false);
            tailGo.transform.localPosition = new Vector3(0f, 0.29f, -0.34f);
            CapsuleCollider tailCol = tailGo.AddComponent<CapsuleCollider>();
            tailCol.direction = 2;
            tailCol.radius = 0.04f;
            tailCol.height = 0.26f;
            Rigidbody tailRb = tailGo.AddComponent<Rigidbody>();
            tailRb.mass = 0.8f;
            CharacterJoint tailJoint = ConfigureRagdollJoint(tailGo, torsoRb, new Vector3(0f, 0f, 0.12f), 55f, 55f, 35f);

            CreateOutlinedPrimitive(tailGo.transform, "CatTail", PrimitiveType.Capsule, Vector3.zero, Quaternion.Euler(65f, 0f, 0f), new Vector3(0.07f, 0.15f, 0.07f), coatMat, p.RescueOutline, mainRenderers, outlineShells);

            PhysicsRagdollRig ragdoll = cat.AddComponent<PhysicsRagdollRig>();
            ragdoll.ConfigureParts(torsoRb, rootCol, new[]
            {
                new PhysicsRagdollRig.RagdollPart { partTransform = torsoGo.transform, body = torsoRb, collider = torsoCol },
                new PhysicsRagdollRig.RagdollPart { partTransform = headGo.transform, body = headRb, collider = headCol, joint = headJoint },
                new PhysicsRagdollRig.RagdollPart { partTransform = tailGo.transform, body = tailRb, collider = tailCol, joint = tailJoint }
            });

            RescueTargetHighlighter highlighter = cat.AddComponent<RescueTargetHighlighter>();
            highlighter.SetReferences(mainRenderers.ToArray(), outlineShells.ToArray());

            RescueTarget target = cat.AddComponent<RescueTarget>();
            target.ConfigureEditor(RescueTargetKind.Cat, displayName, visualRoot.transform, ragdoll, highlighter);
        }

        private static void CreateHumanoidRescueTarget(
            Transform parent,
            string goName,
            string displayName,
            RescueTargetKind kind,
            Vector3 pos,
            float s,
            Material outfitMat,
            MaterialPalette p)
        {
            GameObject person = new GameObject(goName);
            person.layer = GameLayers.InteractableProp;
            person.transform.SetParent(parent, false);
            person.transform.position = pos;

            CapsuleCollider rootCol = person.AddComponent<CapsuleCollider>();
            rootCol.center = new Vector3(0f, 0.85f * s, 0f);
            rootCol.radius = 0.28f * s;
            rootCol.height = 1.70f * s;

            GameObject visualRoot = new GameObject("VisualRoot");
            visualRoot.layer = GameLayers.InteractableProp;
            visualRoot.transform.SetParent(person.transform, false);

            var mainRenderers = new List<Renderer>();
            var outlineShells = new List<GameObject>();

            float torsoMass = kind == RescueTargetKind.Adult ? 18f : 7.5f;
            float headMass = kind == RescueTargetKind.Adult ? 4f : 2.5f;
            float armMass = kind == RescueTargetKind.Adult ? 3.5f : 1.5f;
            float legsMass = kind == RescueTargetKind.Adult ? 13f : 5f;

            // 5 segments with 0.04*s gaps
            GameObject torsoGo = new GameObject("Torso");
            torsoGo.layer = GameLayers.InteractableProp;
            torsoGo.transform.SetParent(visualRoot.transform, false);
            torsoGo.transform.localPosition = new Vector3(0f, 0.95f * s, 0f);
            BoxCollider torsoCol = torsoGo.AddComponent<BoxCollider>();
            torsoCol.size = new Vector3(0.42f * s, 0.56f * s, 0.24f * s);
            Rigidbody torsoRb = torsoGo.AddComponent<Rigidbody>();
            torsoRb.mass = torsoMass;
            CreateOutlinedPrimitive(torsoGo.transform, "TorsoMesh", PrimitiveType.Cube, Vector3.zero, Quaternion.identity, new Vector3(0.42f * s, 0.56f * s, 0.24f * s), outfitMat, p.RescueOutline, mainRenderers, outlineShells);

            GameObject headGo = new GameObject("Head");
            headGo.layer = GameLayers.InteractableProp;
            headGo.transform.SetParent(visualRoot.transform, false);
            headGo.transform.localPosition = new Vector3(0f, 1.43f * s, 0f);
            SphereCollider headCol = headGo.AddComponent<SphereCollider>();
            headCol.radius = 0.16f * s;
            Rigidbody headRb = headGo.AddComponent<Rigidbody>();
            headRb.mass = headMass;
            CharacterJoint headJoint = ConfigureRagdollJoint(headGo, torsoRb, new Vector3(0f, -0.18f * s, 0f), 35f, 35f, 30f);
            CreateOutlinedPrimitive(headGo.transform, "HeadMesh", PrimitiveType.Sphere, Vector3.zero, Quaternion.identity, new Vector3(0.32f * s, 0.32f * s, 0.32f * s), p.SkinTone, p.RescueOutline, mainRenderers, outlineShells);

            GameObject armLGo = new GameObject("Arm_L");
            armLGo.layer = GameLayers.InteractableProp;
            armLGo.transform.SetParent(visualRoot.transform, false);
            armLGo.transform.localPosition = new Vector3(-0.33f * s, 1.00f * s, 0f);
            CapsuleCollider armLCol = armLGo.AddComponent<CapsuleCollider>();
            armLCol.radius = 0.075f * s;
            armLCol.height = 0.50f * s;
            Rigidbody armLRb = armLGo.AddComponent<Rigidbody>();
            armLRb.mass = armMass;
            CharacterJoint armLJoint = ConfigureRagdollJoint(armLGo, torsoRb, new Vector3(0f, 0.22f * s, 0f), 60f, 55f, 40f);
            CreateOutlinedPrimitive(armLGo.transform, "ArmLMesh", PrimitiveType.Capsule, Vector3.zero, Quaternion.identity, new Vector3(0.15f * s, 0.25f * s, 0.15f * s), outfitMat, p.RescueOutline, mainRenderers, outlineShells);

            GameObject armRGo = new GameObject("Arm_R");
            armRGo.layer = GameLayers.InteractableProp;
            armRGo.transform.SetParent(visualRoot.transform, false);
            armRGo.transform.localPosition = new Vector3(0.33f * s, 1.00f * s, 0f);
            CapsuleCollider armRCol = armRGo.AddComponent<CapsuleCollider>();
            armRCol.radius = 0.075f * s;
            armRCol.height = 0.50f * s;
            Rigidbody armRRb = armRGo.AddComponent<Rigidbody>();
            armRRb.mass = armMass;
            CharacterJoint armRJoint = ConfigureRagdollJoint(armRGo, torsoRb, new Vector3(0f, 0.22f * s, 0f), 60f, 55f, 40f);
            CreateOutlinedPrimitive(armRGo.transform, "ArmRMesh", PrimitiveType.Capsule, Vector3.zero, Quaternion.identity, new Vector3(0.15f * s, 0.25f * s, 0.15f * s), outfitMat, p.RescueOutline, mainRenderers, outlineShells);

            GameObject legsGo = new GameObject("Legs");
            legsGo.layer = GameLayers.InteractableProp;
            legsGo.transform.SetParent(visualRoot.transform, false);
            legsGo.transform.localPosition = new Vector3(0f, 0.34f * s, 0f);
            BoxCollider legsCol = legsGo.AddComponent<BoxCollider>();
            legsCol.size = new Vector3(0.36f * s, 0.58f * s, 0.22f * s);
            Rigidbody legsRb = legsGo.AddComponent<Rigidbody>();
            legsRb.mass = legsMass;
            CharacterJoint legsJoint = ConfigureRagdollJoint(legsGo, torsoRb, new Vector3(0f, 0.29f * s, 0f), 45f, 45f, 30f);
            CreateOutlinedPrimitive(legsGo.transform, "LegLMesh", PrimitiveType.Capsule, new Vector3(-0.10f * s, 0f, 0f), Quaternion.identity, new Vector3(0.15f * s, 0.29f * s, 0.15f * s), p.VisorDark, p.RescueOutline, mainRenderers, outlineShells);
            CreateOutlinedPrimitive(legsGo.transform, "LegRMesh", PrimitiveType.Capsule, new Vector3(0.10f * s, 0f, 0f), Quaternion.identity, new Vector3(0.15f * s, 0.29f * s, 0.15f * s), p.VisorDark, p.RescueOutline, mainRenderers, outlineShells);

            PhysicsRagdollRig ragdoll = person.AddComponent<PhysicsRagdollRig>();
            ragdoll.ConfigureParts(torsoRb, rootCol, new[]
            {
                new PhysicsRagdollRig.RagdollPart { partTransform = torsoGo.transform, body = torsoRb, collider = torsoCol },
                new PhysicsRagdollRig.RagdollPart { partTransform = headGo.transform, body = headRb, collider = headCol, joint = headJoint },
                new PhysicsRagdollRig.RagdollPart { partTransform = armLGo.transform, body = armLRb, collider = armLCol, joint = armLJoint },
                new PhysicsRagdollRig.RagdollPart { partTransform = armRGo.transform, body = armRRb, collider = armRCol, joint = armRJoint },
                new PhysicsRagdollRig.RagdollPart { partTransform = legsGo.transform, body = legsRb, collider = legsCol, joint = legsJoint }
            });

            RescueTargetHighlighter highlighter = person.AddComponent<RescueTargetHighlighter>();
            highlighter.SetReferences(mainRenderers.ToArray(), outlineShells.ToArray());

            RescueTarget target = person.AddComponent<RescueTarget>();
            target.ConfigureEditor(kind, displayName, visualRoot.transform, ragdoll, highlighter);
        }

        private static CharacterJoint ConfigureRagdollJoint(
            GameObject partGo,
            Rigidbody connectedBody,
            Vector3 localAnchor,
            float swing1Deg,
            float swing2Deg,
            float twistDeg)
        {
            CharacterJoint joint = partGo.AddComponent<CharacterJoint>();
            joint.connectedBody = connectedBody;
            joint.anchor = localAnchor;
            joint.axis = Vector3.right;
            joint.swingAxis = Vector3.forward;
            joint.lowTwistLimit = new SoftJointLimit { limit = -twistDeg };
            joint.highTwistLimit = new SoftJointLimit { limit = twistDeg };
            joint.swing1Limit = new SoftJointLimit { limit = swing1Deg };
            joint.swing2Limit = new SoftJointLimit { limit = swing2Deg };
            joint.enableProjection = true;
            joint.projectionDistance = 0.05f;
            joint.projectionAngle = 10f;
            joint.enablePreprocessing = false;
            return joint;
        }

        private static void CreateOutlinedPrimitive(
            Transform parent,
            string name,
            PrimitiveType type,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale,
            Material mainMat,
            Material outlineMat,
            List<Renderer> mainRenderers,
            List<GameObject> outlineShells)
        {
            GameObject meshGo = GameObject.CreatePrimitive(type);
            meshGo.name = name;
            meshGo.layer = GameLayers.InteractableProp;
            Object.DestroyImmediate(meshGo.GetComponent<Collider>());
            meshGo.transform.SetParent(parent, false);
            meshGo.transform.localPosition = localPos;
            meshGo.transform.localRotation = localRot;
            meshGo.transform.localScale = localScale;
            Renderer mainRend = meshGo.GetComponent<Renderer>();
            mainRend.sharedMaterial = mainMat;
            mainRenderers.Add(mainRend);

            GameObject shellGo = GameObject.CreatePrimitive(type);
            shellGo.name = $"OutlineShell_{name}";
            shellGo.layer = GameLayers.WaterIgnore;
            Object.DestroyImmediate(shellGo.GetComponent<Collider>());
            shellGo.transform.SetParent(meshGo.transform, false);
            shellGo.transform.localPosition = Vector3.zero;
            shellGo.transform.localRotation = Quaternion.identity;
            shellGo.transform.localScale = Vector3.one * 1.12f;
            Renderer shellRend = shellGo.GetComponent<Renderer>();
            shellRend.sharedMaterial = outlineMat;
            shellRend.shadowCastingMode = ShadowCastingMode.Off;
            shellRend.receiveShadows = false;
            shellGo.SetActive(false);
            outlineShells.Add(shellGo);
        }

        private static void CreateVisualPart(
            Transform parent,
            string name,
            PrimitiveType type,
            Vector3 localPos,
            Vector3 localScale,
            Material mat,
            int layer)
        {
            CreateVisualPart(parent, name, type, localPos, localScale, Color.white, mat, layer, false);
        }

        private static void CreateVisualPart(
            Transform parent,
            string name,
            PrimitiveType type,
            Vector3 localPos,
            Vector3 localScale,
            Color customColor,
            Material mat,
            int layer,
            bool useCustomColor)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.layer = layer;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Renderer rend = go.GetComponent<Renderer>();
            if (useCustomColor)
            {
                Material headMat = CreateUrpLitMat("Mat_TeammateSkin", customColor);
                rend.sharedMaterial = headMat;
            }
            else
            {
                rend.sharedMaterial = mat;
            }
        }

        private static GameHudPresenter BuildHud()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
            {
                font = Font.CreateDynamicFontFromOSFont("Arial", 16);
            }

            GameObject canvasGo = new GameObject("HUD_Canvas");
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();
            GameHudPresenter presenter = canvasGo.AddComponent<GameHudPresenter>();

            // Pooled R.E.P.O. rescue brackets layer (rendered behind HUD panels)
            GameObject bracketsLayer = new GameObject("RescueBracketsLayer");
            bracketsLayer.transform.SetParent(canvasGo.transform, false);
            RectTransform bracketsLayerRt = bracketsLayer.AddComponent<RectTransform>();
            bracketsLayerRt.anchorMin = Vector2.zero;
            bracketsLayerRt.anchorMax = Vector2.one;
            bracketsLayerRt.offsetMin = Vector2.zero;
            bracketsLayerRt.offsetMax = Vector2.zero;

            var brackets = new GameHudPresenter.RescueBracketItem[8];
            for (int i = 0; i < brackets.Length; i++)
            {
                brackets[i] = CreateRescueBracketItem(bracketsLayer.transform, $"RescueBracket_{i + 1}", font);
            }

            // Top-left stats panel
            RectTransform statsPanel = CreateUiPanel(canvasGo.transform, "StatsPanel", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(490f, 162f), new Color(0.05f, 0.06f, 0.08f, 0.68f));
            Text firesText = CreateUiText(statsPanel, "FiresLeftText", "Fires Left: 3 / 3", font, 28, TextAnchor.UpperLeft, new Color(1f, 0.62f, 0.2f), new Vector2(18f, -14f), new Vector2(454f, 40f), new Vector2(0f, 1f));
            Text rescuedText = CreateUiText(statsPanel, "RescuedText", "Rescued: 0 / 7", font, 28, TextAnchor.UpperLeft, new Color(0.32f, 0.96f, 0.82f), new Vector2(18f, -58f), new Vector2(454f, 40f), new Vector2(0f, 1f));
            Text dmgText = CreateUiText(statsPanel, "DamageText", "PAYCHECK: +$0 [CAREFUL...]", font, 22, TextAnchor.UpperLeft, new Color(1f, 0.86f, 0.28f), new Vector2(18f, -106f), new Vector2(454f, 40f), new Vector2(0f, 1f));

            // Center crosshair & prompt
            RectTransform crosshair = CreateUiPanel(canvasGo.transform, "Crosshair", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8f, 8f), new Color(1f, 1f, 1f, 0.9f));
            crosshair.pivot = new Vector2(0.5f, 0.5f);

            Text promptText = CreateUiText(canvasGo.transform, "InteractPromptText", "", font, 26, TextAnchor.MiddleCenter, new Color(1f, 0.95f, 0.45f), new Vector2(0f, -58f), new Vector2(560f, 44f), new Vector2(0.5f, 0.5f));

            // Bottom pressure bar & controls
            RectTransform pressureBg = CreateUiPanel(canvasGo.transform, "PressureBarBg", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 68f), new Vector2(420f, 24f), new Color(0.05f, 0.06f, 0.08f, 0.78f));
            pressureBg.pivot = new Vector2(0.5f, 0f);

            GameObject fillGo = new GameObject("PressureFill");
            fillGo.transform.SetParent(pressureBg, false);
            RectTransform fillRt = fillGo.AddComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = new Vector2(3f, 3f);
            fillRt.offsetMax = new Vector2(-3f, -3f);
            Image fillImg = fillGo.AddComponent<Image>();
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillAmount = 0f;
            fillImg.color = new Color(0.2f, 0.78f, 1f);

            Text pressureLabel = CreateUiText(pressureBg, "PressureLabel", "PRESSURE 0%", font, 16, TextAnchor.MiddleCenter, Color.white, Vector2.zero, new Vector2(420f, 24f), new Vector2(0.5f, 0.5f));

            Text controlsText = CreateUiText(
                canvasGo.transform,
                "ControlsHintText",
                "[1] Hose  [2] Axe  |  [LMB] Spray / Chop  |  [Space] Jet-Jump  |  [E] Carry / Throw / Grab  |  [G] Drop Hose  |  [R] Restart  |  [Esc] Cursor",
                font,
                19,
                TextAnchor.MiddleCenter,
                new Color(0.95f, 0.95f, 0.95f, 0.92f),
                new Vector2(0f, 20f),
                new Vector2(1650f, 36f),
                new Vector2(0.5f, 0f));

            Text activeToolText = CreateUiText(
                canvasGo.transform,
                "ActiveToolText",
                "TOOL [1]: FIRE HOSE",
                font,
                22,
                TextAnchor.LowerRight,
                new Color(1f, 0.88f, 0.32f, 1f),
                new Vector2(-28f, 68f),
                new Vector2(360f, 36f),
                new Vector2(1f, 0f));

            Text[] blameToasts = new Text[4];
            for (int i = 0; i < blameToasts.Length; i++)
            {
                blameToasts[i] = CreateUiText(
                    canvasGo.transform,
                    $"BlameToast_{i + 1}",
                    string.Empty,
                    font,
                    20,
                    TextAnchor.UpperRight,
                    new Color(1f, 0.55f, 0.35f, 1f),
                    new Vector2(-28f, -24f - i * 32f),
                    new Vector2(560f, 30f),
                    new Vector2(1f, 1f));
            }

            // Victory banner
            RectTransform victoryBanner = CreateUiPanel(canvasGo.transform, "VictoryBanner", new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.72f), Vector2.zero, new Vector2(820f, 320f), new Color(0.05f, 0.14f, 0.08f, 0.92f));
            victoryBanner.pivot = new Vector2(0.5f, 0.5f);
            Text victoryText = CreateUiText(victoryBanner, "VictorySummaryText", "SHIFT COMPLETE!", font, 22, TextAnchor.MiddleCenter, new Color(0.65f, 1f, 0.72f), Vector2.zero, new Vector2(780f, 290f), new Vector2(0.5f, 0.5f));
            victoryBanner.gameObject.SetActive(false);

            presenter.SetReferences(firesText, rescuedText, dmgText, promptText, controlsText, pressureLabel, fillImg, victoryBanner.gameObject, victoryText, brackets);
            presenter.SetBlameHudReferences(activeToolText, blameToasts);
            return presenter;
        }

        private static GameHudPresenter.RescueBracketItem CreateRescueBracketItem(Transform parent, string name, Font font)
        {
            GameObject rootGo = new GameObject(name);
            rootGo.transform.SetParent(parent, false);
            RectTransform rootRt = rootGo.AddComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.zero;
            rootRt.pivot = new Vector2(0.5f, 0.5f);
            rootRt.sizeDelta = new Vector2(80f, 80f);

            Color bracketCol = new Color(1.0f, 0.86f, 0.24f, 1f);
            Image[] corners = new Image[8];

            // Top-Left
            corners[0] = CreateBracketBar(rootRt, "TL_H", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(7f, -1.5f), new Vector2(14f, 3f), bracketCol);
            corners[1] = CreateBracketBar(rootRt, "TL_V", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(1.5f, -7f), new Vector2(3f, 14f), bracketCol);
            // Top-Right
            corners[2] = CreateBracketBar(rootRt, "TR_H", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-7f, -1.5f), new Vector2(14f, 3f), bracketCol);
            corners[3] = CreateBracketBar(rootRt, "TR_V", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-1.5f, -7f), new Vector2(3f, 14f), bracketCol);
            // Bottom-Left
            corners[4] = CreateBracketBar(rootRt, "BL_H", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(7f, 1.5f), new Vector2(14f, 3f), bracketCol);
            corners[5] = CreateBracketBar(rootRt, "BL_V", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(1.5f, 7f), new Vector2(3f, 14f), bracketCol);
            // Bottom-Right
            corners[6] = CreateBracketBar(rootRt, "BR_H", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-7f, 1.5f), new Vector2(14f, 3f), bracketCol);
            corners[7] = CreateBracketBar(rootRt, "BR_V", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-1.5f, 7f), new Vector2(3f, 14f), bracketCol);

            Text label = CreateUiText(rootRt, "Label", "Target", font, 17, TextAnchor.LowerCenter, bracketCol, new Vector2(0f, 6f), new Vector2(200f, 26f), new Vector2(0.5f, 1f));
            label.raycastTarget = false;

            rootGo.SetActive(false);

            return new GameHudPresenter.RescueBracketItem
            {
                root = rootRt,
                label = label,
                corners = corners
            };
        }

        private static Image CreateBracketBar(
            RectTransform parent,
            string name,
            Vector2 anchor,
            Vector2 pivot,
            Vector2 pos,
            Vector2 size,
            Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static RectTransform CreateUiPanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = anchorMin;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            Image img = go.AddComponent<Image>();
            img.color = color;
            return rt;
        }

        private static Text CreateUiText(Transform parent, string name, string text, Font font, int fontSize, TextAnchor alignment, Color color, Vector2 anchoredPos, Vector2 size, Vector2 anchor)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Text label = go.AddComponent<Text>();
            label.text = text;
            label.font = font;
            label.fontSize = fontSize;
            label.fontStyle = FontStyle.Bold;
            label.alignment = alignment;
            label.color = color;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;

            Shadow shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);

            return label;
        }

        private static void BuildSceneContext(
            GameConfigsInstaller configsInstaller,
            FirstPersonMotor playerMotor,
            CameraJuiceController cameraJuice,
            GameHudPresenter hudPresenter,
            RescueHighlightTracker highlightTracker)
        {
            GameObject ctxGo = new GameObject("SceneContext");
            SceneContext sceneContext = ctxGo.AddComponent<SceneContext>();
            GameSceneInstaller installer = ctxGo.AddComponent<GameSceneInstaller>();
            installer.SetSceneReferences(playerMotor, cameraJuice, hudPresenter, highlightTracker);

            sceneContext.Installers = new MonoInstaller[] { installer };
            sceneContext.ScriptableObjectInstallers = new ScriptableObjectInstaller[] { configsInstaller };

            SerializedObject ctxSo = new SerializedObject(sceneContext);
            SerializedProperty soList = ctxSo.FindProperty("_scriptableObjectInstallers");
            soList.arraySize = 1;
            soList.GetArrayElementAtIndex(0).objectReferenceValue = configsInstaller;
            SerializedProperty monoList = ctxSo.FindProperty("_monoInstallers");
            monoList.arraySize = 1;
            monoList.GetArrayElementAtIndex(0).objectReferenceValue = installer;
            ctxSo.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(installer);
            EditorUtility.SetDirty(sceneContext);
        }

        private static ParticleSystem CreateParticleSystem(
            Transform parent,
            string name,
            Vector3 localPos,
            Material mat,
            Color startColor,
            float minSize,
            float maxSize,
            float speed,
            float lifetime,
            float shapeAngle,
            float emissionRate,
            bool playOnAwake,
            bool loop)
        {
            GameObject go = new GameObject(name);
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = playOnAwake;
            main.loop = loop;
            main.startLifetime = lifetime;
            main.startSpeed = speed;
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = startColor;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;

            var emission = ps.emission;
            emission.rateOverTime = emissionRate;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = shapeAngle;
            shape.radius = 0.15f;

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = mat;
            psr.renderMode = ParticleSystemRenderMode.Billboard;

            if (!playOnAwake)
            {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            return ps;
        }

        private static void SetLayerRecursive(GameObject root, int layer)
        {
            root.layer = layer;
            for (int i = 0; i < root.transform.childCount; i++)
            {
                SetLayerRecursive(root.transform.GetChild(i).gameObject, layer);
            }
        }

        private static void SetBuildSettingsScene()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };
        }
    }
}
