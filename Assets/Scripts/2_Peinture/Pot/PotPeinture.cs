using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Un pot de peinture pour le pistolet : il porte une couleur, la montre sur sa coque,
// et peut être bloqué sur le pistolet ("sur le rail") par LogementPot.
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(XRGrabInteractable), typeof(Rigidbody))]
public class PotPeinture : MonoBehaviour
{
    [SerializeField] private Color paintColor = Color.red;
    [SerializeField] private Renderer shell;
    [SerializeField] private Collider grabCollider;

    private XRGrabInteractable grab;
    private Rigidbody body;
    private MaterialPropertyBlock properties;
    private bool colorDirty;

    public Color PaintColor => paintColor;
    public XRGrabInteractable Grab => grab;
    public Collider GrabCollider => grabCollider;
    public bool OnRail { get; private set; }

    // Quand le pot s'allume (aussi dans l'éditeur) : applique sa couleur ; en jeu, écoute aussi le moment où on le lâche.
    private void OnEnable()
    {
        ApplyColor();
        if (!Application.isPlaying)
            return;

        grab = GetComponent<XRGrabInteractable>();
        body = GetComponent<Rigidbody>();
        grab.selectExited.AddListener(OnReleased);
    }

    // Quand le pot s'éteint : on n'écoute plus.
    private void OnDisable()
    {
        if (grab != null)
            grab.selectExited.RemoveListener(OnReleased);
    }

    // Appelée par Unity quand on change une valeur dans l'Inspector : note que la couleur est à réappliquer.
    private void OnValidate()
    {
        colorDirty = true;
    }

    // Reste en Update : il sert dans l'éditeur (ExecuteAlways). OnValidate note seulement que la couleur a changé
    // dans l'Inspector, et c'est ici, juste après, qu'elle est appliquée. En jeu, il ne fait rien.
    private void Update()
    {
        if (colorDirty)
            ApplyColor();
    }

    // Appelée par LogementPot : bloque le pot sur le pistolet (il ne suit plus la main) ou le libère.
    public void SetOnRail(bool attached)
    {
        OnRail = attached;
        grab.trackPosition = !attached;
        grab.trackRotation = !attached;
        grab.trackScale = !attached;
        body.isKinematic = attached || grab.isSelected;
    }

    // Appelée quand la main lâche le pot : il reste figé s'il est sur le pistolet, sinon il retombe normalement.
    private void OnReleased(SelectExitEventArgs args)
    {
        body.isKinematic = OnRail;
    }

    // Met la couleur du pot sur sa coque (sans créer de nouveau matériau). Appelée par OnEnable et Update.
    private void ApplyColor()
    {
        colorDirty = false;
        if (shell == null)
            return;

        properties ??= new MaterialPropertyBlock();
        shell.GetPropertyBlock(properties);
        properties.SetColor("_BaseColor", paintColor);
        properties.SetColor("_Color", paintColor);
        shell.SetPropertyBlock(properties);
    }
}
