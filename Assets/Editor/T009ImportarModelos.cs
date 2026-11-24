#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// T009 · Importa los modelos de la T008, crea sus prefabs con collider, los expositores de los peces,
// la escena Catálogo y coloca en la escena Juego lo que se usa en el Sprint 3A.
// Menú: Tools > Fishing SIM VR > T009 ...  (se puede repetir: rehace lo suyo sin tocar lo demás)
public static class T009ImportarModelos
{
    const string Menu = "Tools/Fishing SIM VR/";
    const string EscenaCatalogo = "Assets/Scenes/Catalogo.unity";
    const string EscenaJuego = "Assets/Scenes/Juego.unity";
    const string PrefabXRPlayer = "Assets/Prefabs/XR Player.prefab";
    const string Cielo = "Assets/Environment/SkyAmanecer.mat";
    const string Informe = "Logs/T009_informe.txt";
    const string GrupoJuego = "Equipo de pesca (T008)";

    class Modelo
    {
        public string id, carpeta, textura, carpetaPrefab, etiqueta;
        public bool metalico, pez;
        public float suavidad;
        public int maxTextura;
        public string Fbx => $"{carpeta}/{id}.fbx";
        public string Albedo => $"{carpeta}/{textura}.png";
        public string Ms => $"{carpeta}/{textura}_MetallicSmoothness.png";
        public string NombreMaterial => "M_" + textura.Substring(2);
        public string Material => $"{carpeta}/{NombreMaterial}.mat";
        public string Prefab => $"{carpetaPrefab}/{id}.prefab";
        public string Expositor => $"Assets/Prefabs/Peces/Expositor/PezCapturado_{id.Substring(4)}.prefab";
    }

    static Modelo Equipo(string id, string carpeta, string etiqueta) => new Modelo
    {
        id = id, carpeta = "Assets/Models/Pesca/" + carpeta, textura = "T_" + id, carpetaPrefab = "Assets/Prefabs/Pesca",
        metalico = true, suavidad = 0.5f, maxTextura = 256, etiqueta = etiqueta
    };
    static Modelo Pez(string especie, string etiqueta) => new Modelo
    {
        id = "Pez_" + especie, carpeta = "Assets/Models/Peces/" + especie, textura = "T_" + especie, carpetaPrefab = "Assets/Prefabs/Peces",
        pez = true, suavidad = 0.55f, maxTextura = 512, etiqueta = etiqueta
    };

    static readonly Modelo[] Modelos =
    {
        Equipo("Cana_Carrete", "Cana_Carrete", "Caña con carrete · 2,10 m"),
        Equipo("Soporte_Cana", "Soporte_Cana", "Soporte de la caña · 1,02 m"),
        Equipo("Boya", "Boya", "Boya · 18 cm"),
        Pez("Perca", "Perca · común · 0,28 m"),
        Pez("Trucha", "Trucha · poco común · 0,38 m"),
        Pez("BlackBass", "Black bass · raro · 0,42 m"),
        Pez("Lucio", "Lucio · épico · 0,80 m"),
        Pez("Siluro", "Siluro gigante · legendario · 1,60 m"),
    };

    // ------------------------------------------------------------------ menú

    [MenuItem(Menu + "T009 - Hacerlo todo (importar, prefabs, Catálogo y Juego)", priority = 0)]
    public static void HacerTodo()
    {
        if (!Preparado()) return;
        ImportarYPrefabs();
        CrearCatalogo();
        ColocarEnJuego();
        EscribirInforme();
        EditorSceneManager.OpenScene(EscenaCatalogo);
    }

    [MenuItem(Menu + "T009 - 1. Importar modelos y crear prefabs", priority = 1)]
    public static void MenuImportar() { if (Preparado()) { ImportarYPrefabs(); EscribirInforme(); } }

    [MenuItem(Menu + "T009 - 2. Crear escena Catálogo", priority = 2)]
    public static void MenuCatalogo() { if (Preparado()) { CrearCatalogo(); EscribirInforme(); } }

    [MenuItem(Menu + "T009 - 3. Colocar equipo en la escena Juego", priority = 3)]
    public static void MenuJuego() { if (Preparado()) { ColocarEnJuego(); EscribirInforme(); } }

