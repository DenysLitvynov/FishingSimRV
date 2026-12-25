using System;
using System.Collections.Generic;
using System.Globalization;
using FishingRV.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Tarea 5 (Sprint 3B): lógica del juego.
// - Tres niveles con tiempo y puntuación objetivo (Tabla 5 del documento de diseño).
// - Marcas de colores en el agua: de 1 a 3 a la vez alrededor del jugador, al alcance de la caña,
//   con la probabilidad de color de cada nivel. Cada una dura unos 15 s si no se lanza a ella.
// - El pez de cada marca es el de su color (Tabla 4): PescaPicada pregunta la rareza a esta clase.
// - Suma los puntos de cada captura, lleva el tiempo y decide si se pasa o se repite el nivel.
// - Pausa con el botón de menú del mando (o el botón del marcador) y reinicio del nivel sin recargar la escena.
// La interfaz de la tarea 7 (GameWorldUI y PauseMenuWorldUI) solo muestra lo que se le pasa desde aquí.
// Se monta sola al cargar la escena Juego: no hace falta tocar la escena.
[DisallowMultipleComponent]
public sealed class PartidaPesca : MonoBehaviour
{
    [Serializable]
    public sealed class Nivel
    {
        public float duracion;        // segundos
        public int objetivo;          // puntos para pasar de nivel
        public float[] probabilidad;  // gris, verde, azul, violeta, dorado (en %)
    }

    public enum Estado { Preparando, Jugando, Descuento, Pausa, FinNivel }

    // ------------------------------------------------------------------ datos para la interfaz (tarea 7)

    public static PartidaPesca Instancia { get; private set; }

    public Estado EstadoActual { get; private set; } = Estado.Preparando;
    public int NivelActual { get; private set; } = 1;
    public int NumeroNiveles => niveles.Length;
    /// <summary>Puntos conseguidos en el nivel actual (los que cuentan para el objetivo).</summary>
    public int Puntos { get; private set; }
    /// <summary>Puntos de los niveles ya superados más los del nivel actual.</summary>
    public int PuntosTotales => puntosAcumulados + Puntos;
    public int Objetivo => NivelDatos.objetivo;
    public float TiempoRestante { get; private set; }
    public string TiempoTexto => FormatearTiempo(TiempoRestante);
    public bool UltimoNivelSuperado { get; private set; }
    public int Record { get; private set; }
    /// <summary>Capturas del nivel actual por rareza (0 común ... 4 legendario).</summary>
    public IReadOnlyList<int> CapturasNivel => capturasNivel;
    /// <summary>Capturas de toda la partida por rareza.</summary>
    public IReadOnlyList<int> CapturasPartida => capturasPartida;
    public IReadOnlyList<MarcaPesca> Marcas => marcas;

    /// <summary>Cambia algo de lo que muestra el marcador (puntos, nivel o el segundo del reloj).</summary>
    public event Action Cambio;
    public event Action<int> NivelEmpezado;            // número de nivel
    public event Action<int, bool> NivelTerminado;      // número de nivel, superado
    public event Action<bool> PausaCambiada;
    public event Action<MarcaPesca> MarcaAparecida;

    // ------------------------------------------------------------------ ajustes

    [Header("Niveles (Tabla 5, valores iniciales a ajustar en las pruebas)")]
    [SerializeField] Nivel[] niveles =
    {
        new Nivel { duracion = 180f, objetivo = 100, probabilidad = new[] { 55f, 35f, 10f,  0f,  0f } },
        new Nivel { duracion = 180f, objetivo = 180, probabilidad = new[] { 35f, 35f, 20f, 10f,  0f } },
        new Nivel { duracion = 240f, objetivo = 350, probabilidad = new[] { 20f, 25f, 25f, 20f, 10f } },
    };

    [Header("Marcas")]
    [SerializeField, Range(1, 3)] int minimoMarcas = 1;
    [SerializeField, Range(1, 3)] int maximoMarcas = 3;
    [SerializeField] float duracionMarca = 15f;
    [Tooltip("Espera (s) entre que se va una marca y aparece otra.")]
    [SerializeField] Vector2 esperaNuevaMarca = new Vector2(1.5f, 4f);
    [Tooltip("Distancia (m) desde el jugador. Se ajusta al alcance de la caña.")]
    [SerializeField] Vector2 distanciaMarcas = new Vector2(9f, 19f);
    [Tooltip("Metros más lejos por cada grado de rareza: los peces valiosos aparecen más lejos.")]
    [SerializeField] float lejaniaPorRareza = 1.2f;
    [SerializeField] float separacionMarcas = 5f;

