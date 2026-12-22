using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Cubo de las capturas del Orca. Cuando el pez enseñado tras la captura se cierra, una copia pequeña
// salta desde allí hasta el cubo y se queda flotando en el agua. Al empezar un nivel el cubo se vacía.
public class CuboCapturas : MonoBehaviour
{
    [SerializeField] Transform superficieAgua;      // centro del agua del cubo
    [SerializeField] float radioAgua = 0.12f;
    [SerializeField] float largoPez = 0.18f;
    [SerializeField] float duracionSalto = 0.75f;
    [SerializeField] int maximoPeces = 6;

    readonly List<GameObject> peces = new List<GameObject>();
    readonly HashSet<GameObject> hundiendo = new HashSet<GameObject>();
    CatalogoPeces catalogo;
    PescaPicada picada;
    PartidaPesca partida;
    AudioSource audioCubo;

    void Awake()
    {
        catalogo = Resources.Load<CatalogoPeces>("Pesca/CatalogoPeces");
        audioCubo = gameObject.AddComponent<AudioSource>();
        audioCubo.playOnAwake = false;
        audioCubo.spatialBlend = 1f;
        audioCubo.minDistance = 1f;
        audioCubo.maxDistance = 15f;
        audioCubo.clip = Resources.Load<AudioClip>("SereneLakeAudio/ui_click_water");
    }

    void Update()
    {
        // PescaPicada y PartidaPesca se crean al cargar la escena; se enganchan en cuanto existen.
        if (!picada && PescaPicada.Instancia)
        {
            picada = PescaPicada.Instancia;
            picada.ExpositorCerrado += AlCerrarExpositor;
        }
        if (!partida && PartidaPesca.Instancia)
        {
            partida = PartidaPesca.Instancia;
            partida.NivelEmpezado += AlEmpezarNivel;
        }
    }

    void OnDestroy()
    {
        if (picada) picada.ExpositorCerrado -= AlCerrarExpositor;
        if (partida) partida.NivelEmpezado -= AlEmpezarNivel;
    }

    void AlEmpezarNivel(int nivel) => Vaciar();

    public void Vaciar()
    {
        foreach (var p in peces) if (p) StartCoroutine(Hundir(p));
        peces.Clear();
    }

    void AlCerrarExpositor(PescaPicada.Pez pez, Vector3 desde)
    {
        var modelo = CrearPez(pez);
        if (!modelo) return;
        peces.Add(modelo);
        if (peces.Count > maximoPeces)
        {
            var viejo = peces[0];
            peces.RemoveAt(0);
            if (viejo) StartCoroutine(Hundir(viejo));
        }
        StartCoroutine(Saltar(modelo, desde));
    }

    GameObject CrearPez(PescaPicada.Pez pez)
    {
        var prefab = catalogo ? catalogo.Expositor(pez.rareza) : null;
        GameObject go;
        if (prefab)
        {
            go = Instantiate(prefab);
            // Del expositor solo interesa el modelo: fuera giro, luces y físicas.
            foreach (var ex in go.GetComponentsInChildren<PezExpositor>(true)) { ex.enabled = false; Destroy(ex); }
            foreach (var l in go.GetComponentsInChildren<Light>(true)) Destroy(l);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var r in go.GetComponentsInChildren<Rigidbody>(true)) Destroy(r);
            foreach (var a in go.GetComponentsInChildren<Animator>(true)) a.enabled = false;
        }
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(go.GetComponent<Collider>());
            go.transform.localScale = new Vector3(0.05f, 0.1f, 0.03f);
            go.GetComponent<Renderer>().material.color = pez.color;
        }
        go.name = "Pez en el cubo (" + pez.especie + ")";

        // Contenedor: el pez tumbado de lado (su eje largo es X) y escalado a un largo fijo.
        var raiz = new GameObject(go.name);
        raiz.transform.SetParent(transform, false);
        go.transform.SetParent(raiz.transform, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.localScale = Vector3.one;
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length > 0)
        {
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            float largo = Mathf.Max(b.size.x, b.size.y, b.size.z);
            if (largo > 1e-4f) go.transform.localScale = Vector3.one * (largoPez / largo);
            // Centrado sobre el contenedor.
            b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            go.transform.position += raiz.transform.position - b.center;
        }
        return raiz;
    }

    IEnumerator Saltar(GameObject pez, Vector3 desde)
    {
        Transform t = pez.transform;
        Vector3 centro = superficieAgua ? superficieAgua.position : transform.position + Vector3.up * 0.22f;
        // Sitio libre en el agua, un poco al azar y sin salirse del borde.
        Vector2 azar = Random.insideUnitCircle * Mathf.Max(0f, radioAgua - largoPez * 0.5f);
        Vector3 destino = centro + new Vector3(azar.x, 0.01f * (peces.Count % 3), azar.y);
        Quaternion giroFinal = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        Quaternion giroInicio = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        float altura = Mathf.Max(0.35f, desde.y - destino.y + 0.25f);

        for (float k = 0f; k < 1f; k += Time.deltaTime / duracionSalto)
        {
            if (!pez || hundiendo.Contains(pez)) yield break;
            float e = k;
            Vector3 p = Vector3.Lerp(desde, destino, e);
            p.y += altura * 4f * e * (1f - e) * 0.6f;
            t.position = p;
            // Da una voltereta en el aire y llega tumbado.
            t.rotation = Quaternion.Slerp(giroInicio, giroFinal, e) * Quaternion.AngleAxis(e * 540f, Vector3.right);
            t.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(e * 2.5f));
            yield return null;
        }
        if (!pez || hundiendo.Contains(pez)) yield break;
        t.position = destino;
        t.rotation = giroFinal;
        t.localScale = Vector3.one;
        if (audioCubo.clip) audioCubo.PlayOneShot(audioCubo.clip, 0.8f);

        // Chapoteo y luego flota meciéndose despacio.
        float semilla = Random.value * 10f;
        for (float k = 0f; pez && !hundiendo.Contains(pez); k += Time.deltaTime)
        {
            float rebote = k < 0.5f ? Mathf.Sin(k / 0.5f * Mathf.PI) * -0.02f * (1f - k * 2f) : 0f;
            t.position = destino + Vector3.up * (rebote + 0.004f * Mathf.Sin(k * 1.7f + semilla));
            t.rotation = giroFinal * Quaternion.Euler(3f * Mathf.Sin(k * 1.3f + semilla), 0f, 3f * Mathf.Sin(k * 1.1f + semilla * 2f));
            yield return null;
        }
    }

    IEnumerator Hundir(GameObject pez)
    {
        // Se hunde y desaparece al vaciar el cubo.
        hundiendo.Add(pez);
        Transform t = pez.transform;
        Vector3 inicio = t.localScale;
        for (float k = 0f; k < 1f && pez; k += Time.deltaTime / 0.4f)
        {
            t.localScale = inicio * (1f - k);
            t.position += Vector3.down * Time.deltaTime * 0.1f;
            yield return null;
        }
        hundiendo.Remove(pez);
        if (pez) Destroy(pez);
    }
}
