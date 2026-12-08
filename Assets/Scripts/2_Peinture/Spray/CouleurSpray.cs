using UnityEngine;

// La couleur d'un outil de spray : celle du pot clipsé sur le pistolet s'il y en a un, sinon la couleur fixe de la bombe.
public class CouleurSpray : MonoBehaviour
{
    [Header("Couleur de la peinture")]
    [Tooltip("Couleur utilisée par le jet et les nouvelles traces.")]
    [SerializeField]
    private Color paintColor = Color.red;

    [SerializeField] private Renderer reservoir;

    [SerializeField] private LogementPot reservoirSocket;

    public Color PaintColor => reservoirSocket != null && reservoirSocket.LockedReservoir != null
        ? reservoirSocket.LockedReservoir.PaintColor
        : paintColor;

    // Au tout début : met la couleur fixe sur le réservoir de la bombe (s'il y en a un).
    private void Awake()
    {
        if (reservoir == null)
            return;

        var properties = new MaterialPropertyBlock();
        reservoir.GetPropertyBlock(properties);
        properties.SetColor("_BaseColor", paintColor);
        properties.SetColor("_Color", paintColor);
        reservoir.SetPropertyBlock(properties);
    }
}
