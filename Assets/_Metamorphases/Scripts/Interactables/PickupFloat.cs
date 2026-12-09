using UnityEngine;

// Hace girar y flotar un objeto que se puede recoger (muñequera, etc.).
// A diferencia de DebugSpinner, trabaja en posición LOCAL: se mueve con su padre
// (por ejemplo, cuando TutorialIntro recoloca TutorialRoot).
// Uso: ponlo en el modelo visible. Para que desaparezca al recogerlo, en el
// ModeUnlockTrigger > On Triggered arrastra este objeto > GameObject.SetActive (false).
public class PickupFloat : MonoBehaviour
{
    [Tooltip("Grados por segundo alrededor del eje vertical")]
    public float degreesPerSecond = 60f;
    [Tooltip("Cuánto sube y baja (m)")]
    public float bobHeight = 0.15f;
    [Tooltip("Velocidad del sube y baja")]
    public float bobSpeed = 2f;

    Vector3 startLocalPos;

    void Awake()
    {
        startLocalPos = transform.localPosition;
    }

    void Update()
    {
        // Gira sobre el eje vertical de su padre (sigue bien al edificio aunque se gire)
        Vector3 axis = transform.parent != null ? transform.parent.up : Vector3.up;
        transform.Rotate(axis, degreesPerSecond * Time.deltaTime, Space.World);

        // Sube y baja respecto a su sitio dentro del padre
        transform.localPosition = startLocalPos + Vector3.up * Mathf.Sin(Time.time * bobSpeed) * bobHeight;
    }
}
