using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace FishingRV.UI
{
    /// <summary>Objetos visuales del tablón. Las acciones siguen perteneciendo al menú y a la guía.</summary>
    [ExecuteAlways, DefaultExecutionOrder(100)]
    public sealed class FishingBoardProps : MonoBehaviour
    {
        [SerializeField] Transform menuObjectsRoot;
        [SerializeField] Transform tutorialObjectsRoot;
        [SerializeField] Button[] optionButtons;
        [SerializeField] Material woodTemplate;
        [SerializeField] Sprite postcardArtwork;
        [Header("Objetos destacados sobre la madera")]
        [SerializeField] Material propVisualMaterial;
        [SerializeField] Vector3 visualScales = new Vector3(1.55f, 1.32f, 1.28f);
        [Header("Letra de tiza de la caseta")]
        [SerializeField] Font chalkSource;
        [SerializeField] Canvas[] readingCanvases;
        [Header("Madera visible y cuerpo de lectura de la guía")]
        [SerializeField] Image[] woodSurfaces;
        [SerializeField] TMP_Text readableBodyText;
        [Header("Opcional: sustituir las maquetas por prefabs finales de Hugo")]
        [SerializeField] GameObject buoyPrefab;
        [SerializeField] GameObject postcardPrefab;
        [SerializeField] GameObject notebookPrefab;

        sealed class Hook { public EventTrigger trigger; public EventTrigger.Entry entry; }
        sealed class TextStyle { public TMP_Text label; public TMP_FontAsset font; public Material material; }
        readonly List<Hook> hooks = new List<Hook>();
        readonly List<TextStyle> textStyles = new List<TextStyle>();
        TMP_FontAsset chalkFont;
        readonly List<Material> materials = new List<Material>();
        readonly List<GameObject> generated = new List<GameObject>();
        readonly Transform[] choices = new Transform[3];
        readonly HashSet<int>[] pointers = { new HashSet<int>(), new HashSet<int>(), new HashSet<int>() };

        void OnEnable()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.EditorApplication.delayCall += BuildInEditor;
                return;
            }
#endif
            Build();
        }

#if UNITY_EDITOR
        void BuildInEditor()
        {
            if (this && isActiveAndEnabled && gameObject.scene.IsValid()) Build();
        }
#endif

        void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall -= BuildInEditor;
