using UnityEngine;
using UnityEngine.InputSystem;

// Menú principal · La cámara no está quieta: se balancea despacio (como si flotara) y se
// inclina un poco hacia donde está el ratón (paralaje). Así el fondo parece vivo sin animar nada.
// Va en la Main Camera de SC_MainMenu. Parte de la posición/rotación que tenga al empezar.
public class MenuCameraDrift : MonoBehaviour
{
    [Header("Balanceo (flotar)")]
    [Tooltip("Grados que gira a izquierda/derecha")]
    public float swayYaw = 3f;
    [Tooltip("Grados que gira arriba/abajo")]
    public float swayPitch = 1.2f;
    [Tooltip("Metros que sube y baja")]
    public float bobHeight = 0.08f;
    [Tooltip("Segundos de un balanceo completo")]
    public float swayPeriod = 14f;

    [Header("Paralaje con el ratón")]
    [Tooltip("Grados que gira la cámara hacia el ratón (0 = nada)")]
    public float mouseDegrees = 2f;
    [Tooltip("Suavidad (más alto = sigue al ratón más rápido)")]
    public float mouseSmoothing = 3f;

    Vector3 basePos;
    Quaternion baseRot;
    Vector2 mouseOffset;

    void Start()
    {
        basePos = transform.localPosition;
        baseRot = transform.localRotation;
    }

    void Update()
    {
        float t = Time.unscaledTime * (2f * Mathf.PI / Mathf.Max(swayPeriod, 0.1f));

        // Ratón: -1..1 desde el centro de la pantalla
        Vector2 target = Vector2.zero;
        if (Mouse.current != null && Screen.width > 0 && Screen.height > 0)
        {
            Vector2 m = Mouse.current.position.ReadValue();
            target = new Vector2(m.x / Screen.width * 2f - 1f, m.y / Screen.height * 2f - 1f);
            target = Vector2.ClampMagnitude(target, 1.5f);
        }
        mouseOffset = Vector2.Lerp(mouseOffset, target, 1f - Mathf.Exp(-mouseSmoothing * Time.unscaledDeltaTime));

        // Dos senos con ritmos distintos = movimiento que no se nota repetido
        float yaw = Mathf.Sin(t) * swayYaw + mouseOffset.x * mouseDegrees;
        float pitch = Mathf.Sin(t * 0.73f + 1.3f) * swayPitch - mouseOffset.y * mouseDegrees * 0.6f;

        transform.localRotation = baseRot * Quaternion.Euler(pitch, yaw, 0f);
        transform.localPosition = basePos + Vector3.up * (Mathf.Sin(t * 1.37f) * bobHeight);
    }
}
