using UnityEngine;

// Prefabs del pez que se muestra al capturarlo, en orden de rareza:
// 0 Perca (común), 1 Trucha, 2 Black bass, 3 Lucio, 4 Siluro (legendario).
// El asset está en Resources/Pesca/CatalogoPeces para cargarlo sin tocar la escena.
[CreateAssetMenu(menuName = "FishingSim/Catálogo de peces", fileName = "CatalogoPeces")]
public sealed class CatalogoPeces : ScriptableObject
{
    public GameObject[] expositores = new GameObject[5];

    public GameObject Expositor(int rareza)
    {
        return expositores != null && rareza >= 0 && rareza < expositores.Length ? expositores[rareza] : null;
    }
}
