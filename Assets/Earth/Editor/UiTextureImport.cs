using UnityEditor;

namespace Earth.EditorTools
{
    /// <summary>Import settings for the UI pictures in Resources/UI: no mipmaps, clamped, bilinear, transparent, not rescaled to a power of two.</summary>
    public sealed class UiTextureImport : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Earth/Resources/UI/") || !assetPath.EndsWith(".png"))
                return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.mipmapEnabled = false;
            importer.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            importer.filterMode = UnityEngine.FilterMode.Bilinear;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
        }
    }
}
