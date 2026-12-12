using System.Collections.Generic;
using Ashveil.Logic.Sim;
using UnityEngine;

namespace Ashveil.View.Combat.Procedural
{
    /// <summary>Squelette d'un modèle : les os que la View anime, et ses renderers.</summary>
    public sealed class Rig
    {
        public Transform Root, Body;
        public Transform LegL, LegR, ArmL, ArmR, Cape, Hair, SwordPivot, Sword, Edge;
        public Transform Shield, Scarf, Cap;
        public Transform[] Legs = new Transform[0];
        public Transform[] Arms = new Transform[0];
        public Renderer HairRenderer, EdgeRenderer, CapRenderer;
        public readonly List<Renderer> Renderers = new List<Renderer>();
        public Transform Shadow;
    }

    /// <summary>
    /// Modèles de la vertical slice, repris nombre pour nombre du prototype web (buildHero, buildWolf…).
    /// Placeholder assumé : en production, des prefabs Addressables (VAT pour les monstres de base,
    /// squelettes pour les élites et les boss) remplacent ces assemblages.
    /// </summary>
    public static class Models
    {
        const float Tau = Mathf.PI * 2f;

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        public static Rig Hero(ToonKit kit, Transform parent)
        {
            var mb = new ModelBuilder("Heros", kit.Toon(), parent);
            var r = new Rig { Root = mb.Root };
            const uint coat = 0x9a1630, dark = 0x1d1826, skin = 0xf3d5c2;
            var b = r.Body = mb.Bone("Body", null, Vector3.zero);

            var lg = MeshKit.Box(.22f, .8f, .26f, V(0, -.4f, 0));
            r.LegL = mb.Bone("LegL", b, V(.17f, .82f, 0)); mb.Part(r.LegL, lg, dark, Vector3.zero);
            r.LegR = mb.Bone("LegR", b, V(-.17f, .82f, 0)); mb.Part(r.LegR, lg, dark, Vector3.zero);

            mb.Part(b, MeshKit.Box(.66f, .72f, .4f), coat, V(0, 1.18f, 0));
            mb.Part(b, MeshKit.Box(.7f, .12f, .44f), 0x2a1d16, V(0, .86f, 0));
            mb.Part(b, MeshKit.Box(.44f, .3f, .06f), 0xe8e2d6, V(0, 1.36f, .2f));
            r.Cape = mb.Bone("Cape", b, V(0, 1.5f, -.23f));
            mb.Part(r.Cape, MeshKit.Box(.72f, 1.15f, .06f, V(0, -.57f, 0)), 0x5e0c1e, Vector3.zero);
            foreach (var s in new[] { -1f, 1f }) mb.Part(b, MeshKit.Sphere(.2f, 10, 8), dark, V(.42f * s, 1.48f, 0));

            var ag = MeshKit.Box(.17f, .6f, .17f, V(0, -.3f, 0));
            r.ArmL = mb.Bone("ArmL", b, V(.42f, 1.42f, 0)); mb.Part(r.ArmL, ag, coat, Vector3.zero);
            r.ArmR = mb.Bone("ArmR", b, V(-.42f, 1.42f, 0)); mb.Part(r.ArmR, ag, coat, Vector3.zero);
            mb.Part(b, MeshKit.Sphere(.28f, 16, 12), skin, V(0, 1.82f, 0));

            // Cheveux blancs (rouges sous Éveil) : os séparé, teinté par la View.
            r.Hair = mb.Bone("Hair", b, V(0, 1.9f, -.02f));
            mb.Part(r.Hair, MeshKit.Sphere(.3f, 14, 10), 0xffffff, Vector3.zero, Vector3.zero, V(1, .85f, 1.05f));
            float[][] spikes =
            {
                new[] { 0f, .24f, -.1f, -.9f, 0f, 0f, .6f }, new[] { .18f, .18f, -.12f, -.8f, 0f, -.6f, .52f },
                new[] { -.18f, .18f, -.12f, -.8f, 0f, .6f, .52f }, new[] { .25f, 0f, -.1f, -.4f, 0f, -1.3f, .48f },
                new[] { -.25f, 0f, -.1f, -.4f, 0f, 1.3f, .48f }, new[] { 0f, .04f, -.26f, -1.6f, 0f, 0f, .62f },
                new[] { .12f, .22f, .12f, .5f, 0f, -.3f, .36f }, new[] { -.1f, .24f, .14f, .7f, 0f, .4f, .34f },
            };
            foreach (var k in spikes)
                mb.Part(r.Hair, MeshKit.Cone(.1f, k[6], 5, V(0, k[6] / 2, 0)), 0xffffff, V(k[0], k[1], k[2]), V(k[3], k[4], k[5]));

            foreach (var s in new[] { -1f, 1f }) mb.Part(b, MeshKit.Box(.08f, .05f, .02f), 0xff2d55, V(.1f * s, 1.84f, .265f), unlit: true);

            // Épée : pivot (épaule) → lame. Le fil lumineux est un os à part, teinté par la View.
            r.SwordPivot = mb.Bone("SwordPivot", b, Vector3.zero);
            r.Sword = mb.Bone("Sword", r.SwordPivot, Vector3.zero);
            mb.Part(r.Sword, MeshKit.Box(.08f, .42f, .08f), 0x2a1d16, V(0, -.12f, 0));
            mb.Part(r.Sword, MeshKit.Box(.48f, .09f, .14f), 0xc9a23a, V(0, .14f, 0));
            mb.Part(r.Sword, MeshKit.Box(.22f, 2.3f, .05f, V(0, 1.33f, 0)), 0xd7dbe6, Vector3.zero);
            r.Edge = mb.Bone("Edge", r.Sword, V(.1f, 0, 0));
            mb.Part(r.Edge, MeshKit.Box(.06f, 2.2f, .07f, V(0, 1.3f, 0)), 0xffffff, Vector3.zero, unlit: true);

            mb.Finish();
            Collect(r, mb);
            r.HairRenderer = r.Hair.GetComponent<Renderer>();
            r.EdgeRenderer = r.Edge.GetComponent<Renderer>();
            AddShadow(kit, r, 1.3f);
            return r;
        }

