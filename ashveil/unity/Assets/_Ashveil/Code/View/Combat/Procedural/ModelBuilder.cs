using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ashveil.View.Combat.Procedural
{
    /// <summary>
    /// Assemble un modèle à partir de pièces simples, à la manière du prototype (part(parent, géométrie,
    /// couleur, position, rotation, échelle)). Les pièces d'un même os sont fusionnées en un seul maillage
    /// à couleurs de sommet : un renderer par os, un matériau partagé, deux passes (toon + contour).
    /// </summary>
    public sealed class ModelBuilder
    {
        sealed class BoneParts
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Color> C = new List<Color>();
            public readonly List<Vector2> O = new List<Vector2>();
            public readonly List<int> T = new List<int>();
        }

        readonly Dictionary<Transform, BoneParts> _bones = new Dictionary<Transform, BoneParts>();
        readonly List<Transform> _order = new List<Transform>();
        readonly Material _material;

        public readonly Transform Root;
        public readonly List<Renderer> Renderers = new List<Renderer>();

        public ModelBuilder(string name, Material material, Transform parent = null)
        {
            _material = material;
            Root = new GameObject(name).transform;
            if (parent != null) Root.SetParent(parent, false);
        }

        /// <summary>Crée un os (point d'articulation animé par la View).</summary>
        public Transform Bone(string name, Transform parent, Vector3 pos, Quaternion rot = default)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent != null ? parent : Root, false);
            t.localPosition = pos;
            t.localRotation = rot == default ? Quaternion.identity : rot;
            return t;
        }

        /// <summary>
        /// Ajoute une pièce à un os. <paramref name="rot"/> en radians, ordre XYZ de three.js.
        /// <paramref name="unlit"/> : pièce lumineuse non éclairée (yeux, fil de la lame).
        /// </summary>
        public void Part(Transform bone, Mesh mesh, uint color, Vector3 pos, Vector3 rot = default, Vector3? scale = null,
            bool unlit = false, bool outline = true) =>
            Part(bone, mesh, color, pos, ToonKit.ThreeEuler(rot.x, rot.y, rot.z), scale ?? Vector3.one, unlit, outline);

        /// <summary>Même chose avec une rotation quelconque (décor).</summary>
        public void Part(Transform bone, Mesh mesh, uint color, Vector3 pos, Quaternion rot, Vector3 scale,
            bool unlit = false, bool outline = true)
        {
            var m = Matrix4x4.TRS(pos, rot, scale);
            if (!_bones.TryGetValue(bone, out var b)) { b = new BoneParts(); _bones[bone] = b; _order.Add(bone); }
            var verts = mesh.vertices;
            var norms = mesh.normals;
            var tris = mesh.triangles;
            int baseIndex = b.V.Count;
            var c = ToonKit.Hex(color, unlit ? 0f : 1f);
            var o = new Vector2(outline && !unlit ? 1f : 0f, 0f);
            for (int i = 0; i < verts.Length; i++)
            {
                b.V.Add(m.MultiplyPoint3x4(verts[i]));
                b.N.Add(m.MultiplyVector(norms[i]).normalized);
                b.C.Add(c);
                b.O.Add(o);
            }
            // Une échelle négative retourne les faces : on remet l'ordre à l'endroit.
            bool flip = m.determinant < 0;
            for (int i = 0; i < tris.Length; i += 3)
            {
                b.T.Add(baseIndex + tris[i]);
                b.T.Add(baseIndex + (flip ? tris[i + 2] : tris[i + 1]));
                b.T.Add(baseIndex + (flip ? tris[i + 1] : tris[i + 2]));
            }
        }

        /// <summary>Fusionne les pièces de chaque os et pose les renderers.</summary>
        public Transform Finish()
        {
            foreach (var bone in _order)
            {
                var b = _bones[bone];
                var mesh = new Mesh { name = Root.name + "." + bone.name };
                if (b.V.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(b.V);
                mesh.SetNormals(b.N);
                mesh.SetColors(b.C);
                mesh.SetUVs(1, b.O);
                mesh.SetTriangles(b.T, 0);
                mesh.RecalculateBounds();
                bone.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = bone.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterial = _material;
                Configure(r);
                Renderers.Add(r);
            }
            _bones.Clear();
            return Root;
        }

        /// <summary>Réglages communs : ni ombres portées ni sondes (ombres en pastille, éclairage global par shader).</summary>
        public static void Configure(Renderer r)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>Objet simple à un maillage et un matériau (zones, ondes, sol…).</summary>
        public static MeshRenderer Simple(string name, Mesh mesh, Material material, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            Configure(r);
            return r;
        }
    }
}
