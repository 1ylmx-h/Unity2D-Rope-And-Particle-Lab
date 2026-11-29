using System;
using System.Collections;
using System.IO;
using UnityEngine;
using RopeParticleLab.Rope;
using RopeParticleLab.Particles;

namespace RopeParticleLab.Core
{
    /// <summary>
    /// 命令行驱动的自动演示导演与逐帧捕获器：
    /// 仅当启动参数包含 "-recordDemo <目录>" 时激活，对正常手动运行零影响。
    /// 使用固定步长 Time.captureFramerate = 30 完整演示绳索、粒子与联动模式的全部核心特性。
    /// </summary>
    public class DemoVideoRecorder : MonoBehaviour
    {
        private const int TargetFps = 30;
        private const float TotalDurationSeconds = 48.0f;

        private SimulationManager _manager;
        private string _outputDir;
        private int _frameIndex;
        private int _totalFrames;
        private int _stage = -1;
        private bool _cutStarted;
        private int _fireworkBeat;

        public static void AttachIfRequested(SimulationManager manager)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-recordDemo", StringComparison.OrdinalIgnoreCase))
                {
                    DemoVideoRecorder rec = manager.gameObject.AddComponent<DemoVideoRecorder>();
                    rec.Begin(manager, args[i + 1]);
                    return;
                }
            }
        }

        private void Begin(SimulationManager manager, string outputDir)
        {
            _manager = manager;
            _outputDir = outputDir;
            _totalFrames = Mathf.RoundToInt(TotalDurationSeconds * TargetFps);

            Directory.CreateDirectory(_outputDir);
            Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
            Time.captureFramerate = TargetFps;
            Application.runInBackground = true;

            Debug.Log($"[DemoVideoRecorder] Recording {_totalFrames} frames @ {TargetFps}fps -> {_outputDir}");
            StartCoroutine(CaptureLoop());
        }

        private void Update()
        {
            if (_manager == null) return;

            float t = (float)_frameIndex / TargetFps;
            RunChoreography(t);
        }

        private void RunChoreography(float t)
        {
            float cx = _manager.PlayBounds.center.x;
            float cy = _manager.PlayBounds.center.y;

            // ================= 阶段 0 (0.0s - 6.5s)：单绳摆动 + 抓取甩动 + 障碍物碰撞 =================
            if (t < 6.5f)
            {
                if (_stage != 0)
                {
                    _stage = 0;
                    _manager.RopeSim.SolverType = RopeSolverType.VerletPBD;
                    _manager.RopeSim.CurrentPreset = RopePreset.SingleRope;
                    _manager.RopeSim.ShowTensionHeatmap = true;
                    _manager.RopeSim.ShowNodes = true;
                    _manager.RopeSim.ShowVelocityVectors = false;
                    _manager.RopeSim.WindStrength = 2.0f;
                    _manager.SwitchMode(LabSimulationMode.RopeOnly);
                    _manager.Obstacle.Position = new Vector2(cx + 1.8f, -1.0f);
                    _manager.Obstacle.SyncTransform();
                }

                // 0.8s - 2.3s：抓起绳索末端拉高再松手甩动
                if (t >= 0.8f && t < 2.3f)
                {
                    float u = (t - 0.8f) / 1.5f;
                    Vector2 pullPos = Vector2.Lerp(new Vector2(cx + 3.2f, -1.2f), new Vector2(cx - 3.6f, 2.4f), Mathf.SmoothStep(0f, 1f, u));
                    _manager.RopeSim.ScriptedPullNode(_manager.RopeSim.NodeCount - 1, pullPos, release: false);
                }
                else
                {
                    _manager.RopeSim.ScriptedPullNode(-1, Vector2.zero, release: true);
                }

                // 3.0s - 6.2s：移动圆形障碍物去撞击摆动中的绳索
                if (t >= 3.0f)
                {
                    float u = (t - 3.0f) / 3.2f;
                    float ox = cx + Mathf.Sin(u * Mathf.PI * 1.4f) * 2.2f;
                    _manager.Obstacle.Position = new Vector2(ox, -0.7f);
                    _manager.Obstacle.SyncTransform();
                }
            }
            // ================= 阶段 1 (6.5s - 12.0s)：Euler 弹簧质点 + 悬索吊桥 + 速度矢量 =================
            else if (t < 12.0f)
            {
                if (_stage != 1)
                {
                    _stage = 1;
                    _manager.RopeSim.ScriptedPullNode(-1, Vector2.zero, release: true);
                    _manager.RopeSim.SolverType = RopeSolverType.SemiImplicitEuler;
                    _manager.RopeSim.ShowVelocityVectors = true;
                    _manager.RopeSim.WindStrength = 2.8f;
                    _manager.RopeSim.BuildPreset(RopePreset.SuspensionBridge);
                    _manager.RopeSim.ApplyImpulseWave(7.2f);
                    _manager.Obstacle.Position = new Vector2(cx, -2.5f);
                    _manager.Obstacle.SyncTransform();
                }

                // 将圆盘向上顶起悬索桥中部，再回落
                float local = t - 6.5f;
                float oy = -2.5f + Mathf.Sin(Mathf.Clamp01(local / 5.0f) * Mathf.PI) * 3.2f;
                _manager.Obstacle.Position = new Vector2(cx + Mathf.Sin(local * 1.2f) * 1.4f, oy);
                _manager.Obstacle.SyncTransform();
            }
            // ================= 阶段 2 (12.0s - 18.5s)：布料网格 + 强风 + 剪刀横切 =================
            else if (t < 18.5f)
            {
                if (_stage != 2)
                {
                    _stage = 2;
                    _cutStarted = false;
                    _manager.RopeSim.SolverType = RopeSolverType.VerletPBD;
                    _manager.RopeSim.ShowVelocityVectors = false;
                    _manager.RopeSim.CutMode = true;
                    _manager.RopeSim.WindStrength = 6.2f;
                    _manager.RopeSim.BuildPreset(RopePreset.ClothCurtain);
                    _manager.Obstacle.Position = new Vector2(cx + 0.5f, -2.35f);
                    _manager.Obstacle.SyncTransform();
                }

                // 14.5s - 15.5s：沿布料中部横向划出一刀，观察撕裂下落与圆盘缠绕
                if (t >= 14.5f && t <= 15.5f)
                {
                    float prevU = Mathf.Clamp01((t - 14.5f - (1f / TargetFps)) / 1.0f);
                    float curU = Mathf.Clamp01((t - 14.5f) / 1.0f);
                    Vector2 p1 = new Vector2(Mathf.Lerp(cx - 4.4f, cx + 4.4f, prevU), 0.75f);
                    Vector2 p2 = new Vector2(Mathf.Lerp(cx - 4.4f, cx + 4.4f, curU), 0.45f);
                    if (_cutStarted)
                    {
                        _manager.RopeSim.ScriptedCutLine(p1, p2);
                    }
                    _cutStarted = true;
                }
            }
            // ================= 阶段 3 (18.5s - 25.0s)：粒子系统 - 物理喷泉 + 障碍物折射 =================
            else if (t < 25.0f)
            {
                if (_stage != 3)
                {
                    _stage = 3;
                    _manager.RopeSim.CutMode = false;
                    _manager.ParticleSim.CurrentPreset = ParticlePreset.Fountain;
                    _manager.SwitchMode(LabSimulationMode.ParticleOnly);
                    _manager.Obstacle.Position = new Vector2(cx - 2.6f, 0.3f);
                    _manager.Obstacle.IsVisible = true;
                    _manager.Obstacle.SyncTransform();
                }

                float local = t - 18.5f;
                float ox = cx + Mathf.Sin(local * 1.15f - 1.1f) * 2.4f;
                float oy = 0.25f + Mathf.Cos(local * 1.5f) * 0.75f;
                _manager.Obstacle.Position = new Vector2(ox, oy);
                _manager.Obstacle.SyncTransform();
            }
            // ================= 阶段 4 (25.0s - 30.5s)：粒子系统 - 火焰火星 + 风场摆动 =================
            else if (t < 30.5f)
            {
                if (_stage != 4)
                {
                    _stage = 4;
                    _manager.SwitchParticlePreset(ParticlePreset.FireAndEmbers);
                    _manager.Obstacle.Position = new Vector2(cx + 2.4f, 0.4f);
                    _manager.Obstacle.SyncTransform();
                }

                float local = t - 25.0f;
                _manager.ParticleSim.WindStrength = Mathf.Sin(local * 1.4f) * 5.2f;
                _manager.ParticleSim.EmitterPosition = new Vector2(cx + Mathf.Sin(local * 0.9f) * 2.2f, _manager.PlayBounds.yMin + 0.85f);
            }
            // ================= 阶段 5 (30.5s - 37.0s)：粒子系统 - 双阶段物理烟花 =================
            else if (t < 37.0f)
            {
                if (_stage != 5)
                {
                    _stage = 5;
                    _fireworkBeat = 0;
                    _manager.SwitchParticlePreset(ParticlePreset.Fireworks);
                }

                float local = t - 30.5f;
                if (local > 1.2f && _fireworkBeat == 0)
                {
                    _fireworkBeat = 1;
                    _manager.ParticleSim.ExplodeFireworkAt(new Vector2(cx, 1.8f), 0.92f, 2); // 心形烟花
                }
                else if (local > 2.8f && _fireworkBeat == 1)
                {
                    _fireworkBeat = 2;
                    _manager.ParticleSim.ExplodeFireworkAt(new Vector2(cx - 2.6f, 2.2f), 0.56f, 1); // 双环烟花
                    _manager.ParticleSim.ExplodeFireworkAt(new Vector2(cx + 2.6f, 2.0f), 0.12f, 0); // 球形烟花
                }
                else if (local > 4.4f && _fireworkBeat == 2)
                {
                    _fireworkBeat = 3;
                    _manager.ParticleSim.ExplodeFireworkAt(new Vector2(cx + 0.5f, 1.5f), 0.78f, 2); // 紫色心形
                }
            }
            // ================= 阶段 6 (37.0s - 42.0s)：粒子系统 - 引力漩涡 + 引力井/斥力冲击波 =================
            else if (t < 42.0f)
            {
                if (_stage != 6)
                {
                    _stage = 6;
                    _manager.SwitchParticlePreset(ParticlePreset.GalaxyVortex);
                    _manager.Obstacle.IsVisible = false;
                    _manager.Obstacle.SyncTransform();
                }

                float local = t - 37.0f;
                if (local < 2.8f)
                {
                    // 移动的强引力黑洞
                    Vector2 well = new Vector2(cx + Mathf.Cos(local * 1.8f) * 2.2f, cy + Mathf.Sin(local * 1.8f) * 1.2f);
                    _manager.ParticleSim.SetScriptedForce(true, attractor: true, repulsor: false, well);
                }
                else if (local < 4.0f)
                {
                    // 中心斥力冲击波
                    _manager.ParticleSim.SetScriptedForce(true, attractor: false, repulsor: true, new Vector2(cx, cy));
                }
                else
                {
                    _manager.ParticleSim.SetScriptedForce(false, false, false, Vector2.zero);
                }
            }
            // ================= 阶段 7 (42.0s - 48.0s)：绳索 + 粒子火花联动模式 =================
            else
            {
                if (_stage != 7)
                {
                    _stage = 7;
                    _manager.ParticleSim.SetScriptedForce(false, false, false, Vector2.zero);
                    _manager.RopeSim.SolverType = RopeSolverType.VerletPBD;
                    _manager.RopeSim.CurrentPreset = RopePreset.SingleRope;
                    _manager.RopeSim.WindStrength = 3.2f;
                    _manager.SwitchMode(LabSimulationMode.CombinedSparkler);
                    _manager.RopeSim.ApplyImpulseWave(10.5f);
                }

                float local = t - 42.0f;
                float ox = cx + Mathf.Sin(local * 1.6f) * 2.1f;
                _manager.Obstacle.Position = new Vector2(ox, -1.1f);
                _manager.Obstacle.SyncTransform();

                if (local > 2.6f && local < 3.6f)
                {
                    float u = (local - 2.6f);
                    Vector2 whip = new Vector2(Mathf.Lerp(cx - 3.4f, cx + 3.6f, u), 1.6f - u * 1.2f);
                    _manager.RopeSim.ScriptedPullNode(_manager.RopeSim.NodeCount - 1, whip, release: false);
                }
                else
                {
                    _manager.RopeSim.ScriptedPullNode(-1, Vector2.zero, release: true);
                }
            }
        }

        private IEnumerator CaptureLoop()
        {
            // 跳过首帧初始化确保 HUD 字体与网格已完全就绪
            yield return new WaitForEndOfFrame();

            while (_frameIndex < _totalFrames)
            {
                yield return new WaitForEndOfFrame();

                Texture2D frameTex = ScreenCapture.CaptureScreenshotAsTexture();
                if (frameTex != null)
                {
                    byte[] jpg = frameTex.EncodeToJPG(93);
                    UnityEngine.Object.Destroy(frameTex);

                    string filePath = Path.Combine(_outputDir, $"frame_{_frameIndex:D5}.jpg");
                    File.WriteAllBytes(filePath, jpg);
                }

                _frameIndex++;
            }

            Debug.Log($"[DemoVideoRecorder] Finished recording {_frameIndex} frames. Quitting.");
            Application.Quit();
        }
    }
}
