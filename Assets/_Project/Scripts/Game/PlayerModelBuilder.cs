using System.Collections.Generic;
using FootballGame.Game.Art;
using FootballGame.Presentation.Players;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>Uniform colors for one team.</summary>
    public sealed class Uniform
    {
        public Material Jersey, Pants, Helmet, Mask, Skin, Socks, Shoes;
        public Color NumberColor, JerseyColor;
        public Material Template;
        readonly Dictionary<int, Material> _numbers = new Dictionary<int, Material>();

        /// <summary>Jersey material with the number printed on it (cached per number).</summary>
        public Material NumberMaterial(int n)
        {
            if (_numbers.TryGetValue(n, out var m)) return m;
            m = new Material(Template);
            var tex = BlockDigits.NumberTexture(n.ToString(), NumberColor, JerseyColor);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.25f);
            _numbers[n] = m;
            return m;
        }

        /// <summary>Builds a uniform's materials by copying a URP Lit template (keeps the shader in builds).</summary>
        public static Uniform Make(Material template, Color jersey, Color pants, Color helmet, Color mask, Color number, Color skin)
        {
            Material M(Color c, float smooth)
            {
                var m = new Material(template);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
                if (m.HasProperty("_Color")) m.SetColor("_Color", c);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
                return m;
            }
            return new Uniform
            {
                Jersey = M(jersey, 0.25f), Pants = M(pants, 0.3f), Helmet = M(helmet, 0.85f), Mask = M(mask, 0.6f),
                Skin = M(skin, 0.35f), Socks = M(jersey * 0.85f, 0.2f), Shoes = M(new Color(0.06f, 0.06f, 0.07f), 0.5f),
                NumberColor = number, JerseyColor = jersey, Template = template
            };
        }
    }

    /// <summary>
    /// Procedural football player: helmet with face mask, shoulder pads, numbered jersey, pants, socks and
    /// cleats on a jointed body that <see cref="PlayerAnimator"/> poses. Stand-in for the rigged model.
    /// About 1.88 m tall with real football proportions (wide pads, narrow hips).
    /// </summary>
    public static class PlayerModelBuilder
    {
        public static GameObject Create(string name, Uniform u, int number, float bulk = 1f)
        {
            var go = new GameObject(name);
            var rig = go.AddComponent<PlayerRig>();
            rig.Root = Pivot("Root", go.transform, Vector3.zero);
            rig.Pelvis = Pivot("Pelvis", rig.Root, new Vector3(0, rig.HipHeight, 0));
            float w = bulk;

            Part(PrimitiveType.Cube, "Hips", rig.Pelvis, new Vector3(0, 0, 0), new Vector3(0.36f * w, 0.22f, 0.25f * w), u.Pants);
            // legs
            foreach (int sgn in new[] { -1, 1 })
            {
                var thigh = Pivot(sgn < 0 ? "ThighL" : "ThighR", rig.Pelvis, new Vector3(0.1f * sgn * w, -0.05f, 0));
                Part(PrimitiveType.Capsule, "Thigh", thigh, new Vector3(0, -0.22f, 0), new Vector3(0.18f * w, 0.25f, 0.19f * w), u.Pants);
                var shin = Pivot("Shin", thigh, new Vector3(0, -0.45f, 0));
                Part(PrimitiveType.Capsule, "Calf", shin, new Vector3(0, -0.2f, 0), new Vector3(0.12f, 0.23f, 0.13f), u.Socks);
                Part(PrimitiveType.Cube, "Cleat", shin, new Vector3(0, -0.45f, 0.05f), new Vector3(0.11f, 0.08f, 0.27f), u.Shoes);
                if (sgn < 0) { rig.ThighL = thigh; rig.ShinL = shin; } else { rig.ThighR = thigh; rig.ShinR = shin; }
            }
            // torso, pads, numbers
            rig.Torso = Pivot("Torso", rig.Pelvis, new Vector3(0, 0.08f, 0));
            Part(PrimitiveType.Capsule, "Chest", rig.Torso, new Vector3(0, 0.24f, 0), new Vector3(0.42f * w, 0.28f, 0.3f * w), u.Jersey);
            Part(PrimitiveType.Cube, "Pads", rig.Torso, new Vector3(0, 0.46f, 0), new Vector3(0.64f * w, 0.17f, 0.38f * w), u.Jersey);
            Part(PrimitiveType.Sphere, "PadL", rig.Torso, new Vector3(-0.28f * w, 0.46f, 0), new Vector3(0.2f, 0.2f, 0.36f * w), u.Jersey);
            Part(PrimitiveType.Sphere, "PadR", rig.Torso, new Vector3(0.28f * w, 0.46f, 0), new Vector3(0.2f, 0.2f, 0.36f * w), u.Jersey);
            Number(rig.Torso, u.NumberMaterial(number), new Vector3(0, 0.27f, -0.158f * w), 0f, 0.27f * w);
            Number(rig.Torso, u.NumberMaterial(number), new Vector3(0, 0.27f, 0.158f * w), 180f, 0.24f * w);
            Number(rig.Torso, u.NumberMaterial(number), new Vector3(-0.39f * w, 0.47f, 0), 90f, 0.12f);
            Number(rig.Torso, u.NumberMaterial(number), new Vector3(0.39f * w, 0.47f, 0), -90f, 0.12f);
            // head and helmet
            rig.Head = Pivot("Head", rig.Torso, new Vector3(0, 0.56f, 0));
            Part(PrimitiveType.Cylinder, "Neck", rig.Head, new Vector3(0, 0.02f, 0), new Vector3(0.12f, 0.05f, 0.12f), u.Skin);
            Part(PrimitiveType.Sphere, "Helmet", rig.Head, new Vector3(0, 0.17f, -0.01f), new Vector3(0.29f, 0.29f, 0.33f), u.Helmet);
            Part(PrimitiveType.Cube, "Stripe", rig.Head, new Vector3(0, 0.3f, -0.01f), new Vector3(0.05f, 0.04f, 0.3f), u.Mask);
            for (int i = 0; i < 3; i++)
                Part(PrimitiveType.Cube, "MaskBar", rig.Head, new Vector3(0, 0.09f + i * 0.045f, 0.16f), new Vector3(0.2f, 0.016f, 0.016f), u.Mask);
            Part(PrimitiveType.Cube, "MaskPost", rig.Head, new Vector3(0, 0.12f, 0.165f), new Vector3(0.016f, 0.1f, 0.016f), u.Mask);
            // arms
            foreach (int sgn in new[] { -1, 1 })
            {
                var arm = Pivot(sgn < 0 ? "ArmL" : "ArmR", rig.Torso, new Vector3(0.31f * sgn * w, 0.42f, 0));
                Part(PrimitiveType.Capsule, "UpperArm", arm, new Vector3(0, -0.15f, 0), new Vector3(0.12f * w, 0.16f, 0.12f * w), u.Jersey);
                var fore = Pivot("Forearm", arm, new Vector3(0, -0.29f, 0));
                Part(PrimitiveType.Capsule, "Forearm", fore, new Vector3(0, -0.13f, 0), new Vector3(0.1f, 0.15f, 0.1f), u.Skin);
                Part(PrimitiveType.Sphere, "Glove", fore, new Vector3(0, -0.29f, 0.01f), new Vector3(0.09f, 0.1f, 0.06f), u.Shoes);
                if (sgn < 0) { rig.ArmL = arm; rig.ForearmL = fore; } else { rig.ArmR = arm; rig.ForearmR = fore; }
            }
            return go;
        }

        static Transform Pivot(string name, Transform parent, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        static void Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material m)
        {
            var g = GameObject.CreatePrimitive(type);
            g.name = name;
            Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = name == "Thigh" || name == "Chest" || name == "Helmet" || name == "Pads" ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static void Number(Transform parent, Material m, Vector3 pos, float yaw, float size)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Quad);
            g.name = "Number";
            Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            g.transform.localScale = new Vector3(size, size, 1);
            var r = g.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }
}
