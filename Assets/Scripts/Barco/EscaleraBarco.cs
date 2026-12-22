using UnityEngine;
using Unity.XR.CoreUtils;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Climbing;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

// Escalera de la cabina del Orca (junto al mástil). Se sube agarrando los peldaños con las manos (ClimbInteractable).
// Al llegar arriba y soltar, el jugador pasa al techo de la cabina para no quedarse colgado del borde.
[RequireComponent(typeof(ClimbInteractable))]
public class EscaleraBarco : MonoBehaviour
{
    [SerializeField] Transform destinoArriba;        // punto del techo donde se queda el jugador
    [SerializeField] float margenTecho = 0.85f;      // a cuánto del techo deben estar los pies para pasar arriba
    [SerializeField] float distanciaAgarre = 0.3f;   // solo se agarra con la mano cerca, no con el rayo

    ClimbInteractable escalera;
    XROrigin origen;
    TeleportationProvider teletransporte;
    int manos;

    void Awake()
    {
        escalera = GetComponent<ClimbInteractable>();
        // ClimbInteractable añade un Rigidbody: la escalera va fija al barco, nunca debe caer.
        if (TryGetComponent(out Rigidbody cuerpo)) { cuerpo.isKinematic = true; cuerpo.useGravity = false; }
        escalera.selectFilters.Add(new XRSelectFilterDelegate((interactor, interactable) =>
        {
            var col = GetComponent<Collider>();
            Vector3 mano = interactor.GetAttachTransform(interactable).position;
            return !col || Vector3.Distance(col.ClosestPoint(mano), mano) <= distanciaAgarre;
        }));
    }

    void OnEnable()
    {
        escalera.selectEntered.AddListener(AlAgarrar);
        escalera.selectExited.AddListener(AlSoltar);
    }

    void OnDisable()
    {
        escalera.selectEntered.RemoveListener(AlAgarrar);
        escalera.selectExited.RemoveListener(AlSoltar);
    }

    void Buscar()
    {
        if (!origen) origen = FindFirstObjectByType<XROrigin>();
        if (!teletransporte && origen) teletransporte = origen.GetComponentInChildren<TeleportationProvider>(true);
    }

    void AlAgarrar(SelectEnterEventArgs args)
    {
        Buscar();
        manos++;
        if (args.interactorObject is XRBaseInputInteractor mando) mando.SendHapticImpulse(0.25f, 0.05f);
    }

    void AlSoltar(SelectExitEventArgs args)
    {
        manos = Mathf.Max(0, manos - 1);
        if (manos > 0 || !origen || !destinoArriba || !teletransporte) return;
        // Solo si ha subido de verdad: los pies ya están cerca del techo. Si suelta a medio camino, cae a cubierta.
        if (origen.transform.position.y < destinoArriba.position.y - margenTecho) return;
        teletransporte.QueueTeleportRequest(new TeleportRequest
        {
            destinationPosition = destinoArriba.position,
            destinationRotation = destinoArriba.rotation,
            matchOrientation = MatchOrientation.None,
        });
    }
}
