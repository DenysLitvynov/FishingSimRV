using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Puerta de la cabina del Orca. Cada vez que se agarra (con la mano o con el rayo) se abre o se cierra,
// girando sobre la bisagra con un movimiento suave y el crujido de la madera.
[RequireComponent(typeof(XRSimpleInteractable))]
public class PuertaCabina : MonoBehaviour
{
    [SerializeField] float anguloAbierta = 105f;   // con signo: hacia fuera de la cabina
    [SerializeField] float duracion = 0.9f;
    [SerializeField] bool empiezaAbierta;

    XRSimpleInteractable interactable;
    AudioSource audioPuerta;
    Quaternion cerrada, abierta;
    float progreso, objetivo;

    public bool Abierta => objetivo > 0.5f;

    void Awake()
    {
        interactable = GetComponent<XRSimpleInteractable>();
        cerrada = transform.localRotation;
        // La bisagra es vertical: el eje es el "arriba" del mundo visto desde el padre.
        Vector3 eje = transform.parent ? transform.parent.InverseTransformDirection(Vector3.up) : Vector3.up;
        abierta = Quaternion.AngleAxis(anguloAbierta, eje) * cerrada;
        progreso = objetivo = empiezaAbierta ? 1f : 0f;
        transform.localRotation = empiezaAbierta ? abierta : cerrada;

        audioPuerta = gameObject.AddComponent<AudioSource>();
        audioPuerta.playOnAwake = false;
        audioPuerta.spatialBlend = 1f;
        audioPuerta.minDistance = 1f;
        audioPuerta.maxDistance = 20f;
        AudioJuego.Enrutar(audioPuerta, AudioJuego.Canal.Efectos);
        audioPuerta.clip = Resources.Load<AudioClip>("SereneLakeAudio/boat_wood_creak");
    }

    void OnEnable() => interactable.selectEntered.AddListener(AlSeleccionar);
    void OnDisable() => interactable.selectEntered.RemoveListener(AlSeleccionar);

    void AlSeleccionar(SelectEnterEventArgs args)
    {
        Alternar();
        if (args.interactorObject is XRBaseInputInteractor mando) mando.SendHapticImpulse(0.35f, 0.08f);
    }

    public void Alternar()
    {
        objetivo = objetivo > 0.5f ? 0f : 1f;
        if (audioPuerta.clip)
        {
            audioPuerta.pitch = objetivo > 0.5f ? 1f : 0.9f;
            audioPuerta.Play();
        }
    }

    void Update()
    {
        if (Mathf.Approximately(progreso, objetivo)) return;
        progreso = Mathf.MoveTowards(progreso, objetivo, Time.deltaTime / duracion);
        // Arranca suave y frena al final.
        transform.localRotation = Quaternion.Slerp(cerrada, abierta, Mathf.SmoothStep(0f, 1f, progreso));
    }
}
