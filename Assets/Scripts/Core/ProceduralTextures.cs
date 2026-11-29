using UnityEngine;

namespace RopeParticleLab.Core
{
    /// <summary>
    /// 运行时程序化贴图生成器：
    /// 无需外部 PNG 贴图资源，确保代码仓库轻量且在任意 Unity 版本下零资源丢失。
    /// </summary>
    public static class ProceduralTextures
    {
        private static Texture2D _solidWhite;
        private static Texture2D _softCircle;
        private static Texture2D _radialGlow;
        private static Texture2D _circleRing;

        public static Texture2D SolidWhite
        {
            get
            {
                if (_solidWhite == null)
                {
                    _solidWhite = MakeSolid(Color.white);
                }
                return _solidWhite;
            }
        }

        public static Texture2D SoftCircle
        {
            get
            {
                if (_softCircle == null)
                {
                    _softCircle = CreateCircleTexture(64, edgeSoftness: 0.14f);
                }
                return _softCircle;
            }
        }

        public static Texture2D RadialGlow
        {
            get
            {
                if (_radialGlow == null)
                {
                    _radialGlow = CreateRadialGlowTexture(128);
                }
                return _radialGlow;
            }
        }

        public static Texture2D CircleRing
        {
            get
            {
                if (_circleRing == null)
                {
                    _circleRing = CreateRingTexture(128, innerRadius: 0.80f, outerRadius: 0.96f);
                }
                return _circleRing;
            }
        }

        public static Texture2D MakeSolid(Color color)
        {
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            Color[] pixels = { color, color, color, color };
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        /// <summary>
        /// GLSL 风格 smoothstep(edge0, edge1, x)：当 x <= edge0 返回 0，x >= edge1 返回 1。
        /// </summary>
        private static float SmoothStepRange(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-5f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static Texture2D CreateCircleTexture(int size, float edgeSoftness)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color[] pixels = new Color[size * size];
            float half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = 1f - SmoothStepRange(1f - edgeSoftness, 1f, r);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateRadialGlowTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color[] pixels = new Color[size * size];
            float half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));

                    // 中心高亮核 + 平滑高斯光晕衰减
                    float core = Mathf.Pow(1f - r, 2.2f);
                    float halo = Mathf.Exp(-r * r * 5.2f) * (1f - r);
                    float alpha = Mathf.Clamp01(core * 0.72f + halo * 0.55f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateRingTexture(int size, float innerRadius, float outerRadius)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            Color[] pixels = new Color[size * size];
            float half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);

                    float fillAlpha = (1f - SmoothStepRange(outerRadius - 0.04f, outerRadius, r)) * 0.24f;
                    float ringIn = SmoothStepRange(innerRadius - 0.04f, innerRadius + 0.02f, r);
                    float ringOut = 1f - SmoothStepRange(outerRadius - 0.03f, outerRadius + 0.02f, r);
                    float ringAlpha = ringIn * ringOut;

                    float alpha = Mathf.Clamp01(Mathf.Max(fillAlpha, ringAlpha));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }
    }
}
