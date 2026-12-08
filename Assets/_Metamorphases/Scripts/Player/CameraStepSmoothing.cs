using Unity.Cinemachine;
using UnityEngine;

// Suaviza la cámara al subir o bajar escalones.
// PlayerMovement sube/baja el cuerpo de golpe (en un solo frame de física); este componente
// desplaza la cámara en sentido contrario esa misma altura y la devuelve a su sitio poco a poco.
// Uso: añádelo como extensión al objeto FirstPersonCamera (el que tiene el CinemachineCamera).
[AddComponentMenu("Cinemachine/Metamorphases/Camera Step Smoothing")]
public class CameraStepSmoothing : CinemachineExtension
{
    [Tooltip("El jugador. Si se deja vacío, se busca solo")]
    public PlayerMovement player;
    [Tooltip("Rapidez con la que la cámara alcanza al cuerpo (más alto = más rápido)")]
    public float smoothSpeed = 14f;
    [Tooltip("Desfase máximo acumulado (m), por si se suben muchos escalones muy rápido")]
    public float maxOffset = 0.5f;

    float offset;          // metros que la cámara va por detrás del cuerpo
    PlayerMovement subscribed;

    void Start() => Subscribe();

    protected override void OnDestroy()
    {
        if (subscribed != null) subscribed.onStepped -= OnStepped;
        base.OnDestroy();
    }

    void Subscribe()
    {
        if (player == null) player = FindAnyObjectByType<PlayerMovement>();
        if (player == null || subscribed == player) return;
        if (subscribed != null) subscribed.onStepped -= OnStepped;
        player.onStepped += OnStepped;
        subscribed = player;
    }

    void OnStepped(float height)
    {
        // El cuerpo ha subido "height": la cámara se queda abajo y lo alcanza después
        offset = Mathf.Clamp(offset - height, -maxOffset, maxOffset);
    }

    protected override void PostPipelineStageCallback(
        CinemachineVirtualCameraBase vcam, CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        if (stage != CinemachineCore.Stage.Body) return;

        if (deltaTime < 0f) offset = 0f;   // la cámara se ha reiniciado (teleport, etc.)
        else offset = Mathf.Lerp(offset, 0f, 1f - Mathf.Exp(-smoothSpeed * deltaTime));

        state.PositionCorrection += Vector3.up * offset;
    }
}
