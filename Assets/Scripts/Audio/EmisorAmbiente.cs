using UnityEngine;

// Sonido continuo colocado en un punto del mundo (estufa, reloj, agua...).
// Empieza en un momento al azar para que varios iguales no suenen a la vez, y calla durante el vídeo 360º.
[RequireComponent(typeof(AudioSource))]
public sealed class EmisorAmbiente : MonoBehaviour
{
    AudioSource fuente;

    void Awake()
    {
        fuente = GetComponent<AudioSource>();
        AudioJuego.Enrutar(fuente, AudioJuego.Canal.Ambiente);
    }

    void Start()
    {
        if (!fuente.clip) return;
        fuente.loop = true;
        fuente.time = Random.Range(0f, fuente.clip.length * 0.9f);
        fuente.Play();
    }

    void Update() => fuente.mute = MenuRVAudio.VideoActivo;

    public static void Preparar(AudioSource fuente, string clip, float volumen, float tono)
    {
        fuente.clip = Resources.Load<AudioClip>("SereneLakeAudio/" + clip);
        fuente.volume = volumen;
        fuente.pitch = tono;
        fuente.gameObject.AddComponent<EmisorAmbiente>();
    }
}
