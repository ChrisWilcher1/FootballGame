using UnityEditor;
using UnityEngine;

namespace FootballGame.EditorTools
{
    /// <summary>
    /// Dec 21 graphics pass: the rigged player's body material reads smoothness from the base map's alpha (glossy
    /// helmet shell and face mask, matte jersey, satin pants), which in URP/Lit is the shader_feature
    /// _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A. A runtime-only keyword gets stripped from the phone build, so this keeps a
    /// saved Resources/PlayerBody.mat with it on (made when missing, on editor load and before every iOS build);
    /// Uniform.BodyMaterial copies it.
    /// </summary>
    public static class PlayerMaterial
    {
        public const string Path = "Assets/_Project/Resources/PlayerBody.mat";

        public const string NumberPath = "Assets/_Project/Resources/JerseyNumber.mat";

        [InitializeOnLoadMethod]
        static void OnLoad() => EditorApplication.delayCall += () => { Ensure(); EnsureNumber(); };

        /// <summary>
        /// Jersey numbers as alpha-clipped digits (only the digits draw, no colored patch around them). _ALPHATEST_ON is
        /// a shader_feature too, so it needs this saved material to survive the phone build.
        /// </summary>
        public static Material EnsureNumber()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(NumberPath);
            if (m != null) return m;
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) return null;
            System.IO.Directory.CreateDirectory("Assets/_Project/Resources");
            m = new Material(sh) { name = "JerseyNumber" };
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.45f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.SetFloat("_Smoothness", 0.08f);
            m.SetFloat("_Metallic", 0f);
            m.SetColor("_BaseColor", Color.white);
            AssetDatabase.CreateAsset(m, NumberPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[FootballGame] made " + NumberPath);
            return m;
        }

        public static Material Ensure()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(Path);
            if (m != null) return m;
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) { Debug.LogWarning("[FootballGame] URP/Lit not found; players keep one smoothness"); return null; }
            System.IO.Directory.CreateDirectory("Assets/_Project/Resources");
            m = new Material(sh) { name = "PlayerBody" };
            m.SetFloat("_SmoothnessTextureChannel", 1f);
            m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            m.SetFloat("_Smoothness", 1f);
            m.SetFloat("_Metallic", 0f);
            m.SetColor("_BaseColor", Color.white);
            AssetDatabase.CreateAsset(m, Path);
            AssetDatabase.SaveAssets();
            Debug.Log("[FootballGame] made " + Path);
            return m;
        }
    }
}
