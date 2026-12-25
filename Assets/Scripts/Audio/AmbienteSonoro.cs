using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Tarea 10: ambiente 3D del lago. Se crea solo al cargar Juego o Menu, sin tocar las escenas.
// Juego: agua contra los cuatro lados del casco, crujidos, y animales alrededor, cada uno en su sitio.
// Menu: los mismos animales, más lejos y apagados por las paredes de la caseta.
public sealed class AmbienteSonoro : MonoBehaviour
{
    static readonly string[] Pajaros = { "pajaro_1", "pajaro_2", "pajaro_3" };
    // Lados del casco en metros respecto al Orca (x = estribor, z = proa).
    static readonly Vector3[] Casco =
        { new Vector3(-1.9f, 0.2f, 3f), new Vector3(1.9f, 0.2f, 3f), new Vector3(0f, 0.2f, -0.6f), new Vector3(0f, 0.3f, 10.5f) };

    bool enJuego;
    Transform barco;
    Transform oyente;
    AudioSource[] voces;
    int siguiente;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Iniciar()
    {
        SceneManager.sceneLoaded -= AlCargar;
        SceneManager.sceneLoaded += AlCargar;
        AlCargar(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void AlCargar(Scene escena, LoadSceneMode modo)
    {
        if (escena.name != "Juego" && escena.name != "Menu") return;
        if (FindFirstObjectByType<AmbienteSonoro>()) return;
        var go = new GameObject("Ambiente sonoro 3D");
        go.AddComponent<AmbienteSonoro>().enJuego = escena.name == "Juego";
    }

    void Start()
    {
        var orca = GameObject.Find("Orca");
        barco = orca ? orca.transform : null;
        // Tres voces bastan: los sonidos sueltos casi nunca coinciden.
        voces = new AudioSource[3];
        for (int i = 0; i < voces.Length; i++)
        {
            voces[i] = Crear("Voz " + i, transform, 8f, 90f);
            if (!enJuego) voces[i].gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 2600f;
        }
        if (enJuego && barco)
        {
            for (int i = 0; i < Casco.Length; i++)
            {
                var agua = Crear("Agua en el casco " + i, barco, 1.2f, 14f);
                agua.transform.localPosition = Casco[i];
                EmisorAmbiente.Preparar(agua, "agua_casco_loop", 0.45f, 0.94f + 0.04f * i);
            }
            StartCoroutine(Repetir(9f, 20f, Crujido));
            StartCoroutine(Repetir(14f, 32f, SaltoLejano));
        }
        StartCoroutine(Repetir(3.5f, 9f, Pajaro));
        StartCoroutine(Repetir(18f, 40f, () => Animal("pato", 22f, 40f, 0.3f, 0.5f)));
        StartCoroutine(Repetir(16f, 36f, () => Animal("rana", 18f, 30f, 0.2f, 0.35f)));
    }

    IEnumerator Repetir(float min, float max, System.Action accion)
    {
        yield return new WaitForSeconds(Random.Range(min * 0.3f, max * 0.6f));
        while (true)
        {
            if (!MenuRVAudio.VideoActivo) accion();
            yield return new WaitForSeconds(Random.Range(min, max));
        }
    }

    void Pajaro() => Animal(Pajaros[Random.Range(0, Pajaros.Length)], 14f, 32f, Random.Range(4f, 9f), 0.5f);
    void SaltoLejano() => Animal("pez_salto", 14f, 30f, 0f, 0.4f);

    void Crujido()
    {
        var punto = barco.TransformPoint(new Vector3(Random.Range(-1.5f, 1.5f), 0.6f, Random.Range(0.5f, 8f)));
        Emitir("boat_wood_creak", punto, 0.4f, Random.Range(0.75f, 1.05f));
    }

    void Animal(string clip, float cerca, float lejos, float altura, float volumen)
    {
        if (!oyente)
        {
            var camara = Camera.main;
            if (!camara) return;
            oyente = camara.transform;
        }
        float a = Random.Range(0f, Mathf.PI * 2f), d = Random.Range(cerca, lejos);
        var punto = oyente.position + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
        punto.y = oyente.position.y - 1.6f + altura;
        Emitir(clip, punto, volumen, Random.Range(0.92f, 1.08f));
    }

    void Emitir(string clip, Vector3 punto, float volumen, float tono)
    {
        var c = Resources.Load<AudioClip>("SereneLakeAudio/" + clip);
        var voz = voces[siguiente];
        siguiente = (siguiente + 1) % voces.Length;
        if (!c || voz.isPlaying) return;   // mejor saltarse uno que cortar el que suena
        voz.transform.position = punto;
        voz.clip = c;
        voz.volume = enJuego ? volumen : volumen * 0.6f;
        voz.pitch = tono;
        voz.Play();
    }

    static AudioSource Crear(string nombre, Transform padre, float min, float max)
    {
        var go = new GameObject(nombre);
        go.transform.SetParent(padre, false);
        var a = go.AddComponent<AudioSource>();
        a.playOnAwake = false;
        a.spatialBlend = 1f;
        a.dopplerLevel = 0f;
        a.rolloffMode = AudioRolloffMode.Linear;
        a.minDistance = min;
        a.maxDistance = max;
        AudioJuego.Enrutar(a, AudioJuego.Canal.Ambiente);
        return a;
    }
}
