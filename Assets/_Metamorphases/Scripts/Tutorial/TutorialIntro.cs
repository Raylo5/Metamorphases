using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// Inicio del tutorial (visión de Jan, 30/11):
//  1. Todo blanco. El suelo "arranca" alrededor del jugador (RevealFloor).
//  2. Mientras el jugador camina (hacia donde quiera), el SISTEMA habla.
//     Cada mensaje sale al recorrer X metros (o, si se queda quieto, tras X segundos).
//  3. Tras el último mensaje, el edificio aparece DELANTE del jugador, en la dirección
//     en la que camina, y va saliendo de la niebla. Vaya por donde vaya, "llega".
//     Si se aleja (y el edificio queda oculto en la niebla), se vuelve a colocar delante.
//  4. Al subir los primeros escalones (un PlayerTrigger llama a EnterBuilding) el suelo
//     se apaga y el vacío de abajo se oscurece: ya no hay vuelta atrás.
//
// Uso: un Empty "TutorialIntro" en la escena con este script.
public class TutorialIntro : MonoBehaviour
{
    [System.Serializable]
    public class Step
    {
        [TextArea] public string message = "¿Estás aquí?";
        [Tooltip("Metros a recorrer (desde el mensaje anterior) para que salga")]
        public float meters = 6f;
        [Tooltip("Si no se mueve, sale igualmente pasados estos segundos")]
        public float maxSeconds = 10f;
    }

    [Header("Referencias")]
    public RevealFloor floor;
    [Tooltip("Vacío = lo busca solo (el objeto con PlayerMovement)")]
    public Transform player;

    [Header("Mensajes del SISTEMA")]
    public List<Step> steps = new List<Step>
    {
        new Step { message = "¿Estás aquí?",            meters = 3f,  maxSeconds = 4f  },
        new Step { message = "¿Estamos conectados?",    meters = 10f, maxSeconds = 12f },
        new Step { message = "Bien. Vamos a empezar.",  meters = 10f, maxSeconds = 12f },
    };

    [Header("Edificio")]
    [Tooltip("Objeto padre de TODO el edificio / tutorial")]
    public Transform buildingRoot;
    [Tooltip("Empty en la puerta del edificio. Su eje Z (flecha azul) apunta HACIA FUERA, hacia donde llega el jugador")]
    public Transform entranceAnchor;
    [Tooltip("Colocar el edificio delante del jugador. Desmarcado = se queda donde lo pusiste en la escena")]
    public bool relocateBuilding = true;
    [Tooltip("Ocultar el edificio hasta que se coloca")]
    public bool hideUntilPlaced = true;
    [Tooltip("A cuántos metros por delante aparece la puerta (más que el Fog End para que salga de la niebla)")]
    public float placeDistance = 40f;
    [Tooltip("Si el jugador se aleja más que esto de la puerta, se vuelve a colocar delante")]
    public float replaceDistance = 60f;

    [Header("Al dejar atrás el vacío blanco (EnterBuilding)")]
    [Tooltip("Oscurecer el vacío de abajo (Void Amount → 1): da a entender que no se vuelve atrás")]
    public bool openVoidOnEnter = true;
    [Tooltip("Segundos que tarda en oscurecerse el vacío")]
    public float voidFadeSeconds = 2.5f;
    [Tooltip("Segundos que tarda el suelo en desaparecer")]
    public float floorCollapseSeconds = 2f;

    [Header("Niebla al entrar en el edificio (opcional)")]
    [Tooltip("El objeto SimulationFog de la escena (para la distancia de la niebla y el vacío)")]
    public SimulationFog fog;
    [Tooltip("Fog Start / End dentro del edificio (fuera se ve menos)")]
    public Vector2 insideFogDistance = new Vector2(15f, 70f);
    public float fogChangeSeconds = 3f;

    [Header("Eventos")]
    public UnityEvent onIntroStarted;
    public UnityEvent onBuildingPlaced;
    public UnityEvent onEnteredBuilding;

    float metersSinceStep;
    Vector3 lastPlayerPos;
    Vector3 walkDir = Vector3.forward;   // dirección en la que camina (suavizada)
    bool placed, entered;
    Coroutine sequence;

    void Start()
    {
        if (player == null)
        {
            PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
            if (pm != null) player = pm.transform;
        }
        if (player == null) { Debug.LogWarning("TutorialIntro: no encuentro al jugador."); enabled = false; return; }

        lastPlayerPos = player.position;
        Vector3 f = player.forward; f.y = 0;
        if (f.sqrMagnitude > 0.01f) walkDir = f.normalized;

        if (relocateBuilding && hideUntilPlaced && buildingRoot != null)
            buildingRoot.gameObject.SetActive(false);

        sequence = StartCoroutine(Sequence());
    }

