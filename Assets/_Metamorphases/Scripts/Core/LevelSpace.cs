using UnityEngine;

// LevelSpace — Metamorphases
// Va en el objeto raíz del nivel (TutorialRoot). Manda a los shaders su "espacio":
// así la textura proyectada (MM_Triplanar.hlsl) se mueve y gira con el edificio
// cuando TutorialIntro lo recoloca, en lugar de quedarse fija al mundo.
// Como en Blueprints: un "Set Global Matrix Parameter" cada vez que el objeto se mueve.
[ExecuteAlways]
public class LevelSpace : MonoBehaviour
{
    static readonly int LevelMatrixID = Shader.PropertyToID("_MM_LevelMatrix");

    void OnEnable() => Push();

    void LateUpdate()
    {
        if (!transform.hasChanged) return;
        Push();
        transform.hasChanged = false;
    }

    // Sin LevelSpace activo, el shader vuelve a usar el mundo (matriz a 0 = "no hay")
    void OnDisable() => Shader.SetGlobalMatrix(LevelMatrixID, Matrix4x4.zero);

    void Push() => Shader.SetGlobalMatrix(LevelMatrixID, transform.worldToLocalMatrix);
}
