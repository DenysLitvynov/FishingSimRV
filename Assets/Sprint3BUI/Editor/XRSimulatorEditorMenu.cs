using UnityEditor;
using UnityEngine;

namespace FishingRV.UI.Editor
{
    /// <summary>
    /// Activación manual del simulador de XRI antes de Play.
    /// No crea dispositivos ni objetos propios y no se incluye en las compilaciones.
    /// </summary>
    public static class XRSimulatorEditorMenu
    {
        const string SettingsPath = "Assets/XRI/Settings/Resources/XRDeviceSimulatorSettings.asset";
        const string EnablePath = "Tools/Serene Lake RV/Simulador/Activar teclado y ratón";
        const string DisablePath = "Tools/Serene Lake RV/Simulador/Desactivar para usar el casco";

        [MenuItem(EnablePath)]
        static void EnableSimulator() { SetEnabled(true); }

        [MenuItem(DisablePath)]
        static void DisableSimulator() { SetEnabled(false); }

        [MenuItem(EnablePath, true)]
        static bool CanEnableSimulator() { return !EditorApplication.isPlayingOrWillChangePlaymode; }

        [MenuItem(DisablePath, true)]
        static bool CanDisableSimulator() { return !EditorApplication.isPlayingOrWillChangePlaymode; }

        static void SetEnabled(bool enabled)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Sal de Play antes de cambiar el simulador.");
                return;
            }
            var settings = AssetDatabase.LoadAssetAtPath<Object>(SettingsPath);
            if (!settings)
            {
                Debug.LogError("No se encuentra la configuración del simulador: " + SettingsPath);
                return;
            }
            var serialized = new SerializedObject(settings);
            var automatic = serialized.FindProperty("m_AutomaticallyInstantiateSimulatorPrefab");
            var editorOnly = serialized.FindProperty("m_AutomaticallyInstantiateInEditorOnly");
            if (automatic == null || editorOnly == null)
            {
                Debug.LogError("La configuración de XRI no contiene las opciones esperadas del simulador.");
                return;
            }
            automatic.boolValue = enabled;
            editorOnly.boolValue = true;
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
            Debug.Log(enabled
                ? "Simulador activado para el próximo Play, solo en el editor. Desactívalo desde este menú antes de usar el casco."
                : "Simulador desactivado. El próximo Play usará los dispositivos XR reales que estén conectados.");
        }
    }
}
