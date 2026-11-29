using System.Collections.Generic;
using UnityEngine;
using RopeParticleLab.Core;

namespace RopeParticleLab.Particles
{
    public enum ParticlePreset
    {
        Fountain = 0,
        FireAndEmbers = 1,
        Fireworks = 2,
        GalaxyVortex = 3
    }

    /// <summary>
    /// 完全自研的 2D 物理粒子系统（不依赖 Unity 内置 ParticleSystem 组件）：
    /// - 固定容量对象池（零运行时 GC）
    /// - 显式物理受力模型：重力、阵风、Perlin 涡流湍流、空气阻力、边界弹性碰撞、障碍物圆碰撞、鼠标引力/斥力场
    /// - 支持 4 种经典预设：物理喷泉、火焰与火星、双阶段物理烟花、引力漩涡流场
    /// - 全部粒子合并为单个动态 Mesh（支持速度拉伸尾迹）单 DrawCall 渲染
    /// </summary>
    public class ParticleSystem2DCustom : MonoBehaviour
    {
        public const int MaxParticles = 4500;

        [Header("Preset & Emission")]
        public ParticlePreset CurrentPreset = ParticlePreset.Fountain;
        public bool AutoEmit = true;
        public float EmissionRate = 240f;
        public Vector2 EmitterPosition = new Vector2(0f, -3.6f);

        [Header("Physics Parameters")]
        public float Gravity = -11.5f;
        public float WindStrength = 1.2f;
        public float Turbulence = 2.2f;
        [Range(0f, 0.95f)] public float Bounciness = 0.62f;
        [Range(0.4f, 2.2f)] public float SizeScale = 1.0f;
        public bool VelocityStretch = true;
        public bool EnableCollisions = true;

        [Header("World Bounds")]
        public Rect PlayBounds = new Rect(-8.5f, -4.6f, 17.0f, 9.2f);

        [HideInInspector] public Obstacle2D Obstacle;

        private Particle2D[] _pool;
        private int _cursor;
        private int _activeCount;
        private float _emitAccumulator;
        private float _fireworkTimer;
        private float _simTime;

        // 交互式鼠标力场状态（引力漩涡模式或通用交互）
        private bool _mouseAttractorActive;
        private bool _mouseRepulsorActive;
        private Vector2 _mouseForcePos;
        private bool _scriptedForceOverride;

        public void SetScriptedForce(bool enabled, bool attractor, bool repulsor, Vector2 worldPos)
        {
            _scriptedForceOverride = enabled;
            if (enabled)
            {
                _mouseAttractorActive = attractor;
                _mouseRepulsorActive = repulsor;
                _mouseForcePos = worldPos;
            }
        }

        public void ExplodeFireworkAt(Vector2 center, float hueSeed, byte pattern)
        {
            ExplodeFirework(center, hueSeed, pattern);
        }

        // 合批动态渲染网格
        private GameObject _renderObj;
        private Mesh _mesh;
        private readonly List<Vector3> _verts = new List<Vector3>(MaxParticles * 4);
        private readonly List<Vector2> _uvs = new List<Vector2>(MaxParticles * 4);
        private readonly List<Color32> _colors = new List<Color32>(MaxParticles * 4);
        private readonly List<int> _tris = new List<int>(MaxParticles * 6);

        public int ActiveParticleCount => _activeCount;

        private void Awake()
        {
            _pool = new Particle2D[MaxParticles];
            CreateRenderObject();
        }

        private void Start()
        {
            ApplyPreset(CurrentPreset, clearExisting: true);
        }

        private void CreateRenderObject()
        {
            if (_renderObj != null) return;

            _renderObj = new GameObject("CustomParticlesMesh");
            _renderObj.transform.SetParent(transform, false);

            _mesh = new Mesh { name = "CustomParticlesMesh" };
            _mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            _mesh.MarkDynamic();

            _renderObj.AddComponent<MeshFilter>().sharedMesh = _mesh;
            MeshRenderer mr = _renderObj.AddComponent<MeshRenderer>();

            Shader additiveShader = Shader.Find("RopeParticleLab/Particle2DAdditive");
            if (additiveShader == null) additiveShader = Shader.Find("Sprites/Default");

            Material mat = new Material(additiveShader);
            mat.mainTexture = ProceduralTextures.RadialGlow;
            mr.sharedMaterial = mat;
            mr.sortingOrder = 20;
        }

