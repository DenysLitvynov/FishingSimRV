using System;
using System.Collections;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Attachment;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Tarea 3 (Sprint 3B): lanzar y recoger la caña.
// - La caña se coge del soporte con el grip y, al soltarla, vuelve a su soporte.
// - Lanzar: mantener el gatillo, hacer el gesto de lanzar y soltar el gatillo.
//   La boya sale en la dirección del movimiento de la punta y cae al agua.
// - Recoger: con la boya en el agua, mantener el gatillo y tirar de la caña hacia atrás/arriba.
// El sedal es un LineRenderer de la punta de la caña a la boya.
// Indicador de destino: con la caña en la mano, un aro en el agua marca dónde apunta la punta.
// Al pulsar el gatillo el aro se fija (amarillo) y, si el gesto va hacia él, la boya cae dentro.
// Si hay una marca de pesca registrada cerca del aro, el aro se pega a ella (verde) y la boya
// cae en la marca (ayuda de puntería).
// Se monta solo al cargar la escena Juego (no hace falta tocar la escena) y expone
// eventos para la tarea 4 (picada, ventana de recogida, captura).
[DisallowMultipleComponent]
public sealed class CanaPesca : MonoBehaviour
{
    public enum Estado { EnSoporte, EnMano, Volando, EnAgua, Recogiendo }

    public static CanaPesca Instancia { get; private set; }

    // Eventos para la tarea 4.
    public event Action<Vector3> BoyaEnAgua;      // la boya ha caído al agua (posición)
    public event Action Recogida;                 // el jugador ha hecho el gesto de recoger con la boya en el agua
    public event Action LanceCancelado;           // se soltó la caña o la boya no cayó en el agua
    public event Action<bool> CanaAgarrada;       // true al cogerla, false al soltarla
    public event Action GatilloPulsado;           // se acaba de pulsar el gatillo con la caña en la mano

    [Header("Lanzamiento")]
    [Tooltip("Velocidad mínima de la punta (m/s) para que el gesto cuente como lanzamiento.")]
    [SerializeField] float velocidadMinimaLanzar = 1.5f;
    [SerializeField] float distanciaMinima = 5f;
    [SerializeField] float distanciaMaxima = 22f;
    [Tooltip("Inclinación de la caña (grados sobre la horizontal) para la distancia mínima y la máxima. " +
             "Punta baja: cerca; punta alta: lejos.")]
    [SerializeField] Vector2 inclinacionDistancia = new Vector2(-20f, 40f);
    [Tooltip("Metros de lanzamiento por cada m/s de la punta.")]
    [SerializeField] float metrosPorVelocidad = 1.8f;

    [Header("Recogida")]
    [Tooltip("Velocidad (m/s) de la punta hacia el jugador o hacia arriba para reconocer el gesto de recoger.")]
    [SerializeField] float velocidadMinimaRecoger = 1.0f;
    [SerializeField] float duracionRecogida = 0.7f;

    [Header("Indicador de destino")]
    [Tooltip("Radio del aro que marca dónde caerá la boya (m).")]
    [SerializeField] float radioDestino = 0.7f;
    [Tooltip("Ángulo máximo (grados) entre el gesto y el aro para que la boya caiga dentro.")]
    [SerializeField] float anguloAyuda = 40f;
    [Tooltip("Distancia (m) entre el aro y una marca de pesca para que la boya caiga en la marca.")]
    [SerializeField] float radioImanMarca = 2f;

    [Header("Boya y sedal")]
    [SerializeField] float largoColgando = 0.35f;
    [SerializeField] float anchoSedal = 0.004f;
    [SerializeField] float distanciaEncaje = 0.45f;

    /// <summary>
    /// Marcas de pesca en el agua (tarea 5). Si una está cerca del aro, la boya cae en ella.
    /// La lógica del juego las añade al aparecer y las quita al desaparecer.
    /// </summary>
    public static readonly List<Transform> Marcas = new List<Transform>();
    public static void RegistrarMarca(Transform marca) { if (marca && !Marcas.Contains(marca)) Marcas.Add(marca); }
    public static void QuitarMarca(Transform marca) { Marcas.Remove(marca); }

    /// <summary>
    /// false durante la pausa o entre niveles: la caña se puede coger y soltar, pero no lanza
    /// ni recoge y no se ve el aro. La lógica del juego (tarea 5) lo cambia.
    /// </summary>
    public static bool PermitirPesca = true;

    /// <summary>Alcance del lanzamiento (m), para colocar las marcas donde se puedan alcanzar.</summary>
    public float DistanciaMinima => distanciaMinima;
    public float DistanciaMaxima => distanciaMaxima;

    /// <summary>Punto del agua al que apunta la caña (solo válido si HayDestino).</summary>
    public Vector3 Destino => destinoApuntado;
    public bool HayDestino => destinoValido;

    public Estado EstadoActual { get; private set; } = Estado.EnSoporte;
    public bool Agarrada => grab && grab.isSelected;
    public Transform Boya => boya;
    public Transform Punta => punta;
    public float NivelAgua => nivelAgua;
    /// <summary>0 = flotando, 1 = hundida. La tarea 4 lo sube cuando pica el pez.</summary>
    public float Hundimiento { get; set; }

    /// <summary>
    /// true mientras un pez grande pelea (tarea 4): el gesto de recoger avisa con Recogida pero la boya
    /// no vuelve; se queda en el agua para el siguiente tirón.
    /// </summary>
    public bool Enganchado { get; set; }

