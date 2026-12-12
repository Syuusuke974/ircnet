using System.Collections.Generic;
using UnityEngine;

namespace Ashveil.View.Combat.Procedural
{
    /// <summary>
    /// Matériaux et textures de la vertical slice. Un seul matériau toon sert à tous les personnages :
    /// les couleurs sont dans les sommets, le flash de coup passe par un MaterialPropertyBlock.
    /// Si le shader toon manque (projet sans les shaders ASHVEIL), on retombe sur un shader standard.
    /// </summary>
    public sealed class ToonKit
    {
        public static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        public static readonly int ColorId = Shader.PropertyToID("_Color");
        public static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        public static readonly int FlashId = Shader.PropertyToID("_FlashColor");
        public static readonly int TintId = Shader.PropertyToID("_TintColor");
        public static readonly int OutlineWidthId = Shader.PropertyToID("_OutlineWidth");
        static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
        static readonly int ZTestId = Shader.PropertyToID("_ZTest");

        readonly Shader _toon, _fx;
        readonly Dictionary<string, Material> _cache = new Dictionary<string, Material>();

        /// <summary>Vrai si le shader toon ASHVEIL est utilisé (sinon pas de contour ni de flash).</summary>
        public bool HasToon { get; }
        public bool HasFx { get; }

        public Texture2D SoftDot { get; }
        public Texture2D BlobShadow { get; }

        public ToonKit(Shader toon, Shader fx)
        {
            _toon = toon != null ? toon : Shader.Find("Ashveil/Toon");
            _fx = fx != null ? fx : Shader.Find("Ashveil/Fx");
            HasToon = _toon != null && _toon.isSupported;
            HasFx = _fx != null && _fx.isSupported;
            SoftDot = RadialTexture(64, 1f, 0.5f, 0f);
            BlobShadow = RadialTexture(64, 0.6f, 0.35f, 0f, black: true);
        }

        public static Color Hex(uint rgb, float a = 1f) =>
            new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);

        /// <summary>Matériau toon partagé. <paramref name="outline"/> = épaisseur du contour en mètres.</summary>
        public Material Toon(uint tint = 0xffffff, float outline = 0.028f, uint emission = 0)
        {
            string key = $"toon{tint:x}:{outline}:{emission:x}";
            if (_cache.TryGetValue(key, out var m)) return m;
            if (HasToon)
            {
                m = new Material(_toon);
                m.SetColor(BaseColorId, Hex(tint));
                m.SetColor(EmissionId, Hex(emission, 0));
                m.SetFloat(OutlineWidthId, outline);
            }
            else
            {
                // Repli : URP Lit, sinon Standard. Les couleurs de sommet ne sont pas lues : tout est teinté uniformément.
                var sh = Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                m = new Material(sh);
                m.SetColor(BaseColorId, Hex(tint));
                m.SetColor(ColorId, Hex(tint));
            }
            m.name = key;
            _cache[key] = m;
            return m;
        }

        /// <summary>Matériau d'effet. Additif pour la lumière (lames, étincelles), alpha pour la fumée et les zones.</summary>
        public Material Fx(bool additive, Texture texture = null, bool depthTest = true, string tag = "")
        {
            string key = $"fx{additive}:{(texture != null ? texture.GetInstanceID() : 0)}:{depthTest}:{tag}";
            if (_cache.TryGetValue(key, out var m)) return m;
            if (HasFx)
            {
                m = new Material(_fx);
                m.SetFloat(SrcBlendId, (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat(DstBlendId, (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
                m.SetFloat(ZTestId, (float)(depthTest ? UnityEngine.Rendering.CompareFunction.LessEqual : UnityEngine.Rendering.CompareFunction.Always));
                m.SetColor(TintId, Color.white);
            }
            else
            {
                m = new Material(Shader.Find("Sprites/Default"));
            }
            if (texture != null) m.mainTexture = texture;
            m.name = key;
            _cache[key] = m;
            return m;
        }

        /// <summary>Copie d'un matériau d'effet, pour un objet dont on anime la teinte (zone d'attaque, onde).</summary>
        public Material FxInstance(bool additive, Texture texture = null, bool depthTest = true)
        {
            var m = new Material(Fx(additive, texture, depthTest));
            return m;
        }

        public static void SetTint(Material m, Color c)
        {
            if (m.HasProperty(TintId)) m.SetColor(TintId, c);
            else m.color = c;
        }

        /// <summary>Dégradé radial : blanc (ou noir) au centre, transparent au bord.</summary>
        static Texture2D RadialTexture(int size, float a0, float aMid, float a1, bool black = false)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "radial" };
            var px = new Color32[size * size];
            float h = (size - 1) / 2f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float r = Mathf.Min(1f, Mathf.Sqrt((x - h) * (x - h) + (y - h) * (y - h)) / h);
                    float a = r < 0.5f ? Mathf.Lerp(a0, aMid, r / 0.5f) : Mathf.Lerp(aMid, a1, (r - 0.5f) / 0.5f);
                    byte c = black ? (byte)0 : (byte)255;
                    px[y * size + x] = new Color32(c, c, c, (byte)(Mathf.Clamp01(a) * 255));
                }
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        /// <summary>
        /// Rotation au sens des Euler « XYZ » de three.js (matrice Rx·Ry·Rz), pour reprendre les modèles
        /// du prototype nombre pour nombre. Angles en radians.
        /// </summary>
        public static Quaternion ThreeEuler(float x, float y, float z) =>
            Quaternion.AngleAxis(x * Mathf.Rad2Deg, Vector3.right) *
            Quaternion.AngleAxis(y * Mathf.Rad2Deg, Vector3.up) *
            Quaternion.AngleAxis(z * Mathf.Rad2Deg, Vector3.forward);

        /// <summary>Même chose en ordre « YXZ » (matrice Ry·Rx·Rz).</summary>
        public static Quaternion ThreeEulerYXZ(float x, float y, float z) =>
            Quaternion.AngleAxis(y * Mathf.Rad2Deg, Vector3.up) *
            Quaternion.AngleAxis(x * Mathf.Rad2Deg, Vector3.right) *
            Quaternion.AngleAxis(z * Mathf.Rad2Deg, Vector3.forward);
    }
}
