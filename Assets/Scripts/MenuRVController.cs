using FishingRV.UI;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.UI;

// Reuses the illustrated Menu scene, its original buttons and its existing XR Player.
public sealed class MenuRVController : MonoBehaviour
{
    [Header("Menu existente")]
    [SerializeField] Canvas menuCanvas;
    [SerializeField] Button videoButton;
    [SerializeField] Button gameButton;
    [SerializeField] Button instructionsButton;
    [SerializeField] TMP_Text instructionText;
    [SerializeField] TMP_FontAsset font;

    [Header("Ventana de instrucciones original")]
    [SerializeField] Sprite instructionsArtwork;
    [SerializeField] Sprite gameButtonArtwork;
    [SerializeField] Sprite trailerButtonArtwork;
    [SerializeField] Sprite instructionsButtonArtwork;
    [SerializeField] Sprite backButtonArtwork;

    [Header("Pizarra 3D del Sprint 3B")]
    [SerializeField] BlackboardTutorialUI worldTutorial;
    [SerializeField] GameObject worldMenuObjects;

    [Header("Destinos")]
    [SerializeField] VideoClip introClip;
    [SerializeField] Material panoramicMaterial;
    [SerializeField] string gameSceneName = "Juego";

    const int UILayer = 5;
    const string DefaultInstruction = "Apunta con el rayo y pulsa el gatillo";
    readonly Dictionary<GameObject, int> rigLayers = new Dictionary<GameObject, int>();
    readonly List<LocomotionProvider> menuLocomotion = new List<LocomotionProvider>();

    XROrigin origin;
    Camera headCamera;
    CanvasGroup menuGroup;
    Canvas controls;
    Canvas instructionsCanvas;
    TMP_Text progressText;
    TMP_Text pauseLabel;
    Button pauseButton;
    Button restartButton;
    VideoPlayer player;
    public RenderTexture videoTexture;
    Material videoMaterial;
    Material savedSkybox;
    CameraClearFlags savedClearFlags;
    int savedCullingMask;
    bool videoMode;
    bool loadingGame;
    bool instructionsOpen;
    float prepareDeadline;
    float nextProgressUpdate;
    Vector3 menuHeadPosition;
    bool menuPoseSaved;

    void Awake()
    {
        if (!menuCanvas) menuCanvas = GetComponent<Canvas>();
        origin = FindFirstObjectByType<XROrigin>();
        headCamera = origin && origin.Camera ? origin.Camera : Camera.main;
        menuGroup = menuCanvas.GetComponent<CanvasGroup>();
        if (!menuGroup) menuGroup = menuCanvas.gameObject.AddComponent<CanvasGroup>();
        menuCanvas.renderMode = RenderMode.WorldSpace;
        menuCanvas.worldCamera = headCamera;
        if (instructionText)
        {
            instructionText.outlineColor = new Color(0.015f, 0.04f, 0.06f, 1f);
            instructionText.outlineWidth = 0.18f;
        }

        // Menu navigation must not teleport or turn the player away from the panel.
        // Juego loads its own XR Player with its original locomotion configuration.
        if (origin)
        {
            foreach (var provider in origin.GetComponentsInChildren<LocomotionProvider>(true))
            {
                if (!provider.enabled) continue;
                menuLocomotion.Add(provider);
                provider.enabled = false;
            }
        }
        BuildVideoControls();
        if (worldTutorial)
        {
            worldTutorial.CloseRequested.AddListener(CloseInstructions);
            worldTutorial.PlayRequested.AddListener(PlayFromWorldTutorial);
            worldTutorial.PageChanged.AddListener(MenuRVAudio.Click);
            worldTutorial.OpenRequested.AddListener(OpenInstructions);
            worldTutorial.SetAvailable(true);
            worldTutorial.Hide();
        }
        else BuildInstructionsPanel();
    }

