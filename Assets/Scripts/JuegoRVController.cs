using FishingRV.UI;
using System.Collections;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.UI;

// Minigame UI in Juego: a wrist button on the left controller that returns to
// Menu, a short controls hint on arrival, and a safety net for falling overboard.
// The wrist button only appears while the player looks at the left controller,
// so it is always in the same place but never stays in front of the face.
public sealed class JuegoRVController : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] Transform leftController;
    [SerializeField] TMP_FontAsset font;
    [SerializeField] string menuSceneName = "Menu";

    [Header("Compatibilidad con la UI del Sprint 3A")]
    [SerializeField] bool createLegacyWristMenu = true;
    [SerializeField] bool showLegacyHint = true;
    [SerializeField] bool escapeReturnsToMenu = true;

    [Header("Botón de muñeca")]
    [SerializeField] Vector3 wristOffset = new Vector3(0f, 0.055f, -0.03f);
    [SerializeField, Range(5f, 45f)] float lookAngle = 28f;
    [SerializeField, Range(0.3f, 1.2f)] float maxLookDistance = 0.85f;

    [Header("Aviso inicial")]
    [SerializeField, Range(2f, 15f)] float hintSeconds = 8f;

    [Header("Seguridad")]
    [SerializeField] float fallDistance = 1.2f;

    const int UILayer = 5;
    static readonly Color PanelColor = WorldUIStyle.Panel;

    XROrigin origin;
    Camera headCamera;
    TeleportationProvider teleportation;
    Canvas wristCanvas;
    CanvasGroup wristGroup;
    Button exitButton;
    Canvas hintCanvas;
    CanvasGroup hintGroup;
    Vector3 spawnPosition;
    bool spawnSaved;
    bool leaving;

    void Awake()
    {
        origin = FindFirstObjectByType<XROrigin>();
        headCamera = origin && origin.Camera ? origin.Camera : Camera.main;
        if (origin)
        {
            teleportation = origin.GetComponentInChildren<TeleportationProvider>(true);
            if (!leftController) leftController = FindChild(origin.transform, "Left Controller");
        }
        if (createLegacyWristMenu) BuildWristMenu();
        if (showLegacyHint) BuildHint();
    }

    IEnumerator Start()
    {
        // Wait for the first tracked pose and for gravity to settle on the deck.
        yield return new WaitForSecondsRealtime(0.6f);
        if (origin)
        {
            spawnPosition = origin.transform.position;
            spawnSaved = true;
        }
        ShowHint();
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (escapeReturnsToMenu && keyboard != null && keyboard.escapeKey.wasPressedThisFrame) ReturnToMenu();

        UpdateWristVisibility();
        CheckFall();
    }

    public void ReturnToMenu()
    {
        if (leaving) return;
        if (!Application.CanStreamedLevelBeLoaded(menuSceneName))
        {
            Debug.LogError("Añade la escena " + menuSceneName + " a Build Profiles > Scene List.", this);
            return;
        }
        leaving = true;
        if (exitButton) exitButton.interactable = false;
        StartCoroutine(LoadMenu());
    }

    // Navegación de la escena, externa a las vistas pasivas T007.
    // T005 puede sustituir esta conexión por su reinicio autoritativo.
    public void RestartGame()
    {
        if (leaving) return;
        string destination = gameObject.scene.name;
        if (!Application.CanStreamedLevelBeLoaded(destination))
        {
            Debug.LogError("Añade " + destination + " a Build Profiles > Scene List.", this);
            return;
        }
        leaving = true;
        StartCoroutine(ReloadGame(destination));
    }

    IEnumerator ReloadGame(string destination)
    {
        yield return null;
        SceneManager.LoadSceneAsync(destination, LoadSceneMode.Single);
    }

    IEnumerator LoadMenu()
    {
        // Let the click sound start before the scene transition.
        yield return null;
        SceneManager.LoadSceneAsync(menuSceneName, LoadSceneMode.Single);
    }

    void UpdateWristVisibility()
    {
        if (!wristCanvas) return;
        bool visible = false;
        if (leftController && headCamera && leftController.gameObject.activeInHierarchy && !leaving)
        {
            var head = headCamera.transform;
            var panel = wristCanvas.transform;
            var toPanel = panel.position - head.position;
            float distance = toPanel.magnitude;
            if (distance > 0.05f && distance < maxLookDistance)
            {
                var direction = toPanel / distance;
                // The player looks at the controller and the panel faces the player.
                bool looking = Vector3.Angle(head.forward, direction) < lookAngle;
                bool facing = Vector3.Dot(panel.forward, direction) > 0.25f;
                visible = looking && facing;
            }
        }
        float target = visible ? 1f : 0f;
        wristGroup.alpha = Mathf.MoveTowards(wristGroup.alpha, target, Time.unscaledDeltaTime * 6f);
        bool usable = wristGroup.alpha > 0.6f;
        wristGroup.interactable = usable;
        wristGroup.blocksRaycasts = usable;
    }

    void CheckFall()
    {
        if (!spawnSaved || !origin || !teleportation) return;
        if (origin.transform.position.y > spawnPosition.y - fallDistance) return;
        // Fell off the boat: return to the starting point on the deck.
        teleportation.QueueTeleportRequest(new TeleportRequest
        {
            destinationPosition = spawnPosition,
            matchOrientation = MatchOrientation.None
        });
    }

    void ShowHint()
    {
        if (!hintCanvas || !headCamera) return;
        var head = headCamera.transform;
        var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.ProjectOnPlane(origin.transform.forward, Vector3.up);
        forward.Normalize();
        // Fixed in the world, slightly below eye level. It does not follow the head.
        hintCanvas.transform.SetPositionAndRotation(
            head.position + forward * 1.3f - Vector3.up * 0.25f,
            Quaternion.LookRotation(forward, Vector3.up));
        hintCanvas.gameObject.SetActive(true);
        StartCoroutine(FadeHint());
    }

    IEnumerator FadeHint()
    {
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime * 3f)
        {
            hintGroup.alpha = t;
            yield return null;
        }
        hintGroup.alpha = 1f;
        yield return new WaitForSecondsRealtime(hintSeconds);
        for (float t = 1f; t > 0f; t -= Time.unscaledDeltaTime * 1.5f)
        {
            hintGroup.alpha = t;
            yield return null;
        }
        hintCanvas.gameObject.SetActive(false);
    }

    void BuildWristMenu()
    {
        var root = MakeCanvas("Menú de muñeca", new Vector2(420f, 190f), 0.0004f, out wristCanvas);
        wristGroup = root.AddComponent<CanvasGroup>();
        wristGroup.alpha = 0f;
        wristGroup.interactable = false;
        wristGroup.blocksRaycasts = false;
        if (leftController)
        {
            root.transform.SetParent(leftController, false);
            root.transform.localPosition = wristOffset;
            // Lie over the controller, tilted back toward the player. The canvas
            // forward points away from the viewer, as Unity UI expects.
            var towardViewer = new Vector3(0f, 1f, -0.55f).normalized;
            root.transform.localRotation = Quaternion.LookRotation(-towardViewer,
                Vector3.Cross(Vector3.right, towardViewer));
        }
        MakeText(root.transform, "Título", "Minijuego", new Vector2(0f, 62f), new Vector2(380f, 40f), 26f)
            .color = new Color(0.78f, 0.88f, 0.92f);
        exitButton = MakeButton(root.transform, "Volver al menú", new Vector2(0f, -22f),
            new Vector2(360f, 96f), ReturnToMenu);
    }

    void BuildHint()
    {
        var root = MakeCanvas("Aviso de controles", new Vector2(980f, 370f), 0.0011f, out hintCanvas);
        hintGroup = root.AddComponent<CanvasGroup>();
        hintGroup.alpha = 0f;
        hintGroup.interactable = false;
        hintGroup.blocksRaycasts = false;
        MakeText(root.transform, "Controles",
            "Joystick izquierdo: caminar\nJoystick derecho: teletransportarte y girar\nGrip: coger / soltar la caña  ·  Apunta al agua: el aro marca el destino\nGatillo + gesto: lanzar  ·  Gatillo y tira hacia atrás: recoger",
            new Vector2(0f, 40f), new Vector2(950f, 250f), 36f);
        MakeText(root.transform, "Salir",
            "Mira tu mando izquierdo para volver al menú",
            new Vector2(0f, -145f), new Vector2(930f, 56f), 34f).color = new Color(0.55f, 0.86f, 0.9f);
        root.SetActive(false);
    }

    GameObject MakeCanvas(string name, Vector2 size, float scale, out Canvas canvas)
    {
        var root = new GameObject(name, typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(TrackedDeviceGraphicRaycaster));
        root.layer = UILayer;
        canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = headCamera;
        canvas.sortingOrder = 10;
        root.GetComponent<RectTransform>().sizeDelta = size;
        root.transform.localScale = Vector3.one * scale;
        root.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 10f;
        root.GetComponent<TrackedDeviceGraphicRaycaster>().ignoreReversedGraphics = true;
        var background = root.AddComponent<Image>();
        background.color = PanelColor;
        background.raycastTarget = false;
        return root;
    }

    // Same look as the 360 video controls in Menu ("Volver al menú").
    Button MakeButton(Transform parent, string title, Vector2 position, Vector2 size,
        UnityEngine.Events.UnityAction action)
    {
        var root = new GameObject(title, typeof(RectTransform), typeof(Image), typeof(Button));
        root.layer = UILayer;
        var rect = root.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        root.GetComponent<Image>().color = Color.white;
        var button = root.GetComponent<Button>();
        button.targetGraphic = root.GetComponent<Image>();
        button.onClick.AddListener(() => { MenuRVAudio.Click(); action(); });
        MakeText(root.transform, "Texto", title, Vector2.zero, size - new Vector2(12f, 4f), 36f);
        WorldUIStyle.ApplyButton(button, title, font);
        root.AddComponent<MenuRVButtonHover>();
        return button;
    }

    TMP_Text MakeText(Transform parent, string name, string text, Vector2 position,
        Vector2 size, float fontSize)
    {
        var root = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        root.layer = UILayer;
        var rect = root.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        var label = root.GetComponent<TextMeshProUGUI>();
        label.font = font ? font : TMP_Settings.defaultFontAsset;
        label.text = text;
        label.fontSize = fontSize;
        WorldUIStyle.ApplyText(label);
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        return label;
    }

    static Transform FindChild(Transform parent, string name)
    {
        foreach (var child in parent.GetComponentsInChildren<Transform>(true))
            if (child.name == name) return child;
        return null;
    }
}