        public void SetRenderVisible(bool visible)
        {
            if (_renderObj != null) _renderObj.SetActive(visible);
        }

        public void ClearAllParticles()
        {
            if (_pool == null) return;
            for (int i = 0; i < MaxParticles; i++)
            {
                _pool[i].Alive = false;
            }
            _activeCount = 0;
            _emitAccumulator = 0f;
            if (_mesh != null) _mesh.Clear();
        }

        /// <summary>
        /// 切换预设并自动设置最适合展示的物理参数。
        /// </summary>
        public void ApplyPreset(ParticlePreset preset, bool clearExisting = true)
        {
            CurrentPreset = preset;
            if (clearExisting) ClearAllParticles();

            float cx = PlayBounds.center.x;

            switch (preset)
            {
                case ParticlePreset.Fountain:
                    EmitterPosition = new Vector2(cx, PlayBounds.yMin + 0.65f);
                    EmissionRate = 260f;
                    Gravity = -12.5f;
                    WindStrength = 0.8f;
                    Turbulence = 0.8f;
                    Bounciness = 0.65f;
                    SizeScale = 1.0f;
                    VelocityStretch = true;
                    EnableCollisions = true;
                    break;

                case ParticlePreset.FireAndEmbers:
                    EmitterPosition = new Vector2(cx, PlayBounds.yMin + 0.85f);
                    EmissionRate = 320f;
                    Gravity = 4.2f; // 向上热浮力
                    WindStrength = 1.6f;
                    Turbulence = 4.2f;
                    Bounciness = 0.25f;
                    SizeScale = 1.35f;
                    VelocityStretch = false;
                    EnableCollisions = true;
                    break;

                case ParticlePreset.Fireworks:
                    EmitterPosition = new Vector2(cx, PlayBounds.yMin + 0.2f);
                    EmissionRate = 180f;
                    Gravity = -6.8f;
                    WindStrength = 0.4f;
                    Turbulence = 0.9f;
                    Bounciness = 0.3f;
                    SizeScale = 1.05f;
                    VelocityStretch = true;
                    EnableCollisions = false;
                    _fireworkTimer = 0.1f;
                    // 立即发射两枚烟花，开场就有视觉效果
                    LaunchFirework(new Vector2(cx - 2.4f, PlayBounds.yMin + 0.2f), new Vector2(cx - 1.6f, 2.1f));
                    LaunchFirework(new Vector2(cx + 2.4f, PlayBounds.yMin + 0.2f), new Vector2(cx + 1.8f, 2.5f));
                    break;

                case ParticlePreset.GalaxyVortex:
                    EmitterPosition = PlayBounds.center;
                    EmissionRate = 280f;
                    Gravity = 0f;
                    WindStrength = 0f;
                    Turbulence = 1.5f;
                    Bounciness = 0.85f;
                    SizeScale = 0.95f;
                    VelocityStretch = true;
                    EnableCollisions = true;
                    SeedVortexRing(360);
                    break;
            }
        }