        /// <summary>Monstre selon son cerveau ; un nouveau monstre réutilise le modèle de son archétype.</summary>
        public static Rig Enemy(ToonKit kit, EnemySpec spec, Transform parent)
        {
            Rig r;
            switch (spec.Brain)
            {
                case EnemyBrain.Champi: r = Shroom(kit, parent); break;
                case EnemyBrain.Gardien: r = Treant(kit, parent); break;
                case EnemyBrain.Chasseur: r = Hunter(kit, parent); break;
                case EnemyBrain.Reine:
                case EnemyBrain.Ombre: r = Queen(kit, parent); break;
                default: r = Wolf(kit, parent); break;
            }
            r.Root.name = spec.Key;
            AddShadow(kit, r, spec.Radius * 2.6f);
            return r;
        }

        static Rig Wolf(ToonKit kit, Transform parent)
        {
            var mb = new ModelBuilder("rodeur", kit.Toon(), parent);
            var r = new Rig { Root = mb.Root };
            var b = r.Body = mb.Bone("Body", null, Vector3.zero);
            const uint c = 0x6f84a8, mist = 0x9fb3d4;
            mb.Part(b, MeshKit.Box(.55f, .5f, 1.15f), c, V(0, .75f, 0));
            mb.Part(b, MeshKit.Box(.45f, .4f, .5f), c, V(0, .95f, .7f), V(.15f, 0, 0));
            mb.Part(b, MeshKit.Box(.25f, .2f, .36f), c, V(0, .86f, 1.05f));
            foreach (var s in new[] { -1f, 1f }) mb.Part(b, MeshKit.Cone(.09f, .3f, 4), c, V(.14f * s, 1.22f, .62f), V(-.2f, 0, .2f * s));
            var lg = MeshKit.Box(.14f, .55f, .14f, V(0, -.27f, 0));
            var legs = new List<Transform>();
            foreach (var (x, z) in new[] { (.18f, .5f), (-.18f, .5f), (.18f, -.42f), (-.18f, -.42f) })
            {
                var l = mb.Bone("Leg", b, V(x, .55f, z));
                mb.Part(l, lg, c, Vector3.zero);
                legs.Add(l);
            }
            r.Legs = legs.ToArray();
            mb.Part(b, MeshKit.Cone(.13f, .75f, 5, V(0, .37f, 0)), mist, V(0, .85f, -.55f), V(-2.1f, 0, 0));
            for (int i = 0; i < 4; i++) mb.Part(b, MeshKit.Cone(.08f, .32f, 4), mist, V(0, 1.02f, .35f - i * .25f), V(-.6f, 0, 0));
            foreach (var s in new[] { -1f, 1f }) mb.Part(b, MeshKit.Box(.09f, .05f, .03f), 0x6ff6ff, V(.12f * s, 1f, .96f), unlit: true);
            mb.Finish();
            Collect(r, mb);
            return r;
        }