    [Header("Ritmo")]
    [Tooltip("Segundos entre el aviso de inicio de nivel y el primer momento en que se puede pescar.")]
    [SerializeField] float preparacion = 4f;
    [Tooltip("Si se acaba el tiempo con el pez picando, se espera hasta este tiempo para que se pueda sacar.")]
    [SerializeField] float descuentoMaximo = 2.5f;
    [Tooltip("Lo mismo con un pez grande peleando, que tarda más en salir.")]
    [SerializeField] float descuentoPelea = 25f;

    const string NombreEscena = "Juego";
    const string ClaveRecord = "FishingSimRV.Record";

    Nivel NivelDatos => niveles[Mathf.Clamp(NivelActual, 1, niveles.Length) - 1];

    GameWorldUI ui;
    PauseMenuWorldUI menuPausa;
    JuegoRVController controlEscena;
    CanaPesca cana;
    PescaPicada picada;
    Camera cabeza;
    Transform raizMarcas;
    AudioSource audio2D;
    AudioSource audioMarcas;
    InputAction accionPausa;

    readonly List<MarcaPesca> marcas = new List<MarcaPesca>();
    readonly int[] capturasNivel = new int[5];
    readonly int[] capturasPartida = new int[5];
    int puntosAcumulados;        // de los niveles superados
    int puntosAntesDelNivel;     // para volver a ellos al repetir el nivel
    float tiempoPreparacion;
    float tiempoDescuento;
    bool descuentoDePelea;
    float continuarSolo = -1f;    // sin panel de fin de nivel: segundos para seguir solo
    float esperaMarca;
    int marcasDeseadas;
    int ultimoSegundo = -1;
    bool objetivoAvisado;
    bool avisoTiempoDado;
    Estado estadoAntesDePausa;

    // Aviso grande en el mundo (inicio de nivel, objetivo conseguido, poco tiempo).
    TextMeshPro avisoTitulo;
    TextMeshPro avisoDetalle;
    float avisoHasta;
    float avisoDesde;

    // ------------------------------------------------------------------ montaje automático

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Registrar()
    {
        SceneManager.sceneLoaded -= AlCargarEscena;
        SceneManager.sceneLoaded += AlCargarEscena;
    }

    static void AlCargarEscena(Scene escena, LoadSceneMode modo)
    {
        if (escena.name != NombreEscena || Instancia) return;
        var go = new GameObject("Partida de pesca");
        SceneManager.MoveGameObjectToScene(go, escena);
        go.AddComponent<PartidaPesca>();
    }

