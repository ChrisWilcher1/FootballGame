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

        [InitializeOnLoadMethod]
        static void OnLoad() => EditorApplication.delayCall += () => Ensure();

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
