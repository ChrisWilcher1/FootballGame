using FootballGame.Presentation.Players;
using FootballGame.Sim.Core;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// Graybox football field for the labs: turf, end zones, sidelines, yard lines every 5 yards, hash marks
    /// and goal posts, all to regulation size. The real stadium replaces this in Phase 3.
    /// </summary>
    public static class FieldBuilder
    {
        private const float Y = PlayerView.YardsToMeters;

        public static void Build(Transform parent, Material turf, Material line, Material endZone)
        {
            var root = new GameObject("Field").transform;
            root.SetParent(parent, false);
            float halfW = (float)Field.HalfWidth;

            Quad(root, "Turf", 0, 50, halfW * 2 + 12, 140, turf, 0f);
            Quad(root, "EndZoneNear", 0, -5, halfW * 2, 10, endZone, 0.002f);
            Quad(root, "EndZoneFar", 0, 105, halfW * 2, 10, endZone, 0.002f);

            // sidelines and end lines
            Quad(root, "SidelineL", -halfW - 0.1f, 50, 0.2f, 120, line, 0.004f);
            Quad(root, "SidelineR", halfW + 0.1f, 50, 0.2f, 120, line, 0.004f);
            Quad(root, "EndLineNear", 0, -10, halfW * 2, 0.2f, line, 0.004f);
            Quad(root, "EndLineFar", 0, 110, halfW * 2, 0.2f, line, 0.004f);

            for (int z = 0; z <= 100; z += 5)
                Quad(root, "Yard" + z, 0, z, halfW * 2, z % 10 == 0 ? 0.16f : 0.11f, line, 0.004f);

            // hash marks every yard
            for (int z = 1; z < 100; z++)
            {
                if (z % 5 == 0) continue;
                foreach (float x in new[] { -(float)Field.HashHalf, (float)Field.HashHalf, -halfW + 0.33f, halfW - 0.33f })
                    Quad(root, "Hash", x, z, 0.1f, 0.66f, line, 0.004f);
            }

            GoalPost(root, -10, line);
            GoalPost(root, 110, line);
        }

        private static void Quad(Transform parent, string name, float x, float z, float w, float l, Material m, float lift)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Object.Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false);
            q.transform.localPosition = new Vector3(x * Y, lift, z * Y);
            q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            q.transform.localScale = new Vector3(w * Y, l * Y, 1f);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static void GoalPost(Transform parent, float z, Material m)
        {
            float half = (float)Field.GoalPostHalf, bar = (float)Field.CrossbarHeight;
            Bar(parent, new Vector3(0, bar / 2, z), new Vector3(0.15f, bar, 0.15f), m);
            Bar(parent, new Vector3(0, bar, z), new Vector3(half * 2, 0.12f, 0.12f), m);
            Bar(parent, new Vector3(-half, bar + 3.3f, z), new Vector3(0.1f, 6.6f, 0.1f), m);
            Bar(parent, new Vector3(half, bar + 3.3f, z), new Vector3(0.1f, 6.6f, 0.1f), m);
        }

        private static void Bar(Transform parent, Vector3 posYd, Vector3 sizeYd, Material m)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(c.GetComponent<Collider>());
            c.transform.SetParent(parent, false);
            c.transform.localPosition = posYd * Y;
            c.transform.localScale = sizeYd * Y;
            c.GetComponent<MeshRenderer>().sharedMaterial = m;
        }
    }

    /// <summary>Capsule stand-in for a player until the Meshy models arrive: 1.88 m tall, a facing marker, a team color.</summary>
    public static class PlayerPlaceholder
    {
        public static GameObject Create(string name, Material teamMaterial)
        {
            var root = new GameObject(name);
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.Destroy(body.GetComponent<Collider>());
            body.name = "Body";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0, 0.94f, 0);
            body.transform.localScale = new Vector3(0.62f, 0.94f, 0.45f);
            body.GetComponent<MeshRenderer>().sharedMaterial = teamMaterial;
            var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(nose.GetComponent<Collider>());
            nose.name = "Facing";
            nose.transform.SetParent(root.transform, false);
            nose.transform.localPosition = new Vector3(0, 1.55f, 0.28f);
            nose.transform.localScale = new Vector3(0.22f, 0.14f, 0.22f);
            nose.GetComponent<MeshRenderer>().sharedMaterial = teamMaterial;
            return root;
        }
    }
}
