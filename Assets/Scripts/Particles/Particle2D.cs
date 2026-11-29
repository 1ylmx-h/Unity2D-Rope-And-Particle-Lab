using UnityEngine;

namespace RopeParticleLab.Particles
{
    public enum ParticleRole : byte
    {
        Normal = 0,
        FireworkRocket = 1,
        Spark = 2
    }

    /// <summary>
    /// 轻量级 2D 粒子值类型（Struct）
    /// 采用连续数组对象池存储，避免装箱与高频 GC 分配，可轻松支撑数千粒子同屏 60+ FPS 仿真。
    /// </summary>
    public struct Particle2D
    {
        public bool Alive;
        public ParticleRole Role;

        public Vector2 Position;
        public Vector2 Velocity;

        public float Age;
        public float Lifetime;

        public float StartSize;
        public float EndSize;
        public float Drag;
        public float GravityScale;
        public float StretchFactor;

        public Color StartColor;
        public Color MidColor;
        public Color EndColor;

        // 烟花专用：记录火箭爆炸时的主色调与花型
        public float HueSeed;
        public byte BurstPattern;
    }
}
