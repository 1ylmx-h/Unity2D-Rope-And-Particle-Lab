using System.Collections.Generic;
using UnityEngine;
using RopeParticleLab.Core;

namespace RopeParticleLab.Rope
{
    public enum RopeSolverType
    {
        VerletPBD = 0,
        SemiImplicitEuler = 1
    }

    public enum RopePreset
    {
        SingleRope = 0,
        SuspensionBridge = 1,
        ClothCurtain = 2
    }

    /// <summary>
    /// 2D 物理绳索模拟器：
    /// - 支持 Verlet + PBD 约束投影 与 半隐式欧拉 + Hooke 弹簧阻尼 双求解器实时切换
    /// - 支持鼠标拖拽质点、右键固定/解除锚点、剪刀模式（按住 C 或开启剪切）剪断绳索
    /// - 支持风场、重力、边界反弹、圆形障碍物碰撞以及张力热力图与速度矢量可视化
    /// - 全部采用单次合批动态 Mesh 渲染，剪断与多段布料网均保持极高帧率
    /// </summary>
    public class RopeSimulator2D : MonoBehaviour
    {
        [Header("Solver Parameters")]
        public RopeSolverType SolverType = RopeSolverType.VerletPBD;
        public RopePreset CurrentPreset = RopePreset.SingleRope;

        public float Gravity = -14.0f;
        public float WindStrength = 2.5f;
        public float Damping = 0.015f;

        // Verlet PBD 参数
        [Range(1, 30)] public int ConstraintIterations = 14;

        // Semi-Implicit Euler 弹簧-质点参数
        public float SpringStiffness = 260f;
        public float SpringDamping = 4.5f;
        [Range(4, 24)] public int EulerSubSteps = 12;

        [Header("Visual Settings")]
        public float RopeThickness = 0.11f;
        public float NodeRadius = 0.13f;
        public bool ShowTensionHeatmap = true;
        public bool ShowNodes = true;
        public bool ShowVelocityVectors = false;
        public bool CutMode = false;

        [Header("World Bounds")]
        public Rect PlayBounds = new Rect(-8.5f, -4.6f, 17.0f, 9.2f);
        public float BoundaryBounce = 0.35f;

        // 外部可选圆形障碍物引用
        [HideInInspector] public Obstacle2D Obstacle;

        // 物理数据
        private readonly List<RopeNode> _nodes = new List<RopeNode>();
        private readonly List<RopeConstraint> _constraints = new List<RopeConstraint>();
        private readonly List<int> _tipNodeIndices = new List<int>();

        // 鼠标交互状态
        private RopeNode _draggedNode;
        private RopeNode _hoveredNode;
        private Vector2 _lastMouseWorld;
        private bool _isCuttingDrag;
        private Vector2 _cutStartWorld;
        private Vector2 _cutCurrentWorld;
        private float _scriptedCutDisplayTimer;

        // 合批动态网格渲染组件
        private Mesh _ropeMesh;
        private Mesh _nodeMesh;
        private Mesh _overlayMesh;
        private GameObject _ropeRenderObj;
        private GameObject _nodeRenderObj;
        private GameObject _overlayRenderObj;

        // 网格复用缓存（避免每帧 GC）
        private readonly List<Vector3> _verts = new List<Vector3>(2048);
        private readonly List<Color32> _colors = new List<Color32>(2048);
        private readonly List<Vector2> _uvs = new List<Vector2>(2048);
        private readonly List<int> _tris = new List<int>(4096);

        private float _simTime;