    void Awake()
    {
        Instancia = this;
        Record = PlayerPrefs.GetInt(ClaveRecord, 0);
#if UNITY_EDITOR
        // El objeto de prueba de la interfaz (solo editor) respondería a los mismos botones.
        foreach (var mock in FindObjectsByType<GameUIMockTester>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            mock.enabled = false;
#endif
    }

    void Start()
    {
        // En Start: CanaPesca, PescaPicada y la escena ya están montadas.
        ui = FindFirstObjectByType<GameWorldUI>(FindObjectsInactive.Include);
        menuPausa = FindFirstObjectByType<PauseMenuWorldUI>(FindObjectsInactive.Include);
        controlEscena = FindFirstObjectByType<JuegoRVController>();
        cana = CanaPesca.Instancia;
        picada = PescaPicada.Instancia;
        var origin = FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
        cabeza = origin && origin.Camera ? origin.Camera : Camera.main;
        if (!cana || !picada) Debug.LogWarning("PartidaPesca: no encuentro la caña (CanaPesca/PescaPicada); el juego sigue sin pesca.");

        raizMarcas = new GameObject("Marcas de pesca").transform;
        raizMarcas.SetParent(transform, false);
        audio2D = gameObject.AddComponent<AudioSource>();
        audio2D.playOnAwake = false;
        audio2D.spatialBlend = 0f;
        AudioJuego.Enrutar(audio2D, AudioJuego.Canal.Efectos);
        var go = new GameObject("Audio marcas");
        go.transform.SetParent(transform, false);
        audioMarcas = go.AddComponent<AudioSource>();
        audioMarcas.playOnAwake = false;
        audioMarcas.spatialBlend = 1f;
        audioMarcas.rolloffMode = AudioRolloffMode.Linear;
        audioMarcas.minDistance = 3f;
        audioMarcas.maxDistance = 40f;
        AudioJuego.Enrutar(audioMarcas, AudioJuego.Canal.Efectos);

        PescaPicada.SoloEnMarcas = true;
        PescaPicada.RarezaDeMarca = RarezaDeMarca;
        if (picada)
        {
            picada.PezCapturado += AlCapturar;
            picada.PezEscapado += AlEscapar;
        }
        ConectarInterfaz();
        CrearAccionPausa();
        CrearAviso();
        EmpezarNivel(1);
    }

    void OnDestroy()
    {
        if (Instancia == this) Instancia = null;
        if (picada)
        {
            picada.PezCapturado -= AlCapturar;
            picada.PezEscapado -= AlEscapar;
        }
        if (accionPausa != null)
        {
            accionPausa.performed -= AlPulsarPausa;
            accionPausa.Dispose();
        }
        if (ui)
        {
            ui.NextLevelRequested.RemoveListener(SiguienteNivel);
            ui.RetryRequested.RemoveListener(ReiniciarNivel);
        }
        if (menuPausa)
        {
            menuPausa.PauseRequested.RemoveListener(Pausar);
            menuPausa.ResumeRequested.RemoveListener(Reanudar);
            menuPausa.RestartRequested.RemoveListener(ReiniciarNivel);
        }
        // Al salir de la escena no deben quedar la pesca ni las picadas bloqueadas.
        CanaPesca.PermitirPesca = true;
        PescaPicada.PermitirPicadas = true;
        if (PescaPicada.RarezaDeMarca == RarezaDeMarca) PescaPicada.RarezaDeMarca = null;
    }

    void ConectarInterfaz()
    {
        if (ui)
        {
            ui.NextLevelRequested.AddListener(SiguienteNivel);
            ui.RetryRequested.AddListener(ReiniciarNivel);
        }
        if (menuPausa)
        {
            menuPausa.PauseRequested.AddListener(Pausar);
            menuPausa.ResumeRequested.AddListener(Reanudar);
            // En la escena «Reiniciar» recarga la escena entera (y volvería al nivel 1).
            // Se reinicia solo el nivel actual, sin recargar.
            var reiniciar = menuPausa.RestartRequested;
            for (int i = 0; i < reiniciar.GetPersistentEventCount(); i++)
                if (reiniciar.GetPersistentMethodName(i) == "RestartGame")
                    reiniciar.SetPersistentListenerState(i, UnityEventCallState.Off);
            reiniciar.AddListener(ReiniciarNivel);
            // Salir: la escena ya lo conecta a JuegoRVController.ReturnToMenu. Si faltara, se hace aquí.
            if (menuPausa.ExitRequested.GetPersistentEventCount() == 0) menuPausa.ExitRequested.AddListener(VolverAlMenu);
        }
        if (ui && ui.MenuRequested.GetPersistentEventCount() == 0) ui.MenuRequested.AddListener(VolverAlMenu);
    }

    void CrearAccionPausa()
    {
        // Botón de menú de cualquiera de los dos mandos (Vive y demás mandos OpenXR). P en el teclado para el editor.
        accionPausa = new InputAction("Pausa", InputActionType.Button);
        accionPausa.AddBinding("<XRController>{LeftHand}/{MenuButton}");
        accionPausa.AddBinding("<XRController>{RightHand}/{MenuButton}");
        accionPausa.AddBinding("<Keyboard>/p");
        accionPausa.performed += AlPulsarPausa;
        accionPausa.Enable();
    }

    void AlPulsarPausa(InputAction.CallbackContext contexto)
    {
        if (EstadoActual == Estado.FinNivel) return;
        if (menuPausa) menuPausa.RequestToggle();
        else if (EstadoActual == Estado.Pausa) Reanudar();
        else Pausar();
    }

    // ------------------------------------------------------------------ niveles

    void EmpezarNivel(int nivel)
    {
        continuarSolo = -1f;
        QuitarMarcas();
        if (cana) cana.RecogerBoya();
        if (picada) picada.Cancelar();
        if (ui) { ui.HideLevelEnd(); ui.HideNotice(); }

        NivelActual = Mathf.Clamp(nivel, 1, niveles.Length);
        Puntos = 0;
        Array.Clear(capturasNivel, 0, capturasNivel.Length);
        puntosAntesDelNivel = puntosAcumulados;
        TiempoRestante = NivelDatos.duracion;
        tiempoPreparacion = preparacion;
        objetivoAvisado = false;
        avisoTiempoDado = false;
        ultimoSegundo = -1;
        EstadoActual = Estado.Preparando;
        PescaPicada.Nivel = NivelActual;
        CanaPesca.PermitirPesca = false;
        PescaPicada.PermitirPicadas = false;

        MostrarAviso($"Nivel {NivelActual}",
            $"Consigue <b>{Objetivo} puntos</b> en {FormatearTiempo(NivelDatos.duracion)}\n<size=75%>Lanza la caña a las marcas de colores</size>",
            new Color(1f, 0.9f, 0.55f), preparacion + 1f);
        Sonar("nivel_inicio", 0.6f);
        ActualizarMarcador(true);
        Debug.Log($"PartidaPesca: empieza el nivel {NivelActual} (objetivo {Objetivo}, {NivelDatos.duracion:F0} s).");
        NivelEmpezado?.Invoke(NivelActual);
    }

    void Update()
    {
        switch (EstadoActual)
        {
            case Estado.Preparando:
                tiempoPreparacion -= Time.deltaTime;
                if (tiempoPreparacion <= 0f) EmpezarAPescar();
                break;

            case Estado.Jugando:
                TiempoRestante = Mathf.Max(0f, TiempoRestante - Time.deltaTime);
                GestionarMarcas();
                AvisosDeTiempo();
                if (TiempoRestante <= 0f)
                {
                    // Si el pez está picando justo al acabar, se le deja sacarlo.
                    if (picada && picada.PezEnJuego)
                    {
                        EstadoActual = Estado.Descuento;
                        descuentoDePelea = picada.FaseActual == PescaPicada.Fase.Peleando;
                        tiempoDescuento = descuentoDePelea ? descuentoPelea : descuentoMaximo;
                        PescaPicada.PermitirPicadas = false;
                    }
                    else TerminarNivel();
                }
                break;

            case Estado.FinNivel:
                if (continuarSolo > 0f && (continuarSolo -= Time.deltaTime) <= 0f)
                {
                    continuarSolo = -1f;
                    if (UltimoNivelSuperado) SiguienteNivel();
                    else ReiniciarNivel();
                }
                break;

            case Estado.Descuento:
                // Si el pez que picaba resulta ser grande y empieza la pelea, se le da más tiempo.
                if (!descuentoDePelea && picada && picada.FaseActual == PescaPicada.Fase.Peleando)
                {
                    descuentoDePelea = true;
                    tiempoDescuento = descuentoPelea;
                }
                tiempoDescuento -= Time.deltaTime;
                if (tiempoDescuento <= 0f || !picada || !picada.PezEnJuego) TerminarNivel();
                break;
        }
        ActualizarMarcador(false);
        ActualizarAviso();
    }

    void EmpezarAPescar()
    {
        EstadoActual = Estado.Jugando;
        CanaPesca.PermitirPesca = true;
        PescaPicada.PermitirPicadas = true;
        marcasDeseadas = Mathf.Clamp(2, minimoMarcas, maximoMarcas);
        esperaMarca = 0f;
        // Dos marcas para empezar, una tras otra.
        CrearMarca();
        esperaMarca = 0.8f;
    }

    void AvisosDeTiempo()
    {
        if (!avisoTiempoDado && TiempoRestante <= 30f && NivelDatos.duracion > 45f)
        {
            avisoTiempoDado = true;
            string falta = Puntos >= Objetivo ? "¡Objetivo conseguido! Sigue sumando" : $"Te faltan {Objetivo - Puntos} puntos";
            MostrarAviso("¡Quedan 30 segundos!", falta, new Color(1f, 0.72f, 0.45f), 3f);
            Sonar("aviso_tiempo", 0.5f);
        }
        int segundo = Mathf.CeilToInt(TiempoRestante);
        if (segundo != ultimoSegundo && segundo <= 5 && segundo > 0) Sonar("cuenta_atras", 0.6f);
    }

    void TerminarNivel()
    {
        EstadoActual = Estado.FinNivel;
        CanaPesca.PermitirPesca = false;
        PescaPicada.PermitirPicadas = false;
        if (cana) cana.RecogerBoya();
        if (picada) picada.Cancelar();
        QuitarMarcas();
        OcultarAviso();
        TiempoRestante = 0f;

        bool superado = Puntos >= Objetivo;
        bool ultimo = NivelActual >= niveles.Length;
        UltimoNivelSuperado = superado;
        if (superado)
        {
            puntosAcumulados += Puntos;
            Puntos = 0;
        }
        int total = superado ? puntosAcumulados : puntosAcumulados + Puntos;
        bool nuevoRecord = total > Record;
        if (nuevoRecord)
        {
            Record = total;
            PlayerPrefs.SetInt(ClaveRecord, Record);
            PlayerPrefs.Save();
        }

        int puntosNivel = superado ? puntosAcumulados - puntosAntesDelNivel : Puntos;
        string capturas = ResumenCapturas(capturasNivel, HayPanelFinNivel);
        string titulo, detalle;
        if (superado && ultimo)
        {
            titulo = "¡Has completado el juego!";
            detalle = $"Puntos del nivel: {puntosNivel} / {Objetivo}\nPuntos totales: <b>{total}</b>"
                    + (nuevoRecord ? "  ·  ¡Nuevo récord!" : $"  ·  Récord: {Record}")
                    + "\n" + ResumenCapturas(capturasPartida, HayPanelFinNivel);
        }
        else if (superado)
        {
            titulo = "¡Nivel superado!";
            detalle = $"Puntos: <b>{puntosNivel}</b> / {Objetivo}\n{capturas}\nTotal: {total}";
        }
        else
        {
            titulo = "Inténtalo otra vez";
            detalle = $"Puntos: <b>{puntosNivel}</b> / {Objetivo}\nTe han faltado {Objetivo - puntosNivel} puntos\n{capturas}";
        }
        if (HayPanelFinNivel) ui.ShowLevelEnd(titulo, detalle, superado && !ultimo, true);
        else
        {
            // Sin el marcador de la tarea 7 (se va a sustituir): el resultado sale delante del jugador
            // y la partida sigue sola, al siguiente nivel o repitiendo este.
            bool sigue = !(superado && ultimo);
            MostrarAviso(titulo, detalle + (sigue ? (superado ? "\n<size=70%>El siguiente nivel empieza enseguida</size>"
                                                                : "\n<size=70%>El nivel vuelve a empezar enseguida</size>") : ""),
                         superado ? new Color(1f, 0.9f, 0.55f) : new Color(1f, 0.72f, 0.6f), sigue ? 8f : 15f);
            continuarSolo = sigue ? 8.5f : -1f;
        }
        Sonar(superado ? "nivel_superado" : "nivel_fallado", 0.7f);
        if (cana && cana.Agarrada) cana.Vibrar(superado ? 0.8f : 0.3f, superado ? 0.3f : 0.15f);
        ActualizarMarcador(true);
        Debug.Log($"PartidaPesca: fin del nivel {NivelActual}, {(superado ? "superado" : "no superado")} ({puntosNivel}/{Objetivo}). Total {total}.");
        NivelTerminado?.Invoke(NivelActual, superado);
    }

    // El panel de fin de nivel es del marcador de la tarea 7. Si se quita o se desactiva, la partida sigue sin él.
    bool HayPanelFinNivel => ui && ui.gameObject.activeInHierarchy;

    static string ResumenCapturas(int[] capturas, bool fondoClaro = true)
    {
        int total = 0;
        foreach (var c in capturas) total += c;
        if (total == 0) return "Sin capturas";
        var partes = new List<string>();
        for (int i = capturas.Length - 1; i >= 0; i--)
            if (capturas[i] > 0)
            {
                // Más oscuro que el color de la rareza: el panel es claro y los tonos pastel no se leerían.
                // Sin el panel (texto sobre el paisaje) se usa el color de la rareza tal cual.
                Color c = fondoClaro ? Color.Lerp(PescaPicada.Peces[i].color, Color.black, i == 0 ? 0.6f : 0.45f)
                                     : PescaPicada.Peces[i].color;
                partes.Add($"<color=#{ColorUtility.ToHtmlStringRGB(c)}>{capturas[i]} {PescaPicada.Peces[i].especie}</color>");
            }
        return "Capturas: " + string.Join(", ", partes);
    }

    // ------------------------------------------------------------------ peticiones de la interfaz

    /// <summary>Siguiente nivel (solo tras superar uno que no sea el último).</summary>
    public void SiguienteNivel()
    {
        if (EstadoActual != Estado.FinNivel || !UltimoNivelSuperado || NivelActual >= niveles.Length) return;
        EmpezarNivel(NivelActual + 1);
    }

    /// <summary>Repite el nivel actual desde el principio (desde la pausa o el fin de nivel).</summary>
    public void ReiniciarNivel()
    {
        if (menuPausa && menuPausa.IsPaused) menuPausa.SetPaused(false);
        if (EstadoActual == Estado.Pausa) PausaCambiada?.Invoke(false);
        // Los puntos y las capturas de este nivel no cuentan: se juega otra vez desde cero.
        puntosAcumulados = puntosAntesDelNivel;
        for (int i = 0; i < capturasPartida.Length; i++) capturasPartida[i] -= capturasNivel[i];
        EmpezarNivel(NivelActual);
    }

    public void Pausar()
    {
        if (EstadoActual != Estado.Preparando && EstadoActual != Estado.Jugando && EstadoActual != Estado.Descuento) return;
        estadoAntesDePausa = EstadoActual == Estado.Descuento ? Estado.Jugando : EstadoActual;
        EstadoActual = Estado.Pausa;
        CanaPesca.PermitirPesca = false;
        PescaPicada.PermitirPicadas = false;
        // El lance en curso se pierde: así nadie pierde un pez por la pausa a medias.
        if (cana) cana.RecogerBoya();
        if (picada) picada.Cancelar();
        foreach (var m in marcas) if (m) m.Pausar(true);
        if (menuPausa && !menuPausa.IsPaused) menuPausa.SetPaused(true);
        PausaCambiada?.Invoke(true);
    }

    public void Reanudar()
    {
        if (EstadoActual != Estado.Pausa)
        {
            if (menuPausa && menuPausa.IsPaused) menuPausa.SetPaused(false);
            return;
        }
        EstadoActual = estadoAntesDePausa;
        bool pescando = EstadoActual == Estado.Jugando;
        CanaPesca.PermitirPesca = pescando;
        PescaPicada.PermitirPicadas = pescando;
        foreach (var m in marcas) if (m) m.Pausar(false);
        if (menuPausa && menuPausa.IsPaused) menuPausa.SetPaused(false);
        PausaCambiada?.Invoke(false);
    }

    public void VolverAlMenu()
    {
        if (controlEscena) controlEscena.ReturnToMenu();
        else SceneManager.LoadSceneAsync("Menu");
    }

    // ------------------------------------------------------------------ peces

    int RarezaDeMarca(Transform marca)
    {
        return marca && marca.TryGetComponent<MarcaPesca>(out var m) ? m.Rareza : ElegirRareza();
    }

    void AlCapturar(PescaPicada.Pez pez, Transform marca)
    {
        if (EstadoActual != Estado.Jugando && EstadoActual != Estado.Descuento) return;
        Puntos += pez.puntos;
        capturasNivel[pez.rareza]++;
        capturasPartida[pez.rareza]++;
        CerrarMarca(marca, MarcaPesca.Final.Capturada);
        ActualizarMarcador(true);
        if (!objetivoAvisado && Puntos >= Objetivo)
        {
            objetivoAvisado = true;
            bool ultimo = NivelActual >= niveles.Length;
            // El pez se ve delante de la cara: el aviso sale un poco después para no taparlo.
            Invoke(nameof(AvisarObjetivo), 3.4f);
            if (ultimo) Debug.Log("PartidaPesca: objetivo del último nivel conseguido.");
        }
    }

    void AvisarObjetivo()
    {
        if (EstadoActual != Estado.Jugando) return;
        MostrarAviso("¡Objetivo conseguido!",
            NivelActual < niveles.Length ? "Pasarás de nivel al acabar el tiempo. ¡Sigue sumando!" : "Sigue sumando hasta el final",
            new Color(0.6f, 1f, 0.7f), 3f);
        Sonar("marker_found_chime", 0.8f);
    }

    void AlEscapar(PescaPicada.Pez pez, bool demasiadoPronto, Transform marca)
    {
        // El pez se ha espantado: su marca se va.
        CerrarMarca(marca, MarcaPesca.Final.Espantada);
    }

    void CerrarMarca(Transform marca, MarcaPesca.Final motivo)
    {
        if (marca && marca.TryGetComponent<MarcaPesca>(out var m)) m.Cerrar(motivo);
    }

    // ------------------------------------------------------------------ marcas

    void GestionarMarcas()
    {
        marcas.RemoveAll(m => !m);
        int activas = 0;
        foreach (var m in marcas) if (m.Activa) activas++;
        if (activas >= marcasDeseadas) return;
        esperaMarca -= Time.deltaTime;
        // Sin ninguna marca a la vista no se hace esperar.
        if (activas == 0) esperaMarca = Mathf.Min(esperaMarca, 0.8f);
        if (esperaMarca > 0f) return;
        CrearMarca();
        esperaMarca = UnityEngine.Random.Range(esperaNuevaMarca.x, esperaNuevaMarca.y);
        marcasDeseadas = UnityEngine.Random.Range(minimoMarcas, maximoMarcas + 1);
    }

    void CrearMarca()
    {
        int rareza = ElegirRareza();
        if (!BuscarSitio(rareza, out var punto)) return;
        var marca = MarcaPesca.Crear(raizMarcas, punto, rareza, duracionMarca);
        marca.AlTerminar = AlTerminarMarca;
        marcas.Add(marca);
        CanaPesca.RegistrarMarca(marca.transform);
        SonarEn(punto, "marca_aparece", 0.5f);
        MarcaAparecida?.Invoke(marca);
    }

    void AlTerminarMarca(MarcaPesca marca, MarcaPesca.Final final)
    {
        marcas.Remove(marca);
        if (final == MarcaPesca.Final.Caducada && EstadoActual == Estado.Jugando)
            SonarEn(marca.transform.position, "marca_desaparece", 0.35f);
    }

    void QuitarMarcas()
    {
        foreach (var m in marcas) if (m) m.Cerrar(MarcaPesca.Final.Retirada);
        CanaPesca.Marcas.Clear();
    }

    bool BuscarSitio(int rareza, out Vector3 punto)
    {
        punto = default;
        Transform referencia = cabeza ? cabeza.transform : transform;
        Vector3 centro = referencia.position;
        Vector3 delante = Vector3.ProjectOnPlane(referencia.forward, Vector3.up);
        if (delante.sqrMagnitude < 0.01f) delante = Vector3.forward;
        delante.Normalize();
        float nivelAgua = cana ? cana.NivelAgua : centro.y - 1.3f;
        float dMin = distanciaMarcas.x, dMax = distanciaMarcas.y;
        if (cana)
        {
            dMin = Mathf.Max(dMin, cana.DistanciaMinima + 1.5f);
            dMax = Mathf.Min(dMax, cana.DistanciaMaxima - 1.5f);
            if (dMax < dMin) dMax = dMin;
        }
        // Cuanto más raro el pez, más lejos: el lance largo tiene premio.
        dMin = Mathf.Min(dMin + rareza * lejaniaPorRareza, dMax);

        for (int intento = 0; intento < 40; intento++)
        {
            // Sobre todo por delante y a los lados del jugador; con los intentos se abre a todo alrededor.
            float abanico = intento < 20 ? 110f : 180f;
            Vector3 dir = Quaternion.Euler(0f, UnityEngine.Random.Range(-abanico, abanico), 0f) * delante;
            float d = UnityEngine.Random.Range(dMin, dMax);
            Vector3 p = new Vector3(centro.x, nivelAgua, centro.z) + dir * d;
            if (!AguaAlrededor(p)) continue;
            bool lejos = true;
            float separacion = intento < 30 ? separacionMarcas : separacionMarcas * 0.5f;
            foreach (var m in marcas)
            {
                if (!m || !m.Activa) continue;
                Vector3 dd = m.transform.position - p; dd.y = 0f;
                if (dd.magnitude < separacion) { lejos = false; break; }
            }
            if (!lejos) continue;
            // Un poco por encima del agua: las olas del shader suben hasta 5 cm.
            punto = p + Vector3.up * 0.05f;
            return true;
        }
        return false;
    }

    bool AguaAlrededor(Vector3 p)
    {
        if (!cana) return true;
        if (!cana.EsAgua(p)) return false;
        // Que la marca entera (con sus ondas) quede en el agua, no medio en la orilla ni pegada al casco.
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.PI * 0.5f;
            if (!cana.EsAgua(p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 1.4f)) return false;
        }
        return true;
    }

