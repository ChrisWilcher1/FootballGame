using UnityEditor;
using UnityEngine;
using FootballGame.Game;

namespace FootballGame.EditorTools
{
    /// <summary>
    /// Dec 18: the coach cam's see-through zone areas need a transparent URP/Unlit material saved as an asset. Turning
    /// transparency on at runtime isn't enough on the phone: _SURFACE_TYPE_TRANSPARENT is a shader_feature, and the build
    /// strips variants no saved material uses. This keeps Resources/CoverageZone.mat in the project (made when missing,
    /// on editor load and before every iOS build); CoverageView loads it.
    /// </summary>
    public static class CoverageMaterial
    {
        public const string Path = "Assets/_Project/Resources/CoverageZone.mat";

        [InitializeOnLoadMethod]
        static void OnLoad() => EditorApplication.delayCall += () => Ensure();

        public static Material Ensure()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(Path);
            if (m != null) return m;
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) { Debug.LogWarning("[FootballGame] URP/Unlit not found; coach cam zones stay opaque"); return null; }
            System.IO.Directory.CreateDirectory("Assets/_Project/Resources");
            m = new Material(sh) { name = "CoverageZone" };
            CoverageView.MakeTransparent(m);
            m.color = new Color(0.25f, 0.6f, 1f, 0.28f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", m.color);
            AssetDatabase.CreateAsset(m, Path);
            AssetDatabase.SaveAssets();
            Debug.Log("[FootballGame] made " + Path);
            return m;
        }
    }
}
