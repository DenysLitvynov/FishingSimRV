using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Caja de señuelos del Orca. Se puede coger y mover; mientras se sujeta, la tapa se abre y se ven los señuelos.
// Con el gatillo (activar) se abre o se cierra a voluntad. Si cae al agua o se aleja demasiado, vuelve a su sitio.
[RequireComponent(typeof(XRGrabInteractable), typeof(Rigidbody))]
public class CajaSenuelos : MonoBehaviour
{
    [SerializeField] Transform tapa;
    [SerializeField] float anguloAbierta = -110f;   // con signo: hacia atrás, sobre la bisagra
    [SerializeField] float velocidadTapa = 3f;
    [SerializeField] float distanciaMaxima = 9f;

    XRGrabInteractable agarre;
    Rigidbody cuerpo;
    AudioSource audioCaja;
    Transform padreInicial;
    Vector3 posicionInicial;
    Quaternion rotacionInicial, tapaCerrada, tapaAbierta;
    float abrir, objetivo, fueraDesde = -1f;

    void Awake()
    {
        agarre = GetComponent<XRGrabInteractable>();
        cuerpo = GetComponent<Rigidbody>();
        padreInicial = transform.parent;
        posicionInicial = transform.localPosition;
        rotacionInicial = transform.localRotation;
        if (tapa)
        {
            tapaCerrada = tapa.localRotation;
            tapaAbierta = Quaternion.AngleAxis(anguloAbierta, Vector3.right) * tapaCerrada;
        }
        audioCaja = gameObject.AddComponent<AudioSource>();
        audioCaja.playOnAwake = false;
        audioCaja.spatialBlend = 1f;
        audioCaja.minDistance = 0.8f;
        audioCaja.maxDistance = 12f;
        AudioJuego.Enrutar(audioCaja, AudioJuego.Canal.Efectos);
        audioCaja.clip = Resources.Load<AudioClip>("SereneLakeAudio/ui_boton_serenelake");
    }

    void OnEnable()
    {
        agarre.selectEntered.AddListener(AlCoger);
        agarre.selectExited.AddListener(AlSoltar);
        agarre.activated.AddListener(AlActivar);
    }

    void OnDisable()
    {
        agarre.selectEntered.RemoveListener(AlCoger);
        agarre.selectExited.RemoveListener(AlSoltar);
        agarre.activated.RemoveListener(AlActivar);
    }

    void AlCoger(SelectEnterEventArgs args)
    {
        Tapa(true);
        if (args.interactorObject is XRBaseInputInteractor mando) mando.SendHapticImpulse(0.3f, 0.06f);
    }

    void AlSoltar(SelectExitEventArgs args)
    {
        if (!agarre.isSelected) Tapa(false);
    }

    void AlActivar(ActivateEventArgs args) => Tapa(objetivo < 0.5f);

    void Tapa(bool abierta)
    {
        float nuevo = abierta ? 1f : 0f;
        if (Mathf.Approximately(nuevo, objetivo)) return;
        objetivo = nuevo;
        if (audioCaja.clip)
        {
            audioCaja.pitch = abierta ? 1.1f : 0.85f;
            audioCaja.PlayOneShot(audioCaja.clip, 0.5f);
        }
    }

    void Update()
    {
        if (tapa && !Mathf.Approximately(abrir, objetivo))
        {
            abrir = Mathf.MoveTowards(abrir, objetivo, Time.deltaTime * velocidadTapa);
            tapa.localRotation = Quaternion.Slerp(tapaCerrada, tapaAbierta, Mathf.SmoothStep(0f, 1f, abrir));
        }

        // Caída al agua o lanzada lejos: tras un momento vuelve a su sitio en cubierta.
        if (agarre.isSelected) { fueraDesde = -1f; return; }
        Vector3 casa = padreInicial ? padreInicial.TransformPoint(posicionInicial) : posicionInicial;
        bool fuera = transform.position.y < casa.y - 0.6f || Vector3.Distance(transform.position, casa) > distanciaMaxima;
        if (!fuera) { fueraDesde = -1f; return; }
        if (fueraDesde < 0f) fueraDesde = Time.time;
        else if (Time.time - fueraDesde > 1.5f) VolverASuSitio();
    }

    public void VolverASuSitio()
    {
        fueraDesde = -1f;
        if (transform.parent != padreInicial) transform.SetParent(padreInicial, true);
        cuerpo.linearVelocity = Vector3.zero;
        cuerpo.angularVelocity = Vector3.zero;
        transform.localPosition = posicionInicial;
        transform.localRotation = rotacionInicial;
        cuerpo.position = transform.position;
        cuerpo.rotation = transform.rotation;
        Tapa(false);
    }
}