        /// <summary>
        /// 处理粒子模式下的鼠标交互。
        /// </summary>
        public void HandleInput(Vector2 mouseWorld, bool mouseOverUI, bool obstacleGrabbed)
        {
            if (_scriptedForceOverride) return;

            _mouseAttractorActive = false;
            _mouseRepulsorActive = false;

            if (mouseOverUI || obstacleGrabbed) return;

            _mouseForcePos = mouseWorld;

            switch (CurrentPreset)
            {
                case ParticlePreset.Fountain:
                case ParticlePreset.FireAndEmbers:
                    if (Input.GetMouseButton(0))
                    {
                        EmitterPosition = ClampToBounds(mouseWorld);
                    }
                    if (Input.GetMouseButtonDown(1))
                    {
                        TriggerBurst(mouseWorld, 110);
                    }
                    break;

                case ParticlePreset.Fireworks:
                    if (Input.GetMouseButtonDown(0))
                    {
                        float launchX = Mathf.Clamp(mouseWorld.x, PlayBounds.xMin + 1.0f, PlayBounds.xMax - 1.0f);
                        Vector2 launchOrigin = new Vector2(launchX, PlayBounds.yMin + 0.15f);
                        LaunchFirework(launchOrigin, mouseWorld);
                    }
                    if (Input.GetMouseButtonDown(1))
                    {
                        ExplodeFirework(mouseWorld, Random.value, (byte)Random.Range(0, 3));
                    }
                    break;

                case ParticlePreset.GalaxyVortex:
                    if (Input.GetMouseButton(0))
                    {
                        _mouseAttractorActive = true;
                    }
                    if (Input.GetMouseButton(1))
                    {
                        _mouseRepulsorActive = true;
                    }
                    break;
            }
        }

        /// <summary>
        /// 触发一次通用彩色粒子爆发（右键或按钮演示）。
        /// </summary>
        public void TriggerBurst(Vector2 origin, int count = 120)
        {
            float baseHue = Random.value;
            for (int i = 0; i < count; i++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float speed = Random.Range(2.5f, 9.5f);
                Vector2 vel = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;

                Color cStart = Color.HSVToRGB((baseHue + Random.Range(-0.08f, 0.08f) + 1f) % 1f, 0.75f, 1f);
                Color cMid = Color.HSVToRGB((baseHue + 0.14f) % 1f, 0.9f, 0.95f);
                Color cEnd = new Color(cMid.r * 0.4f, cMid.g * 0.4f, cMid.b * 0.4f, 0f);

                SpawnParticle(
                    origin, vel,
                    lifetime: Random.Range(0.75f, 1.55f),
                    startSize: Random.Range(0.16f, 0.30f),
                    endSize: 0.03f,
                    drag: 0.65f,
                    gravityScale: CurrentPreset == ParticlePreset.GalaxyVortex ? 0f : 0.85f,
                    stretch: 0.055f,
                    cStart, cMid, cEnd,
                    ParticleRole.Spark
                );
            }
        }

        /// <summary>
        /// 联动模式专用接口：从绳索节点发射沿运动切线飞溅的物理火花。
        /// </summary>
        public void EmitRopeSparks(Vector2 pos, Vector2 ropeVelocity, int count)
        {
            float speedMag = ropeVelocity.magnitude;
            for (int i = 0; i < count; i++)
            {
                Vector2 jitter = Random.insideUnitCircle * (1.8f + speedMag * 0.25f);
                Vector2 vel = ropeVelocity * 0.55f + jitter + Vector2.up * Random.Range(0.5f, 2.2f);

                bool warmSpark = Random.value < 0.72f;
                Color cStart = warmSpark
                    ? new Color(1.0f, 0.96f, 0.75f, 1f)
                    : new Color(0.55f, 0.95f, 1.0f, 1f);
                Color cMid = warmSpark
                    ? new Color(1.0f, 0.52f, 0.12f, 0.9f)
                    : new Color(0.18f, 0.72f, 1.0f, 0.85f);
                Color cEnd = new Color(0.75f, 0.15f, 0.05f, 0f);

                SpawnParticle(
                    pos + Random.insideUnitCircle * 0.08f,
                    vel,
                    lifetime: Random.Range(0.45f, 1.15f),
                    startSize: Random.Range(0.12f, 0.24f),
                    endSize: 0.02f,
                    drag: 0.45f,
                    gravityScale: 0.85f,
                    stretch: 0.065f,
                    cStart, cMid, cEnd,
                    ParticleRole.Spark
                );
            }
        }

        /// <summary>
        /// 推进一帧粒子系统物理仿真并更新合批渲染网格。
        /// </summary>
        public void StepSimulation(float dt, bool emitPresetParticles = true)
        {
            if (dt <= 0f || _pool == null) return;

            dt = Mathf.Min(dt, 0.033f);
            _simTime += dt;

            // 1. 发射新粒子
            if (AutoEmit && emitPresetParticles)
            {
                EmitForCurrentPreset(dt);
            }

            // 2. 更新所有存活粒子的受力、速度、位置与碰撞
            UpdateParticles(dt);

            // 3. 重建动态合批网格
            RebuildMesh();
        }

