using UnityEditor;
using UnityEngine;

// (17/12) · Importa solos los sprites de los sliders (carpeta UI/Sliders):
// Sprite · Point · sin compresión · Full Rect · bordes del 9-slice en la barra.
// Si ya estaban importados: clic derecho en la carpeta → Reimport.
public class UISliderSpriteImporter : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        string path = assetPath.Replace('\\', '/');
        if (!path.Contains("/UI/Sliders/")) return;

        TextureImporter ti = (TextureImporter)assetImporter;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.filterMode = FilterMode.Point;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = true;
        ti.spritePixelsPerUnit = 100;

        // izquierda, abajo, derecha, arriba (px del sprite). La barra lleva la sombra abajo/derecha.
        if (path.Contains("T_Slider_Track")) ti.spriteBorder = new Vector4(2, 4, 4, 2);
        else if (path.Contains("T_Slider_Fill")) ti.spriteBorder = new Vector4(1, 1, 1, 1);
        else ti.spriteBorder = Vector4.zero;   // los tiradores no se estiran

        TextureImporterSettings s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        s.spriteMeshType = SpriteMeshType.FullRect;
        ti.SetTextureSettings(s);
    }
}
