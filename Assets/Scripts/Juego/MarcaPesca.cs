using System.Collections.Generic;
using UnityEngine;

// Tarea 5 (Sprint 3B): una marca de pesca en el agua.
// El color dice la rareza del pez que hay debajo (gris, verde, azul, violeta o dorado).
// Se ve como un aro que respira, ondas que salen hacia fuera y burbujas que suben; las marcas
// raras tienen más ondas y una columna de luz para encontrarlas desde lejos.
// Aparece creciendo, parpadea los últimos segundos y se apaga sola al acabar su tiempo,
// salvo si la boya está pescando en ella. La crea y la quita PartidaPesca.
[DisallowMultipleComponent]
public sealed class MarcaPesca : MonoBehaviour
{
    public enum Final { Caducada, Capturada, Espantada, Retirada }

    public int Rareza { get; private set; }
    public Color Color { get; private set; }
    /// <summary>Segundos que le quedan (no baja mientras la boya está en ella o con el juego en pausa).</summary>
    public float TiempoRestante { get; private set; }
    public bool Activa => !cerrando;

    /// <summary>Se llama al apagarse del todo, justo antes de destruirse.</summary>
    public System.Action<MarcaPesca, Final> AlTerminar;

    const float RadioAro = 0.85f;
    const int PuntosAro = 40;
    const float Parpadeo = 3f;

    static Material material;
    readonly List<LineRenderer> ondas = new List<LineRenderer>();
    readonly List<LineRenderer> burbujas = new List<LineRenderer>();
    readonly List<float> faseBurbuja = new List<float>();
    LineRenderer aro;
    LineRenderer disco;       // fondo translúcido: un aro tan ancho como su radio se ve como un círculo lleno
    LineRenderer columna;
    Camera cabeza;
    float nacimiento;
    float aparicion;          // 0 -> 1 al aparecer
    float cierre = 1f;        // 1 -> 0 al desaparecer
    bool cerrando;
    Final final;
    bool pausada;

    public static MarcaPesca Crear(Transform padre, Vector3 punto, int rareza, float duracion)
    {
        var go = new GameObject("Marca " + PescaPicada.Peces[rareza].nombreColor);
        go.transform.SetParent(padre, true);
        go.transform.position = punto;
        var m = go.AddComponent<MarcaPesca>();
        m.Iniciar(rareza, duracion);
        return m;
    }