        private void EmitForCurrentPreset(float dt)
        {
            if (CurrentPreset == ParticlePreset.Fireworks)
            {
                _fireworkTimer -= dt;
                float interval = Mathf.Lerp(1.25f, 0.32f, Mathf.Clamp01(EmissionRate / 450f));
                if (_fireworkTimer <= 0f)
                {
                    _fireworkTimer = interval * Random.Range(0.75f, 1.25f);
                    Vector2 origin = new Vector2(Random.Range(PlayBounds.xMin + 1.4f, PlayBounds.xMax - 1.4f), PlayBounds.yMin + 0.15f);
                    float targetX = Mathf.Clamp(origin.x + Random.Range(-2.0f, 2.0f), PlayBounds.xMin + 1.6f, PlayBounds.xMax - 1.6f);
                    Vector2 target = new Vector2(targetX, Random.Range(0.8f, PlayBounds.yMax - 0.8f));
                    LaunchFirework(origin, target);
                }
                return;
            }

            _emitAccumulator += EmissionRate * dt;
            int toSpawn = Mathf.Min(Mathf.FloorToInt(_emitAccumulator), 40);
            _emitAccumulator -= toSpawn;

            for (int i = 0; i < toSpawn; i++)
            {
                switch (CurrentPreset)
                {
                    case ParticlePreset.Fountain:
                        SpawnFountainDroplet();
                        break;
                    case ParticlePreset.FireAndEmbers:
                        SpawnFireParticle();
                        break;
                    case ParticlePreset.GalaxyVortex:
                        SpawnVortexParticle();
                        break;
                }
            }
        }

        private void SpawnFountainDroplet()
        {
            float spreadAngle = Mathf.Deg2Rad * Random.Range(72f, 108f);
            float speed = Random.Range(7.8f, 11.8f);
            Vector2 vel = new Vector2(Mathf.Cos(spreadAngle), Mathf.Sin(spreadAngle)) * speed;
            Vector2 pos = EmitterPosition + new Vector2(Random.Range(-0.14f, 0.14f), 0f);

            Color cStart = new Color(0.88f, 0.98f, 1.0f, 1f);
            Color cMid = new Color(0.18f, 0.76f, 1.0f, 0.88f);
            Color cEnd = new Color(0.12f, 0.32f, 0.95f, 0f);

            SpawnParticle(
                pos, vel,
                lifetime: Random.Range(1.45f, 2.35f),
                startSize: Random.Range(0.18f, 0.28f),
                endSize: 0.06f,
                drag: 0.08f,
                gravityScale: 1.0f,
                stretch: 0.045f,
                cStart, cMid, cEnd,
                ParticleRole.Normal
            );
        }

        private void SpawnFireParticle()
        {
            bool isEmber = Random.value < 0.16f;
            Vector2 pos = EmitterPosition + new Vector2(Random.Range(-0.65f, 0.65f), Random.Range(-0.1f, 0.15f));

            if (isEmber)
            {
                Vector2 vel = new Vector2(Random.Range(-1.4f, 1.4f), Random.Range(2.4f, 5.2f));
                SpawnParticle(
                    pos, vel,
                    lifetime: Random.Range(1.2f, 2.2f),
                    startSize: Random.Range(0.08f, 0.14f),
                    endSize: 0.02f,
                    drag: 0.35f,
                    gravityScale: 0.45f,
                    stretch: 0.05f,
                    new Color(1.0f, 0.95f, 0.6f, 1f),
                    new Color(1.0f, 0.48f, 0.08f, 0.9f),
                    new Color(0.6f, 0.08f, 0.02f, 0f),
                    ParticleRole.Spark
                );
            }
            else
            {
                // 中心更亮更高，边缘偏红橙
                float centerFactor = 1f - Mathf.Clamp01(Mathf.Abs(pos.x - EmitterPosition.x) / 0.7f);
                Vector2 vel = new Vector2(Random.Range(-0.7f, 0.7f), Random.Range(1.5f, 3.6f) * (0.7f + 0.5f * centerFactor));
                SpawnParticle(
                    pos, vel,
                    lifetime: Random.Range(0.55f, 1.15f) * (0.75f + 0.35f * centerFactor),
                    startSize: Random.Range(0.45f, 0.85f),
                    endSize: 0.10f,
                    drag: 0.6f,
                    gravityScale: 0.9f,
                    stretch: 0f,
                    new Color(1.0f, 0.95f, 0.55f, 0.72f),
                    new Color(1.0f, 0.38f, 0.06f, 0.55f),
                    new Color(0.35f, 0.05f, 0.02f, 0f),
                    ParticleRole.Normal
                );
            }
        }

