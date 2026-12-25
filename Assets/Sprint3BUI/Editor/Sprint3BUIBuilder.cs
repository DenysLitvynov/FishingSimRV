using System;
using System.Collections.Generic;
using System.Linq;
using FishingRV.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Object = UnityEngine.Object;

namespace FishingRV.UI.Editor
{
    /// <summary>Crea objetos editables en la escena actual; no genera UI en runtime.</summary>
    public static class Sprint3BUIBuilder
    {
        const string Menu = "Tools/Serene Lake RV/Sprint 3B/";
        const float Scale = 0.0015f;
        static readonly Color Ink = WorldUIStyle.Ink;
        static readonly Color Panel = WorldUIStyle.Panel;
        static readonly Color Accent = new Color32(99, 214, 193, 255);

        [MenuItem(Menu + "1 - Crear UI de pesca en esta escena")]
        public static void CreateGameUI()
        {
            if (!CanEdit("UI_Juego_WorldSpace")) return;
            if (TryInstantiatePreparedPrefab("UI_Juego_WorldSpace", out var prepared))
            {
                DisableLegacyVisuals();
                Finish(prepared);
                return;
            }
            var root = Root("UI_Juego_WorldSpace");
            var view = root.AddComponent<GameWorldUI>();
            var pause = root.AddComponent<PauseMenuWorldUI>();
            var cameraBinder = root.AddComponent<WorldUICameraBinder>();
            var feedback = root.AddComponent<WorldUIAudioFeedback>();
            var visuals = Child("PanelesJuego", root.transform);
            var gameplayGroup = visuals.AddComponent<CanvasGroup>();

            var score = WorldCanvas("Canvas_Marcador", visuals.transform, new Vector2(960, 300), 0);
            score.transform.localPosition = new Vector3(0, 0.35f, 0);
            Background(score.transform, Panel);
            Text(score.transform, "EtiquetaPuntos", "PUNTOS", new Vector2(-285, 105), new Vector2(250, 40), 30);
            Text(score.transform, "EtiquetaNivel", "NIVEL", new Vector2(0, 105), new Vector2(250, 40), 30);
            Text(score.transform, "EtiquetaTiempo", "TIEMPO", new Vector2(285, 105), new Vector2(250, 40), 30);
            var scoreText = Text(score.transform, "Puntos", "--", new Vector2(-285, 40), new Vector2(250, 75), 48);
            var levelText = Text(score.transform, "Nivel", "--", new Vector2(0, 40), new Vector2(250, 75), 48);
            var timeText = Text(score.transform, "Tiempo", "--:--", new Vector2(285, 40), new Vector2(250, 75), 48);
            var openPause = Button(score.transform, "Pausa", new Vector2(0, -94), new Vector2(300, 72));

            var notice = WorldCanvas("Canvas_Avisos", visuals.transform, new Vector2(960, 240), 1);
            notice.transform.localPosition = new Vector3(0, -0.34f, 0);
            Background(notice.transform, Panel);
            var accent = Image(notice.transform, "Franja", new Vector2(-465, 0), new Vector2(14, 220), Accent);
            var noticeTitle = Text(notice.transform, "Titulo", "", new Vector2(0, 62), new Vector2(850, 60), 44);
            var noticeBody = Text(notice.transform, "Detalle", "", new Vector2(0, -35), new Vector2(850, 120), 32);

            var end = WorldCanvas("Canvas_FinNivel", visuals.transform, new Vector2(960, 720), 10);
            end.transform.localPosition = new Vector3(0, 0.10f, -0.012f);
            Background(end.transform, Panel);
            var endTitle = Text(end.transform, "Resultado", "", new Vector2(0, 245), new Vector2(864, 110), 44);
            var endBody = Text(end.transform, "Detalle", "", new Vector2(0, 45), new Vector2(864, 260), 36);
            var next = Button(end.transform, "Siguiente", new Vector2(-300, -240), new Vector2(270, 88));
            var retry = Button(end.transform, "Repetir", new Vector2(0, -240), new Vector2(270, 88));
            var menu = Button(end.transform, "Caseta / menú", new Vector2(300, -240), new Vector2(270, 88));

            var pauseCanvas = WorldCanvas("Canvas_Pausa", root.transform, new Vector2(960, 720), 20);
            pauseCanvas.transform.localPosition = new Vector3(0, 0.10f, -0.024f);
            Background(pauseCanvas.transform, Panel);
            Text(pauseCanvas.transform, "Titulo", "PAUSA", new Vector2(0, 255), new Vector2(864, 90), 48);
            var resume = Button(pauseCanvas.transform, "Reanudar", new Vector2(0, 90), new Vector2(740, 100));
            var restart = Button(pauseCanvas.transform, "Reiniciar nivel", new Vector2(0, -45), new Vector2(740, 100));
            var exit = Button(pauseCanvas.transform, "Salir a la caseta", new Vector2(0, -180), new Vector2(740, 100));

            Set(view, "scoreText", scoreText); Set(view, "levelText", levelText); Set(view, "timeText", timeText);
            Set(view, "noticeRoot", notice.gameObject); Set(view, "noticeTitle", noticeTitle);
            Set(view, "noticeBody", noticeBody); Set(view, "noticeAccent", accent);
            Set(view, "levelEndRoot", end.gameObject); Set(view, "levelEndTitle", endTitle);
            Set(view, "levelEndBody", endBody); Set(view, "nextLevelButton", next);
            Set(view, "retryButton", retry); Set(view, "menuButton", menu);
            Set(pause, "panelRoot", pauseCanvas.gameObject); Set(pause, "gameplayGroup", gameplayGroup);
            Set(pause, "openPauseButton", openPause); Set(pause, "resumeButton", resume);
            Set(pause, "restartButton", restart); Set(pause, "exitButton", exit);
            Set(feedback, "gameUI", view); Set(feedback, "pauseUI", pause);
            SetCanvases(cameraBinder, score, notice, end, pauseCanvas);
            notice.gameObject.SetActive(false);
            end.gameObject.SetActive(false);
            pauseCanvas.gameObject.SetActive(false);
            DisableLegacyVisuals();
            Finish(root);
        }

