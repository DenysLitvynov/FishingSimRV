using UnityEditor;
using UnityEditor.SceneManagement;

// Al pulsar Play en el editor, el juego arranca desde la primera escena de Build Profiles
// (el Menú), aunque esté abierta otra escena. Se puede desactivar en el menú FishingSim.
[InitializeOnLoad]
static class EmpezarDesdeMenu
{
    const string Clave = "FishingSim.EmpezarDesdeMenu";
    const string Opcion = "FishingSim/Play empieza en el Menú";

    static EmpezarDesdeMenu() => EditorApplication.delayCall += Aplicar;

    static bool Activo
    {
        get => EditorPrefs.GetBool(Clave, true);
        set => EditorPrefs.SetBool(Clave, value);
    }

    [MenuItem(Opcion)]
    static void Alternar()
    {
        Activo = !Activo;
        Aplicar();
    }

    [MenuItem(Opcion, true)]
    static bool Validar()
    {
        Menu.SetChecked(Opcion, Activo);
        return true;
    }

    static void Aplicar()
    {
        SceneAsset primera = null;
        if (Activo)
            foreach (var escena in EditorBuildSettings.scenes)
                if (escena.enabled)
                {
                    primera = AssetDatabase.LoadAssetAtPath<SceneAsset>(escena.path);
                    break;
                }
        EditorSceneManager.playModeStartScene = primera;
    }
}
