using System;
using System.Collections;
using FishingRV.UI;
using TMPro;
using UnityEngine;

// Tarea 4 (Sprint 3B): la pesca después del lanzamiento.
// 1. La boya cae al agua -> espera aleatoria de 2 a 6 s.
// 2. Picada: la boya se hunde a tirones, aparece un «!» con un anillo que se cierra
//    (el tiempo que queda), suena un aviso y el mando vibra suave.
// 3. Ventana de recogida según la rareza (2,0 s la perca ... 0,8 s el siluro).
//    - Recoger dentro de la ventana: captura. El pez salta del agua y se queda delante
//      de la cara, a la altura de los ojos, girando y con su nombre, rareza y puntos.
//      Desaparece a los 3 s o al pulsar el gatillo. Vibración fuerte y anillos del color.
//    - Recoger antes de la picada: «¡Demasiado pronto!», el pez se espanta.
//    - Se agota la ventana: «Se ha escapado».
// 4. Los peces grandes (black bass, lucio y siluro) no salen al primer tirón: hay que pelearlos.
//    El pez da carreras (la boya se aleja, el sedal se tensa, vibración fuerte, «¡AGUANTA!») y
//    descansa (verde, «¡TIRA!»). Cada tirón en el descanso lo acerca; tirar durante una carrera
//    tensa el sedal y a la segunda se rompe; dejar pasar dos descansos sin tirar lo suelta.
//    Cuanto más raro, más tirones hacen falta, más largas y rápidas son las carreras y más corto el descanso.
// Se monta sola junto a CanaPesca. No suma puntos ni lleva el tiempo: eso es de la tarea 5,
// que recibe los eventos PezCapturado / PezEscapado y puede decidir la rareza de cada marca.
// Los avisos de picada, captura y escape de la interfaz (ShowBite, ShowCapture, ShowEscaped)
// ya los da esta clase; la tarea 5 solo actualiza marcador, fin de nivel y pausa.
[DisallowMultipleComponent]
[RequireComponent(typeof(CanaPesca))]
public sealed class PescaPicada : MonoBehaviour
{
    public sealed class Pez
    {
        public readonly int rareza;            // 0 común ... 4 legendario
        public readonly string especie;
        public readonly string nombreRareza;
        public readonly string nombreColor;
        public readonly Color color;
        public readonly int puntos;
        public readonly float ventana;         // segundos para recoger tras la picada

        public Pez(int rareza, string especie, string nombreRareza, string nombreColor, Color color, int puntos, float ventana)
        {
            this.rareza = rareza; this.especie = especie; this.nombreRareza = nombreRareza;
            this.nombreColor = nombreColor; this.color = color; this.puntos = puntos; this.ventana = ventana;
        }
    }

    // Tabla 4 del documento de diseño (valores iniciales, a ajustar en las pruebas).
    public static readonly Pez[] Peces =
    {
        new Pez(0, "Perca",          "Común",      "Gris",    new Color32(0xD0, 0xD5, 0xD8, 0xFF), 10,  2.0f),
        new Pez(1, "Trucha",         "Poco común", "Verde",   new Color32(0x9B, 0xE0, 0xAB, 0xFF), 20,  1.7f),
        new Pez(2, "Black bass",     "Raro",       "Azul",    new Color32(0x91, 0xCB, 0xFF, 0xFF), 40,  1.4f),
        new Pez(3, "Lucio",          "Épico",      "Violeta", new Color32(0xD8, 0xB5, 0xFF, 0xFF), 60,  1.1f),
        new Pez(4, "Siluro gigante", "Legendario", "Dorado",  new Color32(0xFF, 0xE0, 0x9A, 0xFF), 100, 0.8f),
    };

    // Tabla 5: probabilidad de cada rareza por nivel (gris / verde / azul / violeta / dorado).
    static readonly float[][] ProbabilidadPorNivel =
    {
        new[] { 55f, 35f, 10f,  0f,  0f },
        new[] { 35f, 35f, 20f, 10f,  0f },
        new[] { 20f, 25f, 25f, 20f, 10f },
    };

    // ------------------------------------------------------------------ conexión con la tarea 5

    public static PescaPicada Instancia { get; private set; }

    /// <summary>Nivel actual (1-3). Solo se usa para sortear la rareza si no hay marcas.</summary>
    public static int Nivel = 1;

    /// <summary>Si la tarea 5 lo asigna, devuelve la rareza (0-4) del pez de una marca.</summary>
    public static Func<Transform, int> RarezaDeMarca;

    /// <summary>false para que no piquen peces (pausa, fin de nivel...).</summary>
    public static bool PermitirPicadas = true;

    /// <summary>
    /// true: solo pica si la boya cae en una marca, aunque en ese momento no haya ninguna en el agua.
    /// false (por defecto): sin marcas en el agua pica en cualquier sitio, para probar sin la tarea 5.
    /// </summary>
    public static bool SoloEnMarcas = false;

    public event Action<Pez> Picada;                      // el pez ha picado
    public event Action<Pez, Transform> PezCapturado;     // pez y marca (null si no había marca)
    public event Action<Pez, bool, Transform> PezEscapado; // pez, true si fue por recoger demasiado pronto, marca
    /// <summary>El pez de delante de la cara se va (a los 3 s o con el gatillo). Pez y dónde estaba.</summary>
    public event Action<Pez, Vector3> ExpositorCerrado;

    /// <summary>Marca en la que está pescando la boya ahora (null si ninguna). No conviene quitarla mientras tanto.</summary>
    public Transform MarcaActual => marcaActual;