        [MenuItem(Menu + "2 - Crear pizarra provisional en esta escena")]
        public static void CreateBlackboard()
        {
            if (!CanEdit("Pizarra_Tutorial_3D")) return;
            if (TryInstantiatePreparedPrefab("Pizarra_Tutorial_3D", out var prepared))
            {
                Finish(prepared);
                return;
            }
            var root = Root("Pizarra_Tutorial_3D");
            var visuals = Child("VisualesPizarra", root.transform);
            var model = GameObject.CreatePrimitive(PrimitiveType.Cube);
            model.name = "ModeloProvisional";
            model.transform.SetParent(visuals.transform, false);
            model.transform.localPosition = new Vector3(0, 0, 0.06f);
            model.transform.localScale = new Vector3(1.56f, 1.20f, 0.12f);
            model.GetComponent<Renderer>().sharedMaterial = BoardMaterial();

            var anchor = Child("UIAnchor", visuals.transform);
            var canvas = WorldCanvas("Canvas_Tutorial", anchor.transform, new Vector2(960, 720), 0);
            // Frente de la madera: z=0. El Canvas queda 8 mm delante, hacia el lector.
            canvas.transform.localPosition = new Vector3(0, 0, -0.008f);
            Background(canvas.transform, new Color32(18, 43, 35, 255));
            var group = canvas.gameObject.AddComponent<CanvasGroup>();
            Text(canvas.transform, "Cabecera", "SERENE LAKE · GUÍA DE PESCA", new Vector2(0, 322), new Vector2(864, 42), 30);
            var title = Text(canvas.transform, "TituloPagina", "Instrucciones", new Vector2(0, 260), new Vector2(864, 70), 44);
            var body = Text(canvas.transform, "Contenido", "", new Vector2(0, 20), new Vector2(864, 380), 32);
            body.alignment = TextAlignmentOptions.TopLeft;
            var counter = Text(canvas.transform, "NumeroPagina", "1 / 4", new Vector2(0, -230), new Vector2(170, 72), 32);
            var previous = Button(canvas.transform, "Anterior", new Vector2(-300, -230), new Vector2(270, 72));
            var next = Button(canvas.transform, "Siguiente", new Vector2(300, -230), new Vector2(270, 72));
            var close = Button(canvas.transform, "Volver al menú", new Vector2(-230, -312), new Vector2(420, 66));
            var play = Button(canvas.transform, "Ir a pescar", new Vector2(230, -312), new Vector2(420, 66));
            var tutorial = root.AddComponent<BlackboardTutorialUI>();
            Set(tutorial, "contentGroup", group); Set(tutorial, "titleText", title);
            Set(tutorial, "bodyText", body); Set(tutorial, "pageText", counter);
            Set(tutorial, "previousButton", previous); Set(tutorial, "nextButton", next);
            Set(tutorial, "closeButton", close); Set(tutorial, "playButton", play);
            Set(tutorial, "boardVisualRoot", visuals);
            var binder = root.AddComponent<WorldUICameraBinder>();
            SetCanvases(binder, canvas);
            tutorial.ShowFirstPage();
            Finish(root);
        }