        public void LaunchFirework(Vector2 origin, Vector2 targetApex)
        {
            float g = Mathf.Abs(Gravity) < 0.5f ? 6.8f : Mathf.Abs(Gravity);
            float dy = Mathf.Max(2.2f, targetApex.y - origin.y);
            float vy = Mathf.Sqrt(2f * g * dy);
            float flightTime = Mathf.Clamp(vy / g, 0.45f, 1.45f);
            float vx = (targetApex.x - origin.x) / flightTime;

            float hue = Random.value;
            Color rocketCol = Color.HSVToRGB(hue, 0.35f, 1f);

            ref Particle2D p = ref AllocateParticle();
            p.Alive = true;
            p.Role = ParticleRole.FireworkRocket;
            p.Position = origin;
            p.Velocity = new Vector2(vx, vy);
            p.Age = 0f;
            p.Lifetime = flightTime * Random.Range(0.92f, 1.04f);
            p.StartSize = 0.24f;
            p.EndSize = 0.16f;
            p.Drag = 0.05f;
            p.GravityScale = 1.0f;
            p.StretchFactor = 0.07f;
            p.StartColor = Color.white;
            p.MidColor = rocketCol;
            p.EndColor = new Color(1f, 0.8f, 0.3f, 0.8f);
            p.HueSeed = hue;
            p.BurstPattern = (byte)Random.Range(0, 3);
        }

        private void ExplodeFirework(Vector2 center, float hueSeed, byte pattern)
        {
            int count = pattern == 2 ? 96 : 120;
            Color coreColor = Color.HSVToRGB(hueSeed, 0.45f, 1f);
            Color mainColor = Color.HSVToRGB(hueSeed, 0.88f, 1f);
            Color secondaryColor = Color.HSVToRGB((hueSeed + 0.16f) % 1f, 0.94f, 0.98f);

            for (int i = 0; i < count; i++)
            {
                Vector2 dir;
                float speed;

                if (pattern == 0)
                {
                    // 经典球形辐射爆炸
                    float angle = Random.Range(0f, Mathf.PI * 2f);
                    dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    speed = Random.Range(2.0f, 8.2f);
                }
                else if (pattern == 1)
                {
                    // 双环星环爆炸
                    float t = (float)i / count * Mathf.PI * 2f;
                    dir = new Vector2(Mathf.Cos(t), Mathf.Sin(t));
                    speed = (i % 2 == 0) ? Random.Range(6.4f, 7.2f) : Random.Range(3.4f, 4.1f);
                }
                else
                {
                    // 心形参数曲线爆炸
                    float t = (float)i / count * Mathf.PI * 2f;
                    float hx = 16f * Mathf.Pow(Mathf.Sin(t), 3f);
                    float hy = 13f * Mathf.Cos(t) - 5f * Mathf.Cos(2f * t) - 2f * Mathf.Cos(3f * t) - Mathf.Cos(4f * t);
                    dir = new Vector2(hx, hy) * 0.06f;
                    speed = Random.Range(5.6f, 6.4f);
                }

                Color cMid = (i % 3 == 0) ? secondaryColor : mainColor;
                Color cEnd = new Color(cMid.r * 0.25f, cMid.g * 0.25f, cMid.b * 0.25f, 0f);

                SpawnParticle(
                    center,
                    dir * speed,
                    lifetime: Random.Range(0.9f, 1.85f),
                    startSize: Random.Range(0.14f, 0.26f),
                    endSize: 0.02f,
                    drag: 1.45f,
                    gravityScale: 0.55f,
                    stretch: 0.06f,
                    coreColor, cMid, cEnd,
                    ParticleRole.Spark
                );
            }
        }

