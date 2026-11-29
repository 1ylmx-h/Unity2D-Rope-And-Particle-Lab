using UnityEngine;

namespace RopeParticleLab.Core
{
    /// <summary>
    /// 场景中可鼠标拖拽的 2D 圆形碰撞障碍物：
    /// 同时与物理绳索质点及自定义粒子系统进行圆形 SDF 碰撞交互。
    /// </summary>
    public class Obstacle2D : MonoBehaviour
    {
        public Vector2 Position = new Vector2(0.0f, -0.55f);
        [Range(0.4f, 2.2f)] public float Radius = 1.05f;
        public bool IsVisible = true;
        public Rect PlayBounds = new Rect(-8.5f, -4.6f, 17.0f, 9.2f);

        private GameObject _visualObj;
        private MeshRenderer _renderer;
        private Material _material;
        private bool _isDragging;
        private bool _isHovered;
        private Vector2 _dragOffset;

        private readonly Color _idleColor = new Color(0.38f, 0.55f, 0.98f, 0.92f);
        private readonly Color _hoverColor = new Color(0.25f, 0.92f, 0.78f, 1.0f);

        public bool IsDragging => _isDragging;

        private void Awake()
        {
            BuildVisual();
            SyncTransform();
        }

        private void BuildVisual()
        {
            if (_visualObj != null) return;

            _visualObj = new GameObject("ObstacleCircleVisual");
            _visualObj.transform.SetParent(transform, false);

            Mesh quad = new Mesh { name = "ObstacleQuad" };
            quad.vertices = new[]
            {
                new Vector3(-1f, -1f, 0f),
                new Vector3(-1f,  1f, 0f),
                new Vector3( 1f,  1f, 0f),
                new Vector3( 1f, -1f, 0f)
            };
            quad.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f)
            };
            quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            quad.RecalculateBounds();

            _visualObj.AddComponent<MeshFilter>().sharedMesh = quad;
            _renderer = _visualObj.AddComponent<MeshRenderer>();

            Shader s = Shader.Find("Sprites/Default");
            if (s == null) s = Shader.Find("Unlit/Transparent");
            _material = new Material(s);
            _material.mainTexture = ProceduralTextures.CircleRing;
            _material.color = _idleColor;
            _renderer.sharedMaterial = _material;
            _renderer.sortingOrder = 5;
        }

        public bool HandleInput(Vector2 mouseWorld, bool mouseOverUI)
        {
            if (!IsVisible)
            {
                _isDragging = false;
                _isHovered = false;
                SyncTransform();
                return false;
            }

            float dist = Vector2.Distance(mouseWorld, Position);
            _isHovered = !mouseOverUI && dist <= Radius;

            if (Input.GetMouseButtonDown(0) && _isHovered)
            {
                _isDragging = true;
                _dragOffset = Position - mouseWorld;
            }

            if (Input.GetMouseButton(0) && _isDragging)
            {
                Vector2 target = mouseWorld + _dragOffset;
                Position = new Vector2(
                    Mathf.Clamp(target.x, PlayBounds.xMin + Radius, PlayBounds.xMax - Radius),
                    Mathf.Clamp(target.y, PlayBounds.yMin + Radius, PlayBounds.yMax - Radius)
                );
            }

            if (Input.GetMouseButtonUp(0))
            {
                _isDragging = false;
            }

            SyncTransform();
            return _isDragging;
        }

        public void SyncTransform()
        {
            if (_visualObj == null) return;

            _visualObj.SetActive(IsVisible);
            _visualObj.transform.position = new Vector3(Position.x, Position.y, 0f);
            _visualObj.transform.localScale = new Vector3(Radius, Radius, 1f);

            if (_material != null)
            {
                _material.color = (_isDragging || _isHovered) ? _hoverColor : _idleColor;
            }
        }
    }
}
