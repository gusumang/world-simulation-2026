using System;
using System.IO;
using Earth.Unity;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Earth.EditorTools
{
    /// <summary>One-off project setup, run with Unity -batchmode -executeMethod (without -quit: the methods exit themselves).</summary>
    public static class ProjectSetup
    {
        private static AddAndRemoveRequest _install;

        public static void InstallPackages()
        {
            _install = Client.AddAndRemove(new[]
            {
                "com.unity.render-pipelines.universal",
                "com.unity.inputsystem",
                "com.unity.nuget.newtonsoft-json",
                "com.unity.test-framework",
            });
            EditorApplication.update += WaitForInstall;
        }

        public const string ScenePath = "Assets/Earth/Scenes/Globe.unity";

        /// <summary>URP asset, linear colour, Input System, and the Globe scene in the build list.</summary>
        public static void Configure()
        {
            Directory.CreateDirectory("Assets/Earth/Settings");
            Directory.CreateDirectory("Assets/Earth/Scenes");

            var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(renderer, "Assets/Earth/Settings/EarthRenderer.asset");
            ResourceReloader.ReloadAllNullIn(renderer, UniversalRenderPipelineAsset.packagePath);
            var pipeline = UniversalRenderPipelineAsset.Create(renderer);
            AssetDatabase.CreateAsset(pipeline, "Assets/Earth/Settings/EarthPipeline.asset");
            GraphicsSettings.defaultRenderPipeline = pipeline;

            PlayerSettings.colorSpace = ColorSpace.Linear;
            var player = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            player.FindProperty("activeInputHandler").intValue = 1; // Input System only
            player.ApplyModifiedPropertiesWithoutUndo();

            CreateScene();
            AssetDatabase.SaveAssets();
            EditorApplication.Exit(0);
        }

        /// <summary>Writes the Globe scene (one Bootstrap object) and puts it in the build list. Standalone: run with -quit.</summary>
        public static void CreateScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Bootstrap").AddComponent<GlobeBootstrap>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        /// <summary>
        /// Builds the Globe scene in edit mode, runs the simulation and saves a 1280x720 PNG. Command line:
        /// -shot path -lat deg -lon deg -ticks n (the camera looks down at that point after n ticks).
        /// Needs graphics: run -batchmode without -nographics.
        /// </summary>
        public static void CaptureScreenshot()
        {
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.OpenScene(ScenePath);

            var bootstrap = UnityEngine.Object.FindFirstObjectByType<GlobeBootstrap>();
            bootstrap.Build();
            var ticks = long.Parse(Argument("-ticks"));
            while (bootstrap.Host.Ticks < ticks)
            {
                bootstrap.Host.Step((int)Math.Min(100, ticks - bootstrap.Host.Ticks), double.MaxValue);
            }

            UnityEngine.Object.FindFirstObjectByType<GlobeView>().Apply(bootstrap.Host.View);
            var camera = UnityEngine.Object.FindFirstObjectByType<Camera>();
            camera.GetComponent<OrbitCamera>().SetView(double.Parse(Argument("-lat")), double.Parse(Argument("-lon")), 3f);

            var target = new RenderTexture(1280, 720, 24);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(1280, 720, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            File.WriteAllBytes(Argument("-shot"), image.EncodeToPNG());
            EditorApplication.Exit(0);
        }

        private static string Argument(string name)
        {
            var args = Environment.GetCommandLineArgs();
            return args[Array.IndexOf(args, name) + 1];
        }

        private static void WaitForInstall()
        {
            if (!_install.IsCompleted)
            {
                return;
            }

            if (_install.Status == StatusCode.Failure)
            {
                Debug.LogError("InstallPackages failed: " + _install.Error.message);
            }

            EditorApplication.Exit(_install.Status == StatusCode.Success ? 0 : 1);
        }
    }
}