    // Valores por defecto en cada carga de la escena Juego (también sin recargar el dominio al dar a Play).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ReiniciarEstaticos()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= AlCargarEscena;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += AlCargarEscena;
        AlCargarEscena(default, default);
    }

    static void AlCargarEscena(UnityEngine.SceneManagement.Scene escena, UnityEngine.SceneManagement.LoadSceneMode modo)
    {
        Nivel = 1;
        RarezaDeMarca = null;
        PermitirPicadas = true;
        SoloEnMarcas = false;
    }

    public enum Fase { SinPez, Esperando, Picando, Peleando }

    /// <summary>true si hay un pez picando o peleando (la tarea 5 deja terminarlo aunque se acabe el tiempo).</summary>
    public bool PezEnJuego => FaseActual == Fase.Picando || FaseActual == Fase.Peleando;

    /// <summary>Durante la pelea: tirones hechos y tirones que hacen falta (para quien quiera mostrarlo).</summary>
    public int TironesHechos { get; private set; }
    public int TironesNecesarios { get; private set; }
    /// <summary>Durante la pelea: true mientras el pez da una carrera (no hay que tirar), false si descansa.</summary>
    public bool PezTirando => FaseActual == Fase.Peleando && pezTirando;

    // Pelea por rareza (común ... legendario). 0 tirones = sale a la primera.
    static readonly int[] TironesPorRareza = { 0, 0, 3, 4, 6 };
    static readonly float[] DescansoPorRareza = { 0f, 0f, 1.7f, 1.4f, 1.15f };     // s para tirar
    static readonly Vector2[] CarreraPorRareza = { default, default, new Vector2(0.8f, 1.4f), new Vector2(1.0f, 1.8f), new Vector2(1.3f, 2.3f) };
    static readonly float[] VelocidadCarrera = { 0f, 0f, 1.1f, 1.5f, 2.1f };      // m/s que arrastra la boya
    // Medida del pez delante de la cara: el siluro gigante tiene que verse enorme.
    static readonly float[] TamanoPorRareza = { 0.32f, 0.42f, 0.58f, 0.85f, 1.55f };
    public Fase FaseActual { get; private set; } = Fase.SinPez;
    public Pez PezActual { get; private set; }

    [Header("Espera y ventana")]
    [SerializeField] Vector2 esperaPicada = new Vector2(2f, 6f);
    [Tooltip("Tolerancia (s) añadida a la ventana por lo que tarda en reconocerse el gesto.")]
    [SerializeField] float margenVentana = 0.15f;
    [Tooltip("Distancia (m) de la boya a una marca para pescar el pez de esa marca.")]
    [SerializeField] float radioMarca = 2.5f;

    [Header("Pez delante de la cara")]
    [SerializeField] float duracionExpositor = 3f;
    [SerializeField] float distanciaExpositor = 0.85f;
    [Tooltip("Medida máxima (m) del pez mostrado; los grandes se reducen para que quepan a la vista.")]
    [SerializeField] float tamanoExpositor = 0.55f;

    CanaPesca cana;
    Camera cabeza;
    CatalogoPeces catalogo;
    GameWorldUI ui;
    Transform raizEfectos;
    Material materialBase;

    Coroutine rutinaEspera;
    Coroutine rutinaVibracion;
    Coroutine rutinaAvisoUI;
    Transform marcaActual;
    float tiempoPicada;

    // Pelea con los peces grandes.
    Coroutine rutinaPelea;
    bool tironPendiente;
    bool pezTirando;           // true durante una carrera del pez
    float finTramo, duracionTramo;
    TextMeshPro avisoPelea;

    // Aviso de picada sobre la boya.
    TextMeshPro exclamacion;
    LineRenderer anilloTiempo;
    Material materialAnillo;
    Material materialOndas;
    static readonly Color ColorAviso = new Color(1f, 0.85f, 0.25f);
    static readonly Color ColorUrgente = new Color(1f, 0.38f, 0.28f);
    static readonly Color ColorTira = new Color(0.5f, 1f, 0.55f);

    // Expositor del pez capturado.
    GameObject expositor;
    Material materialHalo;
    Coroutine rutinaExpositor;

    AudioSource audioAgua;

    const int PuntosAnillo = 40;

    // ------------------------------------------------------------------ inicio

    void Awake()
    {
        Instancia = this;
        cana = GetComponent<CanaPesca>();
        var origin = FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
        cabeza = origin && origin.Camera ? origin.Camera : Camera.main;
        catalogo = Resources.Load<CatalogoPeces>("Pesca/CatalogoPeces");
        ui = FindFirstObjectByType<GameWorldUI>(FindObjectsInactive.Include);
        materialBase = Resources.Load<Material>("Pesca/Sedal");

        raizEfectos = new GameObject("Pesca (avisos y efectos)").transform;
        raizEfectos.SetParent(transform.parent, false);

        exclamacion = CrearTexto("Aviso picada", "!", new Color(1f, 0.85f, 0.25f), 4.2f);
        exclamacion.fontStyle = FontStyles.Bold;
        exclamacion.gameObject.SetActive(false);
        avisoPelea = CrearTexto("Aviso pelea", "", Color.white, 1.4f);
        avisoPelea.fontStyle = FontStyles.Bold;
        avisoPelea.gameObject.SetActive(false);

        materialAnillo = CrearMaterial(ColorAviso);
        anilloTiempo = CrearAnillo("Anillo tiempo picada", materialAnillo);
        materialOndas = CrearMaterial(new Color(0.85f, 0.95f, 1f));

        var go = new GameObject("Audio pesca");
        go.transform.SetParent(raizEfectos, false);
        audioAgua = go.AddComponent<AudioSource>();
        audioAgua.playOnAwake = false;
        audioAgua.spatialBlend = 1f;
        audioAgua.rolloffMode = AudioRolloffMode.Linear;
        audioAgua.minDistance = 2f;
        audioAgua.maxDistance = 45f;
        AudioJuego.Enrutar(audioAgua, AudioJuego.Canal.Efectos);
    }

    void OnEnable()
    {
        cana.BoyaEnAgua += AlCaerBoya;
        cana.Recogida += AlRecoger;
        cana.LanceCancelado += Cancelar;
        cana.GatilloPulsado += AlPulsarGatillo;
    }

    void OnDisable()
    {
        cana.BoyaEnAgua -= AlCaerBoya;
        cana.Recogida -= AlRecoger;
        cana.LanceCancelado -= Cancelar;
        cana.GatilloPulsado -= AlPulsarGatillo;
        Cancelar();
    }

    void OnDestroy()
    {
        if (Instancia == this) Instancia = null;
        if (materialAnillo) Destroy(materialAnillo);
        if (materialOndas) Destroy(materialOndas);
        if (materialHalo) Destroy(materialHalo);
        if (raizEfectos) Destroy(raizEfectos.gameObject);
    }

    // ------------------------------------------------------------------ ciclo de pesca

    void AlCaerBoya(Vector3 punto)
    {
        Cancelar();
        marcaActual = MarcaCercana(punto);
        // Con marcas en el agua (tarea 5) solo pica si la boya ha caído en una marca.
        bool hayPez = marcaActual || (!SoloEnMarcas && !HayMarcas());
        PezActual = hayPez ? Peces[ElegirRareza(marcaActual)] : null;
        FaseActual = hayPez ? Fase.Esperando : Fase.SinPez;
        rutinaEspera = StartCoroutine(hayPez ? Esperar() : AvisarSinPez());
    }

    IEnumerator Esperar()
    {
        float espera = UnityEngine.Random.Range(esperaPicada.x, esperaPicada.y);
        for (float t = 0f; t < espera || !PermitirPicadas; t += Time.deltaTime)
        {
            if (FaseActual != Fase.Esperando) yield break;
            yield return null;
        }
        Picar();
        rutinaEspera = null;
    }

    IEnumerator AvisarSinPez()
    {
        yield return new WaitForSeconds(esperaPicada.y);
        if (cana.EstadoActual == CanaPesca.Estado.EnAgua && FaseActual == Fase.SinPez)
            MostrarMensaje("Aquí no pica nada\n<size=70%>Lanza a una marca de color</size>", new Color(0.85f, 0.92f, 1f), cana.Boya.position);
        rutinaEspera = null;
    }

    void Picar()
    {
        FaseActual = Fase.Picando;
        tiempoPicada = Time.time;
        exclamacion.gameObject.SetActive(true);
        anilloTiempo.enabled = true;
        Sonar(cana.Boya.position, "picada", 1f);
        rutinaVibracion = StartCoroutine(VibrarPicada());
        StartCoroutine(OndasPicada());
        if (ui) { ui.ShowBite(); OcultarAvisoUI(PezActual.ventana + 1.5f); }
        Debug.Log($"PescaPicada: ha picado {PezActual.especie} ({PezActual.nombreRareza}), ventana {PezActual.ventana:F1} s.");
        Picada?.Invoke(PezActual);
    }

    const float FrecuenciaTirones = 7f; // rad/s: un tirón cada π/7 ≈ 0,45 s

    IEnumerator VibrarPicada()
    {
        // A tirones, al ritmo de los tirones de la boya, mientras dura la ventana. El primero más
        // marcado para que se note aunque se esté mirando a otro lado; después algo más suaves.
        cana.Vibrar(0.6f, 0.12f);
        yield return new WaitForSeconds(Mathf.PI * 0.5f / FrecuenciaTirones);
        while (FaseActual == Fase.Picando)
        {
            cana.Vibrar(0.4f, 0.07f);
            yield return new WaitForSeconds(Mathf.PI / FrecuenciaTirones);
        }
        rutinaVibracion = null;
    }

    IEnumerator OndasPicada()
    {
        // Ondas pequeñas alrededor de la boya mientras el pez tira.
        while (FaseActual == Fase.Picando)
        {
            StartCoroutine(Onda(cana.Boya.position, 0.7f, 0.6f, materialOndas));
            yield return new WaitForSeconds(0.32f);
        }
    }

    IEnumerator Onda(Vector3 centro, float radio, float duracion, Material material)
    {
        var lr = CrearAnillo("Onda picada", material);
        lr.enabled = true;
        Vector3 c = new Vector3(centro.x, cana.NivelAgua + 0.02f, centro.z);
        for (float t = 0f; t < 1f; t += Time.deltaTime / duracion)
        {
            Colocar(lr, c, Mathf.Lerp(0.06f, radio, t));
            lr.widthMultiplier = Mathf.Lerp(0.035f, 0f, t);
            yield return null;
        }
        Destroy(lr.gameObject);
    }

    void AlRecoger()
    {
        Vector3 boya = cana.Boya.position;
        switch (FaseActual)
        {
            case Fase.Esperando:
                Escapar(true, boya);
                break;
            case Fase.Picando:
                if (Time.time - tiempoPicada > PezActual.ventana + margenVentana) Escapar(false, boya);
                else if (TironesPorRareza[PezActual.rareza] > 0) EmpezarPelea(boya);
                else Capturar(boya);
                break;
            case Fase.Peleando:
                tironPendiente = true;
                break;
            default:
                Cancelar();
                break;
        }
    }

    void Capturar(Vector3 boya)
    {
        var pez = PezActual;
        var marca = marcaActual;
        Cancelar();
        Debug.Log($"PescaPicada: capturado {pez.especie} ({pez.puntos} puntos).");
        cana.Vibrar(1f, 0.35f);
        Sonar(boya, pez.rareza >= 2 ? "captura_rara" : "captura", 1f);
        StartCoroutine(Anillos(boya, pez.color));
        if (ui) { ui.ShowCapture(pez.especie, pez.nombreRareza, pez.puntos); OcultarAvisoUI(duracionExpositor + 0.5f); }
        MostrarPez(pez, boya);
        PezCapturado?.Invoke(pez, marca);
    }

    void Escapar(bool demasiadoPronto, Vector3 boya, string textoPelea = null)
    {
        var pez = PezActual;
        var marca = marcaActual;
        Cancelar();
        string texto = textoPelea ?? (demasiadoPronto ? "¡Demasiado pronto!" : "Se ha escapado");
        Debug.Log("PescaPicada: " + texto + (pez != null ? " (" + pez.especie + ")" : ""));
        cana.Vibrar(0.2f, 0.1f);
        Sonar(boya, "pez_escapa", 0.9f);
        MostrarMensaje(texto, new Color(1f, 0.66f, 0.57f), boya);
        if (ui)
        {
            ui.ShowEscaped(textoPelea != null ? "El pez se ha soltado durante la pelea."
                : demasiadoPronto ? "Has recogido antes de la picada." : "Has tardado demasiado en recoger.");
            OcultarAvisoUI(2.5f);
        }
        if (pez != null) PezEscapado?.Invoke(pez, demasiadoPronto, marca);
    }

    /// <summary>Corta la espera o la picada en curso (lance cancelado, caña soltada...).</summary>
    public void Cancelar()
    {
        if (rutinaEspera != null) { StopCoroutine(rutinaEspera); rutinaEspera = null; }
        if (rutinaVibracion != null) { StopCoroutine(rutinaVibracion); rutinaVibracion = null; }
        if (rutinaPelea != null) { StopCoroutine(rutinaPelea); rutinaPelea = null; }
        if (cana && FaseActual == Fase.Peleando) cana.TraerBoyaSinAviso();
        if (cana) cana.Enganchado = false;
        if (avisoPelea) avisoPelea.gameObject.SetActive(false);
        tironPendiente = false;
        TironesHechos = TironesNecesarios = 0;
        FaseActual = Fase.SinPez;
        PezActual = null;
        marcaActual = null;
        if (cana) cana.Hundimiento = 0f;
        if (exclamacion) exclamacion.gameObject.SetActive(false);
        if (anilloTiempo) anilloTiempo.enabled = false;
    }

    void Update()
    {
        if (FaseActual != Fase.Picando) return;
        float t = Time.time - tiempoPicada;
        if (t > PezActual.ventana + margenVentana)
        {
            // Se agota la ventana: el pez escapa aunque el jugador no recoja.
            Escapar(false, cana.Boya.position);
            return;
        }
        // La boya se hunde a tirones: casi siempre asoma y cada tirón la mete bajo el agua.
        cana.Hundimiento = 0.2f + 0.8f * Mathf.Pow(Mathf.Abs(Mathf.Sin(t * FrecuenciaTirones)), 3f);
    }

    void LateUpdate()
    {
        if (FaseActual == Fase.Peleando && cabeza) { DibujarPelea(); return; }
        if (FaseActual != Fase.Picando || !cabeza) return;
        Vector3 boya = cana.Boya.position;
        float distancia = Vector3.Distance(cabeza.transform.position, boya);
        float escala = Mathf.Max(1f, distancia * 0.35f);   // tamaño aparente parecido de cerca y de lejos

        exclamacion.transform.position = new Vector3(boya.x, cana.NivelAgua, boya.z) + Vector3.up * (0.35f * escala);
        MirarAlJugador(exclamacion.transform);
        // Aparece de golpe con un pequeño rebote y luego late.
        float desde = Time.time - tiempoPicada;
        float aparicion = desde < 0.25f ? Rebote(desde / 0.25f) : 1f;
        exclamacion.transform.localScale = Vector3.one * escala * aparicion * (1f + 0.12f * Mathf.Sin(Time.time * 14f));

        float restante = 1f - Mathf.Clamp01(desde / PezActual.ventana);
        // Amarillo al picar, rojo cuando se acaba el tiempo.
        Color c = Color.Lerp(ColorUrgente, ColorAviso, restante);
        exclamacion.color = c;
        if (materialAnillo.HasProperty("_BaseColor")) materialAnillo.SetColor("_BaseColor", c);
        materialAnillo.color = c;
        anilloTiempo.widthMultiplier = 0.035f * escala;
        Colocar(anilloTiempo, new Vector3(boya.x, cana.NivelAgua + 0.03f, boya.z), Mathf.Lerp(0.08f, 0.55f, restante) * escala);
    }

    // ------------------------------------------------------------------ pelea con los peces grandes

    void EmpezarPelea(Vector3 boya)
    {
        FaseActual = Fase.Peleando;
        cana.Enganchado = true;   // así la caña no trae la boya con este primer tirón
        if (rutinaVibracion != null) { StopCoroutine(rutinaVibracion); rutinaVibracion = null; }
        exclamacion.gameObject.SetActive(false);
        TironesNecesarios = TironesPorRareza[PezActual.rareza];
        TironesHechos = 0;
        tironPendiente = false;
        cana.Vibrar(0.9f, 0.25f);
        Sonar(boya, "pez_salto", 1f);
        MostrarMensaje(PezActual.rareza >= 4 ? "¡Es enorme!" : "¡Es grande!", PezActual.color, boya);
        Debug.Log($"PescaPicada: {PezActual.especie} enganchado, pelea de {TironesNecesarios} tirones.");
        rutinaPelea = StartCoroutine(Pelea());
    }

    IEnumerator Pelea()
    {
        int r = PezActual.rareza;
        int tensiones = 0, fallos = 0;
        yield return new WaitForSeconds(0.5f);
        while (TironesHechos < TironesNecesarios)
        {
            // Carrera: el pez tira y se aleja. Tirar ahora tensa el sedal.
            pezTirando = true;
            duracionTramo = UnityEngine.Random.Range(CarreraPorRareza[r].x, CarreraPorRareza[r].y);
            float lado = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            tironPendiente = false;
            cana.SonarCarrete("carrete_freno", 0.8f);
            float vibrar = 0f;
            for (float t = 0f; t < duracionTramo; t += Time.deltaTime)
            {
                if (!CanaPesca.PermitirPesca) { t -= Time.deltaTime; yield return null; continue; } // pausa
                finTramo = Time.time + (duracionTramo - t);
                ArrastrarBoya(VelocidadCarrera[r], lado, t);
                cana.Hundimiento = 0.75f + 0.25f * Mathf.Abs(Mathf.Sin(t * 11f));
                if ((vibrar -= Time.deltaTime) <= 0f) { cana.Vibrar(0.75f, 0.09f); vibrar = 0.16f; }
                if (tironPendiente)
                {
                    tironPendiente = false;
                    tensiones++;
                    cana.Vibrar(1f, 0.2f);
                    if (tensiones >= 2) { cana.SonarCarrete("sedal_roto", 1f); Escapar(false, cana.Boya.position, "¡Se ha roto el sedal!"); yield break; }
                    MostrarMensaje("¡Cuidado, el sedal!\n<size=70%>Espera a que se canse</size>", ColorUrgente, cana.Boya.position);
                }
                yield return null;
            }

            // Descanso: el pez se cansa un momento. Hay que tirar ahora.
            pezTirando = false;
            duracionTramo = DescansoPorRareza[r];
            tironPendiente = false;
            cana.Vibrar(0.35f, 0.06f);
            bool tiro = false;
            for (float t = 0f; t < duracionTramo; t += Time.deltaTime)
            {
                if (!CanaPesca.PermitirPesca) { t -= Time.deltaTime; yield return null; continue; }
                finTramo = Time.time + (duracionTramo - t);
                cana.Hundimiento = 0.3f + 0.1f * Mathf.Sin(t * 6f);
                if (tironPendiente) { tiro = true; break; }
                yield return null;
            }
            tironPendiente = false;
            if (tiro)
            {
                TironesHechos++;
                fallos = 0;
                AcercarBoya();
                cana.Vibrar(0.8f, 0.12f);
                cana.SonarCarrete("carrete_recoger", 0.6f);
                Sonar(cana.Boya.position, "movement_water_swish", 0.8f);
                StartCoroutine(Onda(cana.Boya.position, 1.1f, 0.6f, materialOndas));
            }
            else if (++fallos >= 2)
            {
                Escapar(false, cana.Boya.position, "Se ha soltado");
                yield break;
            }
        }
        // Sacado: la boya vuelve y el pez salta delante de la cara.
        rutinaPelea = null;
        Vector3 donde = cana.Boya.position;
        FaseActual = Fase.Picando;   // para que Cancelar (dentro de Capturar) no vuelva a traer la boya
        cana.TraerBoyaSinAviso();
        Capturar(donde);
    }

    // El pez arrastra la boya alejándose del jugador y hacia un lado.
    void ArrastrarBoya(float velocidad, float lado, float t)
    {
        Vector3 ojos = cabeza ? cabeza.transform.position : transform.position;
        Vector3 p = cana.PuntoAgua;
        Vector3 fuera = p - ojos; fuera.y = 0f;
        if (fuera.sqrMagnitude < 0.01f) return;
        fuera.Normalize();
        Vector3 lateral = Vector3.Cross(Vector3.up, fuera) * lado;
        // No se aleja más allá del alcance de la caña: ahí solo se mueve de lado.
        float lejos = Mathf.InverseLerp(cana.DistanciaMaxima - 2f, cana.DistanciaMaxima + 2f,
                                        Vector3.Distance(new Vector3(ojos.x, p.y, ojos.z), p));
        Vector3 dir = (fuera * (1f - lejos) * 0.8f + lateral * (0.6f + 0.4f * Mathf.Sin(t * 2f))).normalized;
        cana.MoverBoya(p + dir * velocidad * Time.deltaTime);
    }

    // Cada tirón bueno trae el pez hacia el barco.
    void AcercarBoya()
    {
        Vector3 ojos = cabeza ? cabeza.transform.position : transform.position;
        Vector3 p = cana.PuntoAgua;
        Vector3 hacia = new Vector3(ojos.x, p.y, ojos.z) - p;
        float d = hacia.magnitude;
        int quedan = Mathf.Max(1, TironesNecesarios - TironesHechos + 1);
        float paso = Mathf.Max(0f, d - 4f) / quedan;
        if (paso <= 0f || d < 0.01f) return;
        Vector3 destino = p + hacia / d * paso;
        // Si el barco está en medio, se acerca solo hasta donde haya agua.
        for (int i = 0; i < 6 && !cana.EsAgua(destino); i++) destino = Vector3.Lerp(p, destino, 0.6f);
        cana.MoverBoya(destino);
    }

    void DibujarPelea()
    {
        Vector3 boya = cana.Boya.position;
        float distancia = Vector3.Distance(cabeza.transform.position, boya);
        float escala = Mathf.Max(1f, distancia * 0.35f);
        float restante = duracionTramo > 0f ? Mathf.Clamp01((finTramo - Time.time) / duracionTramo) : 0f;
        Color c = pezTirando ? ColorUrgente : ColorTira;
        avisoPelea.gameObject.SetActive(true);
        avisoPelea.text = (pezTirando ? "¡AGUANTA!" : "¡TIRA!") + $"\n<size=55%>{TironesHechos} / {TironesNecesarios}</size>";
        avisoPelea.color = c;
        avisoPelea.transform.position = new Vector3(boya.x, cana.NivelAgua, boya.z) + Vector3.up * (0.55f * escala);
        avisoPelea.transform.localScale = Vector3.one * escala * (pezTirando ? 1f + 0.06f * Mathf.Sin(Time.time * 20f) : 1f);
        MirarAlJugador(avisoPelea.transform);
        // Anillo: en la carrera tiembla en rojo; en el descanso es verde y se cierra con el tiempo para tirar.
        anilloTiempo.enabled = true;
        if (materialAnillo.HasProperty("_BaseColor")) materialAnillo.SetColor("_BaseColor", c);
        materialAnillo.color = c;
        anilloTiempo.widthMultiplier = 0.04f * escala;
        float radio = pezTirando ? 0.6f + 0.05f * Mathf.Sin(Time.time * 25f) : Mathf.Lerp(0.1f, 0.6f, restante);
        Colocar(anilloTiempo, new Vector3(boya.x, cana.NivelAgua + 0.03f, boya.z), radio * escala);
    }

    float TamanoPez(Pez pez) =>
        TamanoPorRareza[Mathf.Clamp(pez.rareza, 0, TamanoPorRareza.Length - 1)] * tamanoExpositor / 0.55f;

    // ------------------------------------------------------------------ pez delante de la cara

    void MostrarPez(Pez pez, Vector3 desde)
    {
        if (rutinaExpositor != null) StopCoroutine(rutinaExpositor);
        QuitarExpositor();
        rutinaExpositor = StartCoroutine(Expositor(pez, desde));
    }

    void QuitarExpositor()
    {
        if (expositor) Destroy(expositor);
        if (materialHalo) Destroy(materialHalo);
        expositor = null;
        materialHalo = null;
    }

    IEnumerator Expositor(Pez pez, Vector3 desde)
    {
        // Sitio fijo en el mundo delante de la cara (no sigue a la cabeza: así no marea).
        Vector3 ojos = cabeza ? cabeza.transform.position : transform.position + Vector3.up;
        Vector3 delante = cabeza ? Vector3.ProjectOnPlane(cabeza.transform.forward, Vector3.up) : transform.forward;
        if (delante.sqrMagnitude < 0.01f) delante = Vector3.forward;
        delante.Normalize();
        // Si delante hay una pared (cabina, mástil...) el pez se acerca para no quedar metido dentro.
        // Los peces grandes se ponen algo más lejos y más bajos para que quepan enteros a la vista.
        float grande = Mathf.Max(0f, TamanoPez(pez) - 0.55f);
        float deseada = distanciaExpositor + grande * 0.75f;
        float distancia = Mathf.Max(0.5f, DistanciaLibre(ojos, delante, deseada + 0.3f) - 0.3f);
        Vector3 destino = ojos + delante * Mathf.Min(deseada, distancia) - Vector3.up * (0.04f + grande * 0.15f);

        expositor = new GameObject("Pez capturado: " + pez.especie);
        expositor.transform.SetParent(raizEfectos, true);
        var modelo = CrearModelo(pez);
        modelo.transform.SetParent(expositor.transform, false);
        // El pez se ve de lado (eje largo X) y las luces del prefab, en su lado -Z, quedan hacia el jugador.
        expositor.transform.rotation = Quaternion.LookRotation(delante, Vector3.up);

        var etiqueta = CrearTexto("Etiqueta pez",
            $"<b>{pez.especie}</b>\n<color=#{ColorUtility.ToHtmlStringRGB(pez.color)}>{pez.nombreRareza}</color>  ·  +{pez.puntos} puntos",
            Color.white, 0.32f);
        etiqueta.transform.SetParent(expositor.transform, false);

        // Halo del color de la rareza alrededor del pez (cabe entero aunque gire) y burbujas que suben.
        materialHalo = CrearMaterial(pez.color);
        float radioHalo = MedidaModelo(modelo) * 0.58f + 0.03f;
        var halo = CrearCirculo("Halo rareza", materialHalo, radioHalo, 64);
        halo.transform.SetParent(expositor.transform, false);
        float anchoHalo = pez.rareza >= 3 ? 0.012f : 0.008f;
        // Encima del halo: ahí no tapa ni la tapan los paneles del marcador, que quedan más abajo.
        etiqueta.transform.localPosition = Vector3.up * (radioHalo + 0.08f);
        var burbujas = new LineRenderer[6];
        for (int i = 0; i < burbujas.Length; i++)
        {
            burbujas[i] = CrearCirculo("Burbuja", materialHalo, Mathf.Lerp(0.008f, 0.016f, (i * 0.37f) % 1f), 12);
            burbujas[i].transform.SetParent(halo.transform, false);
        }

        // Salto desde el agua hasta delante de la cara.
        const float vuelo = 0.75f;
        Vector3 inicio = new Vector3(desde.x, cana.NivelAgua, desde.z);
        float altura = Mathf.Max(1.2f, destino.y - inicio.y + 0.8f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / vuelo)
        {
            float k = 1f - (1f - t) * (1f - t);          // frena al llegar
            Vector3 p = Vector3.Lerp(inicio, destino, k);
            p.y += altura * 4f * k * (1f - k) * 0.5f;
            expositor.transform.position = p;
            expositor.transform.localScale = Vector3.one * Mathf.Lerp(0.35f, 1f, k);
            etiqueta.gameObject.SetActive(t > 0.7f);
            MirarAlJugador(etiqueta.transform);
            halo.widthMultiplier = 0f;
            yield return null;
        }
        expositor.transform.position = destino;
        expositor.transform.localScale = Vector3.one;
        etiqueta.gameObject.SetActive(true);
        MirarAlJugador(etiqueta.transform);

        cerrarExpositor = false;
        for (float t = 0f; t < duracionExpositor && !cerrarExpositor; t += Time.deltaTime)
        {
            MirarAlJugador(etiqueta.transform);
            MirarAlJugador(halo.transform);
            // El halo se abre al llegar el pez y luego respira despacio.
            float abrir = Mathf.Clamp01(t / 0.3f);
            halo.transform.localScale = Vector3.one * (Rebote(abrir) * (1f + 0.04f * Mathf.Sin(t * 4f)));
            halo.widthMultiplier = anchoHalo * abrir;
            for (int i = 0; i < burbujas.Length; i++)
            {
                // Cada burbuja sube por el borde del halo y se apaga arriba.
                float k = (t * 0.6f + i / (float)burbujas.Length) % 1f;
                float lado = (i % 2 == 0 ? 1f : -1f) * (0.75f + 0.2f * Mathf.Sin(i * 2.3f + t * 2f));
                burbujas[i].transform.localPosition = new Vector3(lado * radioHalo, Mathf.Lerp(-0.8f, 0.9f, k) * radioHalo, 0f);
                burbujas[i].widthMultiplier = 0.004f * abrir * Mathf.Sin(k * Mathf.PI);
            }
            yield return null;
        }

        // Se encoge y desaparece. Aviso para quien quiera seguir el pez (por ejemplo, el cubo de capturas).
        if (expositor) ExpositorCerrado?.Invoke(pez, expositor.transform.position);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.25f)
        {
            if (!expositor) { QuitarExpositor(); yield break; }
            expositor.transform.localScale = Vector3.one * (1f - t);
            yield return null;
        }
        QuitarExpositor();
        rutinaExpositor = null;
    }

    // Círculo en el plano XY local (se orienta con su transform hacia el jugador).
    static LineRenderer CrearCirculo(string nombre, Material material, float radio, int puntos)
    {
        var go = new GameObject(nombre);
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.positionCount = puntos;
        lr.alignment = LineAlignment.TransformZ;
        lr.numCornerVertices = 2;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.sharedMaterial = material;
        for (int i = 0; i < puntos; i++)
        {
            float a = i * Mathf.PI * 2f / puntos;
            lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radio, Mathf.Sin(a) * radio, 0f));
        }
        lr.widthMultiplier = 0f;
        return lr;
    }

    // 0 -> 1 pasando un poco de 1 (efecto de aparición).
    static float Rebote(float t)
    {
        t = Mathf.Clamp01(t);
        const float s = 1.7f;
        float u = t - 1f;
        return 1f + (s + 1f) * u * u * u + s * u * u;
    }

    bool cerrarExpositor;

    void AlPulsarGatillo()
    {
        // Gatillo con el pez a la vista: se cierra (tras el salto, para no cerrarlo sin querer).
        if (expositor && expositor.transform.localScale.x >= 0.99f) cerrarExpositor = true;
    }

    GameObject CrearModelo(Pez pez)
    {
        var prefab = catalogo ? catalogo.Expositor(pez.rareza) : null;
        GameObject modelo;
        if (prefab)
        {
            modelo = Instantiate(prefab);
            var ex = modelo.GetComponent<PezExpositor>();
            if (ex)
            {
                ex.gradosPorSegundo = 50f;
                ex.tamanoMaximo = TamanoPez(pez);
                ex.AplicarTamano();
            }
        }
        else
        {
            // Sin catálogo: un pez provisional del color de la rareza.
            modelo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(modelo.GetComponent<Collider>());
            modelo.transform.localScale = new Vector3(0.12f, 0.15f, 0.06f);
            modelo.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            modelo.GetComponent<Renderer>().material.color = pez.color;
            modelo.AddComponent<PezExpositor>().gradosPorSegundo = 50f;
        }
        foreach (var c in modelo.GetComponentsInChildren<Collider>()) c.enabled = false;
        return modelo;
    }

    readonly RaycastHit[] impactosExpositor = new RaycastHit[16];

    // Distancia hasta el primer obstáculo delante de los ojos, sin contar al jugador ni la caña.
    float DistanciaLibre(Vector3 desde, Vector3 direccion, float maximo)
    {
        var origen = cabeza ? cabeza.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() : null;
        Transform jugador = origen ? origen.transform : null;
        float libre = maximo;
        int n = Physics.RaycastNonAlloc(desde, direccion, impactosExpositor, maximo, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var t = impactosExpositor[i].collider.transform;
            if (t.IsChildOf(transform) || (jugador && t.IsChildOf(jugador)) || (cana.Boya && t.IsChildOf(cana.Boya))) continue;
            libre = Mathf.Min(libre, impactosExpositor[i].distance);
        }
        return libre;
    }

    // Medida mayor del pez (su largo), para que el halo lo rodee entero mientras gira.
    static float MedidaModelo(GameObject modelo)
    {
        var rs = modelo.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return 0.3f;
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return Mathf.Max(b.size.x, b.size.y, b.size.z);
    }

    // ------------------------------------------------------------------ mensajes y efectos

    void MostrarMensaje(string texto, Color color, Vector3 boya)
    {
        StartCoroutine(Mensaje(texto, color, new Vector3(boya.x, cana.NivelAgua, boya.z)));
    }

    IEnumerator Mensaje(string texto, Color color, Vector3 punto)
    {
        var t = CrearTexto("Mensaje pesca", texto, color, 1f);
        const float dur = 2.2f;
        for (float k = 0f; k < 1f; k += Time.deltaTime / dur)
        {
            float distancia = cabeza ? Vector3.Distance(cabeza.transform.position, punto) : 5f;
            float escala = Mathf.Max(1f, distancia * 0.35f);
            t.transform.position = punto + Vector3.up * ((0.45f + k * 0.25f) * escala);
            t.transform.localScale = Vector3.one * escala;
            MirarAlJugador(t.transform);
            t.alpha = k < 0.75f ? 1f : 1f - (k - 0.75f) / 0.25f;
            yield return null;
        }
        Destroy(t.gameObject);
    }

    IEnumerator Anillos(Vector3 centro, Color color)
    {
        // Anillos del color de la rareza al sacar el pez.
        var mat = CrearMaterial(color);
        var a = CrearAnillo("Anillos captura", mat);
        var b = CrearAnillo("Anillos captura", mat);
        a.enabled = b.enabled = true;
        Vector3 c = new Vector3(centro.x, cana.NivelAgua + 0.03f, centro.z);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.1f)
        {
            Colocar(a, c, Mathf.Lerp(0.1f, 2.0f, t));
            Colocar(b, c, Mathf.Lerp(0.1f, 2.0f, Mathf.Max(0f, t - 0.25f) / 0.75f));
            a.widthMultiplier = Mathf.Lerp(0.09f, 0f, t);
            b.widthMultiplier = Mathf.Lerp(0.07f, 0f, t);
            yield return null;
        }
        Destroy(a.gameObject);
        Destroy(b.gameObject);
        Destroy(mat);
    }

    void OcultarAvisoUI(float segundos)
    {
        if (rutinaAvisoUI != null) StopCoroutine(rutinaAvisoUI);
        rutinaAvisoUI = StartCoroutine(OcultarAvisoTras(segundos));
    }

    IEnumerator OcultarAvisoTras(float segundos)
    {
        yield return new WaitForSeconds(segundos);
        if (ui) ui.HideNotice();
        rutinaAvisoUI = null;
    }

    void Sonar(Vector3 punto, string clip, float volumen)
    {
        var c = Resources.Load<AudioClip>("SereneLakeAudio/" + clip);
        if (!c) return;
        audioAgua.transform.position = punto;
        audioAgua.PlayOneShot(c, volumen);
    }

    // ------------------------------------------------------------------ utilidades

    int ElegirRareza(Transform marca)
    {
        if (marca && RarezaDeMarca != null)
            return Mathf.Clamp(RarezaDeMarca(marca), 0, Peces.Length - 1);
        var p = ProbabilidadPorNivel[Mathf.Clamp(Nivel, 1, ProbabilidadPorNivel.Length) - 1];
        float total = 0f;
        foreach (var x in p) total += x;
        float r = UnityEngine.Random.value * total;
        for (int i = 0; i < p.Length; i++)
        {
            if (r < p[i]) return i;
            r -= p[i];
        }
        return 0;
    }

    // Las marcas destruidas (por ejemplo al reiniciar el nivel) no cuentan.
    static bool HayMarcas()
    {
        foreach (var m in CanaPesca.Marcas)
            if (m && m.gameObject.activeInHierarchy) return true;
        return false;
    }

    Transform MarcaCercana(Vector3 punto)
    {
        Transform mejor = null;
        float mejorDist = radioMarca;
        foreach (var m in CanaPesca.Marcas)
        {
            if (!m || !m.gameObject.activeInHierarchy) continue;
            Vector3 d = m.position - punto; d.y = 0f;
            if (d.magnitude <= mejorDist) { mejorDist = d.magnitude; mejor = m; }
        }
        return mejor;
    }

    void MirarAlJugador(Transform t)
    {
        if (!cabeza) return;
        // Un TextMeshPro se lee de frente cuando su eje Z apunta en contra del observador.
        Vector3 d = t.position - cabeza.transform.position;
        d.y = 0f;
        if (d.sqrMagnitude > 0.0001f) t.rotation = Quaternion.LookRotation(d, Vector3.up);
    }

    TextMeshPro CrearTexto(string nombre, string texto, Color color, float tamano)
    {
        var go = new GameObject(nombre);
        go.transform.SetParent(raizEfectos, false);
        var t = go.AddComponent<TextMeshPro>();
        if (TMP_Settings.defaultFontAsset) t.font = TMP_Settings.defaultFontAsset;
        t.text = texto;
        t.fontSize = tamano;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.rectTransform.sizeDelta = new Vector2(4f, 1f);
        t.outlineColor = new Color(0.02f, 0.05f, 0.08f, 1f);
        t.outlineWidth = 0.22f;
        // Por encima de los paneles del mundo (marcador, avisos), que se dibujan después del texto.
        t.renderer.sortingOrder = 100;
        return t;
    }

    LineRenderer CrearAnillo(string nombre, Material material)
    {
        var go = new GameObject(nombre);
        go.transform.SetParent(raizEfectos, false);
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.loop = true;
        lr.positionCount = PuntosAnillo;
        lr.alignment = LineAlignment.TransformZ;
        lr.numCornerVertices = 2;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.sharedMaterial = material;
        lr.enabled = false;
        return lr;
    }

    static void Colocar(LineRenderer lr, Vector3 centro, float radio)
    {
        for (int i = 0; i < PuntosAnillo; i++)
        {
            float a = i * Mathf.PI * 2f / PuntosAnillo;
            lr.SetPosition(i, centro + new Vector3(Mathf.Cos(a) * radio, 0f, Mathf.Sin(a) * radio));
        }
    }

    Material CrearMaterial(Color color)
    {
        Material m;
        if (materialBase) m = new Material(materialBase);
        else
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader) return null;
            m = new Material(shader);
        }
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        m.color = color;
        return m;
    }
}
