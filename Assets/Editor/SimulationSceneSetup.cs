#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using RopeParticleLab.Core;

namespace RopeParticleLab.Editor
{
    /// <summary>
    /// Unity 编辑器辅助工具：
    /// 菜单栏提供一键打开/重建主仿真场景与命令行打包 Windows 演示程序功能。
    /// </summary>
    public static class SimulationSceneSetup
    {
        private const string MainScenePath = "Assets/Scenes/MainSimulation.unity";

        [MenuItem("Tools/Rope & Particle Lab/Open Main Simulation Scene")]
        public static void OpenMainScene()
        {
            if (File.Exists(MainScenePath))
            {
                EditorSceneManager.OpenScene(MainScenePath);
            }
            else
            {
                RebuildMainScene();
            }
        }

        [MenuItem("Tools/Rope & Particle Lab/Rebuild Main Simulation Scene")]
        public static void RebuildMainScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            Camera cam = camObj.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.2f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.043f, 0.067f, 0.125f, 1f);
            camObj.transform.position = new Vector3(0f, 0f, -10f);
            camObj.AddComponent<AudioListener>();

            GameObject root = new GameObject("SimulationRoot");
            root.AddComponent<SimulationManager>();

            EditorSceneManager.SaveScene(scene, MainScenePath);
            AssetDatabase.Refresh();
            Debug.Log("[Rope & Particle Lab] MainSimulation.unity rebuilt successfully.");
        }

        [MenuItem("Tools/Rope & Particle Lab/Build Windows Demo")]
        public static void BuildWindowsDemo()
        {
            EnsureAlwaysIncludedShader("Sprites/Default");
            EnsureAlwaysIncludedShader("RopeParticleLab/Particle2DAdditive");

            if (!File.Exists(MainScenePath))
            {
                RebuildMainScene();
            }

            string buildDir = Path.Combine(Directory.GetCurrentDirectory(), "Builds", "Win64");
            Directory.CreateDirectory(buildDir);
            string exePath = Path.Combine(buildDir, "RopeParticleLab.exe");

            BuildPlayerOptions opts = new BuildPlayerOptions
            {
                scenes = new[] { MainScenePath },
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(opts);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[Rope & Particle Lab] Build SUCCEEDED: {exePath} ({summary.totalSize / (1024f * 1024f):F1} MB)");
                if (Application.isBatchMode || Environment.GetEnvironmentVariable("UNITY_AUTO_QUIT") == "1")
                {
                    EditorApplication.Exit(0);
                }
            }
            else
            {
                Debug.LogError($"[Rope & Particle Lab] Build FAILED: {summary.result} (errors={summary.totalErrors})");
                if (Application.isBatchMode || Environment.GetEnvironmentVariable("UNITY_AUTO_QUIT") == "1")
                {
                    EditorApplication.Exit(1);
                }
            }
        }

        private static void EnsureAlwaysIncludedShader(string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogWarning($"[Rope & Particle Lab] Shader not found: {shaderName}");
                return;
            }

            UnityEngine.Object graphicsSettingsObj = AssetDatabase.LoadAssetAtPath<GraphicsSettings>("ProjectSettings/GraphicsSettings.asset");
            if (graphicsSettingsObj == null) return;

            SerializedObject serialized = new SerializedObject(graphicsSettingsObj);
            SerializedProperty arrayProp = serialized.FindProperty("m_AlwaysIncludedShaders");
            if (arrayProp == null) return;

            for (int i = 0; i < arrayProp.arraySize; i++)
            {
                if (arrayProp.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                {
                    return;
                }
            }

            int newIdx = arrayProp.arraySize;
            arrayProp.InsertArrayElementAtIndex(newIdx);
            arrayProp.GetArrayElementAtIndex(newIdx).objectReferenceValue = shader;
            serialized.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            Debug.Log($"[Rope & Particle Lab] Added shader to AlwaysIncludedShaders: {shaderName}");
        }
    }
}
#endif