    void Update()
    {
        if (player == null) return;

        // Metros recorridos (solo en horizontal) y dirección de marcha
        Vector3 delta = player.position - lastPlayerPos; delta.y = 0;
        lastPlayerPos = player.position;
        float d = delta.magnitude;
        if (d > 5f) return;                       // ha sido un teletransporte: no cuenta
        metersSinceStep += d;
        if (d > 0.001f)
            walkDir = Vector3.Slerp(walkDir, delta / d, 1f - Mathf.Exp(-3f * Time.deltaTime)).normalized;

        // Si ya está colocado pero el jugador se ha ido lejos, lo vuelve a poner delante
        if (placed && !entered && relocateBuilding && entranceAnchor != null)
        {
            Vector3 toDoor = entranceAnchor.position - player.position; toDoor.y = 0;
            if (toDoor.magnitude > replaceDistance) PlaceBuilding();
        }
    }

    IEnumerator Sequence()
    {
        onIntroStarted?.Invoke();
        if (floor != null) yield return new WaitForSeconds(floor.bootDelay + floor.bootTime * 0.6f);

        foreach (Step step in steps)
        {
            metersSinceStep = 0f;
            float t = 0f;
            while (metersSinceStep < step.meters && t < step.maxSeconds)
            {
                t += Time.deltaTime;
                yield return null;
            }
            if (SystemMessages.Instance != null) SystemMessages.Instance.Say(step.message);
            else Debug.Log("SISTEMA: " + step.message);
        }

        // Espera a que termine de hablar (máx. 8 s) y coloca el edificio
        float wait = 0f;
        while (SystemMessages.Instance != null && SystemMessages.Instance.IsBusy && wait < 8f)
        {
            wait += Time.deltaTime;
            yield return null;
        }
        PlaceBuilding();
    }

    /// (13/12) Para pruebas (DebugGodMode): se salta los mensajes y coloca el edificio ya.
    /// enterToo = además, como si ya hubiera subido los escalones (suelo blanco fuera, vacío oscuro).
    public void SkipIntro(bool enterToo)
    {
        if (sequence != null) StopCoroutine(sequence);
        sequence = null;
        if (!placed) PlaceBuilding();
        if (enterToo) EnterBuilding();
    }

    /// Coloca la puerta del edificio a placeDistance metros delante del jugador, mirándole.
    public void PlaceBuilding()
    {
        if (buildingRoot == null) return;
        if (!buildingRoot.gameObject.activeSelf) buildingRoot.gameObject.SetActive(true);

        if (relocateBuilding && entranceAnchor != null)
        {
            Vector3 dir = walkDir;
            if (dir.sqrMagnitude < 0.01f) { dir = player.forward; dir.y = 0; }
            dir.Normalize();

            // 1) Girar el edificio (alrededor de la puerta) para que la puerta mire al jugador
            Vector3 doorFwd = entranceAnchor.forward; doorFwd.y = 0;
            float angle = Vector3.SignedAngle(doorFwd.normalized, -dir, Vector3.up);
            buildingRoot.RotateAround(entranceAnchor.position, Vector3.up, angle);

            // 2) Moverlo para que la puerta quede delante (sin cambiar la altura)
            Vector3 target = player.position + dir * placeDistance;
            Vector3 move = target - entranceAnchor.position; move.y = 0;
            buildingRoot.position += move;

            Physics.SyncTransforms();   // los colliders se mueven ya
        }

        if (!placed) onBuildingPlaced?.Invoke();
        placed = true;
    }

    /// Llamar desde un PlayerTrigger en los primeros escalones (o donde se deje atrás el vacío blanco).
    public void EnterBuilding()
    {
        if (entered) return;
        entered = true;
        if (floor != null) floor.Collapse(floorCollapseSeconds);
        if (fog != null)
        {
            fog.FadeDistance(insideFogDistance.x, insideFogDistance.y, fogChangeSeconds);
            if (openVoidOnEnter) fog.FadeVoid(1f, voidFadeSeconds);
        }
        onEnteredBuilding?.Invoke();
    }

    void OnDrawGizmos()
    {
        if (entranceAnchor == null) return;
        Gizmos.color = Color.cyan;
        Vector3 p = entranceAnchor.position;
        Gizmos.DrawWireSphere(p, 0.5f);
        Gizmos.DrawLine(p, p + entranceAnchor.forward * 3f);   // hacia dónde llega el jugador
    }
}