    void Iniciar(int rareza, float duracion)
    {
        Rareza = Mathf.Clamp(rareza, 0, PescaPicada.Peces.Length - 1);
        // El color de la rareza, más vivo: los tonos pastel del pez apenas se distinguen sobre el agua oscura.
        Color.RGBToHSV(PescaPicada.Peces[Rareza].color, out float h, out float s, out float v);
        Color = Rareza == 0 ? new Color(0.92f, 0.95f, 0.97f) : Color.HSVToRGB(h, Mathf.Max(s, 0.6f), 1f);
        TiempoRestante = duracion;
        nacimiento = Time.time;
        cabeza = Camera.main;
        var origin = FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
        if (origin && origin.Camera) cabeza = origin.Camera;
        if (!material) material = Resources.Load<Material>("Juego/MarcaTransparente");

        disco = CrearLinea("Disco", PuntosAro, true, RadioAro);
        aro = CrearLinea("Aro", PuntosAro, true, 0.08f);
        int numOndas = 2 + Rareza / 2;               // 2, 2, 3, 3, 4
        for (int i = 0; i < numOndas; i++) ondas.Add(CrearLinea("Onda", PuntosAro, true, 0.03f));
        int numBurbujas = 4 + Rareza;
        for (int i = 0; i < numBurbujas; i++)
        {
            burbujas.Add(CrearLinea("Burbuja", 10, true, 0.012f));
            faseBurbuja.Add(Random.value);
        }
        if (Rareza >= 3)
        {
            // Columna de luz para las marcas épicas y legendarias: se ve desde lejos.
            columna = CrearLinea("Columna de luz", 2, false, 0.12f);
            columna.alignment = LineAlignment.View;
            columna.SetPosition(0, Vector3.zero);
            columna.SetPosition(1, Vector3.up * (Rareza == 4 ? 3.2f : 2.2f));
            columna.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0.35f);
        }
        Dibujar();
    }

    /// <summary>Apaga la marca con una animación (y avisa con AlTerminar al acabar).</summary>
    public void Cerrar(Final motivo)
    {
        if (cerrando) return;
        cerrando = true;
        final = motivo;
        CanaPesca.QuitarMarca(transform);
    }

    public void Pausar(bool pausa) { pausada = pausa; }

    void Update()
    {
        if (cerrando)
        {
            // Capturada: un destello que se abre; caducada o espantada: se apaga encogiéndose.
            cierre -= Time.deltaTime / (final == Final.Capturada ? 0.5f : 0.7f);
            if (cierre <= 0f)
            {
                AlTerminar?.Invoke(this, final);
                Destroy(gameObject);
                return;
            }
        }
        else
        {
            aparicion = Mathf.Min(1f, aparicion + Time.deltaTime / 0.6f);
            bool enUso = PescaPicada.Instancia && PescaPicada.Instancia.MarcaActual == transform;
            if (!pausada && !enUso) TiempoRestante -= Time.deltaTime;
            if (TiempoRestante <= 0f) Cerrar(Final.Caducada);
        }
        Dibujar();
    }

    void Dibujar()
    {
        float t = Time.time - nacimiento;
        float crecer = Suave(aparicion);
        float apagar = cerrando ? cierre : 1f;
        // Parpadeo suave los últimos segundos: avisa de que la marca se va a ir.
        float aviso = !cerrando && TiempoRestante < Parpadeo ? 0.55f + 0.45f * Mathf.Cos(t * 9f) : 1f;
        float alfa = apagar * aviso;
        Vector3 centro = transform.position;

        float radio = RadioAro * crecer * (1f + 0.06f * Mathf.Sin(t * 3f));
        if (cerrando && final == Final.Capturada) radio *= 1f + (1f - cierre) * 1.5f;
        else if (cerrando) radio *= 0.6f + 0.4f * cierre;
        Circulo(aro, centro, radio);
        Pintar(aro, 0.95f * alfa);
        aro.widthMultiplier = 0.08f * crecer;
        Circulo(disco, centro, radio * 0.5f);
        Pintar(disco, (Rareza == 0 ? 0.12f : 0.22f) * alfa);
        disco.widthMultiplier = radio;

        // Ondas que nacen en el aro y se abren hasta desaparecer.
        for (int i = 0; i < ondas.Count; i++)
        {
            float k = (t * 0.45f + i / (float)ondas.Count) % 1f;
            Circulo(ondas[i], centro, Mathf.Lerp(RadioAro * 0.8f, RadioAro * 2.6f, k) * crecer);
            Pintar(ondas[i], (1f - k) * 0.7f * alfa);
            ondas[i].widthMultiplier = Mathf.Lerp(0.06f, 0.015f, k) * crecer;
        }

        // Burbujas que suben dentro del aro y se apagan arriba.
        Quaternion haciaCabeza = HaciaCabeza(centro);
        for (int i = 0; i < burbujas.Count; i++)
        {
            float k = (t * (0.35f + 0.1f * (i % 3)) + faseBurbuja[i]) % 1f;
            float angulo = faseBurbuja[i] * Mathf.PI * 2f + i * 2.4f;
            float r = RadioAro * 0.55f * ((i * 0.37f + faseBurbuja[i]) % 1f);
            Vector3 p = centro + new Vector3(Mathf.Cos(angulo) * r, k * 0.5f, Mathf.Sin(angulo) * r);
            var b = burbujas[i];
            b.transform.SetPositionAndRotation(p, haciaCabeza);
            float tam = Mathf.Lerp(0.025f, 0.05f, (i * 0.61f) % 1f) * crecer;
            for (int j = 0; j < b.positionCount; j++)
            {
                float a = j * Mathf.PI * 2f / b.positionCount;
                b.SetPosition(j, new Vector3(Mathf.Cos(a) * tam, Mathf.Sin(a) * tam, 0f));
            }
            Pintar(b, Mathf.Sin(k * Mathf.PI) * 0.85f * alfa);
        }

        if (columna)
        {
            Color arriba = Color; arriba.a = 0f;
            Color abajo = Color; abajo.a = (0.35f + 0.1f * Mathf.Sin(t * 2f)) * alfa * crecer;
            columna.startColor = abajo;
            columna.endColor = arriba;
            columna.transform.position = centro;
        }
    }

    Quaternion HaciaCabeza(Vector3 desde)
    {
        if (!cabeza) return Quaternion.identity;
        Vector3 d = desde - cabeza.transform.position;
        return d.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(d, Vector3.up) : Quaternion.identity;
    }

    void Pintar(LineRenderer lr, float alfa)
    {
        Color c = Color; c.a = Mathf.Clamp01(alfa);
        lr.startColor = lr.endColor = c;
    }

    static void Circulo(LineRenderer lr, Vector3 centro, float radio)
    {
        int n = lr.positionCount;
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            lr.SetPosition(i, centro + new Vector3(Mathf.Cos(a) * radio, 0f, Mathf.Sin(a) * radio));
        }
    }

    static float Suave(float x) { x = Mathf.Clamp01(x); return 1f - (1f - x) * (1f - x) * (1f - x); }

    LineRenderer CrearLinea(string nombre, int puntos, bool cerrada, float ancho)
    {
        var go = new GameObject(nombre);
        go.transform.SetParent(transform, false);
        var lr = go.AddComponent<LineRenderer>();
        bool burbuja = nombre == "Burbuja";
        bool vertical = nombre == "Columna de luz";
        lr.useWorldSpace = !burbuja && !vertical;
        lr.loop = cerrada;
        lr.positionCount = puntos;
        lr.widthMultiplier = ancho;
        lr.numCornerVertices = burbuja ? 1 : 2;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        lr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        lr.sharedMaterial = material;
        // Por encima del agua (también transparente), que si no la taparía.
        lr.sortingOrder = 20;
        if (!burbuja && !vertical)
        {
            // Plano sobre el agua.
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            lr.alignment = LineAlignment.TransformZ;
        }
        else if (burbuja) lr.alignment = LineAlignment.TransformZ;
        return lr;
    }
}
