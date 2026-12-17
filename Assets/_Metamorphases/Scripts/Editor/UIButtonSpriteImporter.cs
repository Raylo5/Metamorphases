using UnityEditor;
using UnityEngine;

// (17/12) · Importa solos los sprites de los botones (carpeta UI/Buttons):
// Sprite · Point · sin compresión · Full Rect · y los BORDES del 9-slice ya puestos,
// para que el botón se pueda estirar a cualquier tamaño sin deformar el contorno ni las sombras.
// Si ya estaban importados: clic derecho en la carpeta → Reimport.
public class UIButtonSpriteImporter : AssetPostprocessor
{
    // izquierda, abajo, derecha, arriba (en píxeles del sprite). Derecha/abajo incluyen las sombras.
    static readonly Vector4 Border = new Vector4(3, 6, 6, 3);

    void OnPreprocessTexture()
    {
        if (!assetPath.Replace('\\', '/').Contains("/UI/Buttons/")) return;
        TextureImporter ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.filterMode = FilterMode.Point;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.spritePixelsPerUnit = 100;
        ti.spriteBorder = Border;
        TextureImporterSettings s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        s.spriteMeshType = SpriteMeshType.FullRect;
        ti.SetTextureSettings(s);
    }
}
