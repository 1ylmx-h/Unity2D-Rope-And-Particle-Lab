#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using RopeParticleLab.Core;

namespace RopeParticleLab.Editor
{
    /// <summary>
    /// Unity 编辑器辅助工具：
    /// 菜单栏提供一键打开/重建主仿真场景功能，方便演示与调试。
    /// </summary>
    public static class SimulationSceneSetup
    {
        private const string MainScenePath = "Assets/Scenes/MainSimulation.unity";

        [MenuItem("Tools/Rope & Particle Lab/Open Main Simulation Scene")]
        public static void OpenMainScene()
        {
            if (System.IO.File.Exists(MainScenePath))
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
    }
}
#endif
