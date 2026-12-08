using FootballGame.Presentation.Players;
using FootballGame.Sim.Core;
using UnityEngine;

namespace FootballGame.Game
{
    /// <summary>
    /// Graybox pro stadium around the field: sideline apron, a padded wall, a two-deck seating bowl and
    /// four light towers. Blocks out the venue scale and camera sight lines until the modeled stadiums arrive.
    /// </summary>
    public static class StadiumBuilder
    {
        const float Y = PlayerView.YardsToMeters;

        public static void Build(Transform parent, Material stands, Material wall, Material light)
        {
            var root = new GameObject("Stadium").transform;
            root.SetParent(parent, false);
            float hw = (float)Field.HalfWidth;
            float wallX = hw + 12f, wallZ0 = -22f, wallZ1 = 122f; // yards
            // wall around the field
            Box(root, "WallL", new Vector3(-wallX, 0.7f, 50), new Vector3(0.5f, 1.4f, wallZ1 - wallZ0), wall);
            Box(root, "WallR", new Vector3(wallX, 0.7f, 50), new Vector3(0.5f, 1.4f, wallZ1 - wallZ0), wall);
            Box(root, "WallN", new Vector3(0, 0.7f, wallZ0), new Vector3(wallX * 2, 1.4f, 0.5f), wall);
            Box(root, "WallF", new Vector3(0, 0.7f, wallZ1), new Vector3(wallX * 2, 1.4f, 0.5f), wall);
            // two decks of stands, stepped back and up
            for (int deck = 0; deck < 2; deck++)
            {
                float rise = deck * 14f, back = deck * 16f;
                for (int row = 0; row < 4; row++)
                {
                    float h = 2.2f + rise + row * 2.4f, o = 2f + back + row * 3.2f;
                    Box(root, "StandL", new Vector3(-(wallX + o), h * 0.5f, 50), new Vector3(3.2f, h, wallZ1 - wallZ0 + o * 2), stands);
                    Box(root, "StandR", new Vector3(wallX + o, h * 0.5f, 50), new Vector3(3.2f, h, wallZ1 - wallZ0 + o * 2), stands);
                    Box(root, "StandN", new Vector3(0, h * 0.5f, wallZ0 - o), new Vector3((wallX + o) * 2, h, 3.2f), stands);
                    Box(root, "StandF", new Vector3(0, h * 0.5f, wallZ1 + o), new Vector3((wallX + o) * 2, h, 3.2f), stands);
                }
            }
            // light towers at the corners
            foreach (float sx in new[] { -1f, 1f })
                foreach (float z in new[] { -8f, 108f })
                {
                    Box(root, "LightPole", new Vector3(sx * (wallX + 40), 25f, z), new Vector3(1.2f, 50f, 1.2f), wall);
                    Box(root, "LightBank", new Vector3(sx * (wallX + 40), 50f, z), new Vector3(8f, 4f, 1f), light);
                }
        }

        static void Box(Transform parent, string name, Vector3 posYd, Vector3 sizeYd, Material m)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            c.name = name;
            Object.Destroy(c.GetComponent<Collider>());
            c.transform.SetParent(parent, false);
            c.transform.localPosition = posYd * Y;
            c.transform.localScale = sizeYd * Y;
            var r = c.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