        static Rig Shroom(ToonKit kit, Transform parent)
        {
            var mb = new ModelBuilder("champi", kit.Toon(), parent);
            var r = new Rig { Root = mb.Root };
            var b = r.Body = mb.Bone("Body", null, Vector3.zero);
            mb.Part(b, MeshKit.Cylinder(.2f, .28f, .6f, 10), 0xddd2e6, V(0, .3f, 0));
            r.Cap = mb.Bone("Cap", b, V(0, .55f, 0));
            mb.Part(r.Cap, MeshKit.Sphere(.58f, 16, 10, Mathf.PI / 2), 0xffffff, Vector3.zero, Vector3.zero, V(1, .8f, 1));
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Tau;
                mb.Part(r.Cap, MeshKit.Sphere(.08f, 6, 5), 0xf2e6ff, V(Mathf.Cos(a) * .38f, .27f, Mathf.Sin(a) * .38f), outline: false);
            }
            foreach (var s in new[] { -1f, 1f }) mb.Part(b, MeshKit.Sphere(.05f, 6, 5), 0x1a0f22, V(.09f * s, .42f, .22f), unlit: true);
            mb.Finish();
            Collect(r, mb);
            r.CapRenderer = r.Cap.GetComponent<Renderer>();
            return r;
        }

        static Rig Treant(ToonKit kit, Transform parent)
        {
            var mb = new ModelBuilder("gardien", kit.Toon(), parent);
            var r = new Rig { Root = mb.Root };
            var b = r.Body = mb.Bone("Body", null, Vector3.zero);
            const uint w = 0x4b3626;
            mb.Part(b, MeshKit.Cylinder(.55f, .75f, 2.1f, 8), w, V(0, 1.05f, 0));
            mb.Part(b, MeshKit.Sphere(.5f, 10, 8), 0x3e2c20, V(0, 2.25f, 0), Vector3.zero, V(1, .8f, 1));
            foreach (var s in new[] { -1f, 1f })
            {
                mb.Part(b, MeshKit.Cylinder(.15f, .22f, 1.4f, 6), w, V(.8f * s, 1.45f, .15f), V(.3f, 0, .45f * s));
                mb.Part(b, MeshKit.Cone(.12f, .9f, 5), 0x3a5a34, V(.3f * s, 2.75f, -.1f), V(0, 0, .5f * s));
            }
            r.Shield = mb.Bone("Shield", b, V(0, 1.25f, .85f));
            mb.Part(r.Shield, MeshKit.Box(1.55f, 1.75f, .3f), 0x5d4834, Vector3.zero);
            mb.Part(r.Shield, MeshKit.Box(1.6f, .3f, .34f), 0x3f6b3a, V(0, .85f, 0));
            mb.Part(r.Shield, MeshKit.Box(.25f, 1.2f, .36f), 0x6d563e, V(0, -.05f, .03f), V(0, 0, .25f));
            foreach (var s in new[] { -1f, 1f }) mb.Part(b, MeshKit.Box(.1f, .06f, .03f), 0x8dff6a, V(.17f * s, 2.3f, .42f), unlit: true);
            mb.Finish();
            Collect(r, mb);
            return r;
        }

        static Rig Hunter(ToonKit kit, Transform parent)
        {
            var mb = new ModelBuilder("chasseur", kit.Toon(), parent);
            var r = new Rig { Root = mb.Root };
            var b = r.Body = mb.Bone("Body", null, Vector3.zero);
            const uint dk = 0x17141f;
            mb.Part(b, MeshKit.Cone(.6f, 1.3f, 8), 0x221d2c, V(0, .68f, 0));
            mb.Part(b, MeshKit.Cylinder(.22f, .3f, 1f, 8), dk, V(0, 1.45f, 0));
            mb.Part(b, MeshKit.Sphere(.25f, 12, 10), 0x0e0c14, V(0, 2.1f, 0));
            mb.Part(b, MeshKit.Sphere(.21f, 12, 10), 0xefeae2, V(0, 2.1f, .12f), Vector3.zero, V(1, 1.2f, .5f));
            mb.Part(b, MeshKit.Box(.5f, .16f, .3f), 0xb5122e, V(0, 1.82f, 0));
            r.Scarf = mb.Bone("Scarf", b, V(.1f, 1.85f, -.18f), ToonKit.ThreeEuler(.5f, 0, 0));
            mb.Part(r.Scarf, MeshKit.Box(.14f, .9f, .04f, V(0, -.45f, 0)), 0xb5122e, Vector3.zero);
            var arms = new List<Transform>();
            foreach (var s in new[] { -1f, 1f })
            {
                var a = mb.Bone("Arm", b, V(.34f * s, 1.85f, 0), ToonKit.ThreeEuler(0, 0, .12f * s));
                mb.Part(a, MeshKit.Box(.12f, .7f, .12f, V(0, -.35f, 0)), dk, Vector3.zero);
                mb.Part(a, MeshKit.Box(.05f, .65f, .05f), 0x8ff7ff, V(0, -.85f, .2f), V(.9f, 0, 0), unlit: true);
                arms.Add(a);
            }
            r.Arms = arms.ToArray();
            mb.Finish();
            Collect(r, mb);
            return r;
        }

