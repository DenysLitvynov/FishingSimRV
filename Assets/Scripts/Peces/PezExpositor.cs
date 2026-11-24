using UnityEngine;

// Muestra un pez capturado girando sobre su eje vertical, con su propia luz.
// Estructura de Assets/Prefabs/Peces/Expositor/PezCapturado_*.prefab:
//   PezCapturado_X (este script, no gira)
//   ├─ Giro (gira)  └─ Modelo (prefab del pez)
//   └─ Luces (fijas respecto al jugador): LuzPrincipal, LuzRelleno
[DisallowMultipleComponent]
public class PezExpositor : MonoBehaviour
{
    [Tooltip("Grados por segundo alrededor del eje vertical del mundo.")]
    public float gradosPorSegundo = 45f;

    [Tooltip("Si es mayor que 0, el lado más largo del pez se reduce a esta medida en metros (los peces más pequeños no se tocan). 0 = escala real.")]
    public float tamanoMaximo = 0f;

    [Tooltip("Transform que gira (hijo 'Giro').")]
    public Transform giro;

    [Tooltip("Modelo del pez (hijo de 'Giro').")]
    public Transform modelo;

    Vector3 escalaInicial = Vector3.one;
    bool iniciado;

    void Awake()
    {
        if (giro == null) giro = transform;
        if (modelo == null)
        {
            var r = GetComponentInChildren<Renderer>();
            if (r != null) modelo = r.transform;
        }
        if (modelo != null) escalaInicial = modelo.localScale;
        iniciado = true;
        AplicarTamano();
    }

    // Llamar tras cambiar tamanoMaximo en tiempo de ejecución.
    public void AplicarTamano()
    {
        if (!iniciado || modelo == null) return;
        modelo.localScale = escalaInicial;
        if (tamanoMaximo <= 0f) return;
        var r = modelo.GetComponentInChildren<Renderer>();
        if (r == null) return;
        Vector3 s = r.bounds.size;
        float mayor = Mathf.Max(s.x, Mathf.Max(s.y, s.z));
        if (mayor > tamanoMaximo) modelo.localScale = escalaInicial * (tamanoMaximo / mayor);
    }

    void Update()
    {
        giro.Rotate(Vector3.up, gradosPorSegundo * Time.deltaTime, Space.World);
    }
}
