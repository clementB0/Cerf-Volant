using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// FONCTIONNALITÉ : un contour clair autour de l'objet que la main peut attraper (elle est vide, tout près, et l'objet est libre).
// À mettre à côté du XRInteractionManager de la scène.
// Après les autres LateUpdate (ex. LogementPot qui replace le pot clipsé) : le contour est calculé à la place finale de l'objet.
[DefaultExecutionOrder(10000)]
[RequireComponent(typeof(XRInteractionManager))]
public class ContourPrise : MonoBehaviour
{
    [SerializeField, Min(0f)] private float distance = 0.12f;
    [SerializeField] private Shader outlineShader;
    private XRInteractionManager manager;
    private Material mask, edge;
    private readonly List<IXRInteractor> hands = new();
    private readonly HashSet<XRGrabInteractable> drawn = new();
    private readonly List<MeshFilter> meshes = new();
    private MaterialPropertyBlock properties;
    private int offset;
    private static readonly Vector2[] Directions = { Vector2.left, Vector2.right, Vector2.up, Vector2.down };

    // Au tout début : on prépare les deux matières du contour (le masque qui protège l'objet, et le bord clair autour).
    private void Awake()
    {
        manager = GetComponent<XRInteractionManager>();
        properties = new MaterialPropertyBlock();
        offset = Shader.PropertyToID("_PixelOffset");
        mask = new Material(outlineShader) { renderQueue = 3100 };
        edge = new Material(outlineShader) { renderQueue = 3101 };
        mask.SetInt("_ColorMask", 0);
        mask.SetInt("_StencilPass", (int)StencilOp.Replace);
        // La silhouette qui protège l'objet est posée partout, sans test de profondeur : sinon, à profondeur égale avec l'objet,
        // elle ratait des faces au hasard, et le contour clair les recouvrait (flashs blancs sur le pot clipsé au pistolet).
        mask.SetInt("_ZTest", (int)CompareFunction.Always);
        edge.SetInt("_StencilTest", (int)CompareFunction.NotEqual);
    }

    // À chaque image : pour chaque main vide, dessine le contour des objets survolés qu'elle peut attraper.
    // Reste en LateUpdate : un contour dessiné avec Graphics.RenderMesh ne dure qu'une image, il faut le redessiner à chaque image.
    private void LateUpdate()
    {
        drawn.Clear();
        manager.GetRegisteredInteractors(hands);
        foreach (var item in hands)
        {
            if (item is not XRBaseInputInteractor hand || hand.hasSelection)
                continue;
            foreach (var hovered in hand.interactablesHovered)
            {
                if (hovered is XRGrabInteractable grab && !grab.isSelected && !drawn.Contains(grab) &&
                    grab.GetDistance(hand.transform.position).distanceSqr <= distance * distance &&
                    manager.IsSelectPossible(hand, grab))
                {
                    drawn.Add(grab);
                    Draw(grab);
                }
            }
        }
    }

    // Appelé par LateUpdate pour chaque objet à entourer : dessine son masque, puis son bord décalé dans 4 directions.
    private void Draw(XRGrabInteractable grab)
    {
        grab.GetComponentsInChildren(false, meshes);
        foreach (var filter in meshes)
        {
            Mesh mesh = filter.sharedMesh;
            if (mesh == null || !filter.TryGetComponent<MeshRenderer>(out var renderer) ||
                !renderer.enabled || renderer.forceRenderingOff || filter.GetComponentInParent<XRGrabInteractable>() != grab)
                continue;
            var settings = new RenderParams(mask) { layer = filter.gameObject.layer, worldBounds = renderer.bounds,
                shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                settings.material = mask;
                settings.matProps = null;
                Graphics.RenderMesh(settings, mesh, sub, renderer.localToWorldMatrix);
                settings.material = edge;
                settings.matProps = properties;
                foreach (Vector2 direction in Directions)
                {
                    properties.SetVector(offset, new Vector4(direction.x, direction.y, 0, 0));
                    Graphics.RenderMesh(settings, mesh, sub, renderer.localToWorldMatrix);
                }
            }
        }
    }

    // Quand l'objet est détruit : on détruit les deux matières créées dans Awake.
    private void OnDestroy()
    {
        Destroy(mask);
        Destroy(edge);
    }
}
