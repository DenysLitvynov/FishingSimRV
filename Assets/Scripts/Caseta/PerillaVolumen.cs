using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Perilla de la radio: se agarra (con la mano o con el rayo) y se gira la muñeca.
// A la derecha sube y a la izquierda baja, con una muesca que vibra y suena cada 5 %.
[RequireComponent(typeof(XRSimpleInteractable))]
public sealed class PerillaVolumen : MonoBehaviour
{
    [SerializeField] AudioJuego.Volumen volumen;
    [SerializeField] RadioAjustes radio;
    [SerializeField] float gradosMaximos = 135f;     // a cada lado del centro
    [SerializeField] float gradosMunecaTotal = 150f; // giro de muñeca para ir de 0 a 100 %

    XRSimpleInteractable interactable;
    IXRSelectInteractor mano;
    Quaternion reposo;
    Quaternion anterior;
    float valor;
    int muesca;
    bool listo;

    void Awake()
    {
        interactable = GetComponent<XRSimpleInteractable>();
        Preparar();
    }

    void Preparar()
    {
        if (listo) return;
        reposo = transform.localRotation;
        listo = true;
    }

    void OnEnable()
    {
        interactable.selectEntered.AddListener(AlAgarrar);
        interactable.selectExited.AddListener(AlSoltar);
    }

    void OnDisable()
    {
        interactable.selectEntered.RemoveListener(AlAgarrar);
        interactable.selectExited.RemoveListener(AlSoltar);
        mano = null;
    }

    void AlAgarrar(SelectEnterEventArgs args)
    {
        mano = args.interactorObject;
        anterior = mano.transform.rotation;
        valor = AudioJuego.Leer(volumen);
        muesca = Mathf.RoundToInt(valor * 20f);
        Vibrar(0.3f, 0.05f);
    }

    void AlSoltar(SelectExitEventArgs args)
    {
        if (args.interactorObject == mano) mano = null;
    }

    void Update()
    {
        if (mano == null) return;
        var ahora = mano.transform.rotation;
        // La perilla mira al jugador por su +Z: girar en positivo es girar a la derecha.
        float grados = Giro(ahora * Quaternion.Inverse(anterior), transform.forward);
        anterior = ahora;
        if (Mathf.Abs(grados) < 0.01f) return;
        valor = Mathf.Clamp01(valor + grados / gradosMunecaTotal);
        if (Mathf.Approximately(valor, AudioJuego.Leer(volumen))) return;
        AudioJuego.Fijar(volumen, valor);
        int m = Mathf.RoundToInt(valor * 20f);
        if (m == muesca) return;
        muesca = m;
        Vibrar(0.25f, 0.02f);
        if (radio) radio.Muesca();
    }

    /// <summary>Grados que gira q alrededor del eje indicado (sin contar otros movimientos de la mano).</summary>
    public static float Giro(Quaternion q, Vector3 eje)
    {
        float proyeccion = q.x * eje.x + q.y * eje.y + q.z * eje.z;
        return Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(proyeccion, q.w) * Mathf.Rad2Deg);
    }

    public void Mostrar(float v)
    {
        Preparar();
        transform.localRotation = reposo * Quaternion.AngleAxis(Mathf.Lerp(-gradosMaximos, gradosMaximos, v), Vector3.forward);
    }

    void Vibrar(float fuerza, float duracion)
    {
        if (mano is XRBaseInputInteractor mando) mando.SendHapticImpulse(fuerza, duracion);
    }
}
