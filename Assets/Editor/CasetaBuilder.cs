using System;
using System.Linq;
using System.Reflection;
using FishingRV.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.UI;

// Tareas 9 y 10 (Sprint 3B): monta el interior de la caseta, los objetos del menú y el Audio Mixer.
// Se puede repetir: vuelve a crear los prefabs en su sitio y conserva sus referencias.
// Todo está en coordenadas locales de la cabaña ("cabin in the forest"): x derecha, y arriba, z hacia el lago.
public static class CasetaBuilder
{
    const string Menu = "Tools/Serene Lake RV/Caseta y sonido/";
    const string Modelos = "Assets/Models/Caseta/";
    const string Texturas = Modelos + "Texturas/";
    const string Materiales = Modelos + "Materiales/";
    const string Prefabs = "Assets/Prefabs/Caseta/";
    const string Audios = "Assets/MenuRV/Resources/SereneLakeAudio/";
    const string RutaMezcla = "Assets/Resources/Audio/MezclaSereneLake.mixer";
    const string EscenaMenu = "Assets/Scenes/Menu.unity";
    const string NombreRaiz = "Caseta_Completa";
    const float Suelo = 1.30f;

    static readonly string[] MusicaLarga =
    {
        "musica_lago", "SereneLake_Menu_Theme", "SereneLake_Menu_Theme_Animated", "SereneLake_Anzuelos_Selection_Arcade",
        "SereneLake_Seleccion_Anzuelos_Limpia", "SereneLake_Seleccion_Anzuelos", "360trailer_audio"
    };

    [MenuItem(Menu + "1 - Hacerlo todo (importar, prefabs y escena Menu)")]
    public static void Todo()
    {
        Importar();
        CrearMezcla();
        CrearPrefabs();
        ColocarEnMenu();
    }

    // ------------------------------------------------------------------ importación

    [MenuItem(Menu + "2 - Importar modelos, texturas y audios")]
    public static void Importar()
    {
        AssetDatabase.Refresh();
        foreach (var ruta in Buscar("t:Model", Modelos))
        {
            var m = (ModelImporter)AssetImporter.GetAtPath(ruta);
            m.materialImportMode = ModelImporterMaterialImportMode.None;
            m.animationType = ModelImporterAnimationType.None;
            m.importAnimation = m.importCameras = m.importLights = m.importBlendShapes = false;
            m.importTangents = ModelImporterTangents.None;
            m.isReadable = false;
            m.meshCompression = ModelImporterMeshCompression.Off;
            if (EditorUtility.IsDirty(m)) m.SaveAndReimport();
        }
        foreach (var ruta in Buscar("t:Texture2D", Texturas))
        {
            var t = (TextureImporter)AssetImporter.GetAtPath(ruta);
            t.maxTextureSize = 2048;
            t.mipmapEnabled = true;
            t.anisoLevel = 4;
            t.wrapMode = TextureWrapMode.Clamp;
            var android = t.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 2048;
            android.format = TextureImporterFormat.ASTC_6x6;
            t.SetPlatformTextureSettings(android);
            if (EditorUtility.IsDirty(t)) t.SaveAndReimport();
        }
        foreach (var ruta in Buscar("t:AudioClip", Audios))
        {
            var a = (AudioImporter)AssetImporter.GetAtPath(ruta);
            string nombre = System.IO.Path.GetFileNameWithoutExtension(ruta);
            // La música descomprimida ocupa mucha memoria en el casco autónomo.
            var tipo = MusicaLarga.Contains(nombre) || nombre.EndsWith("_loop")
                ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            var s = a.defaultSampleSettings;
            if (s.loadType == tipo && s.compressionFormat == AudioCompressionFormat.Vorbis) continue;
            s.loadType = tipo;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = Mathf.Min(s.quality, 0.85f);
            a.defaultSampleSettings = s;
            a.SaveAndReimport();
        }
    }

    static string[] Buscar(string filtro, string carpeta) =>
        AssetDatabase.FindAssets(filtro, new[] { carpeta.TrimEnd('/') }).Select(AssetDatabase.GUIDToAssetPath).Distinct().ToArray();

    // ------------------------------------------------------------------ mezclador

