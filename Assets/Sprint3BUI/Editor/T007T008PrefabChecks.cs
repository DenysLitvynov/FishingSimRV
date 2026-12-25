using System;
using FishingRV.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace FishingRV.UI.Editor
{
    /// <summary>Comprobación de importación real disponible en vuestro editor Unity.</summary>
    public static class T007T008PrefabChecks
    {
        [MenuItem("Tools/Serene Lake RV/Sprint 3B/5 - Validar prefabs T007 y T008")]
        public static void ValidatePrefabs()
        {
            int errors = 0;
            var wood = Resources.LoadAll<Sprite>("SereneLakeUI/panel_madera");
            if (wood.Length != 1 || Mathf.Abs(wood[0].rect.width - 800f) > 0.1f
                || Mathf.Abs(wood[0].rect.height - 430f) > 0.1f)
                Report("El sprite común de madera no se ha importado con su región de tablas.", ref errors);
            var settings = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(
                "Assets/XRI/Settings/Resources/XRDeviceSimulatorSettings.asset");
            if (settings)
            {
                var serialized = new SerializedObject(settings);
                // La activación es una elección manual: no se exige para validar la UI.
                if (serialized.FindProperty("m_AutomaticallyInstantiateSimulatorPrefab").boolValue)
                    Report("La instanciación automática debe estar apagada; usa la casilla del XR Interaction Simulator de la escena.", ref errors);
                if (!serialized.FindProperty("m_AutomaticallyInstantiateInEditorOnly").boolValue)
                    Report("El simulador debe estar limitado al editor.", ref errors);
            }
            foreach (string name in new[] { "UI_Juego_WorldSpace", "Pizarra_Tutorial_3D" })
            {
                string path = "Assets/Sprint3BUI/Prefabs/" + name + ".prefab";
                GameObject root = null;
                try
                {
                    root = PrefabUtility.LoadPrefabContents(path);
                    if (Mathf.Abs(root.transform.localScale.x - 1f) > 0.001f
                        || Mathf.Abs(root.transform.localScale.y - 1f) > 0.001f
                        || Mathf.Abs(root.transform.localScale.z - 1f) > 0.001f)
                        Report(name + ": la raíz debe tener escala 1.", ref errors);
                    foreach (var canvas in root.GetComponentsInChildren<Canvas>(true))
                    {
                        if (canvas.renderMode != RenderMode.WorldSpace)
                            Report(canvas.name + ": falta World Space.", ref errors);
                        if (!canvas.GetComponent<TrackedDeviceGraphicRaycaster>())
                            Report(canvas.name + ": falta TrackedDeviceGraphicRaycaster.", ref errors);
                        float expectedScale = 0.0015f;
                        if (Mathf.Abs(canvas.transform.localScale.x - expectedScale) > 0.00001f)
                            Report(canvas.name + ": escala del Canvas inesperada.", ref errors);
                    }
                    foreach (var label in root.GetComponentsInChildren<TMP_Text>(true))
                    {
                        if (!label.font) Report(label.name + ": falta el font asset TMP.", ref errors);
                        if (label.fontSize < 30) Report(label.name + ": tamaño inferior a 30.", ref errors);
                    }
                    if (name == "UI_Juego_WorldSpace"
                        && (!root.GetComponent<GameWorldUI>() || !root.GetComponent<PauseMenuWorldUI>()
                            || !root.GetComponent<GameWorldUIPresentation>() || !root.GetComponent<WorldUIConfirmation>()))
                        Report(name + ": faltan los controladores T007.", ref errors);
                    var tutorial = root.GetComponent<BlackboardTutorialUI>();
                    if (name == "Pizarra_Tutorial_3D" && (!tutorial || tutorial.PageCount != 4))
                        Report(name + ": deben existir cuatro páginas.", ref errors);
                    if (name == "Pizarra_Tutorial_3D")
                    {
                        var props = root.GetComponent<FishingBoardProps>();
                        if (!props) Report(name + ": falta el montaje de objetos 3D.", ref errors);
                        else
                        {
                            var visual = new SerializedObject(props);
                            foreach (string field in new[] { "menuObjectsRoot", "tutorialObjectsRoot", "woodTemplate", "chalkSource", "propVisualMaterial" })
                                if (!visual.FindProperty(field).objectReferenceValue)
                                    Report(name + ": falta " + field + ".", ref errors);
                            var options = visual.FindProperty("optionButtons");
                            if (options.arraySize != 3) Report(name + ": deben existir tres opciones.", ref errors);
                            for (int i = 0; i < options.arraySize; i++)
                                if (!options.GetArrayElementAtIndex(i).objectReferenceValue)
                                    Report(name + ": hay una opción sin botón.", ref errors);
                            var surfaces = visual.FindProperty("woodSurfaces");
                            if (surfaces.arraySize != 2)
                                Report(name + ": deben existir dos fondos de madera: menú e instrucciones.", ref errors);
                            for (int i = 0; i < surfaces.arraySize; i++)
                            {
                                var image = surfaces.GetArrayElementAtIndex(i).objectReferenceValue as UnityEngine.UI.Image;
                                if (!image || !image.sprite || image.color.a < 0.99f || image.raycastTarget)
                                    Report(name + ": fondo de madera sin textura/opacidad o bloqueando los botones.", ref errors);
                            }
                            var body = visual.FindProperty("readableBodyText").objectReferenceValue as TMP_Text;
                            if (!body || body.fontSize < 34f || body.enableAutoSizing)
                                Report(name + ": el cuerpo de instrucciones debe leerse a tamaño fijo de 34 o superior.", ref errors);
                        }
                    }
                    foreach (var child in root.GetComponentsInChildren<Transform>(true))
                        if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) > 0)
                            Report(name + ": hay un script perdido en " + child.name, ref errors);
                }
                catch (Exception exception) { Report(path + ": " + exception.Message, ref errors); }
                finally { if (root) PrefabUtility.UnloadPrefabContents(root); }
            }
            if (errors == 0) Debug.Log("Prefabs T007/T008 importados correctamente. Comprueba después Play, mandos y lectura en casco.");
            else Debug.LogError("Comprobación T007/T008: " + errors + " error(es).");
        }

        static void Report(string message, ref int count) { count++; Debug.LogError(message); }
    }
}
