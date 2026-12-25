using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Tarea 10: la radio de la caseta es el panel de ajustes de sonido.
// Cada volumen se cambia girando su perilla (PerillaVolumen) o con los botones - y + del panel.
// La música del menú sale de la propia radio (la coloca MenuRVAudio).
public sealed class RadioAjustes : MonoBehaviour
{
    [System.Serializable]
    public sealed class Fila
    {
        public AudioJuego.Volumen volumen;
        public PerillaVolumen perilla;
        public Button menos;
        public Button mas;
        public RectTransform relleno;
        public TMP_Text porcentaje;
    }

    const float Paso = 0.1f;

    [SerializeField] Fila[] filas;
    [SerializeField] Canvas panel;
    [SerializeField] Transform aguja;
    [SerializeField] Transform altavoz;
    [SerializeField] float recorridoAguja = 0.07f;

    AudioSource efectos;
    Vector3 agujaInicial;
    float avisoPendiente = -1f;

    public Transform Altavoz => altavoz ? altavoz : transform;

    void Awake()
    {
        efectos = gameObject.AddComponent<AudioSource>();
        efectos.playOnAwake = false;
        efectos.spatialBlend = 1f;
        efectos.minDistance = 1f;
        efectos.maxDistance = 12f;
        AudioJuego.Enrutar(efectos, AudioJuego.Canal.Efectos);
        if (aguja) agujaInicial = aguja.localPosition;
        foreach (var fila in filas)
        {
            var v = fila.volumen;
            if (fila.menos) fila.menos.onClick.AddListener(() => Mover(v, -Paso));
            if (fila.mas) fila.mas.onClick.AddListener(() => Mover(v, Paso));
        }
    }

    void OnEnable()
    {
        AudioJuego.Cambiado += AlCambiar;
        foreach (var fila in filas) Pintar(fila, AudioJuego.Leer(fila.volumen));
    }

    void OnDisable()
    {
        AudioJuego.Cambiado -= AlCambiar;
        AudioJuego.Guardar();
    }

    void Start()
    {
        if (panel && !panel.worldCamera) panel.worldCamera = Camera.main;
        Sonar("radio_sintoniza", 0.35f);
    }

    void Update()
    {
        // El vídeo 360º solo dibuja la capa de interfaz: sin esto el panel flotaría dentro del vídeo.
        if (panel) panel.enabled = !MenuRVAudio.VideoActivo;
        if (avisoPendiente > 0f && Time.unscaledTime >= avisoPendiente)
        {
            avisoPendiente = -1f;
            AudioJuego.Guardar();
            Sonar("boya_chapoteo", 0.8f);   // muestra de cómo suenan ahora los efectos
        }
    }

    void Mover(AudioJuego.Volumen v, float cambio)
    {
        AudioJuego.Fijar(v, Mathf.Round((AudioJuego.Leer(v) + cambio) * 10f) / 10f);
        Muesca();
    }

    /// <summary>Clic de la perilla; lo usan también las perillas al girar.</summary>
    public void Muesca() => Sonar("perilla_clic", 0.7f);

    void AlCambiar(AudioJuego.Volumen v, float valor)
    {
        foreach (var fila in filas)
            if (fila.volumen == v) Pintar(fila, valor);
        // Al terminar de ajustar se oye una muestra; la música ya se oye sola.
        avisoPendiente = v == AudioJuego.Volumen.Musica ? -1f : Time.unscaledTime + 0.45f;
        if (v == AudioJuego.Volumen.Musica) AudioJuego.Guardar();
    }

    void Pintar(Fila fila, float valor)
    {
        if (fila.perilla) fila.perilla.Mostrar(valor);
        if (fila.relleno) fila.relleno.anchorMax = new Vector2(Mathf.Max(0.02f, valor), 1f);
        if (fila.porcentaje) fila.porcentaje.text = Mathf.RoundToInt(valor * 100f) + " %";
        if (aguja && fila.volumen == AudioJuego.Volumen.General)
            aguja.localPosition = agujaInicial + Vector3.left * Mathf.Lerp(-recorridoAguja, recorridoAguja, valor);
    }

    void Sonar(string clip, float volumen)
    {
        var c = Resources.Load<AudioClip>("SereneLakeAudio/" + clip);
        if (c && efectos) efectos.PlayOneShot(c, volumen);
    }
}
