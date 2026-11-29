using System.Collections.Generic;
using UnityEngine;
using RopeParticleLab.Rope;
using RopeParticleLab.Particles;
using RopeParticleLab.UI;

namespace RopeParticleLab.Core
{
    public enum LabSimulationMode
    {
        RopeOnly = 0,
        ParticleOnly = 1,
        CombinedSparkler = 2
    }

    /// <summary>
    /// 顶层仿真协调器：
    /// 自动初始化 2D 相机、物理绳索模拟器、自定义粒子系统、可拖拽圆形障碍物、蓝图网格与中文控制 HUD。
    /// 支持单工程一键切换：纯绳索模式 / 纯粒子模式 / 绳索火花联动模式。
    /// </summary>
    public class SimulationManager : MonoBehaviour
    {
        [Header("Mode & Simulation Control")]
        public LabSimulationMode CurrentMode = LabSimulationMode.RopeOnly;
        public bool IsPaused = false;
        public float TimeScale = 1.0f;

        [Header("Scene Bounds")]
        public Rect PlayBounds = new Rect(-4.9f, -4.45f, 13.7f, 8.45f);

        public RopeSimulator2D RopeSim { get; private set; }
        public ParticleSystem2DCustom ParticleSim { get; private set; }
        public Obstacle2D Obstacle { get; private set; }
        public GridRenderer2D GridRenderer { get; private set; }
        public SimulationHUD Hud { get; private set; }
        public Camera MainCam { get; private set; }

        public float SmoothedFps { get; private set; } = 60f;

        private readonly List<Vector2> _tipPositions = new List<Vector2>(16);
        private readonly List<Vector2> _tipVelocities = new List<Vector2>(16);
        private float _sparkEmitAccum;

        /// <summary>
        /// 兜底自动引导：即使在新建空场景下点击 Play，也会自动创建 SimulationRoot 并启动完整仿真。
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureSimulationRootExists()
        {
#if UNITY_2023_1_OR_NEWER
            SimulationManager existing = Object.FindFirstObjectByType<SimulationManager>();
#else
            SimulationManager existing = Object.FindObjectOfType<SimulationManager>();
#endif
            if (existing == null)
            {
                GameObject root = new GameObject("SimulationRoot");
                root.AddComponent<SimulationManager>();
            }
        }

        private void Awake()
        {
            Application.targetFrameRate = 120;
            SetupCamera();
            EnsureSubsystems();
            SyncBoundsToSubsystems();
        }

        private void Start()
        {
            SwitchMode(CurrentMode);
            DemoVideoRecorder.AttachIfRequested(this);
        }

        private void SetupCamera()
        {
            MainCam = Camera.main;
            if (MainCam == null)
            {
                GameObject camObj = new GameObject("Main Camera");
                camObj.tag = "MainCamera";
                MainCam = camObj.AddComponent<Camera>();
            }

            MainCam.orthographic = true;
            MainCam.orthographicSize = 5.2f;
            MainCam.transform.position = new Vector3(0f, 0f, -10f);
            MainCam.clearFlags = CameraClearFlags.SolidColor;
            MainCam.backgroundColor = new Color(0.043f, 0.067f, 0.125f, 1f); // 深邃蓝黑 #0B1120
        }

        private void EnsureSubsystems()
        {
            GridRenderer = GetComponentInChildren<GridRenderer2D>();
            if (GridRenderer == null)
            {
                GameObject obj = new GameObject("GridRenderer2D");
                obj.transform.SetParent(transform, false);
                GridRenderer = obj.AddComponent<GridRenderer2D>();
            }

            Obstacle = GetComponentInChildren<Obstacle2D>();
            if (Obstacle == null)
            {
                GameObject obj = new GameObject("Obstacle2D");
                obj.transform.SetParent(transform, false);
                Obstacle = obj.AddComponent<Obstacle2D>();
            }

            RopeSim = GetComponentInChildren<RopeSimulator2D>();
            if (RopeSim == null)
            {
                GameObject obj = new GameObject("RopeSimulator2D");
                obj.transform.SetParent(transform, false);
                RopeSim = obj.AddComponent<RopeSimulator2D>();
            }

            ParticleSim = GetComponentInChildren<ParticleSystem2DCustom>();
            if (ParticleSim == null)
            {
                GameObject obj = new GameObject("ParticleSystem2DCustom");
                obj.transform.SetParent(transform, false);
                ParticleSim = obj.AddComponent<ParticleSystem2DCustom>();
            }

            Hud = GetComponent<SimulationHUD>();
            if (Hud == null)
            {
                Hud = gameObject.AddComponent<SimulationHUD>();
            }

            RopeSim.Obstacle = Obstacle;
            ParticleSim.Obstacle = Obstacle;
            Hud.Manager = this;
        }

