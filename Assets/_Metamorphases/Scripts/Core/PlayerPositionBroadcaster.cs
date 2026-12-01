using UnityEngine;

// Manda la posición del jugador a TODOS los shaders como global (_MM_PlayerPos).
// La usan el suelo que se revela (SH_RevealFloor) y, más adelante, las paredes holograma.
// Uso: Add Component en el objeto Player (el que tiene PlayerMovement). Nada que configurar.
[DefaultExecutionOrder(-50)]
public class PlayerPositionBroadcaster : MonoBehaviour
{
    static readonly int PlayerPosID = Shader.PropertyToID("_MM_PlayerPos");

    void OnEnable() => Push();
    void LateUpdate() => Push();   // después de moverse: el suelo va pegado al jugador

    void Push()
    {
        Vector3 p = transform.position;
        Shader.SetGlobalVector(PlayerPosID, new Vector4(p.x, p.y, p.z, 1f));
    }
}