    /// <summary>Punto del agua donde flota la boya.</summary>
    public Vector3 PuntoAgua => puntoAgua;

    const string NombreEscena = "Juego";
    const string NombreCana = "Cana_Carrete";
    const float VentanaGesto = 0.8f;

    XRGrabInteractable grab;
    Rigidbody rb;
    Transform soporte;        // RodSnap del soporte
    Transform padreOriginal;
    Transform punta;          // LineAttach_Tip
    Transform boya;
    Transform boyaEnganche;   // LineAttach de la boya
    Collider[] collidersBoya;
    LineRenderer sedal;
    XROrigin origin;
    Camera cabeza;
    XRBaseInputInteractor mano;
    AudioSource audioCana;
    AudioSource audioBoya;
    float nivelAgua = 12.4f;

    bool gatillo;
    bool lanzamientoArmado;
    bool recogidaArmada;
    Vector3 puntaAnteriorLocal;
    bool hayPuntaAnterior;
    readonly List<Muestra> muestras = new List<Muestra>(128);
    Vector3 velocidadBoya;
    Coroutine rutinaCana;
    Coroutine rutinaBoya;
    float tiempoAgua;
    float bloqueoRecogida;    // durante la pelea, un tirón no cuenta hasta pasado este momento
    XRBaseInputInteractor.InputTriggerType modoGripAnterior;
    Vector3 puntoAgua;        // donde flota la boya (sin el balanceo)

    // Carrete: la manivela y el rotor giran al recoger.
    Transform manivela, rotor;
    Quaternion manivelaInicial, rotorInicial;
    float giroCarrete;

    LineRenderer aro;
    LineRenderer onda;
    Material materialAro;
    Material materialOnda;
    Vector3 destinoApuntado;
    bool destinoValido;
    bool destinoFijado;
    const int PuntosAro = 48;
    static readonly Color ColorApuntando = new Color(0.45f, 0.9f, 1f);
    static readonly Color ColorFijado = new Color(1f, 0.82f, 0.25f);
    static readonly Color ColorEnMarca = new Color(0.55f, 1f, 0.62f);
    Transform marcaApuntada;  // marca sobre la que está el aro (el aro se pega a ella)

    struct Muestra { public float t; public Vector3 v; }

    // ------------------------------------------------------------------ montaje automático

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Registrar()
    {
        SceneManager.sceneLoaded -= AlCargarEscena;
        SceneManager.sceneLoaded += AlCargarEscena;
    }

    static void AlCargarEscena(Scene escena, LoadSceneMode modo)
    {
        if (escena.name != NombreEscena) return;
        // Cada partida empieza limpia, aunque se vuelva del menú o se recargue la escena.
        Marcas.Clear();
        PermitirPesca = true;
        foreach (var raiz in escena.GetRootGameObjects())
        {
            var cana = Buscar(raiz.transform, NombreCana);
            if (!cana) continue;
            if (!cana.GetComponent<CanaPesca>()) cana.gameObject.AddComponent<CanaPesca>();
            // Tarea 4: espera, picada, ventana de recogida, captura y escape.
            if (!cana.GetComponent<PescaPicada>()) cana.gameObject.AddComponent<PescaPicada>();
            return;
        }
        Debug.LogWarning("CanaPesca: no encuentro el objeto 'Cana_Carrete' en la escena Juego.");
    }

    // ------------------------------------------------------------------ inicio

    void Awake()
    {
        Instancia = this;
        padreOriginal = transform.parent;
        punta = Buscar(transform, "LineAttach_Tip");
        if (!punta)
        {
            punta = new GameObject("Punta").transform;
            punta.SetParent(transform, false);
            punta.localPosition = new Vector3(0f, 0f, 1.75f);
        }

        var equipo = padreOriginal ? padreOriginal : transform.root;
        soporte = Buscar(equipo, "RodSnap");
        if (!soporte)
        {
            // Sin soporte: la posición inicial hace de soporte.
            soporte = new GameObject("Soporte de la caña (posición inicial)").transform;
            soporte.SetParent(padreOriginal, false);
            soporte.SetPositionAndRotation(transform.position, transform.rotation);
        }

        var boyaEscena = Buscar(equipo, "Boya");
        boya = boyaEscena ? boyaEscena : CrearBoyaProvisional();
        boyaEnganche = Buscar(boya, "LineAttach");
        collidersBoya = boya.GetComponentsInChildren<Collider>(true);
        foreach (var c in collidersBoya) c.enabled = false; // la boya no debe chocar con el jugador ni con el barco
        boya.SetParent(padreOriginal, true);

        var lago = GameObject.Find("Lake");
        if (lago) nivelAgua = lago.transform.position.y;

        origin = FindFirstObjectByType<XROrigin>();
        cabeza = origin && origin.Camera ? origin.Camera : Camera.main;

        manivela = Buscar(transform, "Reel_Handle");
        rotor = Buscar(transform, "Reel_Rotor");
        if (manivela) manivelaInicial = manivela.localRotation;
        if (rotor) rotorInicial = rotor.localRotation;

        ConfigurarAgarre();
        CrearSedal();
        CrearIndicadores();
        CrearAudio();
        Encajar();
        boya.position = punta.position + Vector3.down * largoColgando;
        boya.rotation = Quaternion.identity;
    }

