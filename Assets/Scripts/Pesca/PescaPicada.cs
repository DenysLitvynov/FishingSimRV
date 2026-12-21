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
// Se monta sola junto a CanaPesca. No suma puntos ni lleva el tiempo: eso es de la tarea 5,
// que recibe los eventos PezCapturado / PezEscapado y puede decidir la rareza de cada marca.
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
        new[] { 60f, 35f,  5f,  0f,  0f },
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

    public event Action<Pez> Picada;                      // el pez ha picado
    public event Action<Pez, Transform> PezCapturado;     // pez y marca (null si no había marca)
    public event Action<Pez, bool, Transform> PezEscapado; // pez, true si fue por recoger demasiado pronto, marca

    public enum Fase { SinPez, Esperando, Picando }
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

    // Aviso de picada sobre la boya.
    TextMeshPro exclamacion;
    LineRenderer anilloTiempo;
    Material materialAnillo;

    // Expositor del pez capturado.
    GameObject expositor;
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

        materialAnillo = CrearMaterial(new Color(1f, 0.85f, 0.25f));
        anilloTiempo = CrearAnillo("Anillo tiempo picada", materialAnillo);

        var go = new GameObject("Audio pesca");
        go.transform.SetParent(raizEfectos, false);
        audioAgua = go.AddComponent<AudioSource>();
        audioAgua.playOnAwake = false;
        audioAgua.spatialBlend = 1f;
        audioAgua.rolloffMode = AudioRolloffMode.Linear;
        audioAgua.minDistance = 2f;
        audioAgua.maxDistance = 45f;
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
        if (raizEfectos) Destroy(raizEfectos.gameObject);
    }

    // ------------------------------------------------------------------ ciclo de pesca

    void AlCaerBoya(Vector3 punto)
    {
        Cancelar();
        marcaActual = MarcaCercana(punto);
        // Con marcas en el agua (tarea 5) solo pica si la boya ha caído en una marca.
        bool hayPez = marcaActual || !HayMarcas();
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
        Sonar(cana.Boya.position, "marker_found_chime", 1f);
        rutinaVibracion = StartCoroutine(VibrarPicada());
        if (ui) { ui.ShowBite(); OcultarAvisoUI(PezActual.ventana + 1.5f); }
        Debug.Log($"PescaPicada: ha picado {PezActual.especie} ({PezActual.nombreRareza}), ventana {PezActual.ventana:F1} s.");
        Picada?.Invoke(PezActual);
    }

    IEnumerator VibrarPicada()
    {
        // Suave y a tirones, como el pez tirando de la boya.
        for (int i = 0; i < 3 && FaseActual == Fase.Picando; i++)
        {
            cana.Vibrar(0.35f, 0.07f);
            yield return new WaitForSeconds(0.16f);
        }
        rutinaVibracion = null;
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
                if (Time.time - tiempoPicada <= PezActual.ventana + margenVentana) Capturar(boya);
                else Escapar(false, boya);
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
        cana.Vibrar(0.9f, 0.3f);
        Sonar(boya, "minigame_ding_splash", 1f);
        StartCoroutine(Anillos(boya, pez.color));
        if (ui) { ui.ShowCapture(pez.especie, pez.nombreRareza, pez.puntos); OcultarAvisoUI(duracionExpositor + 0.5f); }
        MostrarPez(pez, boya);
        PezCapturado?.Invoke(pez, marca);
    }

    void Escapar(bool demasiadoPronto, Vector3 boya)
    {
        var pez = PezActual;
        var marca = marcaActual;
        Cancelar();
        string texto = demasiadoPronto ? "¡Demasiado pronto!" : "Se ha escapado";
        Debug.Log("PescaPicada: " + texto + (pez != null ? " (" + pez.especie + ")" : ""));
        cana.Vibrar(0.2f, 0.1f);
        Sonar(boya, "movement_water_swish", 0.9f);
        MostrarMensaje(texto, new Color(1f, 0.66f, 0.57f), boya);
        if (ui) { ui.ShowEscaped(demasiadoPronto ? "Has recogido antes de la picada." : "Has tardado demasiado en recoger."); OcultarAvisoUI(2.5f); }
        if (pez != null) PezEscapado?.Invoke(pez, demasiadoPronto, marca);
    }

    /// <summary>Corta la espera o la picada en curso (lance cancelado, caña soltada...).</summary>
    public void Cancelar()
    {
        if (rutinaEspera != null) { StopCoroutine(rutinaEspera); rutinaEspera = null; }
        if (rutinaVibracion != null) { StopCoroutine(rutinaVibracion); rutinaVibracion = null; }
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
        // La boya se hunde a tirones.
        cana.Hundimiento = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(t * 11f));
    }

    void LateUpdate()
    {
        if (FaseActual != Fase.Picando || !cabeza) return;
        Vector3 boya = cana.Boya.position;
        float distancia = Vector3.Distance(cabeza.transform.position, boya);
        float escala = Mathf.Max(1f, distancia * 0.35f);   // tamaño aparente parecido de cerca y de lejos

        exclamacion.transform.position = new Vector3(boya.x, cana.NivelAgua, boya.z) + Vector3.up * (0.35f * escala);
        MirarAlJugador(exclamacion.transform);
        exclamacion.transform.localScale = Vector3.one * escala * (1f + 0.12f * Mathf.Sin(Time.time * 14f));

        float restante = 1f - Mathf.Clamp01((Time.time - tiempoPicada) / PezActual.ventana);
        anilloTiempo.widthMultiplier = 0.035f * escala;
        Colocar(anilloTiempo, new Vector3(boya.x, cana.NivelAgua + 0.03f, boya.z), Mathf.Lerp(0.08f, 0.55f, restante) * escala);
    }

    // ------------------------------------------------------------------ pez delante de la cara

    void MostrarPez(Pez pez, Vector3 desde)
    {
        if (rutinaExpositor != null) StopCoroutine(rutinaExpositor);
        if (expositor) Destroy(expositor);
        rutinaExpositor = StartCoroutine(Expositor(pez, desde));
    }

    IEnumerator Expositor(Pez pez, Vector3 desde)
    {
        // Sitio fijo en el mundo delante de la cara (no sigue a la cabeza: así no marea).
        Vector3 ojos = cabeza ? cabeza.transform.position : transform.position + Vector3.up;
        Vector3 delante = cabeza ? Vector3.ProjectOnPlane(cabeza.transform.forward, Vector3.up) : transform.forward;
        if (delante.sqrMagnitude < 0.01f) delante = Vector3.forward;
        delante.Normalize();
        Vector3 destino = ojos + delante * distanciaExpositor - Vector3.up * 0.04f;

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
        etiqueta.transform.localPosition = Vector3.down * (AltoModelo(modelo) * 0.5f + 0.09f);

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
            yield return null;
        }

        // Se encoge y desaparece.
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.25f)
        {
            if (!expositor) yield break;
            expositor.transform.localScale = Vector3.one * (1f - t);
            yield return null;
        }
        Destroy(expositor);
        expositor = null;
        rutinaExpositor = null;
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
                ex.tamanoMaximo = tamanoExpositor;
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

    static float AltoModelo(GameObject modelo)
    {
        var rs = modelo.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return 0.15f;
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        // Mientras gira puede verse de lado o de frente: altura real más algo de margen.
        return Mathf.Max(b.size.y, 0.1f);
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
