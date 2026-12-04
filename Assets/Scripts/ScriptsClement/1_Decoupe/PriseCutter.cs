using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Donne au cutter virtuel une prise adaptée à chaque main dans le menu et l’atelier.
// La pointe, le modèle et la zone de découpe bougent ensemble avec le corps du cutter.
public sealed class PriseCutter : XRGrabInteractable
{
    private Transform priseGauche;

    protected override void Awake()
    {
        base.Awake();
        if (attachTransform == null)
            return;

        // Le demi-tour suit la longueur du cutter, même si le repère du menu et celui
        // de l’atelier n’ont pas la même orientation. La pointe vise ainsi la même
        // direction et le repère enfant suit le réglage de hauteur de l’atelier.
        priseGauche = new GameObject("Point de prise gauche").transform;
        priseGauche.SetParent(attachTransform, false);
        Vector3 axeLame = attachTransform.InverseTransformDirection(transform.forward);
        priseGauche.localRotation = Quaternion.AngleAxis(180f, axeLame);
    }

    public override Transform GetAttachTransform(IXRInteractor interactor)
    {
        if (priseGauche != null && interactor?.handedness == InteractorHandedness.Left)
            return priseGauche;
        return base.GetAttachTransform(interactor);
    }
}