    void OnEnable()
    {
        // Acciones directas: no dependen de llamadas persistentes de una escena antigua.
        if (gameButton) gameButton.onClick.AddListener(OpenGame);
        if (videoButton) videoButton.onClick.AddListener(PlayVideo360);
        if (instructionsButton) instructionsButton.onClick.AddListener(OpenInstructions);
    }

    void OnDisable()
    {
        if (gameButton) gameButton.onClick.RemoveListener(OpenGame);
        if (videoButton) videoButton.onClick.RemoveListener(PlayVideo360);
        if (instructionsButton) instructionsButton.onClick.RemoveListener(OpenInstructions);
    }

    IEnumerator Start()
    {
        PlacePanel(menuCanvas, 0f);
        // Allow the XR camera to receive its first tracked pose, then leave the
        // panel stationary in the world. It does not follow head rotation.
        yield return new WaitForSecondsRealtime(0.35f);
        if (!videoMode && !loadingGame && !instructionsOpen)
        {
            PlacePanel(menuCanvas, 0f);
            FaceMenu();
            MenuRVAudio.MenuArrived();
        }
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.rKey.wasPressedThisFrame)
            {
                if (instructionsOpen && instructionsCanvas) AlignAuxiliaryPanel(instructionsCanvas, 0f);
                else if (videoMode) PlaceVideoControlsAtFeet();
                else PlacePanel(menuCanvas, 0f);
            }
            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                if (instructionsOpen) CloseInstructions();
                else if (videoMode)
                {
                    MenuRVAudio.Click();
                    ReturnToMenu();
                }
            }
        }

        if (!videoMode || !player) return;
        if (player.isPrepared)
            MenuRVAudio.TickVideo(player.time, player.isPlaying);
        if (!player.isPrepared && Time.unscaledTime > prepareDeadline)
        {
            FailVideo("El vídeo no se ha podido preparar. Vuelve a intentarlo.");
            return;
        }
        if (!player.isPrepared || Time.unscaledTime < nextProgressUpdate) return;
        nextProgressUpdate = Time.unscaledTime + 0.2f;
        progressText.text = FormatTime(player.time) + " / " + FormatTime(player.length);
    }

    void LateUpdate()
    {
        if (!videoMode || !controls || !headCamera) return;
        // Keep the controls level in the image, including after turning the
        // head. The panel stays near the feet instead of becoming a head HUD.
        controls.transform.rotation = headCamera.transform.rotation;
    }

    // These public methods are connected to the three original Buttons in Menu.unity.
    public void PlayVideo360()
    {
#if UNITY_EDITOR
        Debug.Log("Menú: Ver tráiler pulsado con UI.", this);
#endif
        if (videoMode || loadingGame) return;
        if (!headCamera || !introClip || !panoramicMaterial)
        {
            ReportMenuProblem("Falta la cámara, el vídeo o el material panorámico.");
            return;
        }
        if (!panoramicMaterial.shader || !panoramicMaterial.shader.isSupported)
        {
            ReportMenuProblem("El material del vídeo no es compatible con este equipo.");
            return;
        }

        SaveMenuPose();
        EnsurePlayer();
        MenuRVAudio.TrailerSelected();
        MenuRVAudio.SetTrailer(true, introClip.audioTrackCount > 0);
        savedSkybox = RenderSettings.skybox;
        savedClearFlags = headCamera.clearFlags;
        savedCullingMask = headCamera.cullingMask;
        videoMode = true;
        instructionsOpen = false;

        // Keep controller models and rays visible while hiding the lake geometry.
        rigLayers.Clear();
        if (origin)
        {
            foreach (var renderer in origin.GetComponentsInChildren<Renderer>(true))
            {
                var rigObject = renderer.gameObject;
                if (rigLayers.ContainsKey(rigObject)) continue;
                rigLayers.Add(rigObject, rigObject.layer);
                rigObject.layer = UILayer;
            }
        }
        headCamera.cullingMask = 1 << UILayer;
        headCamera.clearFlags = CameraClearFlags.Skybox;
        videoMaterial.SetFloat("_Rotation", headCamera.transform.eulerAngles.y);
        RenderSettings.skybox = videoMaterial;
        SetMenuVisible(false);
        if (worldTutorial) { worldTutorial.Hide(); worldTutorial.SetAvailable(false); }
        PlaceVideoControlsAtFeet();
        controls.gameObject.SetActive(true);
        PrepareVideo("Preparando vídeo 360º…");
    }

    public void OpenGame()
    {
#if UNITY_EDITOR
        Debug.Log("Menú: Minijuego pulsado con UI.", this);
#endif
        if (loadingGame || videoMode) return;
        if (!CanOpenGameScene())
        {
            ReportMenuProblem("Añade la escena Juego a Build Profiles > Scene List.");
            return;
        }
        instructionsOpen = false;
        if (worldTutorial) { worldTutorial.Hide(); worldTutorial.SetAvailable(false); }
        loadingGame = true;
        SetMenuVisible(false);
        MenuRVAudio.GameSelected();
        videoButton.interactable = false;
        gameButton.interactable = false;
        if (instructionsButton) instructionsButton.interactable = false;
        SetInstruction("Cargando juego…");
        StartCoroutine(LoadGame());
    }

    public void OpenInstructions()
    {
#if UNITY_EDITOR
        Debug.Log("Menú: Instrucciones pulsado con UI.", this);
#endif
        if (loadingGame || videoMode || instructionsOpen) return;
        MenuRVAudio.InstructionsSelected();
        instructionsOpen = true;
        // El menú y la guía comparten la misma superficie de la pizarra.
        // Se oculta el CanvasGroup, manteniendo activo este controlador.
        SetMenuVisible(false);
        if (worldTutorial)
        {
            worldTutorial.ShowFirstPage();
            worldTutorial.Show();
        }
        else
        {
            AlignAuxiliaryPanel(instructionsCanvas, 0f);
            instructionsCanvas.gameObject.SetActive(true);
        }
    }

    public void CloseInstructions()
    {
        if (!instructionsOpen) return;
        instructionsOpen = false;
        MenuRVAudio.MenuButtonClick();
        if (worldTutorial) worldTutorial.Hide();
        if (instructionsCanvas) instructionsCanvas.gameObject.SetActive(false);
        SetMenuVisible(true);
        PlacePanel(menuCanvas, 0f);
        SetInstruction(DefaultInstruction);
    }

    void PlayFromWorldTutorial()
    {
        if (!instructionsOpen || loadingGame || videoMode) return;
        instructionsOpen = false;
        if (worldTutorial) worldTutorial.Hide();
        SetMenuVisible(true);
        OpenGame();
    }

    bool CanOpenGameScene()
    {
        if (Application.CanStreamedLevelBeLoaded(gameSceneName)) return true;
#if UNITY_EDITOR
        // Un perfil de build puede tener otra lista. El simulador puede abrir
        // Juego desde su asset sin depender de ese perfil del editor.
        return UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>(
            "Assets/Scenes/" + gameSceneName + ".unity") != null;
#else
        return false;
#endif
    }

    IEnumerator LoadGame()
    {
        yield return null;
#if UNITY_EDITOR
        if (!Application.CanStreamedLevelBeLoaded(gameSceneName))
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/Scenes/" + gameSceneName + ".unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield break;
        }