        private void SeedVortexRing(int count)
        {
            for (int i = 0; i < count; i++)
            {
                SpawnVortexParticle();
            }
        }

        private void SpawnVortexParticle()
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float radius = Random.Range(1.2f, 5.2f);
            Vector2 pos = EmitterPosition + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            // 切线轨道初速度
            Vector2 tangent = new Vector2(-Mathf.Sin(angle), Mathf.Cos(angle));
            Vector2 vel = tangent * Random.Range(2.4f, 4.8f);

            float hue = Mathf.Repeat(0.54f + (radius / 6f) * 0.32f + Random.Range(-0.04f, 0.04f), 1f);
            Color cStart = Color.HSVToRGB(hue, 0.65f, 1f);
            Color cMid = Color.HSVToRGB(Mathf.Repeat(hue + 0.12f, 1f), 0.85f, 0.95f);
            Color cEnd = new Color(cMid.r * 0.2f, cMid.g * 0.2f, cMid.b * 0.5f, 0f);

            SpawnParticle(
                pos, vel,
                lifetime: Random.Range(2.8f, 5.2f),
                startSize: Random.Range(0.12f, 0.24f),
                endSize: 0.03f,
                drag: 0.12f,
                gravityScale: 0f,
                stretch: 0.055f,
                cStart, cMid, cEnd,
                ParticleRole.Normal
            );
        }

        private void SpawnParticle(
            Vector2 pos, Vector2 vel, float lifetime,
            float startSize, float endSize, float drag, float gravityScale, float stretch,
            Color startCol, Color midCol, Color endCol, ParticleRole role)
        {
            ref Particle2D p = ref AllocateParticle();
            p.Alive = true;
            p.Role = role;
            p.Position = pos;
            p.Velocity = vel;
            p.Age = 0f;
            p.Lifetime = Mathf.Max(0.05f, lifetime);
            p.StartSize = startSize;
            p.EndSize = endSize;
            p.Drag = drag;
            p.GravityScale = gravityScale;
            p.StretchFactor = stretch;
            p.StartColor = startCol;
            p.MidColor = midCol;
            p.EndColor = endCol;
        }

        private ref Particle2D AllocateParticle()
        {
            // 环形扫描寻找空闲槽位，满载时覆盖最旧槽位
            for (int i = 0; i < MaxParticles; i++)
            {
                int idx = (_cursor + i) % MaxParticles;
                if (!_pool[idx].Alive)
                {
                    _cursor = (idx + 1) % MaxParticles;
                    return ref _pool[idx];
                }
            }

            int overwrite = _cursor;
            _cursor = (_cursor + 1) % MaxParticles;
            return ref _pool[overwrite];
        }