        public int NodeCount => _nodes.Count;
        public int ActiveConstraintCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _constraints.Count; i++)
                {
                    if (_constraints[i].IsActive) count++;
                }
                return count;
            }
        }

        public bool IsDraggingNode => _draggedNode != null;

        private void Awake()
        {
            CreateRenderObjects();
        }

        private void Start()
        {
            if (_nodes.Count == 0)
            {
                BuildPreset(CurrentPreset);
            }
        }

        private void CreateRenderObjects()
        {
            if (_ropeRenderObj != null) return;

            Shader spriteShader = Shader.Find("Sprites/Default");
            if (spriteShader == null) spriteShader = Shader.Find("Unlit/Color");

            // 1. 绳索段网格
            _ropeRenderObj = new GameObject("RopeSegmentsMesh");
            _ropeRenderObj.transform.SetParent(transform, false);
            _ropeMesh = new Mesh { name = "RopeSegmentsMesh" };
            _ropeMesh.MarkDynamic();
            _ropeRenderObj.AddComponent<MeshFilter>().sharedMesh = _ropeMesh;
            MeshRenderer ropeMr = _ropeRenderObj.AddComponent<MeshRenderer>();
            Material ropeMat = new Material(spriteShader);
            ropeMat.mainTexture = ProceduralTextures.SolidWhite;
            ropeMr.sharedMaterial = ropeMat;
            ropeMr.sortingOrder = 10;

            // 2. 质点圆点网格
            _nodeRenderObj = new GameObject("RopeNodesMesh");
            _nodeRenderObj.transform.SetParent(transform, false);
            _nodeMesh = new Mesh { name = "RopeNodesMesh" };
            _nodeMesh.MarkDynamic();
            _nodeRenderObj.AddComponent<MeshFilter>().sharedMesh = _nodeMesh;
            MeshRenderer nodeMr = _nodeRenderObj.AddComponent<MeshRenderer>();
            Material nodeMat = new Material(spriteShader);
            nodeMat.mainTexture = ProceduralTextures.SoftCircle;
            nodeMr.sharedMaterial = nodeMat;
            nodeMr.sortingOrder = 12;

            // 3. 辅助矢量 / 剪刀轨迹网格
            _overlayRenderObj = new GameObject("RopeOverlayMesh");
            _overlayRenderObj.transform.SetParent(transform, false);
            _overlayMesh = new Mesh { name = "RopeOverlayMesh" };
            _overlayMesh.MarkDynamic();
            _overlayRenderObj.AddComponent<MeshFilter>().sharedMesh = _overlayMesh;
            MeshRenderer ovMr = _overlayRenderObj.AddComponent<MeshRenderer>();
            Material ovMat = new Material(spriteShader);
            ovMat.mainTexture = ProceduralTextures.SolidWhite;
            ovMr.sharedMaterial = ovMat;
            ovMr.sortingOrder = 15;
        }

        public void SetRenderVisible(bool visible)
        {
            if (_ropeRenderObj != null) _ropeRenderObj.SetActive(visible);
            if (_nodeRenderObj != null) _nodeRenderObj.SetActive(visible);
            if (_overlayRenderObj != null) _overlayRenderObj.SetActive(visible);
        }

        /// <summary>
        /// 按预设重建绳索拓扑结构。
        /// </summary>
        public void BuildPreset(RopePreset preset)
        {
            CurrentPreset = preset;
            _nodes.Clear();
            _constraints.Clear();
            _tipNodeIndices.Clear();
            _draggedNode = null;
            _hoveredNode = null;

            float cx = PlayBounds.center.x;
            float topY = PlayBounds.yMax - 0.55f;

            switch (preset)
            {
                case RopePreset.SingleRope:
                    BuildSingleRope(new Vector2(cx - 0.4f, topY), 24, 0.27f);
                    break;
                case RopePreset.SuspensionBridge:
                    BuildSuspensionBridge(new Vector2(cx - 4.8f, topY - 0.45f), new Vector2(cx + 4.8f, topY - 0.45f), 28);
                    break;
                case RopePreset.ClothCurtain:
                    BuildClothCurtain(new Vector2(cx - 4.0f, topY), 11, 8, 0.80f, 0.58f);
                    break;
            }

            RebuildMeshes();
        }

        private void BuildSingleRope(Vector2 anchorPos, int nodeCount, float segmentLength)
        {
            for (int i = 0; i < nodeCount; i++)
            {
                // 初始给一个轻微向右的偏角，运行即可自然摆动
                Vector2 pos = anchorPos + new Vector2(i * segmentLength * 0.72f, -i * segmentLength * 0.68f);
                RopeNode node = new RopeNode(pos, mass: 1f, isPinned: i == 0);
                _nodes.Add(node);

                if (i > 0)
                {
                    _constraints.Add(new RopeConstraint(_nodes[i - 1], _nodes[i], segmentLength, 1f));
                }
            }
            _tipNodeIndices.Add(nodeCount - 1);
        }

        private void BuildSuspensionBridge(Vector2 leftAnchor, Vector2 rightAnchor, int nodeCount)
        {
            float span = Vector2.Distance(leftAnchor, rightAnchor);
            float segmentLength = (span * 1.14f) / (nodeCount - 1);

            for (int i = 0; i < nodeCount; i++)
            {
                float t = (float)i / (nodeCount - 1);
                Vector2 pos = Vector2.Lerp(leftAnchor, rightAnchor, t);
                // 初始轻微下垂曲线
                pos.y -= Mathf.Sin(t * Mathf.PI) * 0.6f;
                bool pinned = (i == 0 || i == nodeCount - 1);
                _nodes.Add(new RopeNode(pos, mass: 1f, isPinned: pinned));

                if (i > 0)
                {
                    _constraints.Add(new RopeConstraint(_nodes[i - 1], _nodes[i], segmentLength, 1f));
                }
            }
            _tipNodeIndices.Add(nodeCount / 2);
            _tipNodeIndices.Add(nodeCount / 4);
            _tipNodeIndices.Add(nodeCount * 3 / 4);
        }

        private void BuildClothCurtain(Vector2 topLeft, int cols, int rows, float dx, float dy)
        {
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    Vector2 pos = topLeft + new Vector2(c * dx, -r * dy);
                    bool pinned = (r == 0) && (c == 0 || c == cols - 1 || c % 2 == 0);
                    _nodes.Add(new RopeNode(pos, mass: 0.85f, isPinned: pinned));
                }
            }

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int idx = r * cols + c;
                    if (c < cols - 1)
                    {
                        _constraints.Add(new RopeConstraint(_nodes[idx], _nodes[idx + 1], dx, 0.95f));
                    }
                    if (r < rows - 1)
                    {
                        _constraints.Add(new RopeConstraint(_nodes[idx], _nodes[idx + cols], dy, 1.0f));
                    }
                }
            }

            // 底边端点作为联动模式的火花发射点
            for (int c = 0; c < cols; c += 2)
            {
                _tipNodeIndices.Add((rows - 1) * cols + c);
            }
        }

        /// <summary>
        /// 处理鼠标交互（由 SimulationManager 协调调用，避免与 UI 或障碍物拖拽冲突）。
        /// </summary>
        public void HandleInput(Vector2 mouseWorld, bool mouseOverUI, bool obstacleGrabbed)
        {
            if (obstacleGrabbed)
            {
                _draggedNode = null;
                _isCuttingDrag = false;
                return;
            }

            bool isCutKeyHeld = CutMode || Input.GetKey(KeyCode.C);
            _hoveredNode = mouseOverUI ? null : FindNearestNode(mouseWorld, 0.55f);

            // 左键按下：剪刀模式 OR 抓取质点
            if (Input.GetMouseButtonDown(0) && !mouseOverUI)
            {
                if (isCutKeyHeld)
                {
                    _isCuttingDrag = true;
                    _cutStartWorld = mouseWorld;
                    _cutCurrentWorld = mouseWorld;
                }
                else
                {
                    _draggedNode = _hoveredNode;
                    _lastMouseWorld = mouseWorld;
                }
            }

            // 左键拖拽中
            if (Input.GetMouseButton(0))
            {
                if (_isCuttingDrag)
                {
                    CutSegmentsAlongLine(_cutCurrentWorld, mouseWorld);
                    _cutCurrentWorld = mouseWorld;
                }
                else if (_draggedNode != null)
                {
                    Vector2 clamped = ClampToBounds(mouseWorld);
                    Vector2 delta = clamped - _lastMouseWorld;
                    _draggedNode.Position = clamped;
                    // 保留部分鼠标拖动惯性，松手时可甩动绳索
                    _draggedNode.PrevPosition = clamped - delta * 0.45f;
                    _draggedNode.Velocity = delta / Mathf.Max(Time.deltaTime, 0.008f) * 0.45f;
                    _lastMouseWorld = clamped;
                }
            }

            // 左键抬起
            if (Input.GetMouseButtonUp(0))
            {
                _draggedNode = null;
                _isCuttingDrag = false;
            }

            // 右键点击：切换节点固定/自由状态（Pin / Unpin）
            if (Input.GetMouseButtonDown(1) && !mouseOverUI && _hoveredNode != null)
            {
                _hoveredNode.IsPinned = !_hoveredNode.IsPinned;
                _hoveredNode.Velocity = Vector2.zero;
                _hoveredNode.PrevPosition = _hoveredNode.Position;
            }
        }

        /// <summary>
        /// 演示模式脚本接口：沿指定线段剪断绳索并短时显示红色切割轨迹。
        /// </summary>
        public void ScriptedCutLine(Vector2 p1, Vector2 p2)
        {
            CutSegmentsAlongLine(p1, p2);
            _cutStartWorld = p1;
            _cutCurrentWorld = p2;
            _scriptedCutDisplayTimer = 0.25f;
        }

        /// <summary>
        /// 演示模式脚本接口：抓取指定索引质点移动到目标位置。
        /// </summary>
        public void ScriptedPullNode(int nodeIndex, Vector2 targetPos, bool release = false)
        {
            if (release || nodeIndex < 0 || nodeIndex >= _nodes.Count)
            {
                _draggedNode = null;
                return;
            }

            RopeNode n = _nodes[nodeIndex];
            _draggedNode = n;
            Vector2 clamped = ClampToBounds(targetPos);
            Vector2 delta = clamped - n.Position;
            n.Position = clamped;
            n.PrevPosition = clamped - delta * 0.5f;
            n.Velocity = delta / Mathf.Max(Time.deltaTime, 0.016f) * 0.5f;
        }

        /// <summary>
        /// 推进一帧物理仿真（固定步长或外部暂停控制）。
        /// </summary>
        public void StepSimulation(float dt)
        {
            if (dt <= 0f || _nodes.Count == 0) return;

            dt = Mathf.Min(dt, 0.033f);
            _simTime += dt;
            if (_scriptedCutDisplayTimer > 0f) _scriptedCutDisplayTimer -= dt;

            if (SolverType == RopeSolverType.VerletPBD)
            {
                StepVerletPBD(dt);
            }
            else
            {
                StepSemiImplicitEuler(dt);
            }

            RebuildMeshes();
        }

        /// <summary>
        /// 方法一：Verlet 数值积分 + Position-Based Dynamics (PBD) 迭代距离约束投影
        /// 对应经典图形学作业中的 Verlet 绳索求解算法。
        /// </summary>
        private void StepVerletPBD(float dt)
        {
            float dtSq = dt * dt;
            float dampingFactor = Mathf.Clamp01(1f - Damping);

            // 1. 外力与 Verlet 位置更新
            for (int i = 0; i < _nodes.Count; i++)
            {
                RopeNode n = _nodes[i];
                if (n.IsPinned || n == _draggedNode)
                {
                    n.PrevPosition = n.Position;
                    n.Velocity = Vector2.zero;
                    continue;
                }

                Vector2 accel = ComputeExternalAcceleration(n.Position, n.Mass);
                Vector2 velocityStep = (n.Position - n.PrevPosition) * dampingFactor;
                Vector2 nextPos = n.Position + velocityStep + accel * dtSq;

                n.PrevPosition = n.Position;
                n.Position = nextPos;
            }

            // 2. 迭代投影所有距离约束（Gauss-Seidel Relaxation）
            for (int iter = 0; iter < ConstraintIterations; iter++)
            {
                for (int i = 0; i < _constraints.Count; i++)
                {
                    RopeConstraint c = _constraints[i];
                    if (!c.IsActive) continue;

                    RopeNode a = c.NodeA;
                    RopeNode b = c.NodeB;

                    float wA = (a == _draggedNode) ? 0f : a.InvMass;
                    float wB = (b == _draggedNode) ? 0f : b.InvMass;
                    float wSum = wA + wB;
                    if (wSum <= 0f) continue;

                    Vector2 delta = b.Position - a.Position;
                    float dist = delta.magnitude;
                    if (dist < 1e-6f) continue;

                    float error = (dist - c.RestLength) / dist;
                    Vector2 correction = delta * (error * c.Stiffness);

                    a.Position += correction * (wA / wSum);
                    b.Position -= correction * (wB / wSum);
                }

                // 在约束迭代内同步处理碰撞，避免绳索穿透障碍物
                ResolveCollisions(dt, isVerlet: true);
            }

            // 3. 反推瞬时速度（供速度矢量可视化与联动粒子发射使用）
            float invDt = 1f / Mathf.Max(dt, 1e-5f);
            for (int i = 0; i < _nodes.Count; i++)
            {
                RopeNode n = _nodes[i];
                if (!n.IsPinned && n != _draggedNode)
                {
                    n.Velocity = (n.Position - n.PrevPosition) * invDt;
                }
            }
        }

        /// <summary>
        /// 方法二：半隐式欧拉（Symplectic / Semi-Implicit Euler）+ Hooke 弹簧阻尼模型
        /// 使用子步积分（Sub-stepping）保证高刚度弹簧数值稳定。
        /// </summary>
        private void StepSemiImplicitEuler(float dt)
        {
            int steps = Mathf.Max(1, EulerSubSteps);
            float subDt = dt / steps;

            for (int s = 0; s < steps; s++)
            {
                // 1. 清空受力并施加重力、风力与空气阻尼
                for (int i = 0; i < _nodes.Count; i++)
                {
                    RopeNode n = _nodes[i];
                    n.ClearForce();
                    if (n.IsPinned || n == _draggedNode) continue;

                    Vector2 extAccel = ComputeExternalAcceleration(n.Position, n.Mass);
                    n.AddForce(extAccel * n.Mass);
                    // 全局空气线性阻尼
                    n.AddForce(-n.Velocity * (Damping * 18f * n.Mass));
                }

                // 2. 累加胡克定律弹力与沿弹簧方向的内阻尼力
                for (int i = 0; i < _constraints.Count; i++)
                {
                    RopeConstraint c = _constraints[i];
                    if (!c.IsActive) continue;

                    RopeNode a = c.NodeA;
                    RopeNode b = c.NodeB;

                    Vector2 diff = b.Position - a.Position;
                    float dist = diff.magnitude;
                    if (dist < 1e-6f) continue;

                    Vector2 dir = diff / dist;
                    float stretch = dist - c.RestLength;

                    // F_spring = k_s * (|b - a| - L0) * dir
                    Vector2 springForce = dir * (SpringStiffness * c.Stiffness * stretch);

                    // F_damp = k_d * dot(v_b - v_a, dir) * dir
                    Vector2 relVel = b.Velocity - a.Velocity;
                    float dampMag = Vector2.Dot(relVel, dir) * SpringDamping;
                    Vector2 dampForce = dir * dampMag;

                    Vector2 totalForce = springForce + dampForce;
                    a.AddForce(totalForce);
                    b.AddForce(-totalForce);
                }

                // 3. 半隐式欧拉更新：先更新速度，再用新速度更新位置
                for (int i = 0; i < _nodes.Count; i++)
                {
                    RopeNode n = _nodes[i];
                    if (n.IsPinned || n == _draggedNode)
                    {
                        n.Velocity = Vector2.zero;
                        n.PrevPosition = n.Position;
                        continue;
                    }

                    n.PrevPosition = n.Position;
                    n.Velocity += (n.Force / n.Mass) * subDt;
                    // 限幅防极端拖拽发散
                    if (n.Velocity.sqrMagnitude > 1600f)
                    {
                        n.Velocity = n.Velocity.normalized * 40f;
                    }
                    n.Position += n.Velocity * subDt;
                }

                ResolveCollisions(subDt, isVerlet: false);
            }
        }

        private Vector2 ComputeExternalAcceleration(Vector2 pos, float mass)
        {
            float gust = 0f;
            if (Mathf.Abs(WindStrength) > 0.001f)
            {
                // 随时间与空间变化的阵风扰动（Perlin 噪声 + 正弦阵风）
                float noise = Mathf.PerlinNoise(pos.x * 0.22f + _simTime * 0.85f, pos.y * 0.22f) * 2f - 0.5f;
                float wave = 0.65f + 0.35f * Mathf.Sin(_simTime * 2.1f + pos.y * 0.6f);
                gust = WindStrength * (0.55f + 0.65f * noise) * wave;
            }

            return new Vector2(gust / mass, Gravity);
        }

        private void ResolveCollisions(float dt, bool isVerlet)
        {
            bool hasObstacle = Obstacle != null && Obstacle.IsVisible;
            Vector2 obsPos = hasObstacle ? Obstacle.Position : Vector2.zero;
            float obsRadius = hasObstacle ? (Obstacle.Radius + NodeRadius * 0.85f) : 0f;
            float obsRadiusSq = obsRadius * obsRadius;

            for (int i = 0; i < _nodes.Count; i++)
            {
                RopeNode n = _nodes[i];
                if (n.IsPinned || n == _draggedNode) continue;

                // 1. 圆形障碍物碰撞
                if (hasObstacle)
                {
                    Vector2 toNode = n.Position - obsPos;
                    float distSq = toNode.sqrMagnitude;
                    if (distSq < obsRadiusSq && distSq > 1e-8f)
                    {
                        float dist = Mathf.Sqrt(distSq);
                        Vector2 normal = toNode / dist;
                        n.Position = obsPos + normal * obsRadius;

                        if (isVerlet)
                        {
                            // 施加轻微切向摩擦
                            Vector2 vel = n.Position - n.PrevPosition;
                            Vector2 normalComp = Vector2.Dot(vel, normal) * normal;
                            Vector2 tangentComp = vel - normalComp;
                            n.PrevPosition = n.Position - tangentComp * 0.92f;
                        }
                        else
                        {
                            float vn = Vector2.Dot(n.Velocity, normal);
                            if (vn < 0f)
                            {
                                n.Velocity -= (1f + BoundaryBounce) * vn * normal;
                                n.Velocity *= 0.96f;
                            }
                        }
                    }
                }

                // 2. 场景四壁边界约束
                bool hitFloorOrWall = false;
                if (n.Position.y < PlayBounds.yMin)
                {
                    n.Position.y = PlayBounds.yMin;
                    if (!isVerlet && n.Velocity.y < 0f)
                    {
                        n.Velocity.y = -n.Velocity.y * BoundaryBounce;
                        n.Velocity.x *= 0.88f;
                    }
                    hitFloorOrWall = true;
                }
                else if (n.Position.y > PlayBounds.yMax)
                {
                    n.Position.y = PlayBounds.yMax;
                    if (!isVerlet && n.Velocity.y > 0f) n.Velocity.y = -n.Velocity.y * BoundaryBounce;
                    hitFloorOrWall = true;
                }

                if (n.Position.x < PlayBounds.xMin)
                {
                    n.Position.x = PlayBounds.xMin;
                    if (!isVerlet && n.Velocity.x < 0f) n.Velocity.x = -n.Velocity.x * BoundaryBounce;
                    hitFloorOrWall = true;
                }
                else if (n.Position.x > PlayBounds.xMax)
                {
                    n.Position.x = PlayBounds.xMax;
                    if (!isVerlet && n.Velocity.x > 0f) n.Velocity.x = -n.Velocity.x * BoundaryBounce;
                    hitFloorOrWall = true;
                }

                if (hitFloorOrWall && isVerlet)
                {
                    Vector2 v = n.Position - n.PrevPosition;
                    n.PrevPosition = n.Position - v * 0.82f;
                }
            }
        }

        private RopeNode FindNearestNode(Vector2 worldPos, float maxRadius)
        {
            RopeNode best = null;
            float bestDistSq = maxRadius * maxRadius;
            for (int i = 0; i < _nodes.Count; i++)
            {
                float dSq = (_nodes[i].Position - worldPos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = _nodes[i];
                }
            }
            return best;
        }

        private void CutSegmentsAlongLine(Vector2 p1, Vector2 p2)
        {
            if ((p2 - p1).sqrMagnitude < 1e-6f) return;

            for (int i = 0; i < _constraints.Count; i++)
            {
                RopeConstraint c = _constraints[i];
                if (!c.IsActive) continue;

                if (SegmentsIntersect(p1, p2, c.NodeA.Position, c.NodeB.Position))
                {
                    c.IsActive = false;
                }
            }
        }

        private static bool SegmentsIntersect(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            float ccw1 = Cross(b - a, c - a);
            float ccw2 = Cross(b - a, d - a);
            float ccw3 = Cross(d - c, a - c);
            float ccw4 = Cross(d - c, b - c);
            return (ccw1 * ccw2 < 0f) && (ccw3 * ccw4 < 0f);
        }

        private static float Cross(Vector2 u, Vector2 v) => u.x * v.y - u.y * v.x;

        private Vector2 ClampToBounds(Vector2 p)
        {
            return new Vector2(
                Mathf.Clamp(p.x, PlayBounds.xMin + 0.1f, PlayBounds.xMax - 0.1f),
                Mathf.Clamp(p.y, PlayBounds.yMin + 0.1f, PlayBounds.yMax - 0.1f)
            );
        }

        /// <summary>
        /// 向外部联动模块暴露绳索末端节点的位置与速度（用于“绳索+粒子火花”联动模式）。
        /// </summary>
        public void CollectTipKinematics(List<Vector2> outPositions, List<Vector2> outVelocities)
        {
            outPositions.Clear();
            outVelocities.Clear();

            for (int i = 0; i < _tipNodeIndices.Count; i++)
            {
                int idx = _tipNodeIndices[i];
                if (idx >= 0 && idx < _nodes.Count)
                {
                    outPositions.Add(_nodes[idx].Position);
                    outVelocities.Add(_nodes[idx].Velocity);
                }
            }
        }

        /// <summary>
        /// 给所有自由质点施加一次横向脉冲扰动（方便演示视频一键展示动态摆动）。
        /// </summary>
        public void ApplyImpulseWave(float strength = 8.5f)
        {
            for (int i = 0; i < _nodes.Count; i++)
            {
                RopeNode n = _nodes[i];
                if (n.IsPinned) continue;

                float phase = Mathf.Sin(i * 0.45f + _simTime);
                Vector2 impulse = new Vector2(strength * (0.6f + 0.4f * phase), strength * 0.25f * phase);
                n.Velocity += impulse;
                n.PrevPosition = n.Position - impulse * Time.fixedDeltaTime;
            }
        }

        /// <summary>
        /// 统一重建绳索段、质点圆点与辅助线动态 Mesh。
        /// </summary>
        public void RebuildMeshes()
        {
            if (_ropeMesh == null) return;

            BuildRopeSegmentsMesh();
            BuildNodesMesh();
            BuildOverlayMesh();
        }

        private void BuildRopeSegmentsMesh()
        {
            _verts.Clear();
            _colors.Clear();
            _uvs.Clear();
            _tris.Clear();

            float halfWidth = RopeThickness * 0.5f;
            Color relaxedCol = new Color(0.22f, 0.74f, 0.97f, 1f);   // 天蓝 #38BDF8
            Color mediumCol = new Color(0.98f, 0.80f, 0.08f, 1f);    // 金黄 #FACC15
            Color tenseCol = new Color(0.96f, 0.25f, 0.37f, 1f);     // 绯红 #F43F5E

            for (int i = 0; i < _constraints.Count; i++)
            {
                RopeConstraint c = _constraints[i];
                if (!c.IsActive) continue;

                Color segColor = relaxedCol;
                if (ShowTensionHeatmap)
                {
                    float strain = Mathf.Clamp01(c.GetStrain() * 4.2f);
                    segColor = strain < 0.5f
                        ? Color.Lerp(relaxedCol, mediumCol, strain * 2f)
                        : Color.Lerp(mediumCol, tenseCol, (strain - 0.5f) * 2f);
                }

                AddThickLineQuad(c.NodeA.Position, c.NodeB.Position, halfWidth, segColor);
            }

            ApplyToMesh(_ropeMesh);
        }

        private void BuildNodesMesh()
        {
            _verts.Clear();
            _colors.Clear();
            _uvs.Clear();
            _tris.Clear();

            if (ShowNodes)
            {
                Color pinnedColor = new Color(0.96f, 0.62f, 0.04f, 1f);  // 锚点橙金 #F59E0B
                Color freeColor = new Color(0.88f, 0.95f, 1f, 0.95f);    // 自由质点冰白
                Color hoverColor = new Color(0.20f, 0.95f, 0.60f, 1f);   // 悬停/抓取高亮翠绿

                for (int i = 0; i < _nodes.Count; i++)
                {
                    RopeNode n = _nodes[i];
                    bool isHighlight = (n == _draggedNode || n == _hoveredNode);
                    float r = n.IsPinned ? NodeRadius * 1.45f : NodeRadius;
                    if (isHighlight) r *= 1.35f;

                    Color col = isHighlight ? hoverColor : (n.IsPinned ? pinnedColor : freeColor);
                    AddCenteredQuad(n.Position, r, col);
                }
            }

            ApplyToMesh(_nodeMesh);
        }

        private void BuildOverlayMesh()
        {
            _verts.Clear();
            _colors.Clear();
            _uvs.Clear();
            _tris.Clear();

            // 1. 速度矢量可视化
            if (ShowVelocityVectors)
            {
                Color velColor = new Color(0.29f, 0.87f, 0.50f, 0.85f);
                for (int i = 0; i < _nodes.Count; i++)
                {
                    RopeNode n = _nodes[i];
                    if (n.IsPinned) continue;
                    Vector2 vec = n.Velocity * 0.10f;
                    if (vec.sqrMagnitude > 0.002f)
                    {
                        if (vec.magnitude > 1.4f) vec = vec.normalized * 1.4f;
                        AddThickLineQuad(n.Position, n.Position + vec, 0.028f, velColor);
                    }
                }
            }

            // 2. 剪刀工具轨迹线
            if (_isCuttingDrag || _scriptedCutDisplayTimer > 0f)
            {
                Color cutColor = new Color(1f, 0.25f, 0.35f, 0.9f);
                AddThickLineQuad(_cutStartWorld, _cutCurrentWorld, 0.035f, cutColor);
            }

            ApplyToMesh(_overlayMesh);
        }

        private void AddThickLineQuad(Vector2 a, Vector2 b, float halfWidth, Color col)
        {
            Vector2 dir = b - a;
            float len = dir.magnitude;
            if (len < 1e-5f) return;

            Vector2 perp = new Vector2(-dir.y, dir.x) * (halfWidth / len);
            int baseIdx = _verts.Count;
            Color32 c32 = col;

            _verts.Add(new Vector3(a.x - perp.x, a.y - perp.y, 0f));
            _verts.Add(new Vector3(a.x + perp.x, a.y + perp.y, 0f));
            _verts.Add(new Vector3(b.x + perp.x, b.y + perp.y, 0f));
            _verts.Add(new Vector3(b.x - perp.x, b.y - perp.y, 0f));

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

        private void AddCenteredQuad(Vector2 center, float radius, Color col)
        {
            int baseIdx = _verts.Count;
            Color32 c32 = col;

            _verts.Add(new Vector3(center.x - radius, center.y - radius, 0f));
            _verts.Add(new Vector3(center.x - radius, center.y + radius, 0f));
            _verts.Add(new Vector3(center.x + radius, center.y + radius, 0f));
            _verts.Add(new Vector3(center.x + radius, center.y - radius, 0f));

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

        private void ApplyToMesh(Mesh mesh)
        {
            mesh.Clear();
            if (_verts.Count == 0) return;

            mesh.SetVertices(_verts);
            mesh.SetUVs(0, _uvs);
            mesh.SetColors(_colors);
            mesh.SetTriangles(_tris, 0);
            mesh.RecalculateBounds();
        }
    }
}