        [MenuItem(Menu + "3 - Añadir prueba con teclas SOLO EDITOR")]
        public static void CreateMock()
        {
            if (!CanEdit("EditorOnly_UI_Mock")) return;
            var root = new GameObject("EditorOnly_UI_Mock");
            root.tag = "EditorOnly";
            Undo.RegisterCreatedObjectUndo(root, "Crear mock de UI");
            var mock = root.AddComponent<GameUIMockTester>();
            root.AddComponent<WorldUIEditorMouse>();
            Set(mock, "gameUI", InScene<GameWorldUI>());
            Set(mock, "pauseUI", InScene<PauseMenuWorldUI>());
            Set(mock, "tutorialUI", InScene<BlackboardTutorialUI>());
            Finish(root);
        }

        [MenuItem(Menu + "4 - Comprobar montaje de las vistas")]
        public static void CheckScene()
        {
            int errors = 0;
            var checkedCanvases = new HashSet<Canvas>();
            var roots = SceneManager.GetActiveScene().GetRootGameObjects();
            var systems = roots.SelectMany(r => r.GetComponentsInChildren<EventSystem>(false)).ToArray();
            if (systems.Length != 1) Error("Debe haber un solo EventSystem activo en esta escena.", ref errors);
            else
            {
                var modules = systems[0].GetComponents<BaseInputModule>().Where(m => m.enabled).ToArray();
                if (modules.Length != 1 || !(modules[0] is XRUIInputModule))
                    Error("El único módulo activo del EventSystem debe ser XRUIInputModule.", ref errors);
            }
            foreach (var component in roots.SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>(true)))
            {
                if (!(component is GameWorldUI) && !(component is PauseMenuWorldUI)
                    && !(component is BlackboardTutorialUI)) continue;
                var serialized = new SerializedObject(component);
                var iterator = serialized.GetIterator();
                while (iterator.NextVisible(true))
                    if (iterator.propertyType == SerializedPropertyType.ObjectReference
                        && iterator.name != "m_Script" && iterator.name != "togglePauseAction"
                        && iterator.name != "viewerCamera"
                        && iterator.name != "backgroundArtwork"
                        && iterator.objectReferenceValue == null)
                        Error(component.name + ": falta " + iterator.propertyPath, ref errors);
                foreach (var canvas in component.GetComponentsInChildren<Canvas>(true))
                {
                    if (!checkedCanvases.Add(canvas)) continue;
                    if (canvas.renderMode != RenderMode.WorldSpace) Error(canvas.name + ": debe ser World Space.", ref errors);
                    if (!canvas.worldCamera && !canvas.GetComponentInParent<WorldUICameraBinder>())
                        Error(canvas.name + ": falta Event Camera o su asignador automático.", ref errors);
                    var raycaster = canvas.GetComponent<TrackedDeviceGraphicRaycaster>();
                    if (!raycaster) Error(canvas.name + ": falta TrackedDeviceGraphicRaycaster.", ref errors);
                    if (canvas.GetComponentInParent<Camera>()) Error(canvas.name + ": no puede ser hijo de la cámara.", ref errors);
                    if (canvas.worldCamera)
                    {
                        float distance = Vector3.Distance(canvas.transform.position, canvas.worldCamera.transform.position);
                        if (distance < 1f || distance > 2f)
                            Debug.LogWarning(canvas.name + ": distancia en edición " + distance.ToString("F2")
                                + " m. Comprueba 1–2 m desde la posición real de lectura.", canvas);
                    }
                }
            }
            Debug.Log("Comprobación de montaje terminada: " + errors + " error(es). Falta validar en Play y en casco.");
        }

