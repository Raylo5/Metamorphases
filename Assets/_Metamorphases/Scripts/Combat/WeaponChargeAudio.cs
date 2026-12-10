using UnityEngine;

// (10/12) · Sonido de carga de un arma (SDD): un loop cuyo pitch sube mientras carga y un "listo" al completarse.
// Se pone una vez por arma (en el mismo objeto que la espada / el cañón / los guantes, o donde quieras).
public class WeaponChargeAudio : MonoBehaviour
{
    [Tooltip("El arma que escucha. Vacío = la de este objeto")]
    public WeaponBase weapon;

    [Header("Loop de carga")]
    [Tooltip("AudioSource con el clip del loop (Loop marcado, Play On Awake desmarcado)")]
    public AudioSource loopSource;
    public float minPitch = 0.8f;
    public float maxPitch = 1.6f;
    [Tooltip("Volumen del loop al empezar y al final de la carga")]
    public float minVolume = 0.4f;
    public float maxVolume = 1f;

    [Header("Golpes sueltos")]
    [Tooltip("AudioSource para los sonidos sueltos (puede ser otro o el mismo del arma)")]
    public AudioSource oneShotSource;
    public AudioClip readyClip;
    public AudioClip cancelClip;

    void Start()
    {
        if (weapon == null) weapon = GetComponent<WeaponBase>();
        if (weapon == null) { enabled = false; return; }
        weapon.onChargeReady.AddListener(() => PlayOneShot(readyClip));
        weapon.onChargeCancel.AddListener(() => PlayOneShot(cancelClip));
        if (loopSource != null) { loopSource.loop = true; loopSource.playOnAwake = false; loopSource.Stop(); }
    }

    void Update()
    {
        if (loopSource == null) return;
        if (weapon.IsCharging)
        {
            if (!loopSource.isPlaying) loopSource.Play();
            float p = weapon.ChargeProgress;
            loopSource.pitch = Mathf.Lerp(minPitch, maxPitch, p);
            loopSource.volume = Mathf.Lerp(minVolume, maxVolume, p);
        }
        else if (loopSource.isPlaying) loopSource.Stop();
    }

    void PlayOneShot(AudioClip clip)
    {
        if (clip == null) return;
        AudioSource src = oneShotSource != null ? oneShotSource : loopSource;
        if (src != null) src.PlayOneShot(clip);
    }
}
