using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Roc.EditorTools
{
    public static class RocProject
    {
        const string SceneAsset = "Assets/Roc/Scenes/游戏.unity";
        const string Prefabs = "Assets/Roc/Prefabs";
        const string GlassMaterial = "Assets/Roc/Materials/封面玻璃.mat";
        static readonly string[] routes = { "Menu", "Opening", "Desk", "Investigation", "Interviews", "Ending" };

        [MenuItem("R.O.C./创建可编辑场景")]
        public static void CreateEditableScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SceneAsset))
                throw new InvalidOperationException("可编辑场景已存在。请直接打开场景或 Prefab 编辑。");

            var targetTypes = routes.Select(route => Type.GetType("Roc." + route + "Page, Assembly-CSharp")
                ?? throw new InvalidOperationException("Missing native page " + route)).ToArray();

            Directory.CreateDirectory(Prefabs);
            AssetDatabase.Refresh();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "游戏";
            var root = new GameObject("R.O.C 原生游戏");
            var controller = root.AddComponent<RocGame>();
            var camera = new GameObject("主摄像机", typeof(Camera), typeof(AudioListener));
            camera.transform.SetParent(root.transform, false);
            camera.tag = "MainCamera";
            var view = camera.GetComponent<Camera>();
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color32(17, 12, 13, 255);
            view.cullingMask = 0;
            view.orthographic = true;

            var surface = new GameObject("横屏画布", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            surface.transform.SetParent(root.transform, false);
            var canvas = surface.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = surface.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .35f;
            var safe = RocUi.Rect(surface.transform, "安全显示区域", Vector2.zero, Vector2.one);

            var eventSystem = new GameObject("鼠标与触摸", typeof(EventSystem), typeof(StandaloneInputModule));
            eventSystem.transform.SetParent(root.transform, false);
            var mixer = new GameObject("声音轨");
            mixer.transform.SetParent(root.transform, false);
            var sources = new[] { "配乐 A", "配乐 B", "人物配音", "交互音效" }.Select(name =>
            {
                var child = new GameObject(name, typeof(AudioSource));
                child.transform.SetParent(mixer.transform, false);
                var track = child.GetComponent<AudioSource>();
                track.playOnAwake = false;
                track.spatialBlend = 0f;
                return track;
            }).ToArray();

            var shader = Shader.Find("Roc/MenuGlass");
            var material = AssetDatabase.LoadAssetAtPath<Material>(GlassMaterial);
            if (!material && shader)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, GlassMaterial);
            }
            var pages = new RocPage[targetTypes.Length];
            for (int index = 0; index < routes.Length; index++)
            {
                string route = routes[index];
                // Author each screen as its own Prefab. The scene retains an editable instance.
                var box = RocUi.Rect(safe, route, Vector2.zero, Vector2.one);
                var page = (RocPage)box.gameObject.AddComponent(targetTypes[index]);
                targetTypes[index].GetMethod("BuildLayout", BindingFlags.Public | BindingFlags.Instance)?.Invoke(page, null);
                if (page is MenuPage cover) cover.SetGlass(material);
                PrefabUtility.SaveAsPrefabAssetAndConnect(box.gameObject, Prefabs + "/" + route + ".prefab", InteractionMode.AutomatedAction);
                pages[index] = page;
                box.gameObject.SetActive(route == "Menu");
            }
            controller.Configure(pages, safe, sources);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, SceneAsset);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(SceneAsset, true) };
            ConfigurePlayers();
            AssetDatabase.SaveAssets();
            Debug.Log("ROC EDITABLE SCENE READY: " + SceneAsset);
        }

        [MenuItem("R.O.C./重建可编辑场景")]
        public static void RebuildEditableScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SceneAsset))
                AssetDatabase.DeleteAsset(SceneAsset);
            foreach (var route in routes)
            {
                var prefabPath = Prefabs + "/" + route + ".prefab";
                if (File.Exists(prefabPath)) AssetDatabase.DeleteAsset(prefabPath);
            }
            if (File.Exists(GlassMaterial)) AssetDatabase.DeleteAsset(GlassMaterial);
            AssetDatabase.Refresh();
            CreateEditableScene();
        }

        public static void CreateAndBuildWindows()
        {
            CreateEditableScene();
            BuildWindows();
        }

        public static void RebuildAndBuildWindows()
        {
            RebuildEditableScene();
            ApplyTestShortcuts(true);
            BuildWindows();
        }

        public static void RebuildAndBuildAndroid()
        {
            RebuildEditableScene();
            ApplyTestShortcuts(true);
            BuildAndroid();
        }

        [MenuItem("R.O.C./构建 Windows 正式版")]
        public static void RebuildAndBuildWindowsFormal()
        {
            RebuildEditableScene();
            ApplyTestShortcuts(false);
            Build(BuildTarget.StandaloneWindows64, Output(Path.Combine("正式版", "电脑版"), "ROC.exe"));
        }

        [MenuItem("R.O.C./构建 Android 正式版")]
        public static void RebuildAndBuildAndroidFormal()
        {
            RebuildEditableScene();
            ApplyTestShortcuts(false);
            EditorUserBuildSettings.buildAppBundle = false;
            Build(BuildTarget.Android, Output(Path.Combine("正式版", "手机版"), "ROC-Android.apk"));
        }

        static void ApplyTestShortcuts(bool enabled)
        {
            var scene = EditorSceneManager.OpenScene(SceneAsset, OpenSceneMode.Single);
            var game = UnityEngine.Object.FindAnyObjectByType<RocGame>(FindObjectsInactive.Include);
            if (game == null) throw new InvalidOperationException("场景中未找到 RocGame。");
            game.SetTestShortcuts(enabled);
            EditorUtility.SetDirty(game);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, SceneAsset);
            AssetDatabase.SaveAssets();
        }

        static void ConfigurePlayers()
        {
            PlayerSettings.productName = "R.O.C 罪案之歌";
            PlayerSettings.companyName = "Roc Studio";
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.rocstudio.requiemofcrime");
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.rocstudio.requiemofcrime");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
        }

        static string Output(string folder, string filename)
        {
            var arguments = Environment.GetCommandLineArgs();
            var custom = Array.IndexOf(arguments, "-rocOutput");
            if (custom >= 0 && custom + 1 < arguments.Length) return Path.GetFullPath(arguments[custom + 1]);
            return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "..", "成品", "Unity原生双端版", folder, filename));
        }

        [MenuItem("R.O.C./构建 Windows 测试版")]
        public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, Output("电脑版", "ROC.exe"));

        [MenuItem("R.O.C./构建 Android 测试版")]
        public static void BuildAndroid()
        {
            EditorUserBuildSettings.buildAppBundle = false;
            Build(BuildTarget.Android, Output("手机版", "ROC-Android（测试版）.apk"));
        }

        [MenuItem("R.O.C./导出 iOS 工程")]
        public static void ExportIOS() => Build(BuildTarget.iOS, Output("手机版", "iOS-Xcode"));

        static void Build(BuildTarget target, string destination)
        {
            if (!File.Exists(SceneAsset)) throw new FileNotFoundException("缺少游戏场景", SceneAsset);
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            var result = BuildPipeline.BuildPlayer(new[] { SceneAsset }, destination, target, BuildOptions.None);
            if (result.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException(target + " 构建失败，详见 Unity 日志。");
            Debug.Log("ROC BUILD SUCCESS " + target + " " + result.summary.totalSize + " " + destination);
        }
    }
}


