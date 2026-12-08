using UnityEngine;

// Escena de prueba · Muestra un modelo del viewmodel (espada, cañón, guantes, muñequera) como objeto
// para coger, en lugar del cubo. Va en un objeto vacío "Visual" con el FBX como hijo.
// Al empezar:
//  1. Oculta los brazos (y, si se quiere, la muñequera).
//  2. Centra lo que queda en este objeto (así gira sobre sí mismo con el DebugSpinner del padre).
//  3. Lo escala para que mida "Size" metros en su lado más largo.
public class PickupModel : MonoBehaviour
{
    [Tooltip("Tamaño final del objeto (m, lado más largo)")]
    public float size = 0.8f;
    [Tooltip("Ocultar los brazos (objetos cuyo nombre contiene 'Arm')")]
    public bool hideArms = true;
    [Tooltip("Ocultar la muñequera (Wristband, Wheel, Seg_). Desmárcalo en el objeto de la muñequera")]
    public bool hideWristband = true;

    void Start()
    {
        // 1. Ocultar lo que no toca
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            string n = r.name;
            bool isArm = n.Contains("Arm");
            bool isWristband = n.Contains("Wristband") || n.Contains("Wheel") || n.StartsWith("Seg_") || n.StartsWith("HUD_");
            if ((hideArms && isArm) || (hideWristband && isWristband)) r.enabled = false;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // 2. Medir lo que se ve (en el espacio de este objeto)
        transform.localScale = Vector3.one;
        bool any = false;
        Bounds b = new Bounds();
        foreach (MeshFilter mf in GetComponentsInChildren<MeshFilter>(true))
        {
            Renderer r = mf.GetComponent<Renderer>();
            if (r == null || !r.enabled || mf.sharedMesh == null) continue;
            Matrix4x4 m = transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            Bounds mb = mf.sharedMesh.bounds;
            for (int c = 0; c < 8; c++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents,
                    new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                Vector3 p = m.MultiplyPoint3x4(corner);
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                else b.Encapsulate(p);
            }
        }
        if (!any) return;

        // 3. Centrar y escalar
        foreach (Transform child in transform)
            child.localPosition -= b.center;
        float biggest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        if (biggest > 0.0001f) transform.localScale = Vector3.one * (size / biggest);
    }
}
