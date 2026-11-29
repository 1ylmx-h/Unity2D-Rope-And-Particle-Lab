using UnityEngine;

namespace RopeParticleLab.Rope
{
    /// <summary>
    /// 2D 绳索质点数据结构（Mass Point）
    /// 同时兼容 Verlet 位置积分与半隐式欧拉（Semi-Implicit Euler）速度积分。
    /// </summary>
    public class RopeNode
    {
        public Vector2 Position;
        public Vector2 PrevPosition;
        public Vector2 Velocity;
        public Vector2 Force;
        public float Mass;
        public bool IsPinned;

        /// <summary>
        /// 逆质量（固定锚点逆质量为 0，便于 PBD 约束按质量加权分配位移）。
        /// </summary>
        public float InvMass => IsPinned ? 0f : (Mass > 0f ? 1f / Mass : 0f);

        public RopeNode(Vector2 startPos, float mass = 1f, bool isPinned = false)
        {
            Position = startPos;
            PrevPosition = startPos;
            Velocity = Vector2.zero;
            Force = Vector2.zero;
            Mass = Mathf.Max(0.01f, mass);
            IsPinned = isPinned;
        }

        public void ClearForce()
        {
            Force = Vector2.zero;
        }

        public void AddForce(Vector2 f)
        {
            if (!IsPinned)
            {
                Force += f;
            }
        }
    }
}