#endif
            ClearGenerated();
        }

        void Build()
        {
            ClearGenerated();
            if (!menuObjectsRoot || !tutorialObjectsRoot || !woodTemplate) return;
            if (!propVisualMaterial) propVisualMaterial = Resources.Load<Material>("SereneLakeUI/objetos_menu_realce");
            var white = Paint(new Color32(246, 239, 218, 255));
            var red = Paint(new Color32(220, 72, 45, 255));
            var brass = Paint(new Color32(164, 119, 57, 255));
            var olive = Paint(new Color32(114, 139, 65, 255));
            var ink = Paint(new Color32(48, 39, 26, 255));
            Material wood = new Material(woodTemplate) { hideFlags = HideFlags.DontSave };
            materials.Add(wood);
            Transform root = GeneratedRoot(menuObjectsRoot);
            // Un apunte de paisaje hecho con trazos, integrado en la cara del tablón.
            Stroke(root, new Vector2(-0.3f, 0.255f), new Vector2(0.3f, 0.255f), white);
            Stroke(root, new Vector2(-0.24f, 0.26f), new Vector2(-0.13f, 0.315f), white);
            Stroke(root, new Vector2(-0.13f, 0.315f), new Vector2(0.015f, 0.26f), white);
            Stroke(root, new Vector2(-0.005f, 0.265f), new Vector2(0.09f, 0.3f), white);
            Stroke(root, new Vector2(0.09f, 0.3f), new Vector2(0.24f, 0.26f), white);
            choices[0] = Choice(root, "Boya_Minijuego", new Vector3(-0.45f, 0.02f, -0.07f), -7f);
            choices[1] = Choice(root, "Postal_Trailer", new Vector3(0f, 0.02f, -0.05f), 4f);
            choices[2] = Choice(root, "Cuaderno_Instrucciones", new Vector3(0.45f, 0.02f, -0.05f), -4f);
            var buoyModel = ModelRoot(choices[0], visualScales.x);
            var postcardModel = ModelRoot(choices[1], visualScales.y);
            var notebookModel = ModelRoot(choices[2], visualScales.z);
            if (buoyPrefab) CustomVisual(buoyPrefab, buoyModel);
            else
            {
                Part(buoyModel, "Cuerpo", PrimitiveType.Sphere, Vector3.zero, new Vector3(0.12f, 0.15f, 0.12f), white);
                Part(buoyModel, "Cabeza roja", PrimitiveType.Sphere, new Vector3(0, 0.045f, -0.003f), new Vector3(0.112f, 0.08f, 0.112f), red);
                Part(buoyModel, "Antena", PrimitiveType.Cylinder, new Vector3(0, 0.115f, 0), new Vector3(0.012f, 0.035f, 0.012f), ink);
                Part(choices[0], "Sedal", PrimitiveType.Cylinder, new Vector3(0, 0.19f, 0.005f), new Vector3(0.004f, 0.07f, 0.004f), white);
                Pin(choices[0], new Vector3(0, 0.265f, 0.01f), brass);
            }
            if (postcardPrefab) CustomVisual(postcardPrefab, postcardModel);
            else
            {
                Part(postcardModel, "Postal con grosor", PrimitiveType.Cube, Vector3.zero, new Vector3(0.285f, 0.19f, 0.016f), white);
                if (postcardArtwork)
                {
                    var picture = Paint(Color.white);
                    picture.SetTexture("_BaseMap", postcardArtwork.texture);
                    picture.SetTextureScale("_BaseMap", Vector2.one);
                    picture.SetTextureOffset("_BaseMap", Vector2.zero);
                    // La emisión usa la misma foto para conservar sus colores y detalles.
                    if (picture.HasProperty("_EmissionMap")) picture.SetTexture("_EmissionMap", postcardArtwork.texture);
                    if (picture.HasProperty("_Cull")) picture.SetFloat("_Cull", 0);
                    Part(postcardModel, "Foto del lago", PrimitiveType.Quad, new Vector3(0, 0, -0.01f), new Vector3(0.26f, 0.145f, 1f), picture);
                }
                Part(postcardModel, "Pinza de madera", PrimitiveType.Cube, new Vector3(0, 0.105f, -0.023f), new Vector3(0.031f, 0.083f, 0.025f), wood);
                Pin(postcardModel, new Vector3(0, 0.115f, -0.04f), brass);
            }
            if (notebookPrefab) CustomVisual(notebookPrefab, notebookModel);
            else
            {
                Part(notebookModel, "Cubierta trasera", PrimitiveType.Cube, new Vector3(0, 0, 0.012f), new Vector3(0.19f, 0.25f, 0.012f), olive);
                Part(notebookModel, "Bloque de páginas", PrimitiveType.Cube, Vector3.zero, new Vector3(0.179f, 0.237f, 0.024f), white);
                Part(notebookModel, "Cubierta frontal", PrimitiveType.Cube, new Vector3(0, 0, -0.019f), new Vector3(0.19f, 0.25f, 0.01f), olive);
                for (int i = 0; i < 3; i++)
                {
                    var ring = Part(notebookModel, "Anilla", PrimitiveType.Cylinder, new Vector3(-0.092f, 0.075f - i * 0.075f, -0.023f), new Vector3(0.035f, 0.004f, 0.035f), brass);
                    ring.localRotation = Quaternion.Euler(90, 0, 0);
                }
                Part(notebookModel, "Emblema de pez", PrimitiveType.Sphere, new Vector3(0.015f, 0.035f, -0.026f), new Vector3(0.09f, 0.038f, 0.003f), white);
                var tail = Part(notebookModel, "Cola del emblema", PrimitiveType.Cube, new Vector3(-0.04f, 0.035f, -0.026f), new Vector3(0.025f, 0.025f, 0.002f), white);
                tail.localRotation = Quaternion.Euler(0, 0, 45f);
                Part(notebookModel, "Ojo del emblema", PrimitiveType.Sphere, new Vector3(0.039f, 0.038f, -0.028f), new Vector3(0.006f, 0.006f, 0.002f), ink);
                for (int i = 0; i < 2; i++)
                    Part(notebookModel, "Marca de tiza", PrimitiveType.Cube, new Vector3(0.015f, -0.025f - i * 0.025f, -0.026f), new Vector3(0.1f - i * 0.012f, 0.004f, 0.002f), white);
            }
            // Pequeñas bases con volumen bajo los controles de la guía.
            var controls = GeneratedRoot(tutorialObjectsRoot);
            Block(controls, "Anterior", -0.45f, -0.345f, 0.405f, 0.108f, wood);
            Block(controls, "Siguiente", 0.45f, -0.345f, 0.405f, 0.108f, wood);
            Block(controls, "Borrador_Volver", -0.345f, -0.468f, 0.63f, 0.099f, wood);
            Block(controls, "Etiqueta_IrAPescar", 0.345f, -0.468f, 0.63f, 0.099f, wood);
            if (Application.isPlaying)
            {
                ApplyWoodAndContrast();
                ApplyChalkLettering();
                WireHover();
            }
        }

        void ApplyWoodAndContrast()
        {
            if (woodSurfaces != null)
                foreach (var surface in woodSurfaces) WorldUIStyle.ApplyBoardSurface(surface);
            if (readingCanvases == null) return;
            foreach (var canvas in readingCanvases)
            {
                if (!canvas) continue;
                // Respaldo para escenas de entregas anteriores que aún no tengan
                // asignado el nuevo array. Se conservan sus mismos Canvas.
                var surface = canvas.GetComponent<Image>();
                if (!surface)
                {
                    var background = canvas.transform.Find("Fondo");
                    if (background) surface = background.GetComponent<Image>();
                }
                WorldUIStyle.ApplyBoardSurface(surface);
                foreach (var label in canvas.GetComponentsInChildren<TMP_Text>(true))
                    WorldUIStyle.ApplyBoardText(label);
            }
        }

        void ApplyChalkLettering()
        {
            if (!chalkSource || readingCanvases == null) return;
            // Una sola fuente/atlas para toda la caseta. No se guarda una fuente temporal
            // en la escena: la vista de edición conserva el font asset TMP original.
            chalkFont = TMP_FontAsset.CreateFontAsset(chalkSource);
            if (!chalkFont) return;
            chalkFont.name = "Tiza_Caseta_EnMemoria";
            chalkFont.hideFlags = HideFlags.DontSave;
            chalkFont.material.hideFlags = HideFlags.DontSave;
            if (chalkFont.material.HasProperty("_OutlineWidth")) chalkFont.material.SetFloat("_OutlineWidth", 0.18f);
            if (chalkFont.material.HasProperty("_OutlineColor")) chalkFont.material.SetColor("_OutlineColor", new Color32(39, 20, 8, 255));
            var body = readableBodyText;
            if (!body)
            {
                var tutorial = GetComponent<BlackboardTutorialUI>();
                if (tutorial) body = tutorial.BodyText;
            }
            var fallback = new List<TMP_FontAsset>();
            foreach (var canvas in readingCanvases)
            {
                if (!canvas) continue;
                foreach (var label in canvas.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (label == body) continue;
                    textStyles.Add(new TextStyle { label = label, font = label.font, material = label.fontSharedMaterial });
                    if (label.font && !fallback.Contains(label.font)) fallback.Add(label.font);
                    label.font = chalkFont;
                    label.fontSharedMaterial = chalkFont.material;
                }
            }
            chalkFont.fallbackFontAssetTable = fallback;
            chalkFont.TryAddCharacters("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789ÁÉÍÓÚÜÑáéíóúüñ¡¿· /:.,;!?()-");
        }

        Transform GeneratedRoot(Transform parent)
        {
            var root = new GameObject("Vista_3D_generada") { hideFlags = HideFlags.DontSave };
            root.transform.SetParent(parent, false);
            generated.Add(root);
            return root.transform;
        }

        static Transform Choice(Transform parent, string title, Vector3 position, float angle)
        {
            var child = new GameObject(title) { hideFlags = HideFlags.DontSave };
            child.transform.SetParent(parent, false);
            child.transform.localPosition = position;
            child.transform.localRotation = Quaternion.Euler(0, 0, angle);
            return child.transform;
        }

        static Transform ModelRoot(Transform parent, float scale)
        {
            // El hover modifica el padre, así no deshace el tamaño del modelo.
            // En la boya el sedal y el pasador quedan fuera de esta raíz y no invaden el título.
            var model = Choice(parent, "Modelo_Destacado", Vector3.zero, 0f);
            model.localScale = Vector3.one * Mathf.Clamp(scale, 0.5f, 2f);
            return model;
        }

        static void CustomVisual(GameObject prefab, Transform parent)
        {
            var visual = Instantiate(prefab, parent, false);
            foreach (var node in visual.GetComponentsInChildren<Transform>(true)) node.gameObject.hideFlags = HideFlags.DontSave;
            foreach (var collider in visual.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        }

        Material Paint(Color color)
        {
            var material = new Material(propVisualMaterial ? propVisualMaterial : woodTemplate) { hideFlags = HideFlags.DontSave };
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", null);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            material.color = color;
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0.03f);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.12f);
            material.DisableKeyword("_NORMALMAP");
            if (propVisualMaterial && material.HasProperty("_EmissionColor"))
            {
                material.SetColor("_EmissionColor", new Color(color.r * 0.18f, color.g * 0.18f, color.b * 0.18f, 1f));
                material.EnableKeyword("_EMISSION");
            }
            materials.Add(material);
            return material;
        }

        static Transform Part(Transform parent, string title, PrimitiveType shape, Vector3 position, Vector3 scale, Material material)
        {
            var part = GameObject.CreatePrimitive(shape);
            part.name = title;
            part.layer = 5;
            part.hideFlags = HideFlags.DontSave;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            var collider = part.GetComponent<Collider>();
            if (collider) { collider.enabled = false; Release(collider); }
            var renderer = part.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return part.transform;
        }

        static void Pin(Transform parent, Vector3 position, Material material)
        {
            var pin = Part(parent, "Pasador", PrimitiveType.Cylinder, position, new Vector3(0.026f, 0.008f, 0.026f), material);
            pin.localRotation = Quaternion.Euler(90, 0, 0);
        }

        static void Block(Transform parent, string name, float x, float y, float width, float height, Material material)
        {
            Part(parent, name, PrimitiveType.Cube, new Vector3(x, y, 0.015f), new Vector3(width, height, 0.05f), material);
        }

        static void Stroke(Transform parent, Vector2 from, Vector2 to, Material material)
        {
            Vector2 delta = to - from;
            var line = Part(parent, "Trazo de tiza", PrimitiveType.Cube,
                new Vector3((from.x + to.x) * 0.5f, (from.y + to.y) * 0.5f, -0.023f),
                new Vector3(delta.magnitude, 0.0035f, 0.001f), material);
            line.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }

        void WireHover()
        {
            if (optionButtons == null) return;
            for (int i = 0; i < Mathf.Min(3, optionButtons.Length); i++)
            {
                if (!optionButtons[i]) continue;
                int index = i;
                var trigger = optionButtons[i].GetComponent<EventTrigger>();
                if (!trigger) trigger = optionButtons[i].gameObject.AddComponent<EventTrigger>();
                AddHook(trigger, EventTriggerType.PointerEnter, data =>
                {
                    if (pointers[index].Add(((PointerEventData)data).pointerId) && optionButtons[index].IsInteractable())
                        MenuRVAudio.Hover();
                });
                AddHook(trigger, EventTriggerType.PointerExit, data => pointers[index].Remove(((PointerEventData)data).pointerId));
            }
        }

        void AddHook(EventTrigger trigger, EventTriggerType type, UnityAction<BaseEventData> action)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(action);
            trigger.triggers.Add(entry);
            hooks.Add(new Hook { trigger = trigger, entry = entry });
        }

        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            for (int i = 0; i < choices.Length; i++)
            {
                if (!choices[i]) continue;
                if (!menuObjectsRoot.gameObject.activeInHierarchy) pointers[i].Clear();
                float target = pointers[i].Count > 0 ? 1.035f : 1f;
                choices[i].localScale = Vector3.Lerp(choices[i].localScale, Vector3.one * target, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            }
        }

        void ClearGenerated()
        {
            foreach (var style in textStyles)
                if (style.label) { style.label.font = style.font; style.label.fontSharedMaterial = style.material; }
            textStyles.Clear();
            if (chalkFont)
            {
                foreach (var texture in chalkFont.atlasTextures) if (texture) Release(texture);
                if (chalkFont.material) Release(chalkFont.material);
                Release(chalkFont);
                chalkFont = null;
            }
            foreach (var hook in hooks) if (hook.trigger) hook.trigger.triggers.Remove(hook.entry);
            hooks.Clear();
            foreach (var pointer in pointers) pointer.Clear();
            foreach (var root in generated) if (root) Release(root);
            generated.Clear();
            foreach (var material in materials) if (material) Release(material);
            materials.Clear();
            for (int i = 0; i < choices.Length; i++) choices[i] = null;
        }

        static void Release(Object item)
        {
            if (Application.isPlaying) Destroy(item);
            else DestroyImmediate(item);
        }
    }
}
