using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ashveil.View.Combat.Procedural
{
    /// <summary>
    /// Maillages procéduraux de la vertical slice, mêmes conventions que les géométries du prototype web :
    /// cônes et cylindres le long de +Y, centrés, boîtes centrées. Chaque maillage est construit une fois
    /// et mis en cache par ses paramètres.
    ///
    /// L'ordre des sommets est corrigé automatiquement : pour une forme convexe, la face avant d'un
    /// triangle regarde à l'opposé du centre de la forme ; pour une forme plate, vers le haut.
    /// </summary>
    public static class MeshKit
    {
        static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

        // Clés exactes et indépendantes de la langue du système (pas d'arrondi à 2 décimales).
        static string K(float f) => f.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
        static string K(Vector3 v) => K(v.x) + "," + K(v.y) + "," + K(v.z);

        static Mesh Cached(string key, Func<Mesh> build)
        {
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            m = build();
            m.name = key;
            Cache[key] = m;
            return m;
        }

        /// <summary>Boîte centrée, décalée de <paramref name="offset"/> (pour placer le pivot au bout d'un membre).</summary>
        public static Mesh Box(float w, float h, float d, Vector3 offset = default) =>
            Cached($"box{K(w)}:{K(h)}:{K(d)}:{K(offset)}", () =>
            {
                var b = new Builder();
                Vector3 e = new Vector3(w, h, d) * 0.5f;
                // Six faces à sommets séparés : arêtes franches pour l'ombrage toon.
                for (int axis = 0; axis < 3; axis++)
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        Vector3 n = Vector3.zero; n[axis] = sign;
                        Vector3 u = Vector3.zero; u[(axis + 1) % 3] = 1;
                        Vector3 v = Vector3.zero; v[(axis + 2) % 3] = 1;
                        Vector3 c = Vector3.Scale(n, e);
                        Vector3 du = Vector3.Scale(u, e), dv = Vector3.Scale(v, e);
                        int i0 = b.V(c - du - dv), i1 = b.V(c + du - dv), i2 = b.V(c + du + dv), i3 = b.V(c - du + dv);
                        b.Quad(i0, i1, i2, i3);
                    }
                return b.Build(Builder.Convex(Vector3.zero), offset);
            });

        /// <summary>Cône (pointe en +Y), comme ConeGeometry(radius, height, segments).</summary>
        public static Mesh Cone(float r, float h, int seg, Vector3 offset = default) =>
            Cylinder(0f, r, h, seg, offset);

        /// <summary>Cylindre effilé, comme CylinderGeometry(rTop, rBottom, height, segments).</summary>
        public static Mesh Cylinder(float rTop, float rBottom, float h, int seg, Vector3 offset = default) =>
            Cached($"cyl{K(rTop)}:{K(rBottom)}:{K(h)}:{seg}:{K(offset)}", () =>
            {
                var b = new Builder();
                float y0 = -h / 2, y1 = h / 2;
                var bottom = new int[seg + 1];
                var top = new int[seg + 1];
                for (int i = 0; i <= seg; i++)
                {
                    float a = i / (float)seg * Mathf.PI * 2f;
                    float s = Mathf.Sin(a), c = Mathf.Cos(a);
                    bottom[i] = b.V(new Vector3(s * rBottom, y0, c * rBottom));
                    top[i] = b.V(new Vector3(s * rTop, y1, c * rTop));
                }
                for (int i = 0; i < seg; i++)
                {
                    if (rTop > 0) b.Quad(bottom[i], bottom[i + 1], top[i + 1], top[i]);
                    else b.Tri(bottom[i], bottom[i + 1], top[i]);
                }
                // Bouchons à sommets séparés.
                int cb = b.V(new Vector3(0, y0, 0));
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i / (float)seg * Mathf.PI * 2f, a1 = (i + 1) / (float)seg * Mathf.PI * 2f;
                    b.Tri(cb, b.V(new Vector3(Mathf.Sin(a0) * rBottom, y0, Mathf.Cos(a0) * rBottom)), b.V(new Vector3(Mathf.Sin(a1) * rBottom, y0, Mathf.Cos(a1) * rBottom)));
                }
                if (rTop > 0)
                {
                    int ct = b.V(new Vector3(0, y1, 0));
                    for (int i = 0; i < seg; i++)
                    {
                        float a0 = i / (float)seg * Mathf.PI * 2f, a1 = (i + 1) / (float)seg * Mathf.PI * 2f;
                        b.Tri(ct, b.V(new Vector3(Mathf.Sin(a0) * rTop, y1, Mathf.Cos(a0) * rTop)), b.V(new Vector3(Mathf.Sin(a1) * rTop, y1, Mathf.Cos(a1) * rTop)));
                    }
                }
                return b.Build(Builder.Convex(Vector3.zero), offset);
            });

        /// <summary>Sphère ; <paramref name="thetaLength"/> = π/2 donne la demi-sphère haute (chapeau du champispore).</summary>
        public static Mesh Sphere(float r, int wSeg = 14, int hSeg = 10, float thetaLength = Mathf.PI) =>
            Cached($"sph{K(r)}:{wSeg}:{hSeg}:{K(thetaLength)}", () =>
            {
                var b = new Builder();
                var idx = new int[hSeg + 1, wSeg + 1];
                for (int y = 0; y <= hSeg; y++)
                {
                    float th = y / (float)hSeg * thetaLength;
                    for (int x = 0; x <= wSeg; x++)
                    {
                        float ph = x / (float)wSeg * Mathf.PI * 2f;
                        idx[y, x] = b.V(new Vector3(Mathf.Sin(th) * Mathf.Sin(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Cos(ph)) * r);
                    }
                }
                for (int y = 0; y < hSeg; y++)
                    for (int x = 0; x < wSeg; x++)
                    {
                        if (y > 0) b.Tri(idx[y, x], idx[y, x + 1], idx[y + 1, x]);
                        if (y < hSeg - 1 || thetaLength < Mathf.PI - 1e-3f) b.Tri(idx[y, x + 1], idx[y + 1, x + 1], idx[y + 1, x]);
                    }
                // Le centre de référence est sous le chapeau pour une demi-sphère : l'extérieur reste l'extérieur.
                return b.Build(Builder.Convex(thetaLength < Mathf.PI - 1e-3f ? new Vector3(0, -r, 0) : Vector3.zero), Vector3.zero);
            });

        /// <summary>Disque plat de rayon 1, face vers le haut.</summary>
        public static Mesh Disc(int seg = 48) => Sector(Mathf.PI, seg);

        /// <summary>Secteur plat de rayon 1, ouvert de ±<paramref name="halfAngle"/> autour de +Z.</summary>
        public static Mesh Sector(float halfAngle, int seg = 32) =>
            Cached($"sector{K(halfAngle)}:{seg}", () =>
            {
                var b = new Builder();
                int c = b.V(Vector3.zero);
                int prev = -1;
                for (int i = 0; i <= seg; i++)
                {
                    float a = -halfAngle + 2 * halfAngle * i / seg;
                    int v = b.V(new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)));
                    if (prev >= 0) b.Tri(c, prev, v);
                    prev = v;
                }
                return b.Build(Builder.Up, Vector3.zero);
            });

        /// <summary>Anneau plat, rayon extérieur 1.</summary>
        public static Mesh Ring(float inner, int seg = 64) =>
            Cached($"ring{K(inner)}:{seg}", () =>
            {
                var b = new Builder();
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i / (float)seg * Mathf.PI * 2f, a1 = (i + 1) / (float)seg * Mathf.PI * 2f;
                    Vector3 d0 = new Vector3(Mathf.Sin(a0), 0, Mathf.Cos(a0)), d1 = new Vector3(Mathf.Sin(a1), 0, Mathf.Cos(a1));
                    b.Quad(b.V(d0 * inner), b.V(d0), b.V(d1), b.V(d1 * inner));
                }
                return b.Build(Builder.Up, Vector3.zero);
            });

        /// <summary>Rectangle plat, largeur 1 centrée sur X, longueur 1 de Z = 0 à Z = 1.</summary>
        public static Mesh Strip() =>
            Cached("strip", () =>
            {
                var b = new Builder();
                b.Quad(b.V(new Vector3(-.5f, 0, 0)), b.V(new Vector3(.5f, 0, 0)), b.V(new Vector3(.5f, 0, 1)), b.V(new Vector3(-.5f, 0, 1)));
                return b.Build(Builder.Up, Vector3.zero);
            });

        /// <summary>Carré vertical 1 × 1 centré, face vers -Z (panneau face caméra).</summary>
        public static Mesh Quad() =>
            Cached("quad", () =>
            {
                var b = new Builder();
                b.Quad(b.V(new Vector3(-.5f, -.5f, 0)), b.V(new Vector3(.5f, -.5f, 0)), b.V(new Vector3(.5f, .5f, 0)), b.V(new Vector3(-.5f, .5f, 0)));
                var m = b.Build(_ => Vector3.back, Vector3.zero);
                m.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
                return m;
            });

        /// <summary>Assemble sommets et triangles, corrige l'ordre, calcule les normales.</summary>
        sealed class Builder
        {
            readonly List<Vector3> _v = new List<Vector3>();
            readonly List<int> _t = new List<int>();

            public int V(Vector3 p) { _v.Add(p); return _v.Count - 1; }
            public void Tri(int a, int b, int c) { _t.Add(a); _t.Add(b); _t.Add(c); }
            public void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }

            /// <summary>Direction extérieure d'un triangle dont on donne le centre.</summary>
            public static Func<Vector3, Vector3> Convex(Vector3 center) => centroid => centroid - center;
            public static readonly Func<Vector3, Vector3> Up = _ => Vector3.up;

            public Mesh Build(Func<Vector3, Vector3> outward, Vector3 offset)
            {
                for (int i = 0; i < _t.Count; i += 3)
                {
                    Vector3 a = _v[_t[i]], b = _v[_t[i + 1]], c = _v[_t[i + 2]];
                    // Unity : la face avant est du côté de cross(b - a, c - a).
                    if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward((a + b + c) / 3f)) < 0)
                    {
                        _t[i + 1] = _t[i + 1] ^ _t[i + 2];
                        _t[i + 2] = _t[i + 1] ^ _t[i + 2];
                        _t[i + 1] = _t[i + 1] ^ _t[i + 2];
                    }
                }
                if (offset != Vector3.zero)
                    for (int i = 0; i < _v.Count; i++) _v[i] += offset;
                var m = new Mesh();
                m.SetVertices(_v);
                // Blanc et UV planes : le shader d'effets multiplie par la couleur du sommet et lit une texture.
                var colors = new List<Color>(_v.Count);
                var uvs = new List<Vector2>(_v.Count);
                foreach (var p in _v) { colors.Add(Color.white); uvs.Add(new Vector2(p.x * 0.5f + 0.5f, p.z * 0.5f + 0.5f)); }
                m.SetColors(colors);
                m.SetUVs(0, uvs);
                m.SetTriangles(_t, 0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                // Reste lisible : ModelBuilder fusionne les pièces d'un même os.
                return m;
            }
        }
    }
}
