using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

namespace FishingRV.UI.Editor
{
    /// <summary>
    /// Observa el simulador que el usuario activa en la jerarquía. Conserva ese
    /// mismo objeto entre Menu/Juego y enlaza el rig de cada escena. Solo Editor.
    /// </summary>
    [InitializeOnLoad]
    public static class XRSimulatorGameControls
    {
        static XRInteractionSimulator simulator;
        static GameObject preservedRoot;
        static Scene requestedScene;
        static bool pendingBind;
        static double nextAttempt;
        static double nextDiscovery;
        static bool warnedNestedRig;

        static XRSimulatorGameControls()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            EditorApplication.playModeStateChanged += OnPlayMode;
            AssemblyReloadEvents.beforeAssemblyReload += Stop;
            if (EditorApplication.isPlaying) Start();
        }

        static void OnPlayMode(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode) Start();
            else if (state == PlayModeStateChange.ExitingPlayMode || state == PlayModeStateChange.EnteredEditMode) Stop();
        }

        static void Start()
        {
            Stop();
            EditorApplication.update += Tick;
            Queue(SceneManager.GetActiveScene());
        }

        static void Stop()
        {
            EditorApplication.update -= Tick;
            simulator = null;
            preservedRoot = null;
            pendingBind = false;
            nextAttempt = nextDiscovery = 0d;
            warnedNestedRig = false;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (EditorApplication.isPlaying) Queue(scene);
        }

        static void Queue(Scene scene)
        {
            if (scene.name != "Menu" && scene.name != "Juego") return;
            requestedScene = scene;
            pendingBind = true;
            nextAttempt = 0d;
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            double now = EditorApplication.timeSinceStartup;
            if (!simulator || !simulator.isActiveAndEnabled)
            {
                // No hay plazo máximo: también funciona si se marca el checkbox
                // bastante después de entrar en Play. No se toca el objeto apagado.
                var active = XRInteractionSimulator.instance;
                if (!active || !active.isActiveAndEnabled)
                {
                    if (now < nextDiscovery) return;
                    nextDiscovery = now + 0.1d;
                    active = Object.FindFirstObjectByType<XRInteractionSimulator>();
                }
                if (!active || !active.isActiveAndEnabled) { simulator = null; return; }
                simulator = active;
                PreserveExistingObject(active);
                Queue(SceneManager.GetActiveScene());
            }
            if (!pendingBind || now < nextAttempt) return;
            nextAttempt = now + 0.1d;
            if (TryBind()) pendingBind = false;
        }

        static void PreserveExistingObject(XRInteractionSimulator active)
        {
            var root = active.transform.root.gameObject;
            if (root == preservedRoot) return;
            // En este proyecto el prefab del simulador es una raíz independiente.
            // Evita conservar por accidente un XR Origin o la escena dentro de él.
            if (root.GetComponentInChildren<XROrigin>(true))
            {
                if (!warnedNestedRig)
                    Debug.LogWarning("XR Interaction Simulator debe estar separado del XR Origin en la jerarquía para conservarse entre escenas.", active);
                warnedNestedRig = true;
                return;
            }
            Object.DontDestroyOnLoad(root);
            preservedRoot = root;
        }

        static bool TryBind()
        {
            if (!simulator || !simulator.isActiveAndEnabled || !requestedScene.IsValid() || !requestedScene.isLoaded) return false;
            XROrigin origin = null;
            foreach (var root in requestedScene.GetRootGameObjects())
            {
                origin = root.GetComponentInChildren<XROrigin>();
                if (origin) break;
            }
            if (!origin || !origin.Camera) return false;
            var left = Controller(origin.transform, true);
            var right = Controller(origin.transform, false);
            if (!left || !right) return false;
            simulator.cameraTransform = origin.Camera.transform;
            simulator.leftControllerTransform = left;
            simulator.rightControllerTransform = right;
            simulator.leftHandAimTransform = Aim(left);
            simulator.rightHandAimTransform = Aim(right);
            // La combinación nativa permite WASD/cabeza y el rayo/gatillo derecho
            // al mismo tiempo. Se establece una sola vez al activar/cambiar escena.
            simulator.targetedDeviceInput = TargetedDevices.FPS | TargetedDevices.RightDevice;
            return true;
        }

        static Transform Controller(Transform root, bool left)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                if (left ? child.name == "Left Controller" || child.name == "LeftHand Controller" || child.name == "Left Hand"
                    : child.name == "Right Controller" || child.name == "RightHand Controller" || child.name == "Right Hand") return child;
            return null;
        }

        static Transform Aim(Transform root)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == "Aim Pose" || child.name == "AimPose") return child;
            return root;
        }
    }
}
