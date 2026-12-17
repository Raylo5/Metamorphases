using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// (17/12) · Menú  Metamorphases → UI → Estilizar sliders seleccionados
// Selecciona el panel de Opciones (o los sliders) y pulsa el menú: deja todos los Slider que haya dentro
// con el estilo pixel de los botones (barra blanca con contorno y sombra, relleno negro, tirador con sombras de color).
// También pone en negro los textos de las filas (TextMeshPro) para que se lean sobre los colores del menú.
// Se puede deshacer con Ctrl+Z.
// En nodos:  para cada Slider ─► Background = barra (9-slice) ─► Fill Area dentro del hueco blanco
//            ─► Fill = negro ─► Handle = tirador ─► Transición Sprite Swap (hover / pulsado / desactivado)
public static class SliderStyler
{
    const string Folder = "Assets/_Metamorphases/UI/Sliders/";
    // Píxeles de pantalla (Canvas 1920×1080) por cada píxel del dibujo. 4 = igual de gordos que el mundo a 1080p ×2
    const float Scale = 4f;

    // Medidas del dibujo (en px del sprite)
    const float TrackH = 10, TrackInL = 1, TrackInT = 1, TrackInR = 3, TrackInB = 3;
    const float HandleW = 12, HandleH = 16;

    [MenuItem("Metamorphases/UI/Estilizar sliders seleccionados")]
    static void Style()
    {
        Sprite track = Load("T_Slider_Track"), fill = Load("T_Slider_Fill");
        Sprite hN = Load("T_SliderHandle_Normal"), hH = Load("T_SliderHandle_Hover"),
               hP = Load("T_SliderHandle_Pressed"), hD = Load("T_SliderHandle_Disabled");
        if (track == null || fill == null || hN == null)
        {
            EditorUtility.DisplayDialog("Sliders", "No encuentro los sprites en " + Folder +
                "\n¿Están importados como Sprite? (clic derecho en la carpeta → Reimport)", "OK");
            return;
        }

        int count = 0;
        foreach (GameObject go in Selection.gameObjects)
        {
            foreach (Slider s in go.GetComponentsInChildren<Slider>(true)) { StyleSlider(s, track, fill, hN, hH, hP, hD); count++; }
            foreach (TMP_Text t in go.GetComponentsInChildren<TMP_Text>(true))
            {
                if (t.GetComponentInParent<Button>() != null) continue;   // los textos de botones no se tocan
                Undo.RecordObject(t, "Estilizar sliders");
                t.color = new Color32(14, 14, 14, 255);
                EditorUtility.SetDirty(t);
            }
        }
        Debug.Log("[SliderStyler] Sliders estilizados: " + count);
    }

    [MenuItem("Metamorphases/UI/Estilizar sliders seleccionados", true)]
    static bool Validate() => Selection.gameObjects.Length > 0;

    static void StyleSlider(Slider s, Sprite track, Sprite fill, Sprite hN, Sprite hH, Sprite hP, Sprite hD)
    {
        float mult = 1f / Scale;   // Pixels Per Unit Multiplier (sprites a 100 PPU, Canvas a 100)
        var srt = (RectTransform)s.transform;
        Undo.RecordObject(srt, "Estilizar sliders");
        srt.sizeDelta = new Vector2(srt.sizeDelta.x, HandleH * Scale);
        s.direction = Slider.Direction.LeftToRight;

        float trackPx = TrackH * Scale;

        // --- Barra
        Transform bgT = s.transform.Find("Background");
        if (bgT != null)
        {
            var rt = (RectTransform)bgT;
            Undo.RecordObject(rt, "Estilizar sliders");
            rt.anchorMin = new Vector2(0, 0.5f); rt.anchorMax = new Vector2(1, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(0, trackPx); rt.anchoredPosition = Vector2.zero;
            SetImage(bgT.GetComponent<Image>(), track, Image.Type.Sliced, mult);
        }

        // --- Zona del relleno = hueco blanco de la barra
        float inL = TrackInL * Scale, inR = TrackInR * Scale, inT = TrackInT * Scale, inB = TrackInB * Scale;
        if (s.fillRect != null)
        {
            var area = s.fillRect.parent as RectTransform;
            if (area != null && area != srt)
            {
                Undo.RecordObject(area, "Estilizar sliders");
                area.anchorMin = new Vector2(0, 0.5f); area.anchorMax = new Vector2(1, 0.5f);
                area.pivot = new Vector2(0.5f, 0.5f);
                area.offsetMin = new Vector2(inL, -trackPx / 2f + inB);
                area.offsetMax = new Vector2(-inR, trackPx / 2f - inT);
            }
            Undo.RecordObject(s.fillRect, "Estilizar sliders");
            s.fillRect.offsetMin = Vector2.zero; s.fillRect.offsetMax = Vector2.zero;
            SetImage(s.fillRect.GetComponent<Image>(), fill, Image.Type.Sliced, mult);
        }

        // --- Tirador: su centro recorre el hueco blanco de punta a punta
        if (s.handleRect != null)
        {
            var area = s.handleRect.parent as RectTransform;
            if (area != null && area != srt)
            {
                Undo.RecordObject(area, "Estilizar sliders");
                area.anchorMin = Vector2.zero; area.anchorMax = Vector2.one;
                area.offsetMin = new Vector2(inL, 0); area.offsetMax = new Vector2(-inR, 0);
            }
            Undo.RecordObject(s.handleRect, "Estilizar sliders");
            s.handleRect.sizeDelta = new Vector2(HandleW * Scale, 0);   // alto = el del slider
            var img = s.handleRect.GetComponent<Image>();
            SetImage(img, hN, Image.Type.Simple, mult);

            Undo.RecordObject(s, "Estilizar sliders");
            s.targetGraphic = img;
            s.transition = Selectable.Transition.SpriteSwap;
            s.spriteState = new SpriteState
            {
                highlightedSprite = hH, selectedSprite = hH, pressedSprite = hP, disabledSprite = hD
            };
            EditorUtility.SetDirty(s);
        }
    }

    static void SetImage(Image img, Sprite sp, Image.Type type, float mult)
    {
        if (img == null) return;
        Undo.RecordObject(img, "Estilizar sliders");
        img.sprite = sp;
        img.type = type;
        img.color = Color.white;
        img.pixelsPerUnitMultiplier = mult;
        img.preserveAspect = false;
        EditorUtility.SetDirty(img);
    }

    static Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(Folder + name + ".png");
}
