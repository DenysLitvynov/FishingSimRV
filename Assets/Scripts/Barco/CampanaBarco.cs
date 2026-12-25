using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Campana del mástil del Orca. Se toca agarrándola con la mano o apuntándola con el rayo y pulsando agarrar.
// Se balancea como un péndulo amortiguado y suena con un tañido generado al vuelo (no necesita audio).
[RequireComponent(typeof(XRSimpleInteractable))]
public class CampanaBarco : MonoBehaviour
{
    [SerializeField] float golpeGrados = 28f;      // amplitud del primer vaivén
    [SerializeField] float frecuencia = 1.6f;      // vaivenes por segundo
    [SerializeField] float amortiguacion = 1.8f;
    [SerializeField] float volumen = 0.8f;
    [SerializeField] float esperaMinima = 0.25f;   // para no encadenar golpes al mismo tiempo

    XRSimpleInteractable interactable;
    AudioSource audioCampana;
    Quaternion reposo;
    Vector3 ejeLocal = Vector3.right;
    float amplitud, fase, ultimoToque = -10f;

    static AudioClip tanido;

    void Awake()
    {
        interactable = GetComponent<XRSimpleInteractable>();
        reposo = transform.localRotation;
        audioCampana = gameObject.AddComponent<AudioSource>();
        audioCampana.playOnAwake = false;
        audioCampana.spatialBlend = 1f;
        audioCampana.minDistance = 1.5f;
        audioCampana.maxDistance = 40f;
        audioCampana.rolloffMode = AudioRolloffMode.Linear;
        AudioJuego.Enrutar(audioCampana, AudioJuego.Canal.Efectos);
        audioCampana.clip = tanido ? tanido : (tanido = CrearTanido());
    }

    void OnEnable() => interactable.selectEntered.AddListener(AlSeleccionar);
    void OnDisable() => interactable.selectEntered.RemoveListener(AlSeleccionar);

    void AlSeleccionar(SelectEnterEventArgs args)
    {
        // El balanceo va en la dirección en la que llega la mano.
        Vector3 desde = args.interactorObject.transform.position;
        Tocar(desde, 1f);
        if (args.interactorObject is XRBaseInputInteractor mando) mando.SendHapticImpulse(0.7f, 0.12f);
    }

    public void Tocar(Vector3 desde, float fuerza)
    {
        if (Time.time - ultimoToque < esperaMinima) return;
        ultimoToque = Time.time;
        // Eje de giro horizontal, perpendicular a la llegada del golpe.
        Vector3 dir = transform.position - desde;
        dir.y = 0f;
        if (dir.sqrMagnitude < 1e-4f) dir = transform.parent ? transform.parent.forward : Vector3.forward;
        Vector3 ejeMundo = Vector3.Cross(Vector3.up, dir.normalized);
        ejeLocal = (transform.parent ? transform.parent.InverseTransformDirection(ejeMundo) : ejeMundo).normalized;
        amplitud = Mathf.Min(amplitud * 0.5f + golpeGrados * fuerza, golpeGrados * 1.4f);
        fase = 0f;
        audioCampana.pitch = Random.Range(0.97f, 1.03f);
        audioCampana.PlayOneShot(audioCampana.clip, volumen * Mathf.Clamp01(0.55f + 0.45f * fuerza));
    }

    void Update()
    {
        if (amplitud < 0.05f) { transform.localRotation = reposo; amplitud = 0f; return; }
        fase += Time.deltaTime;
        amplitud *= Mathf.Exp(-amortiguacion * Time.deltaTime);
        float angulo = amplitud * Mathf.Sin(fase * frecuencia * 2f * Mathf.PI);
        transform.localRotation = Quaternion.AngleAxis(angulo, ejeLocal) * reposo;
    }

    // Tañido de campana de barco: varios parciales inarmónicos que se apagan a distinto ritmo.
    static AudioClip CrearTanido()
    {
        const int frecuenciaMuestreo = 44100;
        const float duracion = 2.6f;
        int n = (int)(frecuenciaMuestreo * duracion);
        float[] datos = new float[n];
        float baseHz = 640f;
        float[] relacion = { 0.5f, 1f, 1.19f, 1.5f, 2f, 2.74f, 3.01f, 4.1f };
        float[] volumenParcial = { 0.30f, 1f, 0.55f, 0.42f, 0.32f, 0.18f, 0.12f, 0.06f };
        float[] caida = { 0.9f, 1.4f, 2.1f, 2.6f, 3.3f, 4.6f, 5.8f, 8f };
        var azar = new System.Random(7);
        float maximo = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)frecuenciaMuestreo;
            float s = 0f;
            for (int k = 0; k < relacion.Length; k++)
                s += volumenParcial[k] * Mathf.Exp(-caida[k] * t) * Mathf.Sin(2f * Mathf.PI * baseHz * relacion[k] * t + k);
            // Ataque corto y un poco de ruido metálico al golpear.
            s *= Mathf.Clamp01(t / 0.003f);
            s += (float)(azar.NextDouble() * 2 - 1) * 0.25f * Mathf.Exp(-t * 60f);
            datos[i] = s;
            maximo = Mathf.Max(maximo, Mathf.Abs(s));
        }
        for (int i = 0; i < n; i++) datos[i] *= 0.85f / maximo;
        var clip = AudioClip.Create("Campana", n, 1, frecuenciaMuestreo, false);
        clip.SetData(datos, 0);
        return clip;
    }
}