        private void SyncBoundsToSubsystems()
        {
            RopeSim.PlayBounds = PlayBounds;
            ParticleSim.PlayBounds = PlayBounds;
            Obstacle.PlayBounds = PlayBounds;
            GridRenderer.BuildGrid(PlayBounds, 1.0f);
        }

        public void SwitchMode(LabSimulationMode mode)
        {
            CurrentMode = mode;

            float cx = PlayBounds.center.x;
            switch (mode)
            {
                case LabSimulationMode.RopeOnly:
                    RopeSim.SetRenderVisible(true);
                    ParticleSim.SetRenderVisible(false);
                    ParticleSim.ClearAllParticles();
                    Obstacle.Position = new Vector2(cx + 0.6f, -0.7f);
                    Obstacle.IsVisible = true;
                    Obstacle.SyncTransform();
                    RopeSim.BuildPreset(RopeSim.CurrentPreset);
                    break;

                case LabSimulationMode.ParticleOnly:
                    RopeSim.SetRenderVisible(false);
                    ParticleSim.SetRenderVisible(true);
                    Obstacle.Position = new Vector2(cx + 0.8f, -0.4f);
                    Obstacle.IsVisible = ParticleSim.CurrentPreset != ParticlePreset.Fireworks;
                    Obstacle.SyncTransform();
                    ParticleSim.ApplyPreset(ParticleSim.CurrentPreset, clearExisting: true);
                    break;

                case LabSimulationMode.CombinedSparkler:
                    RopeSim.SetRenderVisible(true);
                    ParticleSim.SetRenderVisible(true);
                    ParticleSim.ClearAllParticles();
                    ParticleSim.Gravity = RopeSim.Gravity * 0.85f;
                    ParticleSim.WindStrength = RopeSim.WindStrength * 0.8f;
                    ParticleSim.Turbulence = 1.6f;
                    ParticleSim.Bounciness = 0.62f;
                    ParticleSim.VelocityStretch = true;
                    ParticleSim.EnableCollisions = true;
                    Obstacle.Position = new Vector2(cx + 0.6f, -1.1f);
                    Obstacle.IsVisible = true;
                    Obstacle.SyncTransform();
                    RopeSim.BuildPreset(RopeSim.CurrentPreset);
                    RopeSim.ApplyImpulseWave(6.5f);
                    break;
            }
        }

        public void ResetCurrentSimulation()
        {
            SwitchMode(CurrentMode);
        }

        private void Update()
        {
            // 更新平滑帧率
            float instFps = 1f / Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
            SmoothedFps = Mathf.Lerp(SmoothedFps, instFps, 0.1f);

            HandleGlobalHotkeys();

            Vector2 mouseWorld = GetMouseWorldPosition();
            bool mouseOverUI = Hud != null && Hud.IsMouseOverUI();

            // 交互优先级：UI > 障碍物拖拽 > 绳索/粒子交互
            bool obstacleGrabbed = false;
            if (!RopeSim.IsDraggingNode)
            {
                obstacleGrabbed = Obstacle.HandleInput(mouseWorld, mouseOverUI);
            }

            if (CurrentMode == LabSimulationMode.RopeOnly || CurrentMode == LabSimulationMode.CombinedSparkler)
            {
                RopeSim.HandleInput(mouseWorld, mouseOverUI, obstacleGrabbed);
            }
            else if (CurrentMode == LabSimulationMode.ParticleOnly)
            {
                ParticleSim.HandleInput(mouseWorld, mouseOverUI, obstacleGrabbed);
            }

            if (!IsPaused)
            {
                StepAll(Time.deltaTime * TimeScale);
            }
            else
            {
                // 暂停期间拖动节点或障碍物仍实时刷新网格视觉
                if (CurrentMode != LabSimulationMode.ParticleOnly)
                {
                    RopeSim.RebuildMeshes();
                }
            }
        }

