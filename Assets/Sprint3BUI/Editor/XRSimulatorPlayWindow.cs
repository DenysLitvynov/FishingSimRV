using UnityEditor;

namespace FishingRV.UI.Editor
{
    /// <summary>
    /// Compatibilidad con layouts guardados de la entrega anterior. Si Unity restaura
    /// esa ventana antigua, se cierra; ningún código nuevo la crea o la abre.
    /// </summary>
    public sealed class XRSimulatorPlayWindow : EditorWindow
    {
        void OnEnable() { EditorApplication.delayCall += CloseObsoleteWindow; }
        void OnDisable() { EditorApplication.delayCall -= CloseObsoleteWindow; }
        void CloseObsoleteWindow() { if (this) Close(); }
    }
}
