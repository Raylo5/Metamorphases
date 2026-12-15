using UnityEditor;

// (15/12) · Importa solos los sprites de los iconos de onboarding (carpeta UI/Hints):
// Sprite (2D and UI) · Point (sin suavizar) · sin compresión · sin mipmaps.
// Así no hay que tocar los PNG uno a uno. Si ya estaban importados: clic derecho en la carpeta → Reimport.
public class HintSpriteImporter : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.Replace('\\', '/').Contains("/UI/Hints/")) return;
        TextureImporter ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.filterMode = UnityEngine.FilterMode.Point;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.spritePixelsPerUnit = 100;
        TextureImporterSettings s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        s.spriteMeshType = UnityEngine.SpriteMeshType.FullRect;
        ti.SetTextureSettings(s);
    }
}
