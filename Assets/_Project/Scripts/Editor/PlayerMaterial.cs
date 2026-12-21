using UnityEditor;
using UnityEngine;
using FootballGame.Game;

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

        public const string NumberPath = "Assets/_Project/Resources/JerseyDigits.mat";

        [InitializeOnLoadMethod]
        static void OnLoad() => EditorApplication.delayCall += () => { Ensure(); EnsureNumber(); };

        /// <summary>
        /// Jersey numbers drawn as alpha-blended digits: only the digits show (no colored patch around them), and unlike
        /// a cut-out they stay whole when they shrink in the broadcast view (Dec 21: an alpha clip at 0.45 broke 60 into
        /// "5C" at phone resolution). _SURFACE_TYPE_TRANSPARENT is a shader_feature, so it needs this saved material.
        /// </summary>
        static void NoPreserveSpecular(Material m)
        {
            if (m.HasProperty("_BlendModePreserveSpecular")) m.SetFloat("_BlendModePreserveSpecular", 0f);
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        }

        public static Material EnsureNumber()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(NumberPath);
            if (m != null)
            {
                // round 5: "preserve specular" made it premultiplied, so the empty square still added shine (a faint box)
                if (m.HasProperty("_BlendModePreserveSpecular") && m.GetFloat("_BlendModePreserveSpecular") != 0f || m.IsKeywordEnabled("_ALPHAPREMULTIPLY_ON"))
                {
                    NoPreserveSpecular(m);
                    EditorUtility.SetDirty(m);
                    AssetDatabase.SaveAssets();
                    Debug.Log("[FootballGame] fixed " + NumberPath + " (plain alpha blend)");
                }
                return m;
            }
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) return null;
            System.IO.Directory.CreateDirectory("Assets/_Project/Resources");
            m = new Material(sh) { name = "JerseyDigits" };
            CoverageView.MakeTransparent(m);
            NoPreserveSpecular(m);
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