        static bool CanEdit(string rootName)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Sal de Play antes de crear la UI.");
                return false;
            }
            var existing = SceneManager.GetActiveScene().GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                .FirstOrDefault(r => r.name == rootName
                    || (rootName == "UI_Juego_WorldSpace" && r.name == "UI_Pesca_World")
                    || (rootName == "Pizarra_Tutorial_3D" && r.name == "PizarraTutorial"));
            if (!existing) return true;
            Selection.activeGameObject = existing.gameObject;
            Debug.LogWarning("Ya existe " + rootName + ". Se ha seleccionado; no se ha duplicado.");
            return false;
        }

        static bool TryInstantiatePreparedPrefab(string name, out GameObject instance)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Sprint3BUI/Prefabs/" + name + ".prefab");
            instance = null;
            if (!prefab) return false;
            instance = PrefabUtility.InstantiatePrefab(prefab, SceneManager.GetActiveScene()) as GameObject;
            if (!instance) return false;
            Undo.RegisterCreatedObjectUndo(instance, "Instanciar " + name);
            var camera = SceneCamera();
            var forward = camera ? Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up) : Vector3.forward;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            forward.Normalize();
            var position = (camera ? camera.transform.position : new Vector3(0, 1.6f, 0)) + forward * 1.6f;
            if (name == "Pizarra_Tutorial_3D")
            {
                // El pivote de la pizarra está en el suelo del soporte.
                var origin = camera ? camera.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() : null;
                position.y = origin ? origin.transform.position.y : camera ? camera.transform.position.y - 1.6f : 0f;
            }
            instance.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, Vector3.up));
            var binder = instance.GetComponent<WorldUICameraBinder>();
            if (binder) binder.BindCamera();
            return true;
        }

        static GameObject Root(string name)
        {
            var root = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(root, "Crear " + name);
            var camera = SceneCamera();
            var forward = camera ? Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up) : Vector3.forward;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            forward.Normalize();
            root.transform.SetPositionAndRotation(
                (camera ? camera.transform.position : new Vector3(0, 1.4f, 0)) + forward * 1.6f,
                Quaternion.LookRotation(forward, Vector3.up));
            // Posición inicial SOLO en edición. El diseñador lo ancla al barco o caseta.
            return root;
        }

        static GameObject Child(string name, Transform parent)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            return root;
        }

        static Canvas WorldCanvas(string name, Transform parent, Vector2 size, int order)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(TrackedDeviceGraphicRaycaster));
            root.layer = LayerMask.NameToLayer("UI");
            root.transform.SetParent(parent, false);
            var rect = root.GetComponent<RectTransform>();
            rect.sizeDelta = size;
            rect.localScale = Vector3.one * Scale;
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = SceneCamera();
            canvas.sortingOrder = order;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 10;
            scaler.referencePixelsPerUnit = 100;
            var raycaster = root.GetComponent<TrackedDeviceGraphicRaycaster>();
            raycaster.ignoreReversedGraphics = true;
            raycaster.checkFor3DOcclusion = true;
            raycaster.checkFor2DOcclusion = false;
            raycaster.blockingMask = ~LayerMask.GetMask("UI", "Ignore Raycast");
            raycaster.raycastTriggerInteraction = QueryTriggerInteraction.Ignore;
            return canvas;
        }

        static TMP_Text Text(Transform parent, string name, string text, Vector2 position, Vector2 size, float fontSize)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            Place(root, parent, position, size);
            var label = root.GetComponent<TextMeshProUGUI>();
            label.font = TMP_Settings.defaultFontAsset
                ? TMP_Settings.defaultFontAsset
                : AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            label.text = text;
            label.fontSize = fontSize;
            label.color = Ink;
            label.alignment = TextAlignmentOptions.Center;
            label.richText = true;
            label.raycastTarget = false;
            label.enableAutoSizing = false;
            return label;
        }

        static Image Image(Transform parent, string name, Vector2 position, Vector2 size, Color color)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(Image));
            Place(root, parent, position, size);
            var image = root.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static void Background(Transform parent, Color color)
        {
            var image = parent.gameObject.AddComponent<Image>();
            image.color = color;
            // Un fondo modal sí bloquea clics hacia paneles que queden detrás.
            image.raycastTarget = true;
        }

        static Button Button(Transform parent, string title, Vector2 position, Vector2 size)
        {
            var image = Image(parent, "Boton_" + title, position, size, Color.white);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            Text(image.transform, "Texto", title, Vector2.zero, size - new Vector2(20, 6), 32);
            WorldUIStyle.ApplyButton(button, title);
            return button;
        }

        static void Place(GameObject root, Transform parent, Vector2 position, Vector2 size)
        {
            root.layer = LayerMask.NameToLayer("UI");
            var rect = root.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        static void Set(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            var property = serialized.FindProperty(field);
            if (property == null) throw new InvalidOperationException(target.name + ": campo inexistente " + field);
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetCanvases(WorldUICameraBinder binder, params Canvas[] canvases)
        {
            var serialized = new SerializedObject(binder);
            var array = serialized.FindProperty("worldCanvases");
            array.arraySize = canvases.Length;
            for (int i = 0; i < canvases.Length; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = canvases[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        static T InScene<T>() where T : Component
        {
            return SceneManager.GetActiveScene().GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<T>(true)).FirstOrDefault();
        }

        static Camera SceneCamera()
        {
            return SceneManager.GetActiveScene().GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<Camera>(true))
                .FirstOrDefault(c => c.CompareTag("MainCamera"));
        }

        static void DisableLegacyVisuals()
        {
            foreach (var component in SceneManager.GetActiveScene().GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>(true)))
            {
                if (!component || component.GetType().Name != "JuegoRVController") continue;
                Undo.RecordObject(component, "Usar UI de Sprint 3B");
                var serialized = new SerializedObject(component);
                foreach (string field in new[] { "createLegacyWristMenu", "showLegacyHint", "escapeReturnsToMenu" })
                {
                    var property = serialized.FindProperty(field);
                    if (property != null) property.boolValue = false;
                    else Debug.LogWarning("Falta el ajuste " + field + ". Copia también JuegoRVController.cs del paquete.");
                }
                serialized.ApplyModifiedProperties();
            }
        }

        static Material BoardMaterial()
        {
            const string folder = "Assets/Sprint3BUI/Generated";
            const string path = folder + "/MaderaProvisional.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Sprint3BUI", "Generated");
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            material = new Material(shader) { color = new Color32(105, 69, 40, 255) };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void Finish(GameObject root)
        {
            Selection.activeGameObject = root;
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log(root.name + " creado. Ajusta el anclaje en el mundo y guarda la escena con Ctrl+S.", root);
        }

        static void Error(string message, ref int count) { count++; Debug.LogError(message); }
    }
}
