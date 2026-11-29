# Unity 2D 物理绳索与自定义粒子系统仿真工程（Unity2D Rope & Particle Lab）

基于 **Unity (C#)** 实现的 2D 物理仿真实验工程，**完全从零编写核心物理求解算法与合批网格渲染**（不依赖 Unity 内置 `ParticleSystem` 或 `HingeJoint2D`），在一个工程内集成 **2D 物理绳索模拟**、**2D 自定义物理粒子系统** 以及 **绳索+粒子火花联动模式**，支持一键切换与实时交互调参。

---

## 一、功能亮点

### 1. 2D 物理绳索模拟器（`Assets/Scripts/Rope/`）
- **双数值积分求解器实时对比**：
  - **Verlet 积分 + PBD（Position-Based Dynamics）距离约束投影**：$x_{t+\Delta t} = x_t + (1 - d)(x_t - x_{t-\Delta t}) + a \Delta t^2$，支持 1–30 次 Gauss-Seidel 约束迭代，高刚度下极度稳定。
  - **半隐式欧拉（Semi-Implicit Euler）+ Hooke 弹簧阻尼模型**：$F_s = k_s(|x_b - x_a| - L_0)\hat{d}$，$F_d = k_d((\mathbf{v}_b - \mathbf{v}_a)\cdot\hat{d})\hat{d}$，采用子步积分（Sub-stepping）保证数值稳定性。
- **3 种预设拓扑**：单绳摆动（Single Rope）、双端固定悬索吊桥（Suspension Bridge）、2D 布料/绳索网格（Cloth Curtain）。
- **丰富鼠标交互**：
  - **左键拖拽**：抓取任意质点甩动、拉伸绳索，或拖动场景中的圆形碰撞障碍物。
  - **右键点击质点**：动态固定（Pin）或解除固定（Unpin）锚点。
  - **按住 `C` + 左键拖拽**（或面板开启「剪刀模式」）：线段相交检测实时剪断绳索/布料网格。
- **物理可视化**：绳索实时张力热力图（蓝 → 黄 → 红）、固定锚点与自由质点区分显示、可选质点速度矢量箭头可视化。

### 2. 2D 自定义物理粒子系统（`Assets/Scripts/Particles/`）
- **零 GC 固定对象池 + 单 DrawCall 动态 Mesh 合批渲染**：支持最高 **4,500** 粒子同屏稳定高帧率运行，并配备自研加色发光着色器 `Particle2DAdditive.shader` 与速度拉伸尾迹（Velocity Stretch）。
- **完整物理受力场**：重力/热浮力、横向阵风、Perlin 噪声涡流湍流场、空气阻尼、四壁与圆形障碍物弹性碰撞（可调恢复系数）、鼠标实时引力井/斥力波。
- **4 种粒子特效预设**：
  1. **物理喷泉（Fountain）**：重力抛物线水柱、地面与障碍物弹性碰撞飞溅。
  2. **火焰与火星（Fire & Embers）**：向上热浮力、Perlin 湍流卷曲、三段色温渐变火焰 + 飞升火星。
  3. **双阶段物理烟花（Fireworks）**：发射火箭尾迹，到达最高点自动绽放球形 / 双环 / 心形烟花；左键点击任意处定点发射。
  4. **引力漩涡流场（Galaxy Vortex）**：轨道切向涡流场，按住左键生成强引力黑洞，按住右键释放斥力冲击波。

### 3. 绳索 + 粒子联动模式（Combined Sparkler）
- 将物理绳索与粒子系统融合在同一物理世界中，共享重力、风场与圆形碰撞障碍物；摆动或甩动绳索时，绳索末端会继承当前运动动量持续喷射物理火花并与障碍物和地面发生弹性碰撞。

---

## 二、工程目录结构（标准未压缩 Unity 工程）

```text
Unity2D-Rope-And-Particle-Lab/
├── Assets/
│   ├── Editor/
│   │   └── SimulationSceneSetup.cs          # 编辑器菜单：一键打开/重建主场景
│   ├── Scenes/
│   │   └── MainSimulation.unity             # 主仿真场景（打开即可 Play）
│   ├── Scripts/
│   │   ├── Core/
│   │   │   ├── SimulationManager.cs         # 总控调度器与模式切换
│   │   │   ├── Obstacle2D.cs                # 可拖拽圆形碰撞障碍物
│   │   │   ├── GridRenderer2D.cs            # 2D 蓝图网格与边界渲染器
│   │   │   └── ProceduralTextures.cs        # 程序化圆形/光晕贴图生成器
│   │   ├── Rope/
│   │   │   ├── RopeNode.cs                  # 绳索质点数据结构
│   │   │   ├── RopeConstraint.cs            # 距离/弹簧约束数据结构
│   │   │   └── RopeSimulator2D.cs           # Verlet PBD & Euler 弹簧质点求解器
│   │   ├── Particles/
│   │   │   ├── Particle2D.cs                # 粒子值类型（Struct）
│   │   │   └── ParticleSystem2DCustom.cs    # 自定义粒子物理引擎与合批网格渲染
│   │   └── UI/
│   │       └── SimulationHUD.cs             # 交互式中文参数控制面板
│   └── Shaders/
│       └── Particle2DAdditive.shader        # 2D 加色发光粒子着色器
├── Packages/
│   └── manifest.json                        # Unity 内置核心模块依赖（零第三方包冲突）
├── ProjectSettings/                         # Unity 标准工程配置
├── .gitignore                               # 屏蔽 Library/Temp/Builds 等临时目录
└── README.md
```

---

## 三、如何运行

1. 使用 **Unity Hub** 打开本工程目录（推荐使用 **Unity 2021.3 LTS / 2022.3 LTS / Unity 6**，工程采用内置渲染管线且零第三方资源依赖，跨版本兼容性极佳）。
2. 在 Project 窗口中打开主场景：`Assets/Scenes/MainSimulation.unity`（也可点击顶部菜单 `Tools -> Rope & Particle Lab -> Open Main Simulation Scene`）。
3. 点击顶部 **Play (▶)** 按钮即可直接运行！

### 快捷操作一览
| 按键 / 操作 | 功能说明 |
| :--- | :--- |
| `Tab` | 一键切换：**2D 物理绳索** → **2D 粒子系统** → **绳索+粒子联动** |
| `1` ~ `4` | 快速切换当前模式下的预设场景 |
| `Space` | 暂停 / 继续物理仿真 |
| `R` | 重置当前场景 |
| `H` | 展开 / 隐藏左侧控制面板（适合录制纯净演示视频） |
| 鼠标左键拖拽 | 绳索模式抓取质点 / 拖动障碍物；粒子模式移动发射器或施加引力 |
| 鼠标右键点击 | 绳索模式固定/解除锚点；粒子模式触发爆发或斥力波 |
| `C` + 左键拖拽 | 剪刀工具：直接划断绳索或布料网格 |

---

## 四、演示视频录制建议（约 45~60 秒）

1. **0:00 – 0:15（2D 物理绳索）**：展示单绳摆动与张力热力图 → 鼠标拖拽质点甩动并与圆形障碍物碰撞 → 切换 `Euler 弹簧质点` 与 `Verlet + PBD` 对比 → 切到「布料网格」按住 `C` 键划断布料观察下落。
2. **0:15 – 0:38（2D 粒子系统）**：按 `Tab` 切入粒子系统 → 展示「物理喷泉」拖动障碍物折射水流 → 切「火焰火星」拖动火源并调大风力 → 切「双阶段烟花」鼠标点击几处绽放烟花 → 切「引力漩涡」左键引力黑洞 + 右键斥力冲击波。
3. **0:38 – 0:55（绳索+粒子联动）**：按 `Tab` 切入联动模式 → 甩动发光火花绳索，拖动圆盘障碍物让绳索与飞溅火花同步发生碰撞反弹，完成演示！
