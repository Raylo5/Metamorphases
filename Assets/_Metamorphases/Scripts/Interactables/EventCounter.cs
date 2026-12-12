using UnityEngine;
using UnityEngine.Events;

// Cuenta eventos y, cuando llegan a "Required", lanza On Completed una vez.
// Ejemplos: 3 dianas rojas → aparece el puente · los 3 cerrojos de color de la puerta final → se abre.
// Uso: en cada elemento, On Broken (o el evento que sea) → EventCounter.Add.
// Equivale en Blueprints a: variable entera ++ → Branch (>= N) → DoOnce → evento.
public class EventCounter : MonoBehaviour
{
    [Min(1)] public int required = 3;
    [Tooltip("Vuelve a 0 cuando el jugador reaparece en un checkpoint (si aún no estaba completo)")]
    public bool resetOnRespawn = false;

    [Header("Eventos")]
    [Tooltip("Cada vez que suma (sonido de 'uno menos', encender una luz del panel...)")]
    public UnityEvent<int> onProgress;
    public UnityEvent onCompleted;

    public int Count { get; private set; }
    public bool IsCompleted { get; private set; }

    void OnEnable() => Checkpoint.OnRespawn += OnRespawn;
    void OnDisable() => Checkpoint.OnRespawn -= OnRespawn;

    void OnRespawn()
    {
        if (resetOnRespawn && !IsCompleted) Count = 0;
    }

    public void Add()
    {
        if (IsCompleted) return;
        Count++;
        onProgress?.Invoke(Count);
        if (Count >= required)
        {
            IsCompleted = true;
            onCompleted?.Invoke();
        }
    }
}
