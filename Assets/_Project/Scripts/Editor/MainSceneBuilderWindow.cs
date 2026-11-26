using System.Collections.Generic;
using System.IO;
using FlameAndBlame.Core;
using FlameAndBlame.Fire;
using FlameAndBlame.Hydrant;
using FlameAndBlame.Juice;
using FlameAndBlame.Player;
using FlameAndBlame.Props;
using FlameAndBlame.Teammate;
using FlameAndBlame.UI;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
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
            GameObject envRoot = BuildEnvironment(palette);
            BakeNavMesh(envRoot);

            Transform wallHoseAnchor = BuildWallHydrant(palette);
            FirstPersonMotor playerMotor = BuildPlayer(palette, out CameraJuiceController cameraJuice, out HoseInteractor hoseInteractor, out Transform holdPivot);
            HydrantNozzle nozzle = BuildHydrantNozzle(palette, holdPivot, wallHoseAnchor);
            WireInitialNozzle(hoseInteractor, nozzle);

            BuildPropsAndCanisters(palette);
            BuildFires(palette);
            BuildTeammate(palette);
            GameHudPresenter hudPresenter = BuildHud();

            BuildSceneContext(configsInstaller, playerMotor, cameraJuice, hudPresenter);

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
            HydrantConfig hydrantCfg = CreateOrLoadAsset<HydrantConfig>($"{SoFolder}/HydrantConfig.asset");
            FireConfig fireCfg = CreateOrLoadAsset<FireConfig>($"{SoFolder}/FireConfig.asset");
            TeammateConfig teammateCfg = CreateOrLoadAsset<TeammateConfig>($"{SoFolder}/TeammateConfig.asset");
            JuiceConfig juiceCfg = CreateOrLoadAsset<JuiceConfig>($"{SoFolder}/JuiceConfig.asset");

            GameConfigsInstaller installer = CreateOrLoadAsset<GameConfigsInstaller>($"{SoFolder}/GameConfigsInstaller.asset");
            installer.playerMovementConfig = playerCfg;
            installer.hydrantConfig = hydrantCfg;
            installer.fireConfig = fireCfg;
            installer.teammateConfig = teammateCfg;
            installer.juiceConfig = juiceCfg;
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
                SoftParticle = CreateParticleMat("Mat_SoftParticle", softCircle)
            };
            return p;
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
            RenderSettings.ambientLight = new Color(0.45f, 0.44f, 0.48f);

            GameObject sunGo = new GameObject("Directional Light");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.96f, 0.88f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(52f, -35f, 0f);

            Vector3[] lightPositions =
            {
                new Vector3(-4.5f, 4.1f, -2.0f),
                new Vector3(4.5f, 4.1f, -2.0f),
                new Vector3(0.0f, 4.1f, 3.8f)
            };

            for (int i = 0; i < lightPositions.Length; i++)
            {
                GameObject ptGo = new GameObject($"CeilingLight_{i + 1}");
                ptGo.transform.position = lightPositions[i];
                Light pt = ptGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = new Color(1.0f, 0.94f, 0.84f);
                pt.intensity = 12f;
                pt.range = 14f;
                pt.shadows = LightShadows.None;
            }
        }

        private static GameObject BuildEnvironment(MaterialPalette p)
        {
            GameObject root = new GameObject("Environment");
            root.layer = GameLayers.Environment;

            CreateStaticBox(root.transform, "Floor", new Vector3(0f, -0.25f, 0f), new Vector3(18f, 0.5f, 14f), p.Floor);
            CreateStaticBox(root.transform, "Ceiling", new Vector3(0f, 5.25f, 0f), new Vector3(18f, 0.5f, 14f), p.Wall);

            CreateStaticBox(root.transform, "Wall_North", new Vector3(0f, 2.5f, 7.25f), new Vector3(18.5f, 5f, 0.5f), p.Wall);
            CreateStaticBox(root.transform, "Wall_South", new Vector3(0f, 2.5f, -7.25f), new Vector3(18.5f, 5f, 0.5f), p.Wall);
            CreateStaticBox(root.transform, "Wall_East", new Vector3(9.25f, 2.5f, 0f), new Vector3(0.5f, 5f, 14.5f), p.Wall);
            CreateStaticBox(root.transform, "Wall_West", new Vector3(-9.25f, 2.5f, 0f), new Vector3(0.5f, 5f, 14.5f), p.Wall);

            for (int i = -1; i <= 1; i++)
            {
                CreateStaticBox(root.transform, $"CeilingBeam_{i + 2}", new Vector3(0f, 4.7f, i * 4.2f), new Vector3(17.8f, 0.45f, 0.45f), p.Beam);
            }

            // Kitchen/office counters and partition
            CreateStaticBox(root.transform, "KitchenCounter_Main", new Vector3(-5.6f, 0.55f, 3.2f), new Vector3(4.2f, 1.1f, 1.1f), p.Counter);
            CreateStaticBox(root.transform, "KitchenCounter_Side", new Vector3(-7.2f, 0.55f, 1.2f), new Vector3(1.0f, 1.1f, 3.2f), p.Counter);
            CreateStaticBox(root.transform, "OfficePartition", new Vector3(4.8f, 0.85f, 2.2f), new Vector3(0.35f, 1.7f, 4.0f), p.Beam);

            SetLayerRecursive(root, GameLayers.Environment);
            return root;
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

        private static void BakeNavMesh(GameObject envRoot)
        {
            NavMeshSurface surface = envRoot.AddComponent<NavMeshSurface>();
            surface.layerMask = GameLayers.EnvironmentMask;
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
        }

        private static Transform BuildWallHydrant(MaterialPalette p)
        {
            GameObject hydrant = new GameObject("WallHydrant");
            hydrant.transform.position = new Vector3(-2.3f, 0.85f, -6.75f);
            hydrant.layer = GameLayers.Environment;

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = "HydrantBody";
            body.transform.SetParent(hydrant.transform, false);
            body.transform.localScale = new Vector3(0.45f, 0.55f, 0.45f);
            body.GetComponent<Renderer>().sharedMaterial = p.HydrantRed;
            body.layer = GameLayers.Environment;

            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cap.name = "HydrantCap";
            cap.transform.SetParent(hydrant.transform, false);
            cap.transform.localPosition = new Vector3(0f, 0.52f, 0f);
            cap.transform.localScale = new Vector3(0.42f, 0.28f, 0.42f);
            cap.GetComponent<Renderer>().sharedMaterial = p.HydrantRed;
            cap.layer = GameLayers.Environment;

            GameObject valve = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            valve.name = "ValveOutlet";
            valve.transform.SetParent(hydrant.transform, false);
            valve.transform.localPosition = new Vector3(0f, 0.1f, 0.25f);
            valve.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            valve.transform.localScale = new Vector3(0.18f, 0.15f, 0.18f);
            valve.GetComponent<Renderer>().sharedMaterial = p.Brass;
            valve.layer = GameLayers.Environment;

            GameObject anchor = new GameObject("WallHoseAnchor");
            anchor.transform.SetParent(hydrant.transform, false);
            anchor.transform.localPosition = new Vector3(0f, 0.1f, 0.42f);
            return anchor.transform;
        }

        private static FirstPersonMotor BuildPlayer(
            MaterialPalette p,
            out CameraJuiceController cameraJuice,
            out HoseInteractor hoseInteractor,
            out Transform holdPivot)
        {
            GameObject playerGo = new GameObject("Player");
            playerGo.layer = GameLayers.Player;
            playerGo.transform.position = new Vector3(0f, 1.0f, -5.2f);
            playerGo.transform.rotation = Quaternion.identity;

            CharacterController cc = playerGo.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = Vector3.zero;
            cc.stepOffset = 0.35f;

            FirstPersonMotor motor = playerGo.AddComponent<FirstPersonMotor>();
            hoseInteractor = playerGo.AddComponent<HoseInteractor>();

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
            cam.farClipPlane = 100f;
            cam.fieldOfView = 72f;
            camGo.AddComponent<UniversalAdditionalCameraData>();
            camGo.AddComponent<AudioListener>();
            cameraJuice = camGo.AddComponent<CameraJuiceController>();

            GameObject holdGo = new GameObject("HoldPivot");
            holdGo.layer = GameLayers.WaterIgnore;
            holdGo.transform.SetParent(pivotGo.transform, false);
            holdGo.transform.localPosition = new Vector3(0.34f, -0.26f, 0.62f);
            holdPivot = holdGo.transform;

            SerializedObject motorSo = new SerializedObject(motor);
            motorSo.FindProperty("cameraPivot").objectReferenceValue = pivotGo.transform;
            motorSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject interactorSo = new SerializedObject(hoseInteractor);
            interactorSo.FindProperty("holdPivot").objectReferenceValue = holdPivot;
            interactorSo.FindProperty("cameraTransform").objectReferenceValue = camGo.transform;
            interactorSo.ApplyModifiedPropertiesWithoutUndo();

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

            // 3 Office Desks
            CreateDeskProp(propsRoot.transform, "Desk_Center", new Vector3(-0.8f, 0f, -0.2f), 15f, p);
            CreateDeskProp(propsRoot.transform, "Desk_Right", new Vector3(3.6f, 0f, -0.8f), -25f, p);
            CreateDeskProp(propsRoot.transform, "Desk_Back", new Vector3(1.5f, 0f, 3.8f), 10f, p);

            // 2 Monitors sitting on desks
            CreateMonitorProp(propsRoot.transform, "Monitor_Center", new Vector3(-0.8f, 0.85f, -0.2f), p);
            CreateMonitorProp(propsRoot.transform, "Monitor_Right", new Vector3(3.6f, 0.85f, -0.8f), p);

            // 4 Chairs
            CreateChairProp(propsRoot.transform, "Chair_1", new Vector3(-0.9f, 0f, -1.4f), 20f, p);
            CreateChairProp(propsRoot.transform, "Chair_2", new Vector3(3.1f, 0f, -1.8f), -35f, p);
            CreateChairProp(propsRoot.transform, "Chair_3", new Vector3(-3.2f, 0f, 1.5f), 50f, p);
            CreateChairProp(propsRoot.transform, "Chair_4", new Vector3(1.6f, 0f, 2.6f), 160f, p);

            // 2 Filing Cabinets
            CreateBoxProp(propsRoot.transform, "Cabinet_1", new Vector3(6.8f, 0.75f, 1.5f), new Vector3(0.8f, 1.5f, 0.8f), 26f, 520, p.Metal);
            CreateBoxProp(propsRoot.transform, "Cabinet_2", new Vector3(-7.4f, 0.75f, -1.8f), new Vector3(0.8f, 1.5f, 0.8f), 26f, 520, p.Metal);

            // 3 Boxes/Crates
            CreateBoxProp(propsRoot.transform, "Crate_1", new Vector3(-2.6f, 0.35f, 0.5f), new Vector3(0.7f, 0.7f, 0.7f), 6f, 160, p.Wood);
            CreateBoxProp(propsRoot.transform, "Crate_2", new Vector3(5.6f, 0.35f, -2.5f), new Vector3(0.65f, 0.65f, 0.65f), 5.5f, 150, p.Wood);
            CreateBoxProp(propsRoot.transform, "Crate_3", new Vector3(5.6f, 1.0f, -2.5f), new Vector3(0.55f, 0.55f, 0.55f), 4.5f, 150, p.Wood);

            // 3 Gas Canisters
            CreateGasCanister(propsRoot.transform, "GasCanister_1", new Vector3(1.1f, 0.55f, -1.1f), p);
            CreateGasCanister(propsRoot.transform, "GasCanister_2", new Vector3(-4.0f, 0.55f, 2.2f), p);
            CreateGasCanister(propsRoot.transform, "GasCanister_3", new Vector3(6.0f, 0.55f, 3.6f), p);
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
            GameObject firesRoot = new GameObject("Fires");
            Vector3[] firePositions =
            {
                new Vector3(-0.8f, 0.85f, -0.2f),  // Center desk
                new Vector3(2.4f, 0.25f, 0.4f),    // Center-right floor
                new Vector3(-2.6f, 0.72f, 0.5f),   // Crate center-left
                new Vector3(-5.6f, 1.15f, 3.2f),   // Kitchen counter
                new Vector3(-6.8f, 0.25f, -1.2f),  // West bay
                new Vector3(1.5f, 0.85f, 3.8f),    // Back desk
                new Vector3(6.2f, 0.25f, 2.2f)     // East bay
            };

            for (int i = 0; i < firePositions.Length; i++)
            {
                CreateFireNode(firesRoot.transform, $"FireNode_{i + 1}", firePositions[i], p);
            }
        }

        private static void CreateFireNode(Transform parent, string name, Vector3 pos, MaterialPalette p)
        {
            GameObject fireGo = new GameObject(name);
            fireGo.layer = GameLayers.Fire;
            fireGo.transform.SetParent(parent, false);
            fireGo.transform.position = pos;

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

            GameObject lightGo = new GameObject("FireLight");
            lightGo.layer = GameLayers.Fire;
            lightGo.transform.SetParent(fireGo.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            Light fireLight = lightGo.AddComponent<Light>();
            fireLight.type = LightType.Point;
            fireLight.color = new Color(1f, 0.52f, 0.16f);
            fireLight.intensity = 3.5f;
            fireLight.range = 6.5f;
            fireLight.shadows = LightShadows.None;

            FireNode node = fireGo.AddComponent<FireNode>();
            SerializedObject so = new SerializedObject(node);
            so.FindProperty("fireParticles").objectReferenceValue = flamePs;
            so.FindProperty("smokeParticles").objectReferenceValue = smokePs;
            so.FindProperty("steamParticles").objectReferenceValue = steamPs;
            so.FindProperty("fireLight").objectReferenceValue = fireLight;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildTeammate(MaterialPalette p)
        {
            GameObject bob = new GameObject("Teammate_Bob");
            bob.layer = GameLayers.Teammate;
            bob.transform.position = new Vector3(1.8f, 0.05f, -0.8f);
            bob.transform.rotation = Quaternion.Euler(0f, -20f, 0f);

            CapsuleCollider col = bob.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.9f, 0f);
            col.height = 1.8f;
            col.radius = 0.35f;

            Rigidbody rb = bob.AddComponent<Rigidbody>();
            rb.mass = 45f;
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            NavMeshAgent agent = bob.AddComponent<NavMeshAgent>();
            agent.height = 1.8f;
            agent.radius = 0.38f;
            agent.speed = 4.2f;
            agent.angularSpeed = 360f;
            agent.acceleration = 12f;

            GameObject visualRoot = new GameObject("VisualRoot");
            visualRoot.layer = GameLayers.Teammate;
            visualRoot.transform.SetParent(bob.transform, false);

            // Legs
            CreateVisualPart(visualRoot.transform, "Leg_L", PrimitiveType.Capsule, new Vector3(-0.14f, 0.38f, 0f), new Vector3(0.22f, 0.38f, 0.22f), p.VisorDark, GameLayers.Teammate);
            CreateVisualPart(visualRoot.transform, "Leg_R", PrimitiveType.Capsule, new Vector3(0.14f, 0.38f, 0f), new Vector3(0.22f, 0.38f, 0.22f), p.VisorDark, GameLayers.Teammate);
            // Torso jacket
            CreateVisualPart(visualRoot.transform, "Torso", PrimitiveType.Cube, new Vector3(0f, 1.0f, 0f), new Vector3(0.56f, 0.72f, 0.36f), p.JacketOrange, GameLayers.Teammate);
            // Head + helmet + visor
            CreateVisualPart(visualRoot.transform, "Head", PrimitiveType.Sphere, new Vector3(0f, 1.54f, 0f), new Vector3(0.36f, 0.36f, 0.36f), new Color(0.95f, 0.78f, 0.66f), p.JacketOrange, GameLayers.Teammate, useCustomColor: true);
            CreateVisualPart(visualRoot.transform, "HelmetDome", PrimitiveType.Sphere, new Vector3(0f, 1.66f, 0f), new Vector3(0.42f, 0.28f, 0.42f), p.HelmetYellow, GameLayers.Teammate);
            CreateVisualPart(visualRoot.transform, "HelmetBrim", PrimitiveType.Cylinder, new Vector3(0f, 1.60f, 0.04f), new Vector3(0.48f, 0.03f, 0.52f), p.HelmetYellow, GameLayers.Teammate);
            CreateVisualPart(visualRoot.transform, "Visor", PrimitiveType.Cube, new Vector3(0f, 1.55f, 0.16f), new Vector3(0.28f, 0.10f, 0.12f), p.VisorDark, GameLayers.Teammate);

            // Extinguisher Arm + Toy Extinguisher
            GameObject armPivot = new GameObject("ExtinguisherArm");
            armPivot.layer = GameLayers.Teammate;
            armPivot.transform.SetParent(visualRoot.transform, false);
            armPivot.transform.localPosition = new Vector3(0.34f, 1.18f, 0.05f);

            CreateVisualPart(armPivot.transform, "Arm", PrimitiveType.Cube, new Vector3(0f, -0.15f, 0.15f), new Vector3(0.14f, 0.14f, 0.42f), p.JacketOrange, GameLayers.Teammate);
            CreateVisualPart(armPivot.transform, "ToyExtinguisher", PrimitiveType.Cylinder, new Vector3(0f, -0.22f, 0.38f), new Vector3(0.16f, 0.22f, 0.16f), p.HydrantRed, GameLayers.Teammate);

            ParticleSystem dizzyPs = CreateParticleSystem(
                bob.transform,
                "DizzyStars",
                new Vector3(0f, 1.95f, 0f),
                p.SoftParticle,
                new Color(1f, 0.92f, 0.2f, 0.95f),
                0.12f,
                0.18f,
                0.8f,
                0.5f,
                85f,
                14f,
                playOnAwake: false,
                loop: true);

            TeammatePhysicsHybrid physics = bob.AddComponent<TeammatePhysicsHybrid>();
            SerializedObject physSo = new SerializedObject(physics);
            physSo.FindProperty("dizzyStarsParticles").objectReferenceValue = dizzyPs;
            physSo.ApplyModifiedPropertiesWithoutUndo();

            TeammateAIController ai = bob.AddComponent<TeammateAIController>();
            SerializedObject aiSo = new SerializedObject(ai);
            aiSo.FindProperty("visualRoot").objectReferenceValue = visualRoot.transform;
            aiSo.FindProperty("extinguisherArm").objectReferenceValue = armPivot.transform;
            aiSo.ApplyModifiedPropertiesWithoutUndo();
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

            // Top-left stats panel
            RectTransform statsPanel = CreateUiPanel(canvasGo.transform, "StatsPanel", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(360f, 118f), new Color(0.05f, 0.06f, 0.08f, 0.65f));
            Text firesText = CreateUiText(statsPanel, "FiresLeftText", "Fires Left: 7 / 7", font, 30, TextAnchor.UpperLeft, new Color(1f, 0.62f, 0.2f), new Vector2(18f, -14f), new Vector2(324f, 44f), new Vector2(0f, 1f));
            Text dmgText = CreateUiText(statsPanel, "DamageText", "Damage: $0", font, 30, TextAnchor.UpperLeft, new Color(0.45f, 1f, 0.52f), new Vector2(18f, -62f), new Vector2(324f, 44f), new Vector2(0f, 1f));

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
                "[LMB] Spray (Recoil!)  |  [Space] Jet-Jump  |  [G] Drop Rogue Hose  |  [E] Grab  |  [R] Restart  |  [Esc] Cursor",
                font,
                19,
                TextAnchor.MiddleCenter,
                new Color(0.95f, 0.95f, 0.95f, 0.92f),
                new Vector2(0f, 20f),
                new Vector2(1500f, 36f),
                new Vector2(0.5f, 0f));

            // Victory banner
            RectTransform victoryBanner = CreateUiPanel(canvasGo.transform, "VictoryBanner", new Vector2(0.5f, 0.8f), new Vector2(0.5f, 0.8f), Vector2.zero, new Vector2(760f, 150f), new Color(0.05f, 0.14f, 0.08f, 0.88f));
            victoryBanner.pivot = new Vector2(0.5f, 0.5f);
            Text victoryText = CreateUiText(victoryBanner, "VictorySummaryText", "ALL FIRES EXTINGUISHED!", font, 28, TextAnchor.MiddleCenter, new Color(0.65f, 1f, 0.72f), Vector2.zero, new Vector2(720f, 130f), new Vector2(0.5f, 0.5f));
            victoryBanner.gameObject.SetActive(false);

            presenter.SetReferences(firesText, dmgText, promptText, controlsText, pressureLabel, fillImg, victoryBanner.gameObject, victoryText);
            return presenter;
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
            GameHudPresenter hudPresenter)
        {
            GameObject ctxGo = new GameObject("SceneContext");
            SceneContext sceneContext = ctxGo.AddComponent<SceneContext>();
            GameSceneInstaller installer = ctxGo.AddComponent<GameSceneInstaller>();
            installer.SetSceneReferences(playerMotor, cameraJuice, hudPresenter);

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