    [MenuItem(Menu + "T009 - 4. Comprobar e informe", priority = 4)]
    public static void MenuInforme() { EscribirInforme(); }

    // Capturas de revisión en Logs/: vista cenital de la cubierta, vista del jugador en Juego y vista del Catálogo.
    [MenuItem(Menu + "T009 - 5. Capturas de revisión", priority = 5)]
    public static void Capturas()
    {
        if (!Preparado()) return;
        var juego = EditorSceneManager.OpenScene(EscenaJuego, OpenSceneMode.Single);
        GameObject orca = null;
        foreach (var r in juego.GetRootGameObjects()) if (r.name == "Orca") orca = r;
        if (orca)
        {
            var grupo = orca.transform.Find(GrupoJuego);
            var t = orca.transform;
            Vector3 centro = grupo ? Limites(grupo.gameObject).center : t.TransformPoint(0f, 1.1f, 3f);
            Capturar("Logs/T009_juego_cenital.png", centro + Vector3.up * 6f, Quaternion.LookRotation(Vector3.down, t.forward), 30f);
            Capturar("Logs/T009_juego_cubierta.png", t.TransformPoint(-1.4f, 2.6f, 0.2f), Quaternion.LookRotation(centro - t.TransformPoint(-1.4f, 2.6f, 0.2f)), 50f);
            Vector3 ojo = t.TransformPoint(0f, 1.11f + 1.65f, 2.3f);
            Capturar("Logs/T009_juego_jugador.png", ojo, Quaternion.LookRotation(t.forward * 0.8f + t.right * 0.6f - Vector3.up * 0.35f), 70f);
        }
        if (File.Exists(EscenaCatalogo))
        {
            EditorSceneManager.OpenScene(EscenaCatalogo, OpenSceneMode.Single);
            Capturar("Logs/T009_catalogo_peces.png", new Vector3(2.0f, 1.6f, -1.6f), Quaternion.Euler(4f, 0f, 0f), 60f);
            Capturar("Logs/T009_catalogo_equipo.png", new Vector3(-1.2f, 1.5f, -0.6f), Quaternion.Euler(18f, -35f, 0f), 60f);
            Capturar("Logs/T009_catalogo_general.png", new Vector3(3f, 9f, -14f), Quaternion.Euler(22f, 0f, 0f), 60f);
        }
        Debug.Log("T009: capturas guardadas en Logs/.");
    }

    // Mide la cubierta del Orca con rayos verticales (añade colliders temporales, no guarda la escena).
    [MenuItem(Menu + "T009 - 6. Sondear cubierta del Orca", priority = 6)]
    public static void SondearCubierta()
    {
        if (!Preparado()) return;
        var juego = EditorSceneManager.OpenScene(EscenaJuego, OpenSceneMode.Single);
        GameObject orca = null;
        foreach (var r in juego.GetRootGameObjects()) if (r.name == "Orca") orca = r;
        if (!orca) return;
        var t = orca.transform;
        var grupo = t.Find(GrupoJuego);
        // Triángulos del barco en coordenadas locales del Orca (sin el equipo de pesca)
        var tris = new List<Vector3>();
        foreach (var mf in orca.GetComponentsInChildren<MeshFilter>())
        {
            if (grupo && mf.transform.IsChildOf(grupo)) continue;
            var m = mf.sharedMesh; if (!m) continue;
            var v = m.vertices; var idx = m.triangles;
            var mtx = t.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            for (int i = 0; i < idx.Length; i++) tris.Add(mtx.MultiplyPoint3x4(v[idx[i]]));
        }
        var sb = new StringBuilder($"triangulos={tris.Count / 3}\nz\\x");
        for (float x = -2.2f; x <= 2.21f; x += 0.1f) sb.Append($";{x:F1}");
        sb.AppendLine();
        for (float z = -0.6f; z <= 13.01f; z += 0.4f)
        {
            sb.Append($"{z:F1}");
            for (float x = -2.2f; x <= 2.21f; x += 0.1f)
            {
                float y = float.NaN;
                for (int i = 0; i < tris.Count; i += 3)
                {
                    Vector3 a = tris[i], b = tris[i + 1], c = tris[i + 2];
                    float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                    if (Mathf.Abs(d) < 1e-8f) continue;
                    float l1 = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d;
                    float l2 = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d;
                    float l3 = 1f - l1 - l2;
                    if (l1 < 0f || l2 < 0f || l3 < 0f) continue;
                    float ly = l1 * a.y + l2 * b.y + l3 * c.y;
                    if (ly > 6f) continue; // ignora mástil y antenas altas
                    if (float.IsNaN(y) || ly > y) y = ly;
                }
                sb.Append(float.IsNaN(y) ? ";-" : $";{y:F2}");
            }
            sb.AppendLine();
        }
        Directory.CreateDirectory("Logs");
        File.WriteAllText("Logs/T009_cubierta.csv", sb.ToString());
        EditorSceneManager.OpenScene(EscenaJuego, OpenSceneMode.Single); // recarga sin cambios
        Debug.Log("T009: sondeo de cubierta en Logs/T009_cubierta.csv");
    }

