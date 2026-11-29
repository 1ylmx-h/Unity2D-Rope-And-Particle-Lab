using UnityEngine;
using RopeParticleLab.Core;
using RopeParticleLab.Rope;
using RopeParticleLab.Particles;

namespace RopeParticleLab.UI
{
    /// <summary>
    /// 交互式中文/英文控制面板（零第三方 UI 依赖，兼容所有 Unity 版本）：
    /// - 顶部模式切换栏（2D 绳索 / 2D 粒子系统 / 绳索火花联动）
    /// - 左侧可折叠物理参数调优面板（按 H 键一键隐藏方便录屏）
    /// - 右上角实时性能与物理实体遥测
    /// - 底部当前模式操作快捷键提示条
    /// </summary>
    public class SimulationHUD : MonoBehaviour
    {
        [HideInInspector] public SimulationManager Manager;
        public bool PanelVisible = true;

        private bool _stylesReady;
        private Font _uiFont;

        private GUIStyle _panelStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _sectionStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _hintStyle;
        private GUIStyle _btnStyle;
        private GUIStyle _btnActiveStyle;
        private GUIStyle _telemetryStyle;

        private Rect _leftPanelRect;
        private Rect _topBarRect;
        private Rect _toggleBtnRect;

        private void InitStyles()
        {
            if (_stylesReady) return;
            _stylesReady = true;

            try
            {
                _uiFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "SimHei", "Arial" },
                    13
                );
            }
            catch
            {
                _uiFont = GUI.skin.font;
            }

            Texture2D panelBg = ProceduralTextures.MakeSolid(new Color(0.06f, 0.09f, 0.16f, 0.86f));
            Texture2D btnNormal = ProceduralTextures.MakeSolid(new Color(0.14f, 0.20f, 0.32f, 0.92f));
            Texture2D btnHover = ProceduralTextures.MakeSolid(new Color(0.20f, 0.30f, 0.46f, 0.96f));
            Texture2D btnActive = ProceduralTextures.MakeSolid(new Color(0.12f, 0.56f, 0.86f, 0.98f));

