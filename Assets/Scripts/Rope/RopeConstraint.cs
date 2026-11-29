using UnityEngine;

namespace RopeParticleLab.Rope
{
    /// <summary>
    /// 2D 绳索弹簧 / 距离约束（Spring / Distance Constraint）
    /// 连接两个 RopeNode，保存原长 RestLength 与刚度 Stiffness。
    /// </summary>
    public class RopeConstraint
    {
        public RopeNode NodeA;
        public RopeNode NodeB;
        public float RestLength;
        public float Stiffness;
        public bool IsActive;

        public RopeConstraint(RopeNode nodeA, RopeNode nodeB, float restLength, float stiffness = 1f)
        {
            NodeA = nodeA;
            NodeB = nodeB;
            RestLength = Mathf.Max(0.001f, restLength);
            Stiffness = stiffness;
            IsActive = true;
        }

        /// <summary>
        /// 计算当前相对形变率（用于张力热力图着色）。
        /// </summary>
        public float GetStrain()
        {
            float currentDist = Vector2.Distance(NodeA.Position, NodeB.Position);
            return Mathf.Abs(currentDist - RestLength) / RestLength;
        }
    }
}
