using UnityEngine;

// (12/12) · Zumbido de sobrecalentamiento del cañón (SDD): un loop que sube de volumen y pitch
// cuanto más se calienta. Se apaga solo cuando el cañón está frío.
// (La alarma y la descarga al bloquearse van aparte, con un SFXPlayer en On Overheat.)
public class CannonHeatAudio : MonoBehaviour
{
    [Tooltip("El cañón que escucha. Vacío = el de este objeto")]
    public CannonWeapon cannon;
    [Tooltip("AudioSource con el clip del zumbido (Loop marcado, Play On Awake desmarcado)")]
    public AudioSource loopSource;

    [Tooltip("Por debajo de este calor (0-1) no suena")]
    [Range(0f, 1f)] public float startHeat = 0.15f;
    public float minPitch = 0.9f;
    public float maxPitch = 1.5f;
    [Range(0f, 1f)] public float maxVolume = 0.7f;

    void Start()
    {
        if (cannon == null) cannon = GetComponent<CannonWeapon>();
        if (cannon == null || loopSource == null) { enabled = false; return; }
        loopSource.loop = true;
        loopSource.playOnAwake = false;
        loopSource.Stop();
    }

    void Update()
    {
        bool on = cannon.IsEquipped && cannon.Heat > startHeat;
        if (!on)
        {
            if (loopSource.isPlaying) loopSource.Stop();
            return;
        }

        float k = Mathf.InverseLerp(startHeat, 1f, cannon.Heat);
        if (!loopSource.isPlaying) loopSource.Play();
        loopSource.pitch = Mathf.Lerp(minPitch, maxPitch, k);
        loopSource.volume = Mathf.Lerp(0f, maxVolume, k);
    }
}