            _panelStyle = new GUIStyle(GUI.skin.box)
            {
                font = _uiFont,
                normal = { background = panelBg, textColor = Color.white },
                padding = new RectOffset(12, 12, 10, 10)
            };

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                font = _uiFont,
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.45f, 0.85f, 1.0f, 1f) }
            };

            _sectionStyle = new GUIStyle(GUI.skin.label)
            {
                font = _uiFont,
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.95f, 0.82f, 0.38f, 1f) }
            };

            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                font = _uiFont,
                fontSize = 12,
                normal = { textColor = new Color(0.88f, 0.93f, 0.98f, 1f) }
            };

            _hintStyle = new GUIStyle(GUI.skin.box)
            {
                font = _uiFont,
                fontSize = 12,
                alignment = TextAnchor.MiddleCenter,
                normal = { background = panelBg, textColor = new Color(0.84f, 0.92f, 1f, 0.95f) }
            };

            _telemetryStyle = new GUIStyle(GUI.skin.box)
            {
                font = _uiFont,
                fontSize = 12,
                alignment = TextAnchor.MiddleRight,
                padding = new RectOffset(10, 10, 6, 6),
                normal = { background = panelBg, textColor = new Color(0.68f, 0.95f, 0.80f, 1f) }
            };

            _btnStyle = new GUIStyle(GUI.skin.button)
            {
                font = _uiFont,
                fontSize = 12,
                normal = { background = btnNormal, textColor = new Color(0.92f, 0.96f, 1f, 1f) },
                hover = { background = btnHover, textColor = Color.white },
                active = { background = btnActive, textColor = Color.white }
            };

            _btnActiveStyle = new GUIStyle(_btnStyle)
            {
                fontStyle = FontStyle.Bold,
                normal = { background = btnActive, textColor = Color.white },
                hover = { background = btnActive, textColor = Color.white }
            };
        }

        public bool IsMouseOverUI()
        {
            Vector2 guiMouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            if (_topBarRect.Contains(guiMouse)) return true;
            if (_toggleBtnRect.Contains(guiMouse)) return true;
            if (PanelVisible && _leftPanelRect.Contains(guiMouse)) return true;
            return false;
        }

        private void OnGUI()
        {
            if (Manager == null) return;
            InitStyles();

            DrawTopModeBar();
            DrawTelemetryBadge();

            if (PanelVisible)
            {
                DrawControlPanel();
            }
            else
            {
                _toggleBtnRect = new Rect(12f, 54f, 118f, 28f);
                if (GUI.Button(_toggleBtnRect, "展开控制面板 (H)", _btnStyle))
                {
                    PanelVisible = true;
                }
            }

            DrawBottomHintBar();
        }

        private void DrawTopModeBar()
        {
            float barWidth = 490f;
            float barX = Mathf.Max(12f, (Screen.width - barWidth) * 0.5f);
            _topBarRect = new Rect(barX, 10f, barWidth, 36f);

            GUI.Box(_topBarRect, GUIContent.none, _panelStyle);

            float btnW = (barWidth - 20f) / 3f;
            float y = 14f;

            if (GUI.Button(new Rect(barX + 6f, y, btnW - 4f, 28f), "1. 2D 物理绳索",
                Manager.CurrentMode == LabSimulationMode.RopeOnly ? _btnActiveStyle : _btnStyle))
            {
                Manager.SwitchMode(LabSimulationMode.RopeOnly);
            }

            if (GUI.Button(new Rect(barX + 8f + btnW, y, btnW - 4f, 28f), "2. 2D 粒子系统",
                Manager.CurrentMode == LabSimulationMode.ParticleOnly ? _btnActiveStyle : _btnStyle))
            {
                Manager.SwitchMode(LabSimulationMode.ParticleOnly);
            }

            if (GUI.Button(new Rect(barX + 10f + btnW * 2f, y, btnW - 4f, 28f), "3. 绳索+粒子联动",
                Manager.CurrentMode == LabSimulationMode.CombinedSparkler ? _btnActiveStyle : _btnStyle))
            {
                Manager.SwitchMode(LabSimulationMode.CombinedSparkler);
            }
        }

        private void DrawTelemetryBadge()
        {
            string pauseTag = Manager.IsPaused ? " [已暂停]" : "";
            string stats = $"FPS: {Manager.SmoothedFps:F0}{pauseTag}\n";

            if (Manager.CurrentMode == LabSimulationMode.RopeOnly)
            {
                stats += $"质点: {Manager.RopeSim.NodeCount}  约束: {Manager.RopeSim.ActiveConstraintCount}";
            }
            else if (Manager.CurrentMode == LabSimulationMode.ParticleOnly)
            {
                stats += $"活跃粒子: {Manager.ParticleSim.ActiveParticleCount} / {ParticleSystem2DCustom.MaxParticles}";
            }
            else
            {
                stats += $"质点: {Manager.RopeSim.NodeCount} | 粒子: {Manager.ParticleSim.ActiveParticleCount}";
            }

            Rect rect = new Rect(Screen.width - 245f, 10f, 233f, 44f);
            GUI.Box(rect, stats, _telemetryStyle);
        }

        private void DrawControlPanel()
        {
            float panelHeight = Mathf.Min(Screen.height - 92f, 624f);
            _leftPanelRect = new Rect(12f, 52f, 276f, panelHeight);
            _toggleBtnRect = new Rect(222f, 60f, 58f, 22f);

            GUILayout.BeginArea(_leftPanelRect, _panelStyle);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Unity 2D 物理仿真实验台", _titleStyle);
            if (GUILayout.Button("隐藏", _btnStyle, GUILayout.Width(48f), GUILayout.Height(22f)))
            {
                PanelVisible = false;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);

            // 通用仿真控制按钮
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Manager.IsPaused ? "继续 (Space)" : "暂停 (Space)", _btnStyle, GUILayout.Height(25f)))
            {
                Manager.IsPaused = !Manager.IsPaused;
            }
            if (GUILayout.Button("单步", _btnStyle, GUILayout.Width(48f), GUILayout.Height(25f)))
            {
                Manager.IsPaused = true;
                Manager.StepSingleFrame();
            }
            if (GUILayout.Button("重置 (R)", _btnStyle, GUILayout.Width(66f), GUILayout.Height(25f)))
            {
                Manager.ResetCurrentSimulation();
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);

            if (Manager.CurrentMode == LabSimulationMode.RopeOnly || Manager.CurrentMode == LabSimulationMode.CombinedSparkler)
            {
                DrawRopeControls();
            }
            else
            {
                DrawParticleControls();
            }

            GUILayout.Space(4f);
            DrawObstacleControls();

            GUILayout.EndArea();
        }

        private void DrawRopeControls()
        {
            RopeSimulator2D rope = Manager.RopeSim;

            GUILayout.Label("▸ 绳索预设场景 (快捷键 1-3)", _sectionStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("单绳摆动", rope.CurrentPreset == RopePreset.SingleRope ? _btnActiveStyle : _btnStyle, GUILayout.Height(24f)))
                rope.BuildPreset(RopePreset.SingleRope);
            if (GUILayout.Button("悬索吊桥", rope.CurrentPreset == RopePreset.SuspensionBridge ? _btnActiveStyle : _btnStyle, GUILayout.Height(24f)))
                rope.BuildPreset(RopePreset.SuspensionBridge);
            if (GUILayout.Button("布料网格", rope.CurrentPreset == RopePreset.ClothCurtain ? _btnActiveStyle : _btnStyle, GUILayout.Height(24f)))
                rope.BuildPreset(RopePreset.ClothCurtain);
            GUILayout.EndHorizontal();

            GUILayout.Space(3f);
            GUILayout.Label("▸ 数值积分求解器", _sectionStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Verlet + PBD", rope.SolverType == RopeSolverType.VerletPBD ? _btnActiveStyle : _btnStyle, GUILayout.Height(23f)))
                rope.SolverType = RopeSolverType.VerletPBD;
            if (GUILayout.Button("Euler 弹簧质点", rope.SolverType == RopeSolverType.SemiImplicitEuler ? _btnActiveStyle : _btnStyle, GUILayout.Height(23f)))
                rope.SolverType = RopeSolverType.SemiImplicitEuler;
            GUILayout.EndHorizontal();

            GUILayout.Space(3f);
            GUILayout.Label("▸ 物理参数", _sectionStyle);
            rope.Gravity = DrawSlider("重力加速度 (G)", rope.Gravity, -25f, 5f, "F1");
            rope.WindStrength = DrawSlider("阵风强度 (Wind)", rope.WindStrength, -10f, 10f, "F1");
            rope.Damping = DrawSlider("空气阻尼 (Damp)", rope.Damping, 0.001f, 0.08f, "F3");

            if (rope.SolverType == RopeSolverType.VerletPBD)
            {
                rope.ConstraintIterations = Mathf.RoundToInt(DrawSlider("约束迭代次数", rope.ConstraintIterations, 1f, 30f, "F0"));
            }
            else
            {
                rope.SpringStiffness = DrawSlider("胡克刚度 (k_s)", rope.SpringStiffness, 60f, 480f, "F0");
                rope.SpringDamping = DrawSlider("弹簧内阻尼 (k_d)", rope.SpringDamping, 0.5f, 12f, "F1");
            }

            GUILayout.Space(3f);
            GUILayout.Label("▸ 交互与可视化", _sectionStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(rope.CutMode ? "剪刀模式: 开启" : "剪刀模式: 关闭", rope.CutMode ? _btnActiveStyle : _btnStyle, GUILayout.Height(24f)))
                rope.CutMode = !rope.CutMode;
            if (GUILayout.Button("施加波浪脉冲", _btnStyle, GUILayout.Height(24f)))
                rope.ApplyImpulseWave(8.5f);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            rope.ShowTensionHeatmap = DrawCheckToggle(rope.ShowTensionHeatmap, "张力热力图");
            rope.ShowNodes = DrawCheckToggle(rope.ShowNodes, "显示质点");
            GUILayout.EndHorizontal();

            rope.ShowVelocityVectors = DrawCheckToggle(rope.ShowVelocityVectors, "显示速度矢量箭头");
        }

        private void DrawParticleControls()
        {
            ParticleSystem2DCustom ps = Manager.ParticleSim;

            GUILayout.Label("▸ 粒子特效预设 (快捷键 1-4)", _sectionStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("物理喷泉", ps.CurrentPreset == ParticlePreset.Fountain ? _btnActiveStyle : _btnStyle, GUILayout.Height(24f)))
                Manager.SwitchParticlePreset(ParticlePreset.Fountain);
            if (GUILayout.Button("火焰火星", ps.CurrentPreset == ParticlePreset.FireAndEmbers ? _btnActiveStyle : _btnStyle, GUILayout.Height(24f)))
                Manager.SwitchParticlePreset(ParticlePreset.FireAndEmbers);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("双阶段烟花", ps.CurrentPreset == ParticlePreset.Fireworks ? _btnActiveStyle : _btnStyle, GUILayout.Height(24f)))
                Manager.SwitchParticlePreset(ParticlePreset.Fireworks);
            if (GUILayout.Button("引力漩涡", ps.CurrentPreset == ParticlePreset.GalaxyVortex ? _btnActiveStyle : _btnStyle, GUILayout.Height(24f)))
                Manager.SwitchParticlePreset(ParticlePreset.GalaxyVortex);
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.Label("▸ 粒子物理参数", _sectionStyle);
            ps.EmissionRate = DrawSlider("发射速率 (/秒)", ps.EmissionRate, 20f, 500f, "F0");
            ps.Gravity = DrawSlider("重力 / 浮力", ps.Gravity, -20f, 12f, "F1");
            ps.WindStrength = DrawSlider("横向风场", ps.WindStrength, -10f, 10f, "F1");
            ps.Turbulence = DrawSlider("涡流湍流强度", ps.Turbulence, 0f, 10f, "F1");
            ps.Bounciness = DrawSlider("弹性恢复系数", ps.Bounciness, 0f, 0.95f, "F2");
            ps.SizeScale = DrawSlider("粒子缩放比例", ps.SizeScale, 0.4f, 2.0f, "F2");

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            ps.VelocityStretch = DrawCheckToggle(ps.VelocityStretch, "速度拉伸尾迹");
            ps.EnableCollisions = DrawCheckToggle(ps.EnableCollisions, "边界碰撞");
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("触发彩色爆发", _btnStyle, GUILayout.Height(25f)))
                ps.TriggerBurst(Manager.PlayBounds.center, 160);
            if (GUILayout.Button("清空粒子", _btnStyle, GUILayout.Width(82f), GUILayout.Height(25f)))
                ps.ClearAllParticles();
            GUILayout.EndHorizontal();
        }

        private void DrawObstacleControls()
        {
            Obstacle2D obs = Manager.Obstacle;
            GUILayout.Label("▸ 场景障碍物（可鼠标直接拖动）", _sectionStyle);
            bool visible = DrawCheckToggle(obs.IsVisible, "启用圆形碰撞障碍物");
            if (visible != obs.IsVisible)
            {
                obs.IsVisible = visible;
                obs.SyncTransform();
            }

            if (obs.IsVisible)
            {
                float newRadius = DrawSlider("障碍物半径", obs.Radius, 0.45f, 2.0f, "F2");
                if (!Mathf.Approximately(newRadius, obs.Radius))
                {
                    obs.Radius = newRadius;
                    obs.SyncTransform();
                }
            }
        }

        private bool DrawCheckToggle(bool value, string label)
        {
            string prefix = value ? "[✓] " : "[  ] ";
            if (GUILayout.Button(prefix + label, value ? _btnActiveStyle : _btnStyle, GUILayout.Height(22f)))
            {
                return !value;
            }
            return value;
        }

        private float DrawSlider(string label, float value, float min, float max, string format)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, _labelStyle);
            GUILayout.FlexibleSpace();
            GUILayout.Label(value.ToString(format), _labelStyle);
            GUILayout.EndHorizontal();
            return GUILayout.HorizontalSlider(value, min, max);
        }

        private void DrawBottomHintBar()
        {
            string hint;
            if (Manager.CurrentMode == LabSimulationMode.RopeOnly || Manager.CurrentMode == LabSimulationMode.CombinedSparkler)
            {
                hint = "左键拖动：抓取绳索质点 / 拖动圆盘障碍物  |  右键点击质点：固定或解除锚点  |  按住 C + 左键拖拽：剪断绳索  |  Tab：切换模式  |  H：隐显面板";
            }
            else if (Manager.ParticleSim.CurrentPreset == ParticlePreset.Fireworks)
            {
                hint = "左键点击：发射烟花火箭至点击位置  |  右键点击：直接在鼠标处绽放烟花  |  数字 1-4：切换特效  |  Tab：切换模式  |  H：隐显面板";
            }
            else if (Manager.ParticleSim.CurrentPreset == ParticlePreset.GalaxyVortex)
            {
                hint = "按住左键：创建强引力黑洞  |  按住右键：释放斥力冲击波  |  拖动圆盘：碰撞引流  |  Tab：切换模式  |  H：隐显面板";
            }
            else
            {
                hint = "按住左键：移动粒子发射器  |  右键点击：触发高能粒子爆发  |  拖动圆盘：碰撞折射粒子流  |  Tab：切换模式  |  H：隐显面板";
            }

            Rect rect = new Rect(12f, Screen.height - 34f, Screen.width - 24f, 26f);
            GUI.Box(rect, hint, _hintStyle);
        }
    }
}
