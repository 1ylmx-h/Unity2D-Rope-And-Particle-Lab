using System.Collections.Generic;
using UnityEngine;

namespace RopeParticleLab.Core
{
    /// <summary>
    /// 2D 仿真背景蓝图网格与物理边界框渲染器（单 DrawCall 动态 Mesh）。
    /// </summary>
    public class GridRenderer2D : MonoBehaviour
    {
        private Mesh _mesh;
        private GameObject _gridObj;

        private readonly List<Vector3> _verts = new List<Vector3>(1024);
        private readonly List<Color32> _colors = new List<Color32>(1024);
        private readonly List<int> _tris = new List<int>(2048);

        private void Awake()
        {
            _gridObj = new GameObject("BlueprintGridMesh");
            _gridObj.transform.SetParent(transform, false);

            _mesh = new Mesh { name = "BlueprintGridMesh" };
            _gridObj.AddComponent<MeshFilter>().sharedMesh = _mesh;

            MeshRenderer mr = _gridObj.AddComponent<MeshRenderer>();
            Shader s = Shader.Find("Sprites/Default");
            if (s == null) s = Shader.Find("Unlit/Color");
            Material mat = new Material(s);
            mat.mainTexture = ProceduralTextures.SolidWhite;
            mr.sharedMaterial = mat;
            mr.sortingOrder = -10;
        }

        public void BuildGrid(Rect bounds, float cellSize = 1.0f)
        {
            if (_mesh == null) return;

            _verts.Clear();
            _colors.Clear();
            _tris.Clear();

            Color32 minorCol = new Color(0.18f, 0.26f, 0.38f, 0.32f);
            Color32 axisCol = new Color(0.28f, 0.42f, 0.62f, 0.52f);
            Color32 borderCol = new Color(0.32f, 0.65f, 0.92f, 0.65f);

            int minX = Mathf.CeilToInt(bounds.xMin / cellSize);
            int maxX = Mathf.FloorToInt(bounds.xMax / cellSize);
            for (int x = minX; x <= maxX; x++)
            {
                float px = x * cellSize;
                bool isAxis = (x == 0);
                AddLine(new Vector2(px, bounds.yMin), new Vector2(px, bounds.yMax), isAxis ? 0.016f : 0.009f, isAxis ? axisCol : minorCol);
            }

            int minY = Mathf.CeilToInt(bounds.yMin / cellSize);
            int maxY = Mathf.FloorToInt(bounds.yMax / cellSize);
            for (int y = minY; y <= maxY; y++)
            {
                float py = y * cellSize;
                bool isAxis = (y == 0);
                AddLine(new Vector2(bounds.xMin, py), new Vector2(bounds.xMax, py), isAxis ? 0.016f : 0.009f, isAxis ? axisCol : minorCol);
            }

            // 物理边界四边框
            Vector2 bl = new Vector2(bounds.xMin, bounds.yMin);
            Vector2 tl = new Vector2(bounds.xMin, bounds.yMax);
            Vector2 tr = new Vector2(bounds.xMax, bounds.yMax);
            Vector2 br = new Vector2(bounds.xMax, bounds.yMin);

            AddLine(bl, tl, 0.028f, borderCol);
            AddLine(tl, tr, 0.028f, borderCol);
            AddLine(tr, br, 0.028f, borderCol);
            AddLine(br, bl, 0.028f, borderCol);

            _mesh.Clear();
            _mesh.SetVertices(_verts);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_tris, 0);
            _mesh.RecalculateBounds();
        }

        private void AddLine(Vector2 a, Vector2 b, float halfWidth, Color32 col)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 1e-5f) return;

            Vector2 perp = new Vector2(-d.y, d.x) * (halfWidth / len);
            int baseIdx = _verts.Count;

            _verts.Add(new Vector3(a.x - perp.x, a.y - perp.y, 1f));
            _verts.Add(new Vector3(a.x + perp.x, a.y + perp.y, 1f));
            _verts.Add(new Vector3(b.x + perp.x, b.y + perp.y, 1f));
            _verts.Add(new Vector3(b.x - perp.x, b.y - perp.y, 1f));

            _colors.Add(col);
            _colors.Add(col);
            _colors.Add(col);
            _colors.Add(col);

            _tris.Add(baseIdx);
            _tris.Add(baseIdx + 1);
            _tris.Add(baseIdx + 2);
            _tris.Add(baseIdx);
            _tris.Add(baseIdx + 2);
            _tris.Add(baseIdx + 3);
        }
    }
}
