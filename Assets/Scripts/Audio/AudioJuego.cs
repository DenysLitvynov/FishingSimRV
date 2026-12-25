using UnityEngine;
using UnityEngine.Audio;

// Tarea 10 (Sprint 3B): mezcla de audio común a todo el juego.
// El mezclador (Resources/Audio/MezclaSereneLake) tiene General > Música y Efectos > Ambiente / Interfaz.
// Cualquier AudioSource creado por código debe pasar por Enrutar() para obedecer a los volúmenes de la radio.
// Los tres volúmenes (0 a 1) se guardan en PlayerPrefs y se recuperan al arrancar.
public static class AudioJuego
{
    public enum Canal { Musica, Efectos, Ambiente, Interfaz }
    public enum Volumen { General, Musica, Efectos }

    const string RutaMezcla = "Audio/MezclaSereneLake";
    static readonly float[] PorDefecto = { 1f, 0.8f, 0.8f };
    static readonly string[] Parametros = { "VolGeneral", "VolMusica", "VolEfectos" };
    static readonly string[] Claves = { "Audio.General", "Audio.Musica", "Audio.Efectos" };

    static AudioMixer mezcla;
    static readonly AudioMixerGroup[] grupos = new AudioMixerGroup[4];

    /// <summary>Avisa a las perillas y a los paneles de que un volumen ha cambiado.</summary>
    public static event System.Action<Volumen, float> Cambiado;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reiniciar()
    {
        mezcla = null;
        Cambiado = null;
        System.Array.Clear(grupos, 0, grupos.Length);
    }

    public static AudioMixer Mezcla
    {
        get
        {
            if (!mezcla)
            {
                mezcla = Resources.Load<AudioMixer>(RutaMezcla);
                if (!mezcla) Debug.LogError("Falta el Audio Mixer Resources/" + RutaMezcla);
            }
            return mezcla;
        }
    }

    public static void Enrutar(AudioSource fuente, Canal canal)
    {
        if (!fuente) return;
        int i = (int)canal;
        if (!grupos[i] && Mezcla)
            foreach (var g in Mezcla.FindMatchingGroups(canal.ToString()))
                if (g.name == canal.ToString()) grupos[i] = g;
        if (grupos[i]) fuente.outputAudioMixerGroup = grupos[i];
    }

    public static float Leer(Volumen v) => Mathf.Clamp01(PlayerPrefs.GetFloat(Claves[(int)v], PorDefecto[(int)v]));

    public static void Fijar(Volumen v, float valor)
    {
        valor = Mathf.Clamp01(valor);
        PlayerPrefs.SetFloat(Claves[(int)v], valor);
        AplicarUno(v, valor);
        Cambiado?.Invoke(v, valor);
    }

    public static void Guardar() => PlayerPrefs.Save();

    /// <summary>Unity ignora SetFloat durante Awake: hay que llamarlo desde Start o más tarde.</summary>
    public static void Aplicar()
    {
        for (int i = 0; i < Parametros.Length; i++) AplicarUno((Volumen)i, Leer((Volumen)i));
    }

    static void AplicarUno(Volumen v, float valor)
    {
        if (Mezcla) Mezcla.SetFloat(Parametros[(int)v], ADecibelios(valor));
    }

    // El oído es logarítmico: con esta curva la mitad de la perilla suena a la mitad de fuerte.
    public static float ADecibelios(float valor) => valor <= 0.001f ? -80f : Mathf.Max(-80f, 33.2f * Mathf.Log10(valor));
}