        private void UpdateParticles(float dt)
        {
            int alive = 0;
            bool hasObstacle = EnableCollisions && Obstacle != null && Obstacle.IsVisible;
            Vector2 obsPos = hasObstacle ? Obstacle.Position : Vector2.zero;
            float obsRadius = hasObstacle ? Obstacle.Radius : 0f;

            for (int i = 0; i < MaxParticles; i++)
            {
                if (!_pool[i].Alive) continue;

                ref Particle2D p = ref _pool[i];
                p.Age += dt;

                // 烟花火箭到达寿命或到达最高点时触发二段爆炸
                if (p.Role == ParticleRole.FireworkRocket)
                {
                    // 火箭上升期间持续喷出金色小火星尾迹
                    if (Random.value < 0.7f)
                    {
                        SpawnParticle(
                            p.Position,
                            -p.Velocity * 0.15f + Random.insideUnitCircle * 0.65f,
                            lifetime: Random.Range(0.18f, 0.38f),
                            startSize: 0.11f,
                            endSize: 0.02f,
                            drag: 1.5f,
                            gravityScale: 0.25f,
                            stretch: 0.04f,
                            new Color(1f, 0.96f, 0.7f, 0.9f),
                            new Color(1f, 0.62f, 0.15f, 0.6f),
                            new Color(0.5f, 0.1f, 0f, 0f),
                            ParticleRole.Spark
                        );
                    }

                    if (p.Age >= p.Lifetime || p.Velocity.y <= 0.3f)
                    {
                        Vector2 burstPos = p.Position;
                        float hue = p.HueSeed;
                        byte pat = p.BurstPattern;
                        p.Alive = false;
                        ExplodeFirework(burstPos, hue, pat);
                        continue;
                    }
                }
                else if (p.Age >= p.Lifetime)
                {
                    p.Alive = false;
                    continue;
                }

                // 1. 基础受力：重力 + 阵风
                Vector2 accel = new Vector2(WindStrength, Gravity * p.GravityScale);

                // 2. Perlin 噪声涡流湍流场
                if (Turbulence > 0.01f)
                {
                    float nx = Mathf.PerlinNoise(p.Position.x * 0.35f + _simTime * 0.7f, p.Position.y * 0.35f) * 2f - 1f;
                    float ny = Mathf.PerlinNoise(p.Position.x * 0.35f, p.Position.y * 0.35f + _simTime * 0.7f + 19.7f) * 2f - 1f;
                    accel += new Vector2(nx, ny) * Turbulence;
                }

                // 3. 引力漩涡中心力场（或鼠标交互引力井/斥力波）
                if (CurrentPreset == ParticlePreset.GalaxyVortex)
                {
                    Vector2 center = _mouseAttractorActive ? _mouseForcePos : EmitterPosition;
                    Vector2 toCenter = center - p.Position;
                    float distSq = toCenter.sqrMagnitude + 0.35f;
                    float dist = Mathf.Sqrt(distSq);
                    Vector2 dir = toCenter / dist;
                    Vector2 swirl = new Vector2(-dir.y, dir.x);

                    float pull = _mouseAttractorActive ? 26f : 11.5f;
                    accel += dir * (pull / Mathf.Max(0.75f, dist)) + swirl * (4.5f / Mathf.Max(0.8f, dist));
                }

                if (_mouseRepulsorActive)
                {
                    Vector2 away = p.Position - _mouseForcePos;
                    float distSq = away.sqrMagnitude + 0.15f;
                    if (distSq < 25f)
                    {
                        float dist = Mathf.Sqrt(distSq);
                        accel += (away / dist) * (42f / dist);
                    }
                }

                // 4. 半隐式欧拉积分 + 线性阻尼
                p.Velocity += accel * dt;
                if (p.Drag > 0f)
                {
                    p.Velocity *= Mathf.Clamp01(1f - p.Drag * dt);
                }
                p.Position += p.Velocity * dt;

                // 5. 障碍物与四壁弹性碰撞
                if (EnableCollisions)
                {
                    if (hasObstacle)
                    {
                        float r = obsRadius + p.StartSize * 0.35f;
                        Vector2 diff = p.Position - obsPos;
                        float dSq = diff.sqrMagnitude;
                        if (dSq < r * r && dSq > 1e-6f)
                        {
                            float d = Mathf.Sqrt(dSq);
                            Vector2 normal = diff / d;
                            p.Position = obsPos + normal * r;
                            float vn = Vector2.Dot(p.Velocity, normal);
                            if (vn < 0f)
                            {
                                p.Velocity -= (1f + Bounciness) * vn * normal;
                                p.Velocity *= 0.94f;
                            }
                        }
                    }

                    if (p.Position.y < PlayBounds.yMin)
                    {
                        p.Position.y = PlayBounds.yMin;
                        if (p.Velocity.y < 0f)
                        {
                            p.Velocity.y = -p.Velocity.y * Bounciness;
                            p.Velocity.x *= 0.88f;
                        }
                    }
                    else if (p.Position.y > PlayBounds.yMax)
                    {
                        p.Position.y = PlayBounds.yMax;
                        if (p.Velocity.y > 0f) p.Velocity.y = -p.Velocity.y * Bounciness;
                    }

                    if (p.Position.x < PlayBounds.xMin)
                    {
                        p.Position.x = PlayBounds.xMin;
                        if (p.Velocity.x < 0f) p.Velocity.x = -p.Velocity.x * Bounciness;
                    }
                    else if (p.Position.x > PlayBounds.xMax)
                    {
                        p.Position.x = PlayBounds.xMax;
                        if (p.Velocity.x > 0f) p.Velocity.x = -p.Velocity.x * Bounciness;
                    }
                }

                alive++;
            }

            _activeCount = alive;
        }