        public void StepSingleFrame()
        {
            StepAll(1f / 60f);
        }

        private void StepAll(float dt)
        {
            switch (CurrentMode)
            {
                case LabSimulationMode.RopeOnly:
                    RopeSim.StepSimulation(dt);
                    break;

                case LabSimulationMode.ParticleOnly:
                    ParticleSim.StepSimulation(dt, emitPresetParticles: true);
                    break;

                case LabSimulationMode.CombinedSparkler:
                    RopeSim.StepSimulation(dt);

                    // 同步环境风力与重力，使火花与绳索受力一致
                    ParticleSim.Gravity = RopeSim.Gravity * 0.85f;
                    ParticleSim.WindStrength = RopeSim.WindStrength * 0.85f;

                    // 从绳索末端节点发射高速火花
                    RopeSim.CollectTipKinematics(_tipPositions, _tipVelocities);
                    _sparkEmitAccum += dt * 165f;
                    int sparksPerTip = Mathf.FloorToInt(_sparkEmitAccum);
                    if (sparksPerTip > 0)
                    {
                        _sparkEmitAccum -= sparksPerTip;
                        int capped = Mathf.Min(sparksPerTip, 6);
                        for (int i = 0; i < _tipPositions.Count; i++)
                        {
                            ParticleSim.EmitRopeSparks(_tipPositions[i], _tipVelocities[i], capped);
                        }
                    }

                    ParticleSim.StepSimulation(dt, emitPresetParticles: false);
                    break;
            }
        }

        private void HandleGlobalHotkeys()
        {
            if (Input.GetKeyDown(KeyCode.Space))
            {
                IsPaused = !IsPaused;
            }

            if (Input.GetKeyDown(KeyCode.R))
            {
                ResetCurrentSimulation();
            }

            if (Input.GetKeyDown(KeyCode.H) && Hud != null)
            {
                Hud.PanelVisible = !Hud.PanelVisible;
            }

            if (Input.GetKeyDown(KeyCode.Tab))
            {
                int next = ((int)CurrentMode + 1) % 3;
                SwitchMode((LabSimulationMode)next);
            }

            // 数字键 1-4 快速切换当前模式的预设
            if (CurrentMode == LabSimulationMode.RopeOnly || CurrentMode == LabSimulationMode.CombinedSparkler)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) RopeSim.BuildPreset(RopePreset.SingleRope);
                if (Input.GetKeyDown(KeyCode.Alpha2)) RopeSim.BuildPreset(RopePreset.SuspensionBridge);
                if (Input.GetKeyDown(KeyCode.Alpha3)) RopeSim.BuildPreset(RopePreset.ClothCurtain);
            }
            else if (CurrentMode == LabSimulationMode.ParticleOnly)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) SwitchParticlePreset(ParticlePreset.Fountain);
                if (Input.GetKeyDown(KeyCode.Alpha2)) SwitchParticlePreset(ParticlePreset.FireAndEmbers);
                if (Input.GetKeyDown(KeyCode.Alpha3)) SwitchParticlePreset(ParticlePreset.Fireworks);
                if (Input.GetKeyDown(KeyCode.Alpha4)) SwitchParticlePreset(ParticlePreset.GalaxyVortex);
            }
        }

        public void SwitchParticlePreset(ParticlePreset preset)
        {
            ParticleSim.ApplyPreset(preset, clearExisting: true);
            Obstacle.IsVisible = (preset != ParticlePreset.Fireworks);
            Obstacle.SyncTransform();
        }

        private Vector2 GetMouseWorldPosition()
        {
            if (MainCam == null) return Vector2.zero;
            Vector3 screenPos = Input.mousePosition;
            screenPos.z = -MainCam.transform.position.z;
            Vector3 world = MainCam.ScreenToWorldPoint(screenPos);
            return new Vector2(world.x, world.y);
        }
    }
}