        static Rig Queen(ToonKit kit, Transform parent)
        {
            var mb = new ModelBuilder("reine", kit.Toon(), parent);
            var r = new Rig { Root = mb.Root };
            var b = r.Body = mb.Bone("Body", null, Vector3.zero);
            var rnd = new System.Random(7); // épines placées au hasard, mais toujours les mêmes
            float R(float lo, float hi) => lo + (float)rnd.NextDouble() * (hi - lo);

            mb.Part(b, MeshKit.Cone(1.7f, 2.9f, 12), 0x24331f, V(0, 1.45f, 0));
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Tau + R(-.1f, .1f), h = R(.4f, 2.3f), rr = 1.7f * (1 - h / 2.9f) + .05f;
                mb.Part(b, MeshKit.Cone(.1f, .6f, 4), 0x6b1a24, V(Mathf.Cos(a) * rr, h, Mathf.Sin(a) * rr), V(Mathf.Sin(a) * 1.3f, 0, -Mathf.Cos(a) * 1.3f));
            }
            mb.Part(b, MeshKit.Cylinder(.42f, .6f, 1.3f, 10), 0x2f4027, V(0, 3.35f, 0));
            mb.Part(b, MeshKit.Sphere(.3f, 10, 8), 0xc0172f, V(0, 3.45f, .42f), Vector3.zero, V(1, 1, .6f));
            mb.Part(b, MeshKit.Sphere(.46f, 14, 12), 0xcfd9c0, V(0, 4.3f, 0));
            for (int i = 0; i < 7; i++)
            {
                float a = (i / 6f - .5f) * 2.2f;
                mb.Part(b, MeshKit.Cone(.08f, .8f, 4), 0xb3122e, V(Mathf.Sin(a) * .35f, 4.75f, -.05f + Mathf.Cos(a) * .05f), V(0, 0, -a * .6f));
            }
            var vg = MeshKit.Box(.14f, 2.2f, .1f, V(0, -1.1f, 0));
            for (int i = 0; i < 5; i++) mb.Part(b, vg, 0x1d2a18, V((i - 2) * .18f, 4.4f, -.35f), V(.2f, 0, (i - 2) * .08f));
            var am = MeshKit.Box(.22f, 2.3f, .22f, V(0, -1.15f, 0));
            var arms = new List<Transform>();
            foreach (var s in new[] { -1f, 1f })
            {
                var a = mb.Bone("Arm", b, V(.62f * s, 3.9f, 0), ToonKit.ThreeEuler(0, 0, .5f * s));
                mb.Part(a, am, 0x2f4027, Vector3.zero);
                for (int k = 0; k < 3; k++) mb.Part(a, MeshKit.Cone(.07f, .45f, 4), 0x6b1a24, V(.15f * s, -.5f - k * .6f, 0), V(0, 0, -1.2f * s));
                mb.Part(a, MeshKit.Cone(.12f, .7f, 4), 0x6b1a24, V(0, -2.5f, 0), V(Mathf.PI, 0, 0));
                arms.Add(a);
            }
            r.Arms = arms.ToArray();
            foreach (var s in new[] { -1f, 1f }) mb.Part(b, MeshKit.Box(.12f, .05f, .03f), 0xff2040, V(.16f * s, 4.32f, .44f), V(0, 0, -.25f * s), unlit: true);
            mb.Finish();
            Collect(r, mb);
            return r;
        }

        static void Collect(Rig r, ModelBuilder mb) => r.Renderers.AddRange(mb.Renderers);

        static void AddShadow(ToonKit kit, Rig r, float size)
        {
            var sh = ModelBuilder.Simple("Shadow", MeshKit.Disc(24), kit.Fx(false, kit.BlobShadow, true, "shadow"), r.Root);
            sh.transform.localPosition = new Vector3(0, .03f, 0);
            sh.transform.localScale = new Vector3(size * .5f, 1, size * .5f);
            r.Shadow = sh.transform;
        }
    }
}