    // Unity no tiene una API pública para crear un Audio Mixer: se usa la interna del editor.
    [MenuItem(Menu + "3 - Crear el Audio Mixer")]
    public static void CrearMezcla()
    {
        if (AssetDatabase.LoadAssetAtPath<AudioMixer>(RutaMezcla)) return;
        const BindingFlags Todas = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        var editor = typeof(AudioImporter).Assembly;
        var tipo = editor.GetType("UnityEditor.Audio.AudioMixerController", true);
        var tipoGrupo = editor.GetType("UnityEditor.Audio.AudioMixerGroupController", true);
        var tipoRuta = editor.GetType("UnityEditor.Audio.AudioGroupParameterPath", true);
        var mezcla = tipo.GetMethod("CreateMixerControllerAtPath", Todas).Invoke(null, new object[] { RutaMezcla });
        var maestro = tipo.GetProperty("masterGroup", Todas).GetValue(mezcla);

        object Grupo(string nombre, object padre)
        {
            var g = tipo.GetMethod("CreateNewGroup", Todas).Invoke(mezcla, new object[] { nombre, false });
            tipo.GetMethod("AddChildToParent", Todas).Invoke(mezcla, new[] { g, padre });
            return g;
        }
        void Exponer(object grupo, string nombre)
        {
            var guid = tipoGrupo.GetMethod("GetGUIDForVolume", Todas).Invoke(grupo, null);
            tipo.GetMethod("AddExposedParameter", Todas).Invoke(mezcla, new[] { Activator.CreateInstance(tipoRuta, grupo, guid) });
            var propiedad = tipo.GetProperty("exposedParameters", Todas);
            var lista = (Array)propiedad.GetValue(mezcla);
            for (int i = 0; i < lista.Length; i++)
            {
                var p = lista.GetValue(i);
                if (!p.GetType().GetField("guid").GetValue(p).Equals(guid)) continue;
                p.GetType().GetField("name").SetValue(p, nombre);
                lista.SetValue(p, i);
            }
            propiedad.SetValue(mezcla, lista);
        }

        var musica = Grupo("Musica", maestro);
        var efectos = Grupo("Efectos", maestro);
        Grupo("Ambiente", efectos);
        Grupo("Interfaz", efectos);
        Exponer(maestro, "VolGeneral");
        Exponer(musica, "VolMusica");
        Exponer(efectos, "VolEfectos");
        EditorUtility.SetDirty((UnityEngine.Object)mezcla);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(RutaMezcla, ImportAssetOptions.ForceUpdate);
    }

    // ------------------------------------------------------------------ materiales