    static void Capturar(string ruta, Vector3 pos, Quaternion rot, float fov)
    {
        var go = new GameObject("CamaraCaptura");
        var cam = go.AddComponent<Camera>();
        cam.transform.SetPositionAndRotation(pos, rot);
        cam.fieldOfView = fov; cam.nearClipPlane = 0.02f; cam.farClipPlane = 2000f;
        var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
        RenderTexture.active = null;
        Directory.CreateDirectory("Logs");
        File.WriteAllBytes(ruta, tex.EncodeToPNG());
        cam.targetTexture = null;
        Object.DestroyImmediate(rt); Object.DestroyImmediate(tex); Object.DestroyImmediate(go);
    }

    static bool Preparado()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("T009: sal de Play antes de ejecutar el importador.");
            return false;
        }
        return EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
    }

    // ------------------------------------------------------------------ 1. importación y prefabs

    static void ImportarYPrefabs()
    {
        Carpeta("Assets/Prefabs/Pesca"); Carpeta("Assets/Prefabs/Peces/Expositor");
        foreach (var m in Modelos)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(m.Fbx) == null)
            {
                Debug.LogError($"T009: falta {m.Fbx}");
                continue;
            }
            ConfigurarTextura(m.Albedo, true, m.maxTextura);
            if (m.metalico) ConfigurarTextura(m.Ms, false, m.maxTextura);
            var mat = CrearMaterial(m);
            ConfigurarModelo(m, mat);
            CrearPrefab(m);
        }
        foreach (var m in Modelos) if (m.pez) CrearExpositor(m);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("T009: modelos importados y prefabs creados.");
    }

    static void ConfigurarTextura(string ruta, bool srgb, int max)
    {
        var ti = AssetImporter.GetAtPath(ruta) as TextureImporter;
        if (ti == null) { Debug.LogWarning($"T009: no encuentro la textura {ruta}"); return; }
        ti.textureType = TextureImporterType.Default;
        ti.sRGBTexture = srgb;
        ti.alphaSource = srgb ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
        ti.mipmapEnabled = true;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.anisoLevel = srgb ? 4 : 1;
        ti.maxTextureSize = max;
        ti.textureCompression = TextureImporterCompression.Compressed;
        var android = ti.GetPlatformTextureSettings("Android");
        android.overridden = true;
        android.maxTextureSize = max;
        android.format = TextureImporterFormat.ASTC_6x6;
        ti.SetPlatformTextureSettings(android);
        ti.SaveAndReimport();
    }

    static Material CrearMaterial(Modelo m)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(m.Material);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, m.Material);
        }
        else mat.shader = shader;
        var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(m.Albedo);
        mat.SetTexture("_BaseMap", albedo);
        mat.SetColor("_BaseColor", Color.white);
        var ms = m.metalico ? AssetDatabase.LoadAssetAtPath<Texture2D>(m.Ms) : null;
        if (ms != null)
        {
            mat.SetTexture("_MetallicGlossMap", ms);
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Smoothness", 1f);
        }
        else
        {
            mat.SetTexture("_MetallicGlossMap", null);
            mat.DisableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", m.suavidad);
        }
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void ConfigurarModelo(Modelo m, Material mat)
    {
        var imp = (ModelImporter)AssetImporter.GetAtPath(m.Fbx);
        imp.globalScale = 1f;
        imp.useFileScale = true;
        imp.bakeAxisConversion = false;
        imp.importAnimation = false;
        imp.animationType = ModelImporterAnimationType.None;
        imp.importCameras = false;
        imp.importLights = false;
        imp.importBlendShapes = false;
        imp.importVisibility = false;
        imp.isReadable = false;
        imp.meshCompression = ModelImporterMeshCompression.Off;
        imp.importNormals = ModelImporterNormals.Import;
        imp.generateSecondaryUV = !m.pez; // el equipo puede ir estático con luz precalculada
        imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        imp.materialLocation = ModelImporterMaterialLocation.InPrefab;
        imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.NombreMaterial), mat);
        imp.SaveAndReimport();
    }

    static void CrearPrefab(Modelo m)
    {
        var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(m.Fbx);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(modelo);
        go.name = m.id;
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        // Ejes en Unity: +Z = frente (punta de la caña, cabeza del pez), +Y = arriba.
        switch (m.id)
        {
            case "Cana_Carrete":
                var mango = go.AddComponent<CapsuleCollider>();
                mango.direction = 2; mango.radius = 0.018f; mango.height = 0.56f; mango.center = new Vector3(0f, 0f, -0.0725f);
                var carrete = go.AddComponent<BoxCollider>();
                carrete.center = new Vector3(0f, -0.062f, 0.008f); carrete.size = new Vector3(0.13f, 0.10f, 0.115f);
                break;
            case "Soporte_Cana":
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
                break;
            case "Boya":
                var boya = go.AddComponent<CapsuleCollider>();
                boya.direction = 1; boya.radius = 0.023f; boya.height = 0.18f; boya.center = new Vector3(0f, 0.022f, 0f);
                break;
            default:
                go.AddComponent<BoxCollider>(); // se ajusta a la malla del pez
                break;
        }
        foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.On;
            r.receiveShadows = true;
        }
        PrefabUtility.SaveAsPrefabAsset(go, m.Prefab);
        Object.DestroyImmediate(go);
    }

    static void CrearExpositor(Modelo m)
    {
        var raiz = new GameObject(Path.GetFileNameWithoutExtension(m.Expositor));
        var exp = raiz.AddComponent<PezExpositor>();
        var giro = new GameObject("Giro").transform; giro.SetParent(raiz.transform, false);
        var pez = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(m.Prefab), giro);
        pez.name = "Modelo";
        pez.transform.localRotation = Quaternion.Euler(0f, 90f, 0f); // de perfil para quien mira hacia +Z
        var col = pez.GetComponent<Collider>(); if (col) col.isTrigger = true; // el pez mostrado no empuja nada
        exp.giro = giro; exp.modelo = pez.transform;

        var r = pez.GetComponentInChildren<Renderer>();
        float tam = r ? Mathf.Max(r.bounds.size.x, r.bounds.size.z) : 0.4f;
        float d = Mathf.Clamp(tam * 0.7f, 0.45f, 1.4f);
        var luces = new GameObject("Luces").transform; luces.SetParent(raiz.transform, false);
        // Intensidad proporcional a la distancia al cuadrado: el pez recibe siempre la misma luz extra
        // (~0,45 la principal y ~0,15 la de relleno, sumadas al sol y al cielo de la escena).
        var pPrincipal = new Vector3(-0.35f, 0.55f, -0.75f) * d;
        var pRelleno = new Vector3(0.6f, -0.1f, -0.5f) * d;
        Luz("LuzPrincipal", luces, pPrincipal, 0.45f * pPrincipal.sqrMagnitude, d * 3f, new Color(1f, 0.95f, 0.86f));
        Luz("LuzRelleno", luces, pRelleno, 0.15f * pRelleno.sqrMagnitude, d * 3f, new Color(0.78f, 0.88f, 1f));

        PrefabUtility.SaveAsPrefabAsset(raiz, m.Expositor);
        Object.DestroyImmediate(raiz);
    }

    static void Luz(string nombre, Transform padre, Vector3 pos, float intensidad, float alcance, Color color)
    {
        var go = new GameObject(nombre); go.transform.SetParent(padre, false); go.transform.localPosition = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point; l.intensity = intensidad; l.range = alcance; l.color = color;
        l.shadows = LightShadows.None; l.renderMode = LightRenderMode.ForcePixel; l.lightmapBakeType = LightmapBakeType.Realtime;
    }

    // ------------------------------------------------------------------ 2. escena Catálogo

    static void CrearCatalogo()
    {
        var escena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var cielo = AssetDatabase.LoadAssetAtPath<Material>(Cielo);
        if (cielo) RenderSettings.skybox = cielo;
        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.fog = false;

        var sol = new GameObject("Sol").AddComponent<Light>();
        sol.type = LightType.Directional; sol.intensity = 1.2f; sol.shadows = LightShadows.Soft;
        sol.color = new Color(1f, 0.93f, 0.82f);
        sol.transform.rotation = Quaternion.Euler(40f, -35f, 0f);

        var suelo = GameObject.CreatePrimitive(PrimitiveType.Plane);
        suelo.name = "Suelo"; suelo.transform.localScale = new Vector3(8f, 1f, 8f); suelo.transform.position = new Vector3(0f, 0f, 20f);
        suelo.GetComponent<Renderer>().sharedMaterial = MaterialSuelo();

        // 01 · Escenario reutilizado del Sprint 1 (al fondo)
        var g1 = Grupo("01 Escenario (Sprint 1)");
        var fondo = new List<(GameObject go, string etiqueta)>();
        var orcaFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Props/Orca/Orca.fbx");
        if (orcaFbx)
        {
            var o = (GameObject)PrefabUtility.InstantiatePrefab(orcaFbx, g1.transform);
            // eslora a lo ancho del catálogo; se conserva la rotación de importación del FBX
            o.transform.rotation = Quaternion.Euler(0f, 90f, 0f) * o.transform.rotation;
            fondo.Add((o, "Barco Orca · 12,80 m"));
        }
        // La cabaña lleva los materiales asignados en la escena Juego: se copia de allí.
        var cabana = CopiarDeJuego("cabin in the forest", escena, g1.transform);
        if (!cabana)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Props/cabin in the forest.fbx");
            if (fbx) cabana = (GameObject)PrefabUtility.InstantiatePrefab(fbx, g1.transform);
        }
        if (cabana) fondo.Add((cabana, "Cabaña con muelle"));
        foreach (var (ruta, etiqueta) in new[] {
            ("Assets/Models/Props/Arbol.prefab", "Árbol"), ("Assets/Models/Props/Arbol2.prefab", "Árbol 2"),
            ("Assets/Models/Props/Arbol Variant.prefab", "Árbol (variante)"), ("Assets/Models/Props/LP_TREE_PACK.fbx", "Pack de árboles") })
        {
            var a = AssetDatabase.LoadAssetAtPath<GameObject>(ruta);
            if (a) fondo.Add(((GameObject)PrefabUtility.InstantiatePrefab(a, g1.transform), etiqueta));
            else Debug.LogWarning("T009: no encuentro " + ruta);
        }
        Fila(g1, fondo, new Vector3(-8f, 0f, 22f), 3f);

        // 02 · Equipo de pesca (izquierda del jugador)
        var g2 = Grupo("02 Equipo de pesca (T008)");
        var soporte = Instanciar(PrefabDe("Soporte_Cana"), g2.transform, new Vector3(-1.6f, 0f, 1.6f), Quaternion.Euler(0f, -90f, 0f));
        if (soporte)
        {
            var cana = Instanciar(PrefabDe("Cana_Carrete"), g2.transform, Vector3.zero, Quaternion.identity);
            ColocarEnSoporte(cana, soporte);
            if (cana) cana.name = "Cana_Carrete (en el soporte)";
            Etiqueta(g2.transform, "Soporte con la caña colocada", new Vector3(-1.6f, 1.75f, 1.6f));
        }
        var suelta = Instanciar(PrefabDe("Cana_Carrete"), g2.transform, new Vector3(-2.4f, 1.05f, 2.6f), Quaternion.Euler(0f, 90f, 0f));
        if (suelta) Etiqueta(g2.transform, Modelos[0].etiqueta, new Vector3(-2.4f, 1.35f, 2.6f));
        var boya = Instanciar(PrefabDe("Boya"), g2.transform, new Vector3(-0.9f, 1.1f, 1.3f), Quaternion.identity);
        if (boya)
        {
            var peana = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            peana.name = "Peana"; peana.transform.SetParent(g2.transform, false);
            peana.transform.localPosition = new Vector3(-0.9f, 0.5f, 1.3f); peana.transform.localScale = new Vector3(0.15f, 0.5f, 0.15f);
            peana.GetComponent<Renderer>().sharedMaterial = MaterialSuelo();
            Etiqueta(g2.transform, Modelos[2].etiqueta, new Vector3(-0.9f, 1.32f, 1.3f));
        }

        // 03 · Peces (delante del jugador, a la altura de la cara, girando con su luz)
        var g3 = Grupo("03 Peces (T008)");
        float x = -0.4f;
        foreach (var m in Modelos)
        {
            if (!m.pez) continue;
            var pref = AssetDatabase.LoadAssetAtPath<GameObject>(m.Expositor);
            if (!pref) continue;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(pref, g3.transform);
            var r = go.GetComponentInChildren<Renderer>();
            float largo = r ? r.bounds.size.x : 0.4f;
            go.transform.position = new Vector3(x + largo * 0.5f, 1.5f, 1.4f);
            Etiqueta(g3.transform, m.etiqueta, new Vector3(x + largo * 0.5f, 1.12f, 1.4f));
            x += largo + 0.35f;
        }

        // Jugador RV para la prueba con el casco
        var xr = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabXRPlayer);
        if (xr)
        {
            var p = (GameObject)PrefabUtility.InstantiatePrefab(xr);
            p.transform.position = new Vector3(0.6f, 0f, 0f);
        }
        else
        {
            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            cam.tag = "MainCamera"; cam.transform.position = new Vector3(0.6f, 1.6f, -1f);
        }

        Carpeta("Assets/Scenes");
        EditorSceneManager.SaveScene(escena, EscenaCatalogo);
        AnadirABuild(EscenaCatalogo);
        Debug.Log("T009: escena Catálogo creada en " + EscenaCatalogo);
    }

    static void Fila(GameObject grupo, List<(GameObject go, string etiqueta)> items, Vector3 inicio, float hueco)
    {
        float x = inicio.x;
        foreach (var (go, etiqueta) in items)
        {
            var b = Limites(go);
            go.transform.position += new Vector3(x - b.min.x, -b.min.y, inicio.z - b.center.z);
            b = Limites(go);
            Etiqueta(grupo.transform, etiqueta, new Vector3(b.center.x, 0.5f, b.min.z - 0.5f), 3f, 2.5f);
            x = b.max.x + hueco;
        }
    }

    static GameObject CopiarDeJuego(string nombreRaiz, Scene destino, Transform padre)
    {
        if (!File.Exists(EscenaJuego)) return null;
        var juego = EditorSceneManager.OpenScene(EscenaJuego, OpenSceneMode.Additive);
        GameObject copia = null;
        foreach (var r in juego.GetRootGameObjects())
        {
            if (r.name != nombreRaiz) continue;
            copia = Object.Instantiate(r);
            copia.name = nombreRaiz;
            SceneManager.MoveGameObjectToScene(copia, destino);
            copia.transform.SetParent(padre, true);
            copia.transform.position = Vector3.zero;
            break;
        }
        EditorSceneManager.CloseScene(juego, true);
        return copia;
    }

    // ------------------------------------------------------------------ 3. escena Juego

    static void ColocarEnJuego()
    {
        if (!File.Exists(EscenaJuego)) { Debug.LogError("T009: no encuentro " + EscenaJuego); return; }
        var escena = EditorSceneManager.OpenScene(EscenaJuego, OpenSceneMode.Single);
        GameObject orca = null;
        foreach (var r in escena.GetRootGameObjects()) if (r.name == "Orca") orca = r;
        if (!orca) { Debug.LogError("T009: la escena Juego no tiene un objeto raíz 'Orca'."); return; }
        var viejo = orca.transform.Find(GrupoJuego);
        if (viejo) Object.DestroyImmediate(viejo.gameObject);

        var grupo = new GameObject(GrupoJuego).transform;
        grupo.SetParent(orca.transform, false);
        // Cubierta de popa: la superficie real del casco está a 1,20-1,30 m (sube hacia proa), la borda de estribor
        // empieza en x ≈ 1,9 y la cabina en z ≈ 4,0. El jugador aparece en (0, 1,12, 2,3) mirando a proa: el soporte
        // queda delante a su derecha, pegado a la borda, con la caña inclinada hacia fuera (estribor).
        var tris = TriangulosOrca(orca.transform, grupo);
        Vector2 pSoporte = new Vector2(1.55f, 3.0f), pBoya = new Vector2(1.2f, 2.75f);
        float ySoporte = AlturaCubierta(tris, pSoporte, 0.11f);
        float yBoya = AlturaCubierta(tris, pBoya, 0.03f);
        var soporte = Instanciar(PrefabDe("Soporte_Cana"), grupo, new Vector3(pSoporte.x, ySoporte, pSoporte.y), Quaternion.Euler(0f, 90f, 0f), true);
        var cana = Instanciar(PrefabDe("Cana_Carrete"), grupo, Vector3.zero, Quaternion.identity, true);
        ColocarEnSoporte(cana, soporte);
        Instanciar(PrefabDe("Boya"), grupo, new Vector3(pBoya.x, yBoya + 0.022f, pBoya.y), Quaternion.Euler(0f, 30f, 90f), true);
        Debug.Log($"T009: cubierta bajo el soporte a {ySoporte:F3} m y bajo la boya a {yBoya:F3} m (local del Orca).");

        EditorSceneManager.MarkSceneDirty(escena);
        EditorSceneManager.SaveScene(escena);
        Debug.Log("T009: soporte, caña y boya colocados en la cubierta de popa del Orca (escena Juego).");
    }

    // Triángulos del Orca en sus coordenadas locales (sin el grupo del equipo de pesca).
    static List<Vector3> TriangulosOrca(Transform orca, Transform excluir)
    {
        var tris = new List<Vector3>();
        foreach (var mf in orca.GetComponentsInChildren<MeshFilter>())
        {
            if (excluir && mf.transform.IsChildOf(excluir)) continue;
            var m = mf.sharedMesh; if (!m) continue;
            var v = m.vertices; var idx = m.triangles;
            var mtx = orca.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            for (int i = 0; i < idx.Length; i++) tris.Add(mtx.MultiplyPoint3x4(v[idx[i]]));
        }
        return tris;
    }

    // Altura más alta de la malla (por debajo de 2 m) en un pequeño círculo alrededor de (x, z): la cubierta bajo un objeto.
    static float AlturaCubierta(List<Vector3> tris, Vector2 p, float radio)
    {
        float mejor = float.NaN;
        for (int k = 0; k < 9; k++)
        {
            float ang = k * Mathf.PI * 2f / 8f;
            float x = p.x + (k == 0 ? 0f : Mathf.Cos(ang) * radio), z = p.y + (k == 0 ? 0f : Mathf.Sin(ang) * radio);
            for (int i = 0; i < tris.Count; i += 3)
            {
                Vector3 a = tris[i], b = tris[i + 1], c = tris[i + 2];
                float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(d) < 1e-8f) continue;
                float l1 = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d;
                float l2 = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d;
                float l3 = 1f - l1 - l2;
                if (l1 < 0f || l2 < 0f || l3 < 0f) continue;
                float y = l1 * a.y + l2 * b.y + l3 * c.y;
                if (y > 2f) continue;
                if (float.IsNaN(mejor) || y > mejor) mejor = y;
            }
        }
        return float.IsNaN(mejor) ? 1.11f : mejor;
    }

    static void ColocarEnSoporte(GameObject cana, GameObject soporte)
    {
        if (!cana || !soporte) return;
        var snap = Buscar(soporte.transform, "RodSnap");
        if (!snap) { Debug.LogWarning("T009: el soporte no tiene RodSnap."); return; }
        cana.transform.SetPositionAndRotation(snap.position, snap.rotation);
    }

    // ------------------------------------------------------------------ informe

    static void EscribirInforme()
    {
        var sb = new StringBuilder();
        sb.AppendLine("T009 · informe " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
        int totalTris = 0;
        foreach (var m in Modelos)
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>(m.Prefab);
            if (!p) { sb.AppendLine($"{m.id}: FALTA el prefab {m.Prefab}"); continue; }
            int tris = 0;
            foreach (var mf in p.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh) for (int s = 0; s < mf.sharedMesh.subMeshCount; s++) tris += (int)mf.sharedMesh.GetIndexCount(s) / 3;
            totalTris += tris;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(p);
            var b = Limites(inst);
            Object.DestroyImmediate(inst);
            var cols = p.GetComponentsInChildren<Collider>(true).Length;
            var rend = p.GetComponentInChildren<Renderer>();
            var mat = rend ? rend.sharedMaterial : null;
            var tex = mat ? mat.GetTexture("_BaseMap") : null;
            var ti = tex ? AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex)) as TextureImporter : null;
            sb.AppendLine($"{m.id}: tris={tris} tamaño={b.size.x:F3}x{b.size.y:F3}x{b.size.z:F3} m colliders={cols} " +
                          $"material={(mat ? mat.name + " / " + mat.shader.name : "NINGUNO")} textura={(tex ? tex.name + " " + tex.width + "px max=" + (ti ? ti.maxTextureSize : 0) : "NINGUNA")}");
            if (m.pez) sb.AppendLine($"   expositor: {(AssetDatabase.LoadAssetAtPath<GameObject>(m.Expositor) ? m.Expositor : "FALTA")}");
        }
        sb.AppendLine("TOTAL tris = " + totalTris);
        sb.AppendLine("Catálogo: " + (File.Exists(EscenaCatalogo) ? "existe" : "FALTA"));
        Directory.CreateDirectory("Logs");
        File.WriteAllText(Informe, sb.ToString());
        Debug.Log(sb.ToString());
    }

    // ------------------------------------------------------------------ utilidades

    static GameObject PrefabDe(string id)
    {
        foreach (var m in Modelos) if (m.id == id) return AssetDatabase.LoadAssetAtPath<GameObject>(m.Prefab);
        return null;
    }

    static GameObject Instanciar(GameObject prefab, Transform padre, Vector3 pos, Quaternion rot, bool local = false)
    {
        if (!prefab) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, padre);
        if (local) { go.transform.localPosition = pos; go.transform.localRotation = rot; }
        else go.transform.SetPositionAndRotation(pos, rot);
        return go;
    }

    static GameObject Grupo(string nombre) => new GameObject(nombre);

    // Etiqueta de texto 3D. tamano ≈ altura de letra en décimas de metro (0,5 → unos 5 cm).
    static void Etiqueta(Transform padre, string texto, Vector3 pos, float ancho = 1.0f, float tamano = 0.5f)
    {
        var go = new GameObject("Etiqueta - " + texto.Split('·')[0].Trim());
        go.transform.SetParent(padre, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.identity; // legible desde -Z (donde está el jugador)
        var t = go.AddComponent<TextMeshPro>();
        t.text = texto;
        t.alignment = TextAlignmentOptions.Center;
        t.enableAutoSizing = true; t.fontSizeMin = tamano * 0.5f; t.fontSizeMax = tamano;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.color = new Color(0.12f, 0.12f, 0.12f);
        t.rectTransform.sizeDelta = new Vector2(ancho, tamano * 0.35f);
    }

    static Material sueloCache;
    static Material MaterialSuelo()
    {
        if (sueloCache) return sueloCache;
        const string ruta = "Assets/Materials/Catalogo_Suelo.mat";
        sueloCache = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (!sueloCache)
        {
            Carpeta("Assets/Materials");
            sueloCache = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            sueloCache.SetColor("_BaseColor", new Color(0.62f, 0.64f, 0.66f));
            sueloCache.SetFloat("_Smoothness", 0.1f);
            AssetDatabase.CreateAsset(sueloCache, ruta);
        }
        return sueloCache;
    }

    static Bounds Limites(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static Transform Buscar(Transform t, string nombre)
    {
        if (t.name == nombre) return t;
        foreach (Transform c in t) { var r = Buscar(c, nombre); if (r) return r; }
        return null;
    }

    static void Carpeta(string ruta)
    {
        if (AssetDatabase.IsValidFolder(ruta)) return;
        string padre = Path.GetDirectoryName(ruta).Replace('\\', '/');
        Carpeta(padre);
        AssetDatabase.CreateFolder(padre, Path.GetFileName(ruta));
    }

    static void AnadirABuild(string ruta)
    {
        var lista = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        foreach (var s in lista) if (s.path == ruta) return;
        lista.Add(new EditorBuildSettingsScene(ruta, true));
        EditorBuildSettings.scenes = lista.ToArray();
    }
}
#endif
