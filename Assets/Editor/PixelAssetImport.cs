using UnityEditor;
using UnityEngine;

// Imported pixel-art assets (Assets/Resources/ThirdParty/...): keep textures crisp (no smoothing, no mipmaps,
// no compression), and don't create the models' own materials (the game puts its echo shader on them).
public class PixelAssetImport : AssetPostprocessor
{
    const string Root = "Assets/Resources/ThirdParty/";

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Root)) return;
        var ti = (TextureImporter)assetImporter;
        ti.filterMode = FilterMode.Point;
        ti.mipmapEnabled = false;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.alphaIsTransparency = true;
        ti.wrapMode = TextureWrapMode.Repeat;
    }

    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(Root)) return;
        var mi = (ModelImporter)assetImporter;
        mi.materialImportMode = ModelImporterMaterialImportMode.None;
        mi.importCameras = false;
        mi.importLights = false;
        mi.importAnimation = false;
        mi.isReadable = true;   // the game reads vertices to orient furniture
    }
}
