using UnityEngine;

// (15/12) · Cambia el material de unas piezas entre "apagado" y "encendido".
// Para que el jugador vea qué se ha activado aunque no le llegue un cable:
// una tira roja en una plataforma, la luz de un "enchufe", una puerta...
//
// Montaje: en cualquier objeto → Targets = las mallas que cambian (piezas separadas) → Off / On Material.
// Eventos: cable → On Pulse Arrived → MaterialSwapper → TurnOn ()
// (Si la malla tiene varios materiales, "Material Index" dice cuál se cambia.)
//
// En nodos:  TurnOn ─► cada Target: material[índice] = On  ·  TurnOff ─► = Off
public class MaterialSwapper : MonoBehaviour
{
    public Renderer[] targets;
    public Material offMaterial;
    public Material onMaterial;
    [Tooltip("Qué material de la malla se cambia (0 = el primero / el único)")]
    public int materialIndex = 0;
    public bool startOn = false;

    public bool IsOn { get; private set; }

    void Awake() => Set(startOn);

    public void TurnOn() => Set(true);
    public void TurnOff() => Set(false);
    public void Toggle() => Set(!IsOn);

    void Set(bool on)
    {
        IsOn = on;
        Material m = on ? onMaterial : offMaterial;
        if (m == null || targets == null) return;
        foreach (Renderer r in targets)
        {
            if (r == null) continue;
            Material[] mats = r.sharedMaterials;
            if (materialIndex < 0 || materialIndex >= mats.Length) continue;
            mats[materialIndex] = m;
            r.sharedMaterials = mats;
        }
    }
}