    void Start()
    {
        // Que el cuerpo del jugador no choque con la caña al moverse con ella en la mano.
        var cuerpo = origin ? origin.GetComponent<CharacterController>() : null;
        if (cuerpo)
            foreach (var c in GetComponentsInChildren<Collider>(true))
                Physics.IgnoreCollision(cuerpo, c, true);
    }

    void OnDestroy()
    {
        if (Instancia == this) Instancia = null;
        if (materialAro) Destroy(materialAro);
        if (materialOnda) Destroy(materialOnda);
    }

    void ConfigurarAgarre()
    {
        rb = GetComponent<Rigidbody>();
        if (!rb) rb = gameObject.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        // Punto de agarre: en el mango, con la caña algo levantada respecto al mando.
        var agarre = Buscar(transform, "GripPoint");
        var attach = new GameObject("Agarre caña (XR)").transform;
        attach.SetParent(transform, false);
        attach.localPosition = agarre ? transform.InverseTransformPoint(agarre.position) : Vector3.zero;
        attach.localRotation = Quaternion.Euler(15f, 0f, 0f);

        grab = gameObject.AddComponent<XRGrabInteractable>();
        grab.attachTransform = attach;
        grab.useDynamicAttach = false;
        grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
        grab.throwOnDetach = false;
        grab.retainTransformParent = true;
        grab.farAttachMode = InteractableFarAttachMode.Near;
        grab.selectEntered.AddListener(AlCoger);
        grab.selectExited.AddListener(AlSoltar);
        grab.activated.AddListener(AlPulsarGatillo);
        grab.deactivated.AddListener(AlSoltarGatillo);
    }

