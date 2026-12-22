using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// La escena usa el cielo como luz ambiente pero nunca se generó su iluminación, así que el ambiente queda
// a cero y todo lo que está a la sombra se ve negro. Al cargar una escena así, se calcula el ambiente
// a partir del cielo (una sola vez y en tiempo real; no hace falta hornear nada).
public static class AmbienteEscena
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Iniciar()
    {
        SceneManager.sceneLoaded -= AlCargar;
        SceneManager.sceneLoaded += AlCargar;
        Revisar();
    }

    static void AlCargar(Scene escena, LoadSceneMode modo) => Revisar();

    static void Revisar()
    {
        if (RenderSettings.ambientMode != AmbientMode.Skybox || !RenderSettings.skybox) return;
        SphericalHarmonicsL2 sh = RenderSettings.ambientProbe;
        if (sh[0, 0] + sh[1, 0] + sh[2, 0] > 0.001f) return;   // ya tiene ambiente: no se toca
        DynamicGI.UpdateEnvironment();
    }
}