    int ElegirRareza()
    {
        var p = NivelDatos.probabilidad;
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

    // ------------------------------------------------------------------ marcador y avisos

    void ActualizarMarcador(bool forzar)
    {
        int segundo = Mathf.CeilToInt(TiempoRestante);
        if (!forzar && segundo == ultimoSegundo) return;
        ultimoSegundo = segundo;
        if (ui) { ui.SetMatchState(Puntos, NivelActual, TiempoTexto); ui.SetObjective(Objetivo); }
        Cambio?.Invoke();
    }

    static string FormatearTiempo(float segundos)
    {
        int s = Mathf.Max(0, Mathf.CeilToInt(segundos));
        return (s / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (s % 60).ToString("00", CultureInfo.InvariantCulture);
    }

    void CrearAviso()
    {
        // T007 presenta los mismos mensajes recibidos; se conserva el texto 3D como respaldo.
        if (ui) return;
        avisoTitulo = CrearTexto("Aviso partida (título)", 1.5f, FontStyles.Bold);
        avisoDetalle = CrearTexto("Aviso partida (detalle)", 0.75f, FontStyles.Normal);
        avisoTitulo.transform.SetParent(transform, false);
        avisoDetalle.transform.SetParent(avisoTitulo.transform, false);
        avisoDetalle.transform.localPosition = Vector3.down * 0.26f;
        avisoTitulo.gameObject.SetActive(false);
    }

    TextMeshPro CrearTexto(string nombre, float tamano, FontStyles estilo)
    {
        var go = new GameObject(nombre);
        var t = go.AddComponent<TextMeshPro>();
        if (TMP_Settings.defaultFontAsset) t.font = TMP_Settings.defaultFontAsset;
        t.fontSize = tamano;
        t.fontStyle = estilo;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.rectTransform.sizeDelta = new Vector2(3f, 0.5f);
        t.outlineColor = new Color(0.02f, 0.05f, 0.08f, 1f);
        t.outlineWidth = 0.2f;
        t.renderer.sortingOrder = 100;
        return t;
    }

    /// <summary>Aviso grande, fijo en el mundo delante del jugador (no sigue a la cabeza, para no marear).</summary>
    void MostrarAviso(string titulo, string detalle, Color color, float duracion)
    {
        if (ui) { ui.ShowMessage(titulo, detalle, color, duracion); return; }
        if (!avisoTitulo || !cabeza) return;
        var head = cabeza.transform;
        Vector3 delante = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (delante.sqrMagnitude < 0.01f) delante = Vector3.forward;
        delante.Normalize();
        // Por encima del aviso de controles del principio y de los paneles del marcador.
        avisoTitulo.transform.SetPositionAndRotation(head.position + delante * 2.2f + Vector3.up * 0.55f,
            Quaternion.LookRotation(delante, Vector3.up));
        avisoTitulo.text = titulo;
        avisoTitulo.color = color;
        avisoDetalle.text = detalle;
        avisoDetalle.color = Color.white;
        avisoTitulo.gameObject.SetActive(true);
        avisoDesde = Time.time;
        avisoHasta = Time.time + duracion;
    }

    void OcultarAviso()
    {
        if (ui) ui.HideNotice();
        avisoHasta = 0f;
        if (avisoTitulo) avisoTitulo.gameObject.SetActive(false);
    }

    void ActualizarAviso()
    {
        if (!avisoTitulo || !avisoTitulo.gameObject.activeSelf) return;
        float t = Time.time;
        if (t >= avisoHasta) { avisoTitulo.gameObject.SetActive(false); return; }
        // Entra creciendo un poco y sale desvaneciéndose.
        float entrada = Mathf.Clamp01((t - avisoDesde) / 0.35f);
        float salida = Mathf.Clamp01((avisoHasta - t) / 0.5f);
        float alfa = Mathf.Min(entrada, salida);
        avisoTitulo.transform.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, 1f - (1f - entrada) * (1f - entrada));
        avisoTitulo.alpha = alfa;
        avisoDetalle.alpha = alfa;
    }

    // ------------------------------------------------------------------ sonido

    void Sonar(string clip, float volumen)
    {
        var c = Resources.Load<AudioClip>("SereneLakeAudio/" + clip);
        if (c && audio2D) audio2D.PlayOneShot(c, volumen);
    }

    void SonarEn(Vector3 punto, string clip, float volumen)
    {
        var c = Resources.Load<AudioClip>("SereneLakeAudio/" + clip);
        if (!c || !audioMarcas) return;
        audioMarcas.transform.position = punto;
        audioMarcas.PlayOneShot(c, volumen);
    }
}