#endif
        SceneManager.LoadSceneAsync(gameSceneName, LoadSceneMode.Single);
    }

    public void ReturnToMenu()
    {
        if (!videoMode) return;
        // Clear the flag before Stop, so late decoder events cannot reopen playback.
        videoMode = false;
        if (player) player.Stop();
        MenuRVAudio.SetTrailer(false);
        // The control's onClick already plays the shared click once.
        controls.gameObject.SetActive(false);
        ClearVideoTexture();
        // Restore the menu pose before showing the house, in this same frame.
        // Keep the current scene and simulator alive throughout the transition.
        RestoreMenuPose();
        RestoreView();
        if (worldTutorial) { worldTutorial.SetAvailable(true); worldTutorial.Hide(); }
        instructionsOpen = false;
        SetMenuVisible(true);
        PlacePanel(menuCanvas, 0f);
        SetInstruction(DefaultInstruction);
    }

    public void TogglePause()
    {
        if (!videoMode || !player || !player.isPrepared) return;
        if (player.isPlaying)
        {
            player.Pause();
            MenuRVAudio.PauseVideoEffects(true);
            pauseLabel.text = "Reanudar";
        }
        else
        {
            player.Play();
            MenuRVAudio.PauseVideoEffects(false);
            pauseLabel.text = "Pausar";
        }
    }

    public void RestartVideo()
    {
        if (!videoMode || !player || !player.isPrepared) return;
        // Restart from a stopped decoder rather than depend on a seek callback.
        player.Stop();
        ClearVideoTexture();
        PrepareVideo("Reiniciando vídeo 360º…");
    }

    void PrepareVideo(string status)
    {
        MenuRVAudio.PauseVideoEffects(true);
        progressText.text = status;
        pauseLabel.text = "Pausar";
        pauseButton.interactable = false;
        restartButton.interactable = false;
        prepareDeadline = Time.unscaledTime + 30f;
        nextProgressUpdate = 0f;
        player.Prepare();
    }

    void EnsurePlayer()
    {
        if (player) return;
        videoTexture = new RenderTexture((int)introClip.width, (int)introClip.height,
            0, RenderTextureFormat.ARGB32)
        {
            name = "Intro360 (runtime)",
            dimension = UnityEngine.Rendering.TextureDimension.Tex2D,
            useMipMap = false,
            autoGenerateMips = false,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            antiAliasing = 1
        };
        videoTexture.Create();
        ClearVideoTexture();
        videoMaterial = new Material(panoramicMaterial);
        videoMaterial.SetTexture("_MainTex", videoTexture);

        var playerObject = new GameObject("Reproductor Intro360");
        playerObject.transform.SetParent(transform, false);
        player = playerObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.source = VideoSource.VideoClip;
        player.clip = introClip;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.targetTexture = videoTexture;
        player.waitForFirstFrame = true;
        player.skipOnDrop = true;
        player.isLooping = false;
        player.audioOutputMode = VideoAudioOutputMode.None;
        if (introClip.audioTrackCount > 0)
        {
            var audio = playerObject.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;
            AudioJuego.Enrutar(audio, AudioJuego.Canal.Musica);
            player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            player.controlledAudioTrackCount = 1;
            player.EnableAudioTrack(0, true);
            player.SetTargetAudioSource(0, audio);
        }
        player.prepareCompleted += OnVideoPrepared;
        player.loopPointReached += OnVideoFinished;
        player.errorReceived += OnVideoError;
    }

    void OnVideoPrepared(VideoPlayer source)
    {
        if (!videoMode || source != player || !source.isPrepared) return;
        pauseButton.interactable = true;
        restartButton.interactable = true;
        MenuRVAudio.SyncVideoTime(0);
        MenuRVAudio.PauseVideoEffects(false);
        source.Play();
    }

    void OnVideoFinished(VideoPlayer source)
    {
        if (!videoMode || source != player) return;
        ReturnToMenu();
    }

    void OnVideoError(VideoPlayer source, string message)
    {
        // Ignore decoder errors from a playback already cancelled by the user.
        if (!videoMode || source != player) return;
        FailVideo("No se pudo reproducir el vídeo. Revisa la consola.");
        Debug.LogError("Intro360: " + message, this);
    }

    void FailVideo(string message)
    {
        ReturnToMenu();
        SetInstruction(message);
    }

    void SetMenuVisible(bool visible)
    {
        menuGroup.alpha = visible ? 1f : 0f;
        menuGroup.interactable = visible;
        menuGroup.blocksRaycasts = visible;
        if (worldMenuObjects) worldMenuObjects.SetActive(visible);
    }

    // El menú está colocado a mano en la escena: no se mueve delante de la cabeza.
    void PlacePanel(Canvas canvas, float heightOffset) { }

    void AlignAuxiliaryPanel(Canvas panel, float heightOffset)
    {
        if (!panel || !menuCanvas) return;
        // Use the teacher's manually placed menu as the fixed world reference.
        // Keep independent roots so hiding the menu CanvasGroup does not hide
        // the video controls or the instructions. Do not move the main menu.
        var anchor = menuCanvas.transform;
        panel.transform.SetPositionAndRotation(
            anchor.position + anchor.up * heightOffset, anchor.rotation);
    }

    void PlaceVideoControlsAtFeet()
    {
        if (!controls || !headCamera) return;
        // Fix the panel position near the feet. Its orientation is updated
        // separately so the button row stays horizontal on screen.
        var forward = Vector3.ProjectOnPlane(headCamera.transform.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.01f)
            forward = Vector3.ProjectOnPlane(origin ? origin.transform.forward : Vector3.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
        forward.Normalize();
        var feet = headCamera.transform.position;
        feet.y = (origin ? origin.transform.position.y : feet.y - 1.65f) + 0.20f;
        controls.transform.SetPositionAndRotation(
            feet + forward * 0.45f, headCamera.transform.rotation);
    }

    void SaveMenuPose()
    {
        if (!headCamera) return;
        menuHeadPosition = headCamera.transform.position;
        menuPoseSaved = true;
    }

    void RestoreMenuPose()
    {
        if (!headCamera) return;
        if (origin && menuPoseSaved)
        {
            // Restore the entry position horizontally. Keep the real headset
            // height and its tracked pitch/roll instead of resetting devices.
            var offset = menuHeadPosition - headCamera.transform.position;
            offset.y = 0f;
            origin.transform.position += offset;
        }
        FaceMenu();
    }

    void FaceMenu()
    {
        if (!origin || !headCamera || !menuCanvas) return;
        var targetForward = Vector3.ProjectOnPlane(
            menuCanvas.transform.position - headCamera.transform.position, Vector3.up);
        if (targetForward.sqrMagnitude < 0.01f) return;
        var currentForward = Vector3.ProjectOnPlane(headCamera.transform.forward, Vector3.up);
        if (currentForward.sqrMagnitude < 0.01f)
        {
            var right = Vector3.ProjectOnPlane(headCamera.transform.right, Vector3.up);
            currentForward = Vector3.Cross(right, Vector3.up);
        }
        if (currentForward.sqrMagnitude < 0.01f) return;
        float angle = Vector3.SignedAngle(currentForward, targetForward, Vector3.up);
        // Recenter yaw around the headset, keeping physical pitch and roll.
        origin.transform.RotateAround(headCamera.transform.position, Vector3.up, angle);
    }

    void RestoreView()
    {
        RenderSettings.skybox = savedSkybox;
        if (headCamera)
        {
            headCamera.clearFlags = savedClearFlags;
            headCamera.cullingMask = savedCullingMask;
        }
        foreach (var entry in rigLayers)
            if (entry.Key) entry.Key.layer = entry.Value;
        rigLayers.Clear();
    }

    void ClearVideoTexture()
    {
        if (!videoTexture) return;
        var previous = RenderTexture.active;
        RenderTexture.active = videoTexture;
        GL.Clear(false, true, Color.black);
        RenderTexture.active = previous;
    }

    void ReportMenuProblem(string message)
    {
        SetInstruction(message);
        Debug.LogError(message, this);
    }

    void SetInstruction(string text)
    {
        if (instructionText) instructionText.text = text;
    }

    static string FormatTime(double seconds)
    {
        int whole = Mathf.Max(0, (int)seconds);
        return (whole / 60).ToString("00") + ":" + (whole % 60).ToString("00");
    }

    void BuildVideoControls()
    {
        var root = new GameObject("Controles Video360", typeof(RectTransform),
            typeof(Canvas), typeof(CanvasScaler), typeof(TrackedDeviceGraphicRaycaster));
        root.layer = UILayer;
        controls = root.GetComponent<Canvas>();
        controls.renderMode = RenderMode.WorldSpace;
        controls.worldCamera = headCamera;
        controls.sortingOrder = 10;
        root.GetComponent<RectTransform>().sizeDelta = new Vector2(800f, 240f);
        root.transform.localScale = Vector3.one * 0.0015f;
        root.GetComponent<TrackedDeviceGraphicRaycaster>().ignoreReversedGraphics = true;
        root.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 10f;
        var background = root.AddComponent<Image>();
        WorldUIStyle.ApplyPanel(background);
        background.raycastTarget = false;
        progressText = MakeText(root.transform, "Estado", "", new Vector2(0f, 78f),
            new Vector2(760f, 42f), 32f);
        pauseButton = MakeButton(root.transform, "Pausar", -255f, TogglePause, out pauseLabel);
        TMP_Text unused;
        restartButton = MakeButton(root.transform, "Reiniciar", 0f, RestartVideo, out unused);
        MakeButton(root.transform, "Volver", 255f, ReturnToMenu, out unused);
        MakeText(root.transform, "Ayuda", "Mira alrededor · Elige con rayo y gatillo",
            new Vector2(0f, -87f), new Vector2(760f, 44f), 30f);
        root.SetActive(false);
    }

    void BuildInstructionsPanel()
    {
        var root = new GameObject("Ventana Instrucciones", typeof(RectTransform),
            typeof(Canvas), typeof(CanvasScaler), typeof(TrackedDeviceGraphicRaycaster));
        root.layer = UILayer;
        instructionsCanvas = root.GetComponent<Canvas>();
        instructionsCanvas.renderMode = RenderMode.WorldSpace;
        instructionsCanvas.worldCamera = headCamera;
        instructionsCanvas.sortingOrder = 10;
        root.GetComponent<RectTransform>().sizeDelta = new Vector2(1280f, 720f);
        root.transform.localScale = menuCanvas.transform.lossyScale;
        root.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 10f;
        root.GetComponent<TrackedDeviceGraphicRaycaster>().ignoreReversedGraphics = true;
        var illustration = root.AddComponent<Image>();
        illustration.sprite = instructionsArtwork;
        illustration.color = Color.white;
        illustration.raycastTarget = false;

        // Preserve the illustrated frame/header and put the VR instructions on
        // an opaque cream panel over the old mobile/AR instructions.
        MakePanel(root.transform, "Contenido RV", new Vector2(0f, -20f),
            new Vector2(1040f, 528f), new Color(1f, 0.941f, 0.816f));
        AddInstructionRow(root.transform, gameButtonArtwork, 168f,
            "Selecciona Minijuego con el rayo y pulsa el gatillo para entrar en Juego RV.");
        AddInstructionRow(root.transform, trailerButtonArtwork, 40f,
            "Mira alrededor en 360º moviendo la cabeza. Usa Pausar, Reiniciar o Volver al menú.");
        AddInstructionRow(root.transform, instructionsButtonArtwork, -88f,
            "Apunta con el mando HTC y pulsa y suelta el gatillo. Volver te devuelve a la pantalla de inicio.");
        var lineColor = new Color(0.63f, 0.40f, 0.19f, 0.45f);
        MakePanel(root.transform, "Separador 1", new Vector2(0f, 104f), new Vector2(940f, 2f), lineColor);
        MakePanel(root.transform, "Separador 2", new Vector2(0f, -24f), new Vector2(940f, 2f), lineColor);

        var back = new GameObject("Volver al menú", typeof(RectTransform), typeof(Image), typeof(Button));
        back.layer = UILayer;
        var rect = back.GetComponent<RectTransform>();
        rect.SetParent(root.transform, false);
        // Leave a clear footer below the last row, inside the illustrated frame.
        rect.anchoredPosition = new Vector2(0f, -222f);
        rect.sizeDelta = new Vector2(396f, 132f);
        var image = back.GetComponent<Image>();
        image.sprite = backButtonArtwork;
        image.preserveAspect = true;
        var button = back.GetComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.highlightedColor = new Color(1f, 0.96f, 0.84f);
        colors.pressedColor = new Color(0.78f, 0.74f, 0.68f);
        colors.selectedColor = Color.white;
        button.colors = colors;
        var navigation = button.navigation;
        navigation.mode = Navigation.Mode.None;
        button.navigation = navigation;
        button.onClick.AddListener(CloseInstructions);
        back.AddComponent<MenuRVButtonHover>();
        root.SetActive(false);
    }

    void AddInstructionRow(Transform parent, Sprite icon, float y, string text)
    {
        var image = MakePanel(parent, "Ilustración de opción", new Vector2(-294f, y),
            new Vector2(390f, 78f), Color.white);
        image.sprite = icon;
        image.preserveAspect = true;
        var label = MakeText(parent, "Explicación", text, new Vector2(188f, y),
            new Vector2(540f, 112f), 29f);
        label.alignment = TextAlignmentOptions.Left;
        label.color = new Color(0.035f, 0.16f, 0.22f);
    }

    Image MakePanel(Transform parent, string name, Vector2 position, Vector2 size, Color color)
    {
        var root = new GameObject(name, typeof(RectTransform), typeof(Image));
        root.layer = UILayer;
        var rect = root.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        var image = root.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    Button MakeButton(Transform parent, string title, float x,
        UnityEngine.Events.UnityAction action, out TMP_Text label)
    {
        var root = new GameObject(title, typeof(RectTransform), typeof(Image), typeof(Button));
        root.layer = UILayer;
        var rect = root.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchoredPosition = new Vector2(x, -6f);
        rect.sizeDelta = new Vector2(238f, 74f);
        root.GetComponent<Image>().color = Color.white;
        var button = root.GetComponent<Button>();
        button.targetGraphic = root.GetComponent<Image>();
        var colors = button.colors;
        colors.normalColor = new Color(0.04f, 0.29f, 0.38f);
        colors.highlightedColor = new Color(0.04f, 0.43f, 0.48f);
        colors.selectedColor = colors.normalColor;
        colors.pressedColor = new Color(0.02f, 0.19f, 0.25f);
        colors.disabledColor = new Color(0.15f, 0.19f, 0.22f);
        button.colors = colors;
        var navigation = button.navigation;
        navigation.mode = Navigation.Mode.None;
        button.navigation = navigation;
        button.onClick.AddListener(() => { MenuRVAudio.Click(); action(); });
        label = MakeText(root.transform, "Texto", title, Vector2.zero, new Vector2(226f, 70f), 29f);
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

    void OnDestroy()
    {
        if (worldTutorial)
        {
            worldTutorial.CloseRequested.RemoveListener(CloseInstructions);
            worldTutorial.PlayRequested.RemoveListener(PlayFromWorldTutorial);
            worldTutorial.PageChanged.RemoveListener(MenuRVAudio.Click);
            worldTutorial.OpenRequested.RemoveListener(OpenInstructions);
        }
        if (player)
        {
            player.prepareCompleted -= OnVideoPrepared;
            player.loopPointReached -= OnVideoFinished;
            player.errorReceived -= OnVideoError;
            player.Stop();
        }
        if (videoMode) RestoreView();
        foreach (var provider in menuLocomotion)
            if (provider) provider.enabled = true;
        if (controls) Destroy(controls.gameObject);
        if (instructionsCanvas) Destroy(instructionsCanvas.gameObject);
        if (videoTexture) { videoTexture.Release(); Destroy(videoTexture); }
        if (videoMaterial) Destroy(videoMaterial);
    }
}
