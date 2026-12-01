using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

// Voces del SISTEMA (T059): texto fijado a la cámara, letra a letra, con un sonido
// estridente y repetitivo (SDD). Sin doblaje.
//
// Cualquier script o UnityEvent puede llamar a:
//   SystemMessages.Instance.Say("¿Estás aquí?")   -> lo pone en cola y lo muestra
// Desde un UnityEvent (p. ej. PlayerTrigger): arrastra el objeto con SystemMessages
// y elige SystemMessages → Say (string), escribiendo el texto en el Inspector.
//
// Uso: en un objeto del Canvas con un TextMeshPro - Text (UI) y un CanvasGroup.
[RequireComponent(typeof(CanvasGroup))]
public class SystemMessages : MonoBehaviour
{
    public static SystemMessages Instance { get; private set; }

    [Header("Referencias")]
    public TMP_Text text;
    [Tooltip("Opcional: un AudioSource para el sonido de las letras")]
    public AudioSource blipSource;
    public AudioClip blipClip;

    [Header("Ritmo")]
    [Tooltip("Letras por segundo")]
    public float charsPerSecond = 28f;
    [Tooltip("Segundos que se queda el texto completo (mínimo)")]
    public float holdTime = 2.5f;
    [Tooltip("Segundos extra por cada letra (frases largas duran más)")]
    public float holdPerChar = 0.03f;
    [Tooltip("Pausa entre un mensaje y el siguiente")]
    public float gapTime = 1.2f;
    [Tooltip("El texto no se va hasta que el sonido del SISTEMA ha terminado (y el siguiente mensaje espera)")]
    public bool waitForSound = true;
    public float fadeTime = 0.25f;

    public enum SoundMode { OncePerMessage, PerLetter, LoopWhileTyping }

    [Header("Sonido")]
    [Tooltip("OncePerMessage: un golpe de sonido al empezar cada mensaje (diseño de Jan).\nPerLetter: un bip cada N letras.\nLoopWhileTyping: el clip en bucle mientras escribe.")]
    public SoundMode soundMode = SoundMode.OncePerMessage;
    [Range(0f, 1f)] public float volume = 0.35f;
    [Tooltip("Solo por letra: suena cada N letras (1 = todas)")]
    public int blipEveryChars = 2;
    [Tooltip("Variación de tono aleatoria (± semitonos, SDD = 3). 0 = siempre igual")]
    public float pitchSemitones = 3f;
    [Tooltip("Solo en bucle: segundos de fundido al acabar de escribir")]
    public float loopFadeOut = 0.15f;

    [Header("Glitch")]
    [Tooltip("Probabilidad por frame de que una letra salga cambiada mientras escribe")]
    [Range(0f, 1f)] public float glitchChance = 0.25f;
    public string glitchChars = "#%&@$*/\\|01";

    [Header("Eventos (ducking de música -6 dB, etc.)")]
    public UnityEvent onMessageStarted;
    public UnityEvent onMessageFinished;
    public UnityEvent onQueueEmpty;

    public bool IsBusy => current != null;
    public int Pending => queue.Count;

    readonly Queue<string> queue = new Queue<string>();
    float soundEndTime;   // cuándo acaba el sonido que está sonando
    CanvasGroup group;
    Coroutine current;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        group = GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        if (text != null) text.text = "";
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    /// Añade un mensaje a la cola.
    public void Say(string message)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        queue.Enqueue(message);
        if (current == null) current = StartCoroutine(Run());
    }

    /// Corta lo que haya y muestra este mensaje ya.
    public void SayNow(string message)
    {
        queue.Clear();
        if (current != null) StopCoroutine(current);
        current = null;
        if (blipSource != null) { blipSource.Stop(); blipSource.loop = false; }
        Say(message);
    }

    IEnumerator Run()
    {
        while (queue.Count > 0)
        {
            string msg = queue.Dequeue();
            onMessageStarted?.Invoke();

            text.text = "";
            if (soundMode == SoundMode.OncePerMessage) PlayOnce();
            yield return Fade(1f);

            bool loop = UseLoop();
            if (loop) StartLoop();

            // Letra a letra
            float perChar = 1f / Mathf.Max(charsPerSecond, 1f);
            for (int i = 1; i <= msg.Length; i++)
            {
                string shown = msg.Substring(0, i);
                // Glitch: la última letra sale "corrupta" un instante
                if (i < msg.Length && glitchChars.Length > 0 && Random.value < glitchChance && msg[i - 1] != ' ')
                    shown = msg.Substring(0, i - 1) + glitchChars[Random.Range(0, glitchChars.Length)];
                text.text = shown;

                if (soundMode == SoundMode.PerLetter && msg[i - 1] != ' ' && blipEveryChars > 0 && i % blipEveryChars == 0) Blip();
                yield return new WaitForSeconds(perChar);
            }
            text.text = msg;
            if (loop) yield return StopLoop();

            yield return new WaitForSeconds(holdTime + msg.Length * holdPerChar);
            // No quitar el texto mientras aún suena la voz del SISTEMA
            while (waitForSound && Time.time < soundEndTime - fadeTime) yield return null;
            yield return Fade(0f);
            onMessageFinished?.Invoke();

            if (queue.Count > 0) yield return new WaitForSeconds(gapTime);
        }
        current = null;
        onQueueEmpty?.Invoke();
    }

    IEnumerator Fade(float target)
    {
        float from = group.alpha;
        for (float t = 0; t < fadeTime; t += Time.deltaTime)
        {
            group.alpha = Mathf.Lerp(from, target, t / fadeTime);
            yield return null;
        }
        group.alpha = target;
    }

    bool UseLoop() => soundMode == SoundMode.LoopWhileTyping && blipSource != null && blipClip != null;

    // Golpe de sonido al empezar a hablar (se oye entero; si llega otro mensaje, lo corta)
    void PlayOnce()
    {
        if (blipSource == null || blipClip == null) return;
        blipSource.Stop();
        blipSource.loop = false;
        blipSource.clip = blipClip;
        blipSource.volume = volume;
        blipSource.pitch = RandomPitch();
        blipSource.time = 0f;
        blipSource.Play();
        soundEndTime = Time.time + blipClip.length / Mathf.Max(blipSource.pitch, 0.01f);
    }

    float RandomPitch() => Mathf.Pow(2f, Random.Range(-pitchSemitones, pitchSemitones) / 12f);

    // Un "bip" por letra. Corta el anterior para que nunca se acumulen.
    void Blip()
    {
        if (blipSource == null || blipClip == null) return;
        blipSource.Stop();
        blipSource.loop = false;
        blipSource.clip = blipClip;
        blipSource.volume = volume;
        blipSource.pitch = RandomPitch();
        blipSource.Play();
    }

    // Clip largo (una "voz" de varios segundos): suena en bucle solo mientras escribe.
    void StartLoop()
    {
        blipSource.Stop();
        blipSource.clip = blipClip;
        blipSource.loop = true;
        blipSource.volume = volume;
        blipSource.pitch = RandomPitch();
        blipSource.time = Random.Range(0f, blipClip.length * 0.5f);   // empieza en un punto distinto cada vez
        blipSource.Play();
    }

    IEnumerator StopLoop()
    {
        float from = blipSource.volume;
        for (float t = 0; t < loopFadeOut; t += Time.deltaTime)
        {
            blipSource.volume = Mathf.Lerp(from, 0f, t / loopFadeOut);
            yield return null;
        }
        blipSource.Stop();
        blipSource.loop = false;
        blipSource.volume = volume;
    }
}
