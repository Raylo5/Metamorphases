using UnityEngine;

// (12/12) · Elige el sonido de cada corte del combo de la espada.
// El 3º corte (índice 2) suena distinto: más largo y grave (SDD).
// Conectar a SwordWeapon > On Slash (Int32) en el apartado "Dynamic int".
public class SwordSlashSFX : MonoBehaviour
{
    [Tooltip("Cortes 1 y 2")]
    public SFXPlayer normalSlash;
    [Tooltip("3er corte (final del combo)")]
    public SFXPlayer heavySlash;

    public void OnSlash(int index)
    {
        if (index >= 2) { if (heavySlash != null) heavySlash.Play(); }
        else if (normalSlash != null) normalSlash.Play();
    }
}