    void CrearSedal()
    {
        var go = new GameObject("Sedal");
        go.transform.SetParent(transform, false);
        sedal = go.AddComponent<LineRenderer>();
        sedal.useWorldSpace = true;
        sedal.positionCount = 20;
        sedal.widthMultiplier = anchoSedal;
        // Más fino en la punta y algo más grueso hacia la boya, para que se vea a lo lejos.
        sedal.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 2.5f);
        sedal.numCapVertices = 0;
        sedal.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        sedal.receiveShadows = false;
        var mat = Resources.Load<Material>("Pesca/Sedal");
        if (!mat)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader) mat = new Material(shader) { color = new Color(0.85f, 0.88f, 0.9f) };
        }
        sedal.sharedMaterial = mat;
    }

    void CrearIndicadores()
    {
        materialAro = CrearMaterial(ColorApuntando);
        materialOnda = CrearMaterial(new Color(0.85f, 0.95f, 1f));
        aro = CrearAro("Indicador destino boya", materialAro, 0.05f);
        onda = CrearAro("Onda boya", materialOnda, 0.03f);
    }

    Material CrearMaterial(Color color)
    {
        Material m;
        if (sedal && sedal.sharedMaterial) m = new Material(sedal.sharedMaterial);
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

    LineRenderer CrearAro(string nombre, Material material, float ancho)
    {
        // Fuera de la caña: el aro vive en el mundo, no debe moverse con ella.
        var go = new GameObject(nombre);
        go.transform.SetParent(padreOriginal, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.loop = true;
        lr.positionCount = PuntosAro;
        lr.widthMultiplier = ancho;
        lr.numCornerVertices = 2;
        lr.alignment = LineAlignment.TransformZ; // plano sobre el agua
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.sharedMaterial = material;
        lr.enabled = false;
        return lr;
    }

    void ColocarAro(LineRenderer lr, Vector3 centro, float radio)
    {
        for (int i = 0; i < PuntosAro; i++)
        {
            float a = i * Mathf.PI * 2f / PuntosAro;
            lr.SetPosition(i, centro + new Vector3(Mathf.Cos(a) * radio, 0f, Mathf.Sin(a) * radio));
        }
    }

    void CrearAudio()
    {
        audioCana = gameObject.AddComponent<AudioSource>();
        audioBoya = boya.gameObject.AddComponent<AudioSource>();
        foreach (var a in new[] { audioCana, audioBoya })
        {
            a.playOnAwake = false;
            a.spatialBlend = 1f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = 1f;
            a.maxDistance = 40f;
            AudioJuego.Enrutar(a, AudioJuego.Canal.Efectos);
        }
    }

    Transform CrearBoyaProvisional()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Boya (provisional)";
        go.transform.localScale = Vector3.one * 0.06f;
        go.GetComponent<Renderer>().material.color = new Color(0.95f, 0.25f, 0.15f);
        return go.transform;
    }

    // ------------------------------------------------------------------ agarre

    void AlCoger(SelectEnterEventArgs args)
    {
        if (rutinaCana != null) { StopCoroutine(rutinaCana); rutinaCana = null; }
        mano = args.interactorObject as XRBaseInputInteractor;
        if (mano)
        {
            // Grip en modo alternar solo mientras se sujeta la caña: un toque la coge y otro la suelta,
            // sin mantener pulsado el grip del Vive mientras se usa el gatillo. Al soltarla se
            // restaura el modo anterior, así los demás objetos del barco se cogen como siempre.
            modoGripAnterior = mano.selectActionTrigger;
            mano.selectActionTrigger = XRBaseInputInteractor.InputTriggerType.Toggle;
        }
        if (EstadoActual == Estado.EnSoporte) EstadoActual = Estado.EnMano;
        destinoFijado = false;
        gatillo = false;
        hayPuntaAnterior = false;
        muestras.Clear();
        Vibrar(0.25f, 0.06f);
        CanaAgarrada?.Invoke(true);
    }

    void AlSoltar(SelectExitEventArgs args)
    {
        gatillo = false;
        lanzamientoArmado = recogidaArmada = false;
        destinoFijado = false;
        if (mano) mano.selectActionTrigger = modoGripAnterior;
        mano = null;
        // XRI también notifica selectExited al desactivar el objeto o descargar la escena.
        // Se libera el input, pero una caña inactiva no puede iniciar animaciones.
        if (!isActiveAndEnabled)
        {
            if (rutinaCana != null) StopCoroutine(rutinaCana);
            if (rutinaBoya != null) StopCoroutine(rutinaBoya);
            rutinaCana = rutinaBoya = null;
            return;
        }
        bool boyaFuera = EstadoActual == Estado.Volando || EstadoActual == Estado.EnAgua;
        if (boyaFuera)
        {
            LanceCancelado?.Invoke();
            if (!isActiveAndEnabled) return; // un receptor puede desactivar la caña
            if (rutinaBoya != null) StopCoroutine(rutinaBoya);
            rutinaBoya = StartCoroutine(TraerBoya());
        }
        else if (EstadoActual == Estado.EnMano) EstadoActual = Estado.EnSoporte;
        CanaAgarrada?.Invoke(false);
        if (!isActiveAndEnabled) return;
        rutinaCana = StartCoroutine(VolverAlSoporte());
    }

    IEnumerator VolverAlSoporte()
    {
        yield return null; // deja que XRGrabInteractable termine de soltarla
        transform.SetParent(padreOriginal, true);
        rb.isKinematic = true;
        float distancia = Vector3.Distance(transform.position, soporte.position);
        if (distancia > distanciaEncaje)
        {
            // Soltada lejos del soporte: vuelve sola en un momento.
            Vector3 p0 = transform.position; Quaternion r0 = transform.rotation;
            float dur = Mathf.Clamp(distancia * 0.25f, 0.3f, 0.8f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / dur)
            {
                float k = Mathf.SmoothStep(0f, 1f, t);
                transform.SetPositionAndRotation(Vector3.Lerp(p0, soporte.position, k), Quaternion.Slerp(r0, soporte.rotation, k));
                yield return null;
            }
        }
        Encajar();
        rutinaCana = null;
    }

    void Encajar()
    {
        transform.SetPositionAndRotation(soporte.position, soporte.rotation);
    }

    // ------------------------------------------------------------------ gatillo y gestos

    // Los eventos de activar del interactable se usan como respaldo; el gatillo se lee
    // directamente del mando en Update (LeerGatillo) para no depender de ellos.
    void AlPulsarGatillo(ActivateEventArgs args) { if (isActiveAndEnabled && !gatillo && PermitirPesca) PulsarGatillo(); }
    void AlSoltarGatillo(DeactivateEventArgs args) { if (isActiveAndEnabled && gatillo && !LeerGatillo(true)) SoltarGatillo(); }

    void PulsarGatillo()
    {
        gatillo = true;
        muestras.Clear();
        lanzamientoArmado = EstadoActual == Estado.EnMano;
        recogidaArmada = EstadoActual == Estado.EnAgua;
        // Al pulsar el gatillo el aro se queda fijo: ya se puede hacer el gesto sin que se mueva.
        destinoFijado = lanzamientoArmado && destinoValido;
        if (lanzamientoArmado || recogidaArmada) Vibrar(0.12f, 0.03f); // aviso: gatillo detectado
        GatilloPulsado?.Invoke();
    }

    void SoltarGatillo()
    {
        gatillo = false;
        if (lanzamientoArmado && EstadoActual == Estado.EnMano) IntentarLanzar();
        lanzamientoArmado = recogidaArmada = false;
        destinoFijado = false;
    }

    bool LeerGatillo(bool pulsadoAntes)
    {
        if (!mano) return false;
        var lector = mano.activateInput;
        if (lector == null) return false;
        float valor = lector.ReadValue();
        // Histéresis: se pulsa a partir de 0,55 y se suelta por debajo de 0,3.
        return lector.ReadIsPerformed() || valor > (pulsadoAntes ? 0.3f : 0.55f);
    }

    void Update()
    {
        MedirPunta();
        if (!PermitirPesca)
        {
            // Pausa o fin de nivel: no se arma ningún gesto. Al volver hay que pulsar el gatillo otra vez.
            lanzamientoArmado = recogidaArmada = false;
            destinoFijado = false;
            gatillo = Agarrada && LeerGatillo(gatillo);
            return;
        }
        if (Agarrada)
        {
            bool pulsado = LeerGatillo(gatillo);
            if (pulsado && !gatillo) PulsarGatillo();
            else if (!pulsado && gatillo) SoltarGatillo();
        }
        // Si el gatillo sigue pulsado desde el lanzamiento, la recogida se arma sola cuando la boya
        // lleva un momento en el agua: así un tirón al picar el pez cuenta sin soltar y volver a pulsar.
        if (gatillo && !recogidaArmada && EstadoActual == Estado.EnAgua && Time.time - tiempoAgua > 0.6f)
        {
            recogidaArmada = true;
            muestras.Clear();
        }
        // Con el gatillo pulsado, el lanzamiento sale solo al terminar el golpe de caña,
        // aunque el jugador tarde en soltar el gatillo.
        if (lanzamientoArmado && gatillo && EstadoActual == Estado.EnMano && GolpeTerminado())
            IntentarLanzar();
        if (recogidaArmada && gatillo && EstadoActual == Estado.EnAgua && Time.time - tiempoAgua > 0.25f
            && Time.time >= bloqueoRecogida && GestoRecoger())
            Recoger();
    }

    // El golpe ha terminado si hubo un pico rápido y la punta ya ha frenado claramente.
    bool GolpeTerminado()
    {
        if (muestras.Count < 4) return false;
        Vector3 picoV = Vector3.zero;
        foreach (var m in muestras) if (m.v.sqrMagnitude > picoV.sqrMagnitude) picoV = m.v;
        float pico = picoV.magnitude;
        if (pico < velocidadMinimaLanzar * 1.4f) return false;
        // Solo el golpe hacia delante (hacia donde mira el jugador), no el de echar la caña atrás.
        Vector3 delante = cabeza ? Vector3.ProjectOnPlane(cabeza.transform.forward, Vector3.up).normalized : transform.forward;
        if (Vector3.Dot(picoV, delante) < pico * 0.3f) return false;
        float actual = (muestras[muestras.Count - 1].v.magnitude + muestras[muestras.Count - 2].v.magnitude) * 0.5f;
        return actual < pico * 0.35f;
    }

    void LateUpdate()
    {
        ActualizarBoya();
        DibujarSedal();
        ActualizarDestino();
    }

    // ------------------------------------------------------------------ indicador de destino

    void ActualizarDestino()
    {
        bool apuntando = Agarrada && EstadoActual == Estado.EnMano && PermitirPesca;
        if (apuntando && !destinoFijado)
        {
            destinoValido = CalcularDestino(out destinoApuntado);
            // Si el aro pasa cerca de una marca de pesca se pega a ella (verde) y el mando da un toque:
            // así se sabe antes de lanzar que la boya caerá en la marca.
            var marca = destinoValido ? MarcaCercana(destinoApuntado) : null;
            if (marca)
            {
                Vector3 enMarca = new Vector3(marca.position.x, nivelAgua, marca.position.z);
                if (HayAgua(enMarca)) destinoApuntado = enMarca;
                else marca = null;
            }
            if (marca && marca != marcaApuntada) Vibrar(0.12f, 0.025f);
            marcaApuntada = marca;
        }
        if (!apuntando) marcaApuntada = null;
        bool visible = apuntando && destinoValido;
        if (aro) aro.enabled = visible;
        if (!visible || !aro) return;

        float radio = destinoFijado ? radioDestino
                    : marcaApuntada ? radioDestino * (0.85f + 0.1f * Mathf.Sin(Time.time * 9f))
                    : radioDestino * (1f + 0.07f * Mathf.Sin(Time.time * 5f));
        ColocarAro(aro, destinoApuntado + Vector3.up * 0.03f, radio);
        if (materialAro)
        {
            Color c = destinoFijado ? ColorFijado : marcaApuntada ? ColorEnMarca : ColorApuntando;
            if (materialAro.HasProperty("_BaseColor")) materialAro.SetColor("_BaseColor", c);
            else materialAro.color = c;
        }
    }

    // Punto del agua al que apunta la punta de la caña, entre la distancia mínima y la máxima.
    bool CalcularDestino(out Vector3 punto)
    {
        punto = default;
        Vector3 eje = (punta.position - transform.position).normalized;
        Vector3 ejeH = new Vector3(eje.x, 0f, eje.z);
        if (ejeH.sqrMagnitude < 0.02f) return false; // caña casi vertical: no hay dirección clara
        ejeH.Normalize();

        // La inclinación de la caña decide la distancia: con la punta baja cae cerca y al subirla se aleja.
        // (Antes se usaba el punto donde la caña corta el agua, pero con la caña en alto, que es como se
        // lleva, siempre salía la distancia máxima.)
        float inclinacion = Mathf.Asin(Mathf.Clamp(eje.y, -1f, 1f)) * Mathf.Rad2Deg;
        float k = Mathf.InverseLerp(inclinacionDistancia.x, inclinacionDistancia.y, inclinacion);
        float distancia = Mathf.Lerp(distanciaMinima, distanciaMaxima, k);

        Vector3 origenAgua = new Vector3(punta.position.x, nivelAgua, punta.position.z);
        punto = origenAgua + ejeH * distancia;
        while (!HayAgua(punto) && distancia > distanciaMinima * 0.6f)
        {
            distancia -= 1f;
            punto = origenAgua + ejeH * distancia;
        }
        return HayAgua(punto);
    }

    Transform MarcaCercana(Vector3 punto)
    {
        Transform mejor = null;
        float mejorDist = radioImanMarca;
        for (int i = Marcas.Count - 1; i >= 0; i--)
        {
            var m = Marcas[i];
            if (!m) { Marcas.RemoveAt(i); continue; }
            if (!m.gameObject.activeInHierarchy) continue;
            Vector3 d = m.position - punto; d.y = 0f;
            if (d.magnitude <= mejorDist) { mejorDist = d.magnitude; mejor = m; }
        }
        return mejor;
    }

    IEnumerator Onda(Vector3 centro)
    {
        if (!onda) yield break;
        onda.enabled = true;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.9f)
        {
            ColocarAro(onda, centro + Vector3.up * 0.02f, Mathf.Lerp(0.1f, 1.2f, t));
            onda.widthMultiplier = Mathf.Lerp(0.05f, 0f, t);
            yield return null;
        }
        onda.enabled = false;
    }

    // Velocidad de la punta medida respecto al XR Origin, para que el teletransporte o caminar no cuenten como gesto.
    void MedirPunta()
    {
        Transform referencia = origin ? origin.transform : null;
        Vector3 local = referencia ? referencia.InverseTransformPoint(punta.position) : punta.position;
        if (hayPuntaAnterior && Time.deltaTime > 0f)
        {
            Vector3 v = (local - puntaAnteriorLocal) / Time.deltaTime;
            if (referencia) v = referencia.TransformDirection(v);
            muestras.Add(new Muestra { t = Time.time, v = v });
        }
        puntaAnteriorLocal = local;
        hayPuntaAnterior = true;
        while (muestras.Count > 0 && Time.time - muestras[0].t > VentanaGesto) muestras.RemoveAt(0);
    }

    void IntentarLanzar()
    {
        // Busca el último tramo rápido del gesto (el golpe hacia delante, no el de echar la caña atrás).
        int fin = -1;
        for (int i = muestras.Count - 1; i >= 0; i--)
            if (muestras[i].v.magnitude >= velocidadMinimaLanzar) { fin = i; break; }
        if (fin < 0) { Vibrar(0.1f, 0.03f); Debug.Log("CanaPesca: gesto demasiado lento para lanzar."); return; }

        Vector3 pico = muestras[fin].v;
        for (int i = fin; i >= 0 && muestras[i].v.magnitude >= velocidadMinimaLanzar * 0.6f; i--)
            if (muestras[i].v.magnitude > pico.magnitude) pico = muestras[i].v;

        Vector3 horizontal = new Vector3(pico.x, 0f, pico.z);
        if (horizontal.magnitude < pico.magnitude * 0.25f)
        {
            // Gesto casi vertical: usa hacia dónde apunta la caña.
            horizontal = Vector3.ProjectOnPlane(punta.position - transform.position, Vector3.up);
        }
        Vector3 direccion = horizontal.normalized;
        float distancia = Mathf.Clamp(pico.magnitude * metrosPorVelocidad, distanciaMinima, distanciaMaxima);
        Vector3 origenAgua = new Vector3(punta.position.x, nivelAgua, punta.position.z);
        Vector3 destino = origenAgua + direccion * distancia;
        string ayuda = "sin aro";

        // Ayuda de puntería: si el gesto va hacia el aro fijado, la boya cae dentro del aro
        // (y en la marca de pesca si hay una cerca).
        Vector3 haciaAro = destinoApuntado - origenAgua; haciaAro.y = 0f;
        if (destinoFijado && destinoValido && Vector3.Angle(direccion, haciaAro) <= anguloAyuda)
        {
            Vector2 r = UnityEngine.Random.insideUnitCircle * radioDestino * 0.6f;
            destino = destinoApuntado + new Vector3(r.x, 0f, r.y);
            ayuda = "en el aro";
            var marca = MarcaCercana(destinoApuntado);
            if (marca)
            {
                Vector2 m = UnityEngine.Random.insideUnitCircle * 0.25f;
                destino = new Vector3(marca.position.x + m.x, nivelAgua, marca.position.z + m.y);
                ayuda = "en la marca " + marca.name;
            }
            if (!HayAgua(destino)) destino = destinoApuntado;
            distancia = Vector3.Distance(origenAgua, destino);
        }
        else
        {
            // Sin aro: dirección y distancia salen del gesto. Si cae en tierra, la acerca hasta el agua.
            while (!HayAgua(destino) && distancia > 2.5f)
            {
                distancia -= 1f;
                destino = origenAgua + direccion * distancia;
            }
        }
        Debug.Log($"CanaPesca: lanzamiento a {distancia:F1} m ({ayuda}, punta a {pico.magnitude:F1} m/s).");
        lanzamientoArmado = false;
        destinoFijado = false;
        rutinaBoya = StartCoroutine(Lanzar(destino, distancia));
    }

    IEnumerator Lanzar(Vector3 destino, float distancia)
    {
        EstadoActual = Estado.Volando;
        Vibrar(0.5f, 0.08f);
        Sonar(audioCana, "cana_lanzar", 0.8f);

        Vector3 inicio = boya.position;
        float altura = 1.2f + distancia * 0.12f;
        float dur = 0.45f + distancia * 0.045f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / dur)
        {
            if (EstadoActual != Estado.Volando) yield break;
            Vector3 p = Vector3.Lerp(inicio, destino, t);
            p.y = Mathf.Lerp(inicio.y, destino.y, t) + altura * 4f * t * (1f - t);
            boya.position = p;
            yield return null;
        }
        if (EstadoActual != Estado.Volando) yield break;

        boya.position = destino;
        if (HayAgua(destino, true))
        {
            EstadoActual = Estado.EnAgua;
            tiempoAgua = Time.time;
            puntoAgua = destino;
            Hundimiento = 0f;
            Sonar(audioBoya, "boya_chapoteo", 1f);
            Vibrar(0.2f, 0.05f);
            StartCoroutine(Onda(destino));
            rutinaBoya = null;
            BoyaEnAgua?.Invoke(destino);
        }
        else
        {
            // Ha caído en tierra o en el barco: se recoge sola.
            LanceCancelado?.Invoke();
            yield return new WaitForSeconds(0.4f);
            rutinaBoya = StartCoroutine(TraerBoya());
        }
    }

    bool HayAgua(Vector3 punto, bool avisar = false)
    {
        var desde = new Vector3(punto.x, nivelAgua + 30f, punto.z);
        int n = Physics.RaycastNonAlloc(desde, Vector3.down, impactos, 60f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var hit = impactos[i];
            if (hit.collider.transform.IsChildOf(transform) || hit.collider.transform.IsChildOf(boya)) continue;
            if (origin && hit.collider.transform.IsChildOf(origin.transform)) continue;
            if (hit.point.y > nivelAgua + 0.05f)
            {
                if (avisar) Debug.Log("CanaPesca: la boya ha caído sobre " + hit.collider.name + ", no en el agua.");
                return false;
            }
        }
        return true;
    }

    readonly RaycastHit[] impactos = new RaycastHit[16];

    bool GestoRecoger()
    {
        // Media de las últimas muestras (~50 ms) para no reaccionar a un temblor.
        Vector3 v = Vector3.zero; int n = 0;
        for (int i = muestras.Count - 1; i >= 0 && n < 4; i--, n++) v += muestras[i].v;
        if (n == 0) return false;
        v /= n;

        Vector3 haciaJugador = (cabeza ? cabeza.transform.position : transform.position) - boya.position;
        haciaJugador.y = 0f;
        Vector3 tirar = (haciaJugador.normalized + Vector3.up).normalized;
        return Vector3.Dot(v, tirar) >= velocidadMinimaRecoger || v.y >= velocidadMinimaRecoger * 1.2f;
    }

    void Recoger()
    {
        recogidaArmada = false;
        Debug.Log("CanaPesca: gesto de recoger reconocido.");
        Vibrar(0.6f, 0.12f);
        Recogida?.Invoke();
        if (Enganchado && EstadoActual == Estado.EnAgua)
        {
            // Pez grande peleando: cada tirón cuenta por separado y la boya sigue en el agua.
            muestras.Clear();
            recogidaArmada = gatillo;
            bloqueoRecogida = Time.time + 0.4f;
            return;
        }
        if (rutinaBoya != null) StopCoroutine(rutinaBoya);
        rutinaBoya = StartCoroutine(TraerBoya());
    }

    IEnumerator TraerBoya()
    {
        EstadoActual = Estado.Recogiendo;
        Enganchado = false;
        Sonar(audioCana, "carrete_recoger", 0.7f);
        Vector3 inicio = boya.position;
        for (float t = 0f; t < 1f; t += Time.deltaTime / duracionRecogida)
        {
            if (EstadoActual != Estado.Recogiendo) yield break;
            float k = Mathf.SmoothStep(0f, 1f, t);
            Vector3 destino = punta.position + Vector3.down * largoColgando;
            Vector3 p = Vector3.Lerp(inicio, destino, k);
            p.y += Mathf.Sin(k * Mathf.PI) * 0.6f;
            boya.position = p;
            // La manivela gira más deprisa al principio y frena al llegar la boya.
            GirarCarrete(Mathf.Lerp(1100f, 250f, k) * Time.deltaTime);
            yield return null;
        }
        if (audioCana.isPlaying) audioCana.Stop();
        if (EstadoActual == Estado.Recogiendo) EstadoActual = Agarrada ? Estado.EnMano : Estado.EnSoporte;
        velocidadBoya = Vector3.zero;
        Hundimiento = 0f;
        rutinaBoya = null;
    }

    // ------------------------------------------------------------------ boya y sedal

    void ActualizarBoya()
    {
        switch (EstadoActual)
        {
            case Estado.EnSoporte:
            case Estado.EnMano:
                // Cuelga de la punta con un poco de balanceo.
                Vector3 objetivo = punta.position + Vector3.down * largoColgando;
                boya.position = Vector3.SmoothDamp(boya.position, objetivo, ref velocidadBoya, 0.08f);
                Vector3 desdePunta = boya.position - punta.position;
                if (desdePunta.magnitude > largoColgando) boya.position = punta.position + desdePunta.normalized * largoColgando;
                boya.rotation = Quaternion.Slerp(boya.rotation, Quaternion.FromToRotation(Vector3.up, -desdePunta.normalized), 0.3f);
                break;
            case Estado.EnAgua:
                float tt = Time.time - tiempoAgua;
                float h = Hundimiento;
                // Al caer se hunde un poco y rebota; luego flota con el oleaje.
                float rebote = -0.07f * Mathf.Exp(-tt * 5f) * Mathf.Cos(tt * 16f);
                float oleaje = Mathf.Sin(tt * 2.2f) * 0.008f;
                // Con el pez picando da tirones de lado además de hundirse.
                Vector3 tiron = new Vector3(Mathf.Sin(tt * 17f), 0f, Mathf.Cos(tt * 13f)) * (0.045f * h);
                // Flota 3 cm por encima del nivel: las olas del shader del agua suben hasta 5 cm y la taparían.
                boya.position = new Vector3(puntoAgua.x, nivelAgua + 0.03f + rebote + oleaje - h * 0.1f, puntoAgua.z) + tiron;
                var inclinacion = Quaternion.Euler(
                    Mathf.Sin(tt * 1.7f) * 4f + h * Mathf.Sin(tt * 19f) * 18f, 0f,
                    Mathf.Cos(tt * 1.3f) * 4f + h * Mathf.Cos(tt * 15f) * 14f);
                boya.rotation = Quaternion.Slerp(boya.rotation, inclinacion, Time.deltaTime * 8f);
                break;
            case Estado.Volando:
            case Estado.Recogiendo:
                boya.rotation = Quaternion.Slerp(boya.rotation, Quaternion.identity, Time.deltaTime * 4f);
                break;
        }
    }

    void DibujarSedal()
    {
        Vector3 a = punta.position;
        Vector3 b = boyaEnganche ? boyaEnganche.position : boya.position;
        float distancia = Vector3.Distance(a, b);
        // Con el pez picando el sedal se tensa.
        float caida = EstadoActual == Estado.EnAgua ? Mathf.Min(distancia * 0.08f, 1.2f) * (1f - 0.8f * Hundimiento)
                    : EstadoActual == Estado.Volando ? distancia * 0.03f : 0f;
        Vector3 control = (a + b) * 0.5f + Vector3.down * caida;
        if (EstadoActual == Estado.EnAgua) control.y = Mathf.Max(control.y, nivelAgua + 0.02f);
        int n = sedal.positionCount;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)(n - 1);
            sedal.SetPosition(i, (1 - t) * (1 - t) * a + 2 * (1 - t) * t * control + t * t * b);
        }
    }

    // ------------------------------------------------------------------ pruebas sin casco

    /// <summary>Lanza la boya a un punto del agua sin hacer el gesto (pruebas en el editor).</summary>
    public bool SimularLanzamiento(Vector3 destino)
    {
        if (!isActiveAndEnabled || (EstadoActual != Estado.EnSoporte && EstadoActual != Estado.EnMano)) return false;
        destino.y = nivelAgua;
        if (!HayAgua(destino)) return false;
        Vector3 origenAgua = new Vector3(punta.position.x, nivelAgua, punta.position.z);
        if (rutinaBoya != null) StopCoroutine(rutinaBoya);
        rutinaBoya = StartCoroutine(Lanzar(destino, Vector3.Distance(origenAgua, destino)));
        return true;
    }

    /// <summary>Hace como si el jugador hubiera hecho el gesto de recoger (pruebas en el editor).</summary>
    public bool SimularRecogida()
    {
        if (!isActiveAndEnabled || EstadoActual != Estado.EnAgua) return false;
        Recoger();
        return true;
    }

    /// <summary>Mueve la boya en el agua (el pez la arrastra). No sale del agua: si hay barco o tierra se queda.</summary>
    public void MoverBoya(Vector3 punto)
    {
        if (EstadoActual != Estado.EnAgua) return;
        punto.y = nivelAgua;
        if (HayAgua(punto)) puntoAgua = punto;
    }

    /// <summary>Fin de la pelea: trae la boya sin avisar de nada (el resultado ya lo ha decidido la tarea 4).</summary>
    public void TraerBoyaSinAviso()
    {
        Enganchado = false;
        // PescaPicada.Cancelar puede llamarse durante OnDisable del mismo objeto.
        if (!isActiveAndEnabled || EstadoActual != Estado.EnAgua) return;
        recogidaArmada = false;
        if (rutinaBoya != null) StopCoroutine(rutinaBoya);
        rutinaBoya = StartCoroutine(TraerBoya());
    }

    /// <summary>true si en ese punto hay agua (sin barco ni tierra encima).</summary>
    public bool EsAgua(Vector3 punto) => HayAgua(punto);

    /// <summary>
    /// Trae la boya sin contar como recogida (fin de nivel, reinicio...). Avisa con LanceCancelado,
    /// así la picada en curso se corta sin dar el pez por escapado.
    /// </summary>
    public void RecogerBoya()
    {
        if (!isActiveAndEnabled || (EstadoActual != Estado.Volando && EstadoActual != Estado.EnAgua)) return;
        lanzamientoArmado = recogidaArmada = false;
        LanceCancelado?.Invoke();
        if (!isActiveAndEnabled) return;
        if (rutinaBoya != null) StopCoroutine(rutinaBoya);
        rutinaBoya = StartCoroutine(TraerBoya());
    }

    // ------------------------------------------------------------------ utilidades

    /// <summary>Vibración en el mando que sujeta la caña (también la usa la tarea 4).</summary>
    public void Vibrar(float intensidad, float duracion)
    {
        if (mano) mano.SendHapticImpulse(intensidad, duracion);
    }

    // Gira la manivela (y el rotor, más deprisa) y da un clic de vibración por cada cuarto de vuelta.
    void GirarCarrete(float grados)
    {
        float antes = giroCarrete;
        giroCarrete += grados;
        if (manivela) manivela.localRotation = manivelaInicial * Quaternion.AngleAxis(giroCarrete, Vector3.right);
        if (rotor) rotor.localRotation = rotorInicial * Quaternion.AngleAxis(giroCarrete * 1.6f, Vector3.forward);
        if (Agarrada && Mathf.FloorToInt(giroCarrete / 90f) != Mathf.FloorToInt(antes / 90f)) Vibrar(0.14f, 0.015f);
    }

    /// <summary>Sonido que sale del carrete (freno durante la pelea, tirones...).</summary>
    public void SonarCarrete(string clip, float volumen) => Sonar(audioCana, clip, volumen);

    void Sonar(AudioSource fuente, string clip, float volumen)
    {
        var c = Resources.Load<AudioClip>("SereneLakeAudio/" + clip);
        if (!c || !fuente) return;
        fuente.clip = c;
        fuente.volume = volumen;
        fuente.Play();
    }

    static Transform Buscar(Transform raiz, string nombre)
    {
        if (!raiz) return null;
        if (raiz.name == nombre) return raiz;
        for (int i = 0; i < raiz.childCount; i++)
        {
            var t = Buscar(raiz.GetChild(i), nombre);
            if (t) return t;
        }
        return null;
    }
}