    static Material Mat(string nombre, string shader, string textura, Color color, float suavidad = 0f)
    {
        string ruta = Materiales + nombre + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (!m)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/" + shader));
            AssetDatabase.CreateAsset(m, ruta);
        }
        m.shader = Shader.Find("Universal Render Pipeline/" + shader);
        m.SetColor("_BaseColor", color);
        m.SetTexture("_BaseMap", textura == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(Texturas + textura + ".png"));
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", suavidad);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(m);
        return m;
    }

    // La luz del interior ya está horneada en la textura: por eso no recibe luces (Unlit) y cuesta muy poco.
    static Material MatRevestimiento => Mat("Caseta_Revestimiento", "Unlit", "T_Caseta_Revestimiento", Color.white);
    static Material MatMobiliario => Mat("Caseta_Mobiliario", "Unlit", "T_Caseta_Mobiliario", Color.white);
    static Material MatObjetos
    {
        get
        {
            var m = Mat("Caseta_Objetos", "Lit", "T_Caseta_Objetos", Color.white, 0.25f);
            // Un poco de luz propia cálida para que no queden apagados junto al interior horneado.
            m.SetTexture("_EmissionMap", m.GetTexture("_BaseMap"));
            m.SetColor("_EmissionColor", new Color(0.46f, 0.38f, 0.28f));
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return m;
        }
    }
    static Material MatDial => Mat("Radio_Dial", "Unlit", "T_Caseta_Objetos", new Color(1.25f, 1.15f, 0.95f));
    static Material MatPantalla => Mat("Tele_Pantalla", "Unlit", "T_Tele_Pantalla", Color.white);

    // ------------------------------------------------------------------ prefabs

    [MenuItem(Menu + "4 - Crear los prefabs de la caseta")]
    public static void CrearPrefabs()
    {
        var cartel = CrearCartel();
        CrearInterior();
        CrearCana(cartel);
        CrearTele(cartel);
        CrearPizarra();
        CrearRadio();
        CrearCompleta();
        AssetDatabase.SaveAssets();
        Debug.Log("Caseta: prefabs creados en " + Prefabs);
    }

    static GameObject Raiz(string nombre) => new GameObject(nombre);

    static GameObject Guardar(GameObject go)
    {
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, Prefabs + go.name + ".prefab");
        UnityEngine.Object.DestroyImmediate(go);
        return prefab;
    }

    static GameObject Modelo(string archivo, Transform padre, Material material)
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Modelos + archivo + ".fbx");
        if (!fbx) throw new InvalidOperationException("Falta el modelo " + archivo);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(fbx, padre);
        go.name = "Modelo";
        foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = material;
        return go;
    }

    static Transform Hijo(GameObject raiz, string nombre) =>
        raiz.GetComponentsInChildren<Transform>(true).First(t => t.name == nombre);

    static GameObject Poner(string ruta, Transform padre, Vector3 posicion, Quaternion giro)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ruta);
        if (!prefab) throw new InvalidOperationException("Falta el prefab " + ruta);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, padre);
        go.transform.localPosition = posicion;
        go.transform.localRotation = giro;
        return go;
    }

    static void Caja(GameObject go, Vector3 centro, Vector3 tamano)
    {
        var c = go.AddComponent<BoxCollider>();
        c.center = centro;
        c.size = tamano;
    }

    static GameObject CrearCartel()
    {
        var raiz = Raiz("Caseta_Cartel");
        Modelo("Caseta_Cartel", raiz.transform, MatObjetos);
        Texto(raiz.transform, "Texto", "CARTEL", new Vector3(0f, 0f, 0.0125f), new Vector2(0.36f, 0.09f));
        return Guardar(raiz);
    }

    static TextMeshPro Texto(Transform padre, string nombre, string texto, Vector3 posicion, Vector2 tamano)
    {
        var go = new GameObject(nombre);
        var t = go.AddComponent<TextMeshPro>();
        go.transform.SetParent(padre, false);
        go.transform.localPosition = posicion;
        go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // se lee desde +Z
        t.rectTransform.sizeDelta = tamano;
        t.text = texto;
        t.enableAutoSizing = true;
        t.fontSizeMin = 0.1f;
        t.fontSizeMax = 0.85f;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        t.color = new Color32(58, 32, 16, 255);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        return t;
    }

    static void Rotulo(GameObject cartel, Transform padre, string texto, Vector3 posicion)
    {
        var c = (GameObject)PrefabUtility.InstantiatePrefab(cartel, padre);
        c.name = "Cartel";
        c.transform.localPosition = posicion;
        c.GetComponentInChildren<TextMeshPro>().text = texto;
    }

    static void CrearInterior()
    {
        var raiz = Raiz("Caseta_Interior");
        var modelo = Modelo("Caseta_Interior", raiz.transform, MatMobiliario);
        Hijo(modelo, "Caseta_Revestimiento").GetComponent<Renderer>().sharedMaterial = MatRevestimiento;
        foreach (var r in modelo.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        // El suelo va aparte: es el que servirá para el teletransporte de la tarea 2.
        var suelo = new GameObject("Suelo (teletransporte)");
        suelo.transform.SetParent(raiz.transform, false);
        Caja(suelo, new Vector3(-0.06f, Suelo - 0.05f, -2.085f), new Vector3(3.80f, 0.1f, 4.57f));
        Caja(suelo, new Vector3(-0.055f, Suelo - 0.05f, -2.09f), new Vector3(5.21f, 0.1f, 1.17f));

        var paredes = new GameObject("Colisiones paredes");
        paredes.transform.SetParent(raiz.transform, false);
        void Pared(float x0, float x1, float z0, float z1) =>
            Caja(paredes, new Vector3((x0 + x1) / 2f, 2.35f, (z0 + z1) / 2f), new Vector3(x1 - x0, 2.2f, z1 - z0));
        Pared(-2.1f, 2f, 0.19f, 0.34f);
        Pared(-2.1f, 2f, -4.51f, -4.36f);
        Pared(-2.1f, -1.95f, -4.4f, -2.67f);
        Pared(-2.1f, -1.95f, -1.51f, 0.2f);
        Pared(1.83f, 1.98f, -4.4f, -2.67f);
        Pared(1.83f, 1.98f, -1.51f, 0.2f);
        Pared(-2.8f, -2.65f, -2.7f, -1.5f);
        Pared(2.54f, 2.69f, -2.7f, -1.5f);
        Pared(-2.7f, -1.96f, -2.8f, -2.66f);
        Pared(-2.7f, -1.96f, -1.52f, -1.38f);
        Pared(1.84f, 2.6f, -2.8f, -2.66f);
        Pared(1.84f, 2.6f, -1.52f, -1.38f);

        var muebles = new GameObject("Colisiones muebles");
        muebles.transform.SetParent(raiz.transform, false);
        void Mueble(float x, float z, float ancho, float fondo, float alto) =>
            Caja(muebles, new Vector3(x, Suelo + alto / 2f, z), new Vector3(ancho, alto, fondo));
        Mueble(-1.68f, -3.525f, 0.54f, 1.53f, 0.86f);    // banco de trabajo
        Mueble(-2.32f, -2.09f, 0.68f, 1.15f, 0.53f);     // asiento de la ventana
        Mueble(-1.50f, -0.625f, 0.52f, 0.54f, 0.69f);    // estufa
        Mueble(-1.60f, -0.625f, 0.13f, 0.13f, 2.09f);    // tubo
        Mueble(-1.52f, 0.07f, 0.64f, 0.24f, 0.32f);      // leñera
        Mueble(1.60f, -0.625f, 0.48f, 1.12f, 0.55f);     // mueble de la tele
        Mueble(2.36f, -2.09f, 0.37f, 1.13f, 0.74f);      // estantería
        Mueble(0.72f, -4.10f, 0.42f, 0.42f, 0.62f);      // barril
        Mueble(-1.08f, -3.35f, 0.33f, 0.33f, 0.48f);     // taburete

        // Trofeo: el lucio del juego, sobre la placa de encima de la tele.
        var pez = Poner("Assets/Prefabs/Peces/Pez_Lucio.prefab", raiz.transform, new Vector3(1.76f, 2.98f, -0.625f), Quaternion.identity);
        pez.name = "Trofeo_Lucio";
        foreach (var c in pez.GetComponentsInChildren<Collider>()) c.enabled = false;

        var sonidos = new GameObject("Sonidos");
        sonidos.transform.SetParent(raiz.transform, false);
        Emisor(sonidos.transform, "Sonido_Estufa", "estufa_loop", new Vector3(-1.3f, 1.75f, -0.625f), 0.9f, 0.6f, 7f);
        Emisor(sonidos.transform, "Sonido_Reloj", "reloj_loop", new Vector3(-0.86f, 3.07f, -4.3f), 0.5f, 0.35f, 4f);
        Emisor(sonidos.transform, "Sonido_AguaMuelle", "agua_casco_loop", new Vector3(0f, 1.0f, 2.5f), 0.4f, 1.5f, 12f);
        Guardar(raiz);
    }

    static void Emisor(Transform padre, string nombre, string clip, Vector3 posicion, float volumen, float min, float max)
    {
        var go = new GameObject(nombre);
        go.transform.SetParent(padre, false);
        go.transform.localPosition = posicion;
        var a = go.AddComponent<AudioSource>();
        a.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Audios + clip + ".wav");
        a.playOnAwake = false;
        a.loop = true;
        a.spatialBlend = 1f;
        a.dopplerLevel = 0f;
        a.rolloffMode = AudioRolloffMode.Linear;
        a.volume = volumen;
        a.minDistance = min;
        a.maxDistance = max;
        a.outputAudioMixerGroup = Grupo("Ambiente");
        go.AddComponent<EmisorAmbiente>();
    }

    static AudioMixerGroup Grupo(string nombre)
    {
        var mezcla = AssetDatabase.LoadAssetAtPath<AudioMixer>(RutaMezcla);
        return mezcla ? mezcla.FindMatchingGroups(nombre).FirstOrDefault(g => g.name == nombre) : null;
    }

    static void CrearCana(GameObject cartel)
    {
        var raiz = Raiz("Caseta_Cana");
        Modelo("Caseta_Canero", raiz.transform, MatObjetos);
        Caja(raiz, new Vector3(0f, 0.03f, 0.085f), new Vector3(0.70f, 0.06f, 0.19f));
        // La caña es la misma del juego, apoyada en el cañero con 19 grados de inclinación.
        float a = 19f * Mathf.Deg2Rad;
        var eje = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);
        var cana = Poner("Assets/Prefabs/Pesca/Cana_Carrete.prefab", raiz.transform,
            new Vector3(-0.30f, 0.07f, 0.09f) + eje * 0.352f, Quaternion.LookRotation(eje, Vector3.back));
        cana.name = "Cana_Menu";
        Rotulo(cartel, raiz.transform, "PESCAR", new Vector3(-0.06f, 1.72f, 0.03f));
        Guardar(raiz);
    }

    static void CrearTele(GameObject cartel)
    {
        var raiz = Raiz("Caseta_Tele");
        var modelo = Modelo("Caseta_Tele", raiz.transform, MatObjetos);
        Hijo(modelo, "Tele_Pantalla").GetComponent<Renderer>().sharedMaterial = MatPantalla;
        Caja(raiz, new Vector3(0f, 0.27f, -0.03f), new Vector3(0.62f, 0.54f, 0.46f));
        Rotulo(cartel, raiz.transform, "VÍDEO 360º", new Vector3(0f, 0.73f, -0.20f));
        Guardar(raiz);
    }

    static void CrearPizarra()
    {
        var raiz = Raiz("Caseta_Pizarra");
        Modelo("Caseta_Pizarra", raiz.transform, MatObjetos);
        // Mismo punto que el UIAnchor de Pizarra_Tutorial_3D: ahí van los Canvas.
        var ancla = new GameObject("UIAnchor");
        ancla.transform.SetParent(raiz.transform, false);
        ancla.transform.localPosition = new Vector3(0f, 1.45f, 0f);
        Caja(raiz, new Vector3(0f, 1.45f, 0.045f), new Vector3(1.72f, 1.30f, 0.06f));
        Guardar(raiz);
    }

    static void CrearRadio()
    {
        var raiz = Raiz("Caseta_Radio");
        var modelo = Modelo("Caseta_Radio", raiz.transform, MatObjetos);
        Hijo(modelo, "Radio_Dial").GetComponent<Renderer>().sharedMaterial = MatDial;
        Caja(raiz, new Vector3(0f, 0.145f, 0f), new Vector3(0.46f, 0.25f, 0.17f));
        var altavoz = new GameObject("Altavoz");
        altavoz.transform.SetParent(raiz.transform, false);
        altavoz.transform.localPosition = new Vector3(0.105f, 0.172f, 0.12f);
        var radio = raiz.AddComponent<RadioAjustes>();

        // Panel de madera en la pared, detrás de la radio.
        var lienzo = new GameObject("Panel_Ajustes", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(TrackedDeviceGraphicRaycaster));
        lienzo.layer = 5;
        lienzo.transform.SetParent(raiz.transform, false);
        lienzo.transform.localPosition = new Vector3(0f, 0.64f, -0.215f);
        lienzo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        lienzo.transform.localScale = Vector3.one * 0.0011f;
        ((RectTransform)lienzo.transform).sizeDelta = new Vector2(760f, 480f);
        var canvas = lienzo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        lienzo.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 10f;
        lienzo.GetComponent<TrackedDeviceGraphicRaycaster>().ignoreReversedGraphics = true;
        var fondo = lienzo.AddComponent<Image>();
        WorldUIStyle.ApplyPanel(fondo);
        fondo.raycastTarget = false;
        Etiqueta(lienzo.transform, "Titulo", "AJUSTES DE SONIDO", new Vector2(0f, 178f), new Vector2(680f, 64f), 46f, TextAlignmentOptions.Center);
        Etiqueta(lienzo.transform, "Ayuda", "Gira las perillas de la radio o pulsa  –  y  +", new Vector2(0f, -196f), new Vector2(700f, 46f), 30f, TextAlignmentOptions.Center);

        var so = new SerializedObject(radio);
        so.FindProperty("panel").objectReferenceValue = canvas;
        so.FindProperty("aguja").objectReferenceValue = Hijo(modelo, "Radio_Aguja");
        so.FindProperty("altavoz").objectReferenceValue = altavoz.transform;
        var filas = so.FindProperty("filas");
        filas.arraySize = 3;
        string[] piezas = { "General", "Musica", "Efectos" };
        string[] titulos = { "General", "Música", "Efectos" };
        Color[] colores = { new Color32(74, 122, 162, 255), new Color32(84, 158, 158, 255), new Color32(206, 86, 62, 255) };
        for (int i = 0; i < 3; i++)
        {
            float y = 92f - 98f * i;
            Etiqueta(lienzo.transform, "Nombre_" + piezas[i], titulos[i], new Vector2(-258f, y), new Vector2(190f, 70f), 42f, TextAlignmentOptions.Left);
            var menos = Boton(lienzo.transform, "Menos_" + piezas[i], "–", new Vector2(-112f, y));
            var mas = Boton(lienzo.transform, "Mas_" + piezas[i], "+", new Vector2(192f, y));
            var barra = Imagen(lienzo.transform, "Barra_" + piezas[i], new Vector2(40f, y), new Vector2(196f, 34f), new Color32(44, 25, 13, 255));
            var relleno = Imagen(barra.transform, "Relleno", Vector2.zero, Vector2.zero, colores[i]).rectTransform;
            relleno.anchorMin = Vector2.zero;
            relleno.anchorMax = new Vector2(0.8f, 1f);
            relleno.offsetMin = new Vector2(4f, 4f);
            relleno.offsetMax = new Vector2(-4f, -4f);
            var cifra = Etiqueta(lienzo.transform, "Cifra_" + piezas[i], "80 %", new Vector2(302f, y), new Vector2(130f, 70f), 38f, TextAlignmentOptions.Center);

            var pieza = Hijo(modelo, "Radio_Perilla_" + piezas[i]).gameObject;
            var c = pieza.AddComponent<BoxCollider>();
            c.center = new Vector3(0f, 0f, 0.02f);
            c.size = new Vector3(0.095f, 0.095f, 0.07f);
            pieza.AddComponent<XRSimpleInteractable>();
            var perilla = pieza.AddComponent<PerillaVolumen>();
            var sp = new SerializedObject(perilla);
            sp.FindProperty("volumen").enumValueIndex = i;
            sp.FindProperty("radio").objectReferenceValue = radio;
            sp.ApplyModifiedPropertiesWithoutUndo();

            var fila = filas.GetArrayElementAtIndex(i);
            fila.FindPropertyRelative("volumen").enumValueIndex = i;
            fila.FindPropertyRelative("perilla").objectReferenceValue = perilla;
            fila.FindPropertyRelative("menos").objectReferenceValue = menos;
            fila.FindPropertyRelative("mas").objectReferenceValue = mas;
            fila.FindPropertyRelative("relleno").objectReferenceValue = relleno;
            fila.FindPropertyRelative("porcentaje").objectReferenceValue = cifra;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        Guardar(raiz);
    }

    static Image Imagen(Transform padre, string nombre, Vector2 posicion, Vector2 tamano, Color color)
    {
        var go = new GameObject(nombre, typeof(RectTransform), typeof(Image)) { layer = 5 };
        var r = (RectTransform)go.transform;
        r.SetParent(padre, false);
        r.anchoredPosition = posicion;
        r.sizeDelta = tamano;
        var imagen = go.GetComponent<Image>();
        imagen.color = color;
        imagen.raycastTarget = false;
        return imagen;
    }

    static Button Boton(Transform padre, string nombre, string texto, Vector2 posicion)
    {
        var imagen = Imagen(padre, nombre, posicion, new Vector2(92f, 82f), Color.white);
        imagen.raycastTarget = true;
        var boton = imagen.gameObject.AddComponent<Button>();
        boton.targetGraphic = imagen;
        var colores = boton.colors;
        colores.normalColor = new Color32(240, 214, 160, 255);
        colores.highlightedColor = Color.white;
        colores.pressedColor = new Color32(214, 150, 70, 255);
        colores.selectedColor = colores.normalColor;
        colores.fadeDuration = 0.08f;
        boton.colors = colores;
        boton.navigation = new Navigation { mode = Navigation.Mode.None };
        var t = Etiqueta(boton.transform, "Texto", texto, new Vector2(0f, 3f), new Vector2(92f, 82f), 66f, TextAlignmentOptions.Center);
        t.color = new Color32(58, 32, 16, 255);
        return boton;
    }

    static TMP_Text Etiqueta(Transform padre, string nombre, string texto, Vector2 posicion, Vector2 tamano, float cuerpo, TextAlignmentOptions alineacion)
    {
        var go = new GameObject(nombre, typeof(RectTransform), typeof(TextMeshProUGUI)) { layer = 5 };
        var r = (RectTransform)go.transform;
        r.SetParent(padre, false);
        r.anchoredPosition = posicion;
        r.sizeDelta = tamano;
        var t = go.GetComponent<TextMeshProUGUI>();
        t.text = texto;
        t.fontSize = cuerpo;
        t.fontStyle = FontStyles.Bold;
        t.alignment = alineacion;
        t.color = new Color32(255, 246, 222, 255);
        t.raycastTarget = false;
        return t;
    }

    static void CrearCompleta()
    {
        var raiz = Raiz(NombreRaiz);
        Poner(Prefabs + "Caseta_Interior.prefab", raiz.transform, Vector3.zero, Quaternion.identity);
        Poner(Prefabs + "Caseta_Cana.prefab", raiz.transform, new Vector3(0.71f, Suelo, 0.20f), Quaternion.Euler(0f, 180f, 0f));
        Poner(Prefabs + "Caseta_Tele.prefab", raiz.transform, new Vector3(1.60f, Suelo + 0.55f, -0.625f), Quaternion.Euler(0f, -90f, 0f));
        Poner(Prefabs + "Caseta_Radio.prefab", raiz.transform, new Vector3(-1.70f, Suelo + 0.863f, -3.55f), Quaternion.Euler(0f, 90f, 0f));
        Guardar(raiz);
    }

    // ------------------------------------------------------------------ escena

    [MenuItem(Menu + "5 - Colocar la caseta en la escena Menu")]
    public static void ColocarEnMenu()
    {
        var escena = EditorSceneManager.OpenScene(EscenaMenu);
        var cabana = GameObject.Find("cabin in the forest");
        if (!cabana) throw new InvalidOperationException("No encuentro la cabaña en " + EscenaMenu);

        var caseta = GameObject.Find(NombreRaiz);
        if (!caseta)
            caseta = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + NombreRaiz + ".prefab"));
        caseta.transform.SetPositionAndRotation(cabana.transform.position, cabana.transform.rotation);

        // La pizarra de Sepubi se queda igual: solo cambia el modelo provisional por el definitivo
        // y se adelanta unos centímetros para no quedar dentro del revestimiento nuevo.
        var pizarra = GameObject.Find("Pizarra_Tutorial_3D");
        var visuales = pizarra ? pizarra.transform.Find("VisualesPizarra") : null;
        if (visuales)
        {
            pizarra.transform.position = cabana.transform.TransformPoint(new Vector3(1.73f, 1.27f, -3.45f));
            var provisional = visuales.Find("ModeloProvisional");
            if (provisional) provisional.gameObject.SetActive(false);
            if (!visuales.Find("Caseta_Pizarra"))
                Poner(Prefabs + "Caseta_Pizarra.prefab", visuales, Vector3.zero, Quaternion.identity);
        }
        else Debug.LogWarning("Caseta: no encuentro Pizarra_Tutorial_3D/VisualesPizarra; no se cambia la pizarra.");
        EditorSceneManager.MarkSceneDirty(escena);
        EditorSceneManager.SaveScene(escena);
        Debug.Log("Caseta colocada en " + EscenaMenu);
    }
}