        private void RebuildMesh()
        {
            if (_mesh == null) return;

            _verts.Clear();
            _uvs.Clear();
            _colors.Clear();
            _tris.Clear();

            for (int i = 0; i < MaxParticles; i++)
            {
                if (!_pool[i].Alive) continue;

                ref Particle2D p = ref _pool[i];
                float t = Mathf.Clamp01(p.Age / p.Lifetime);

                // 三段颜色渐变插值
                Color col = t < 0.45f
                    ? Color.Lerp(p.StartColor, p.MidColor, t / 0.45f)
                    : Color.Lerp(p.MidColor, p.EndColor, (t - 0.45f) / 0.55f);

                float halfSize = Mathf.Lerp(p.StartSize, p.EndSize, t) * SizeScale * 0.5f;
                if (halfSize < 0.004f) continue;

                Vector2 right;
                Vector2 up;

                if (VelocityStretch && p.StretchFactor > 0f && p.Velocity.sqrMagnitude > 0.25f)
                {
                    float speed = p.Velocity.magnitude;
                    Vector2 dir = p.Velocity / speed;
                    Vector2 perp = new Vector2(-dir.y, dir.x);
                    float lengthHalf = halfSize + Mathf.Min(speed * p.StretchFactor, halfSize * 4.5f);
                    right = dir * lengthHalf;
                    up = perp * (halfSize * 0.78f);
                }
                else
                {
                    right = new Vector2(halfSize, 0f);
                    up = new Vector2(0f, halfSize);
                }

                int baseIdx = _verts.Count;
                Color32 c32 = col;
                Vector2 pos = p.Position;

                _verts.Add(new Vector3(pos.x - right.x - up.x, pos.y - right.y - up.y, 0f));
                _verts.Add(new Vector3(pos.x - right.x + up.x, pos.y - right.y + up.y, 0f));
                _verts.Add(new Vector3(pos.x + right.x + up.x, pos.y + right.y + up.y, 0f));
                _verts.Add(new Vector3(pos.x + right.x - up.x, pos.y + right.y - up.y, 0f));

                _uvs.Add(new Vector2(0f, 0f));
                _uvs.Add(new Vector2(0f, 1f));
                _uvs.Add(new Vector2(1f, 1f));
                _uvs.Add(new Vector2(1f, 0f));

                _colors.Add(c32);
                _colors.Add(c32);
                _colors.Add(c32);
                _colors.Add(c32);

                _tris.Add(baseIdx);
                _tris.Add(baseIdx + 1);
                _tris.Add(baseIdx + 2);
                _tris.Add(baseIdx);
                _tris.Add(baseIdx + 2);
                _tris.Add(baseIdx + 3);
            }

            _mesh.Clear();
            if (_verts.Count == 0) return;

            _mesh.SetVertices(_verts);
            _mesh.SetUVs(0, _uvs);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_tris, 0);
            _mesh.RecalculateBounds();
        }

        private Vector2 ClampToBounds(Vector2 p)
        {
            return new Vector2(
                Mathf.Clamp(p.x, PlayBounds.xMin + 0.15f, PlayBounds.xMax - 0.15f),
                Mathf.Clamp(p.y, PlayBounds.yMin + 0.15f, PlayBounds.yMax - 0.15f)
            );
        }
    }
}
