using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace FishingRV.UI
{
    /// <summary>
    /// Llena la superficie de la pizarra sin deformar la ilustración.
    /// Recorta solo las UV del fondo: los botones conservan su propio tamaño y aspecto.
    /// </summary>
    [AddComponentMenu("Serene Lake UI/Board Menu Artwork")]
    public sealed class BoardMenuArtwork : Image
    {
        [SerializeField, Range(0f, 1f)] float horizontalAlignment = 1f;
        [SerializeField, Range(0f, 1f)] float verticalAlignment = 0.5f;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            base.OnPopulateMesh(mesh);
            Sprite artwork = overrideSprite ? overrideSprite : sprite;
            Rect area = GetPixelAdjustedRect();
            if (!artwork || type != Type.Simple || preserveAspect
                || area.width <= 0f || area.height <= 0f || artwork.rect.height <= 0f) return;

            float sourceAspect = artwork.rect.width / artwork.rect.height;
            float targetAspect = area.width / area.height;
            float visibleWidth = Mathf.Min(1f, targetAspect / sourceAspect);
            float visibleHeight = Mathf.Min(1f, sourceAspect / targetAspect);
            Vector4 uv = DataUtility.GetOuterUV(artwork);
            float uvWidth = uv.z - uv.x;
            float uvHeight = uv.w - uv.y;
            if (uvWidth <= 0f || uvHeight <= 0f) return;

            // Alineado a la derecha para conservar completos el logotipo y el barco.
            float left = (1f - visibleWidth) * horizontalAlignment;
            float bottom = (1f - visibleHeight) * verticalAlignment;
            UIVertex vertex = default;
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref vertex, i);
                float x = (vertex.uv0.x - uv.x) / uvWidth;
                float y = (vertex.uv0.y - uv.y) / uvHeight;
                vertex.uv0.x = uv.x + (left + x * visibleWidth) * uvWidth;
                vertex.uv0.y = uv.y + (bottom + y * visibleHeight) * uvHeight;
                mesh.SetUIVertex(vertex, i);
            }
        }
    }
}
