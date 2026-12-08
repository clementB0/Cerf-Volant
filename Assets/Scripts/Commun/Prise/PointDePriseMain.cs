using UnityEngine;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;

// FONCTIONNALITÉ : avec les manettes, un objet attrapé vient se mettre dans la POIGNÉE de la manette (là où est vraiment la main).
// Les objets à attraper, eux, sont cherchés DEVANT la manette (au "pointeur", son bout avant), un peu décalés vers l'intérieur :
// sans ce décalage, il fallait mettre la main à gauche d'un crayon (main droite) pour l'attraper.
// Le décalage se règle en jeu : en Play, sélectionner la main (ex. "Right_NearFarInteractor") et changer "Decalage Recherche".
// Avec les mains suivies (sans manette), rien ne change.
// Rien à poser dans la scène : PriseProche l'ajoute tout seul sur les deux mains.
[DefaultExecutionOrder(-200)] // avant XRI : le point de prise est à jour avant que l'objet soit placé dans la main
public class PointDePriseMain : MonoBehaviour
{
    [SerializeField] private float decalageRecherche = 0.04f; // 4 cm vers la gauche pour la main droite (vers la droite pour la main gauche)

    private NearFarInteractor main;
    private Transform pointDePrise;
    private Transform pointDeRecherche; // là où la main cherche les objets à attraper
    private bool surUneManette; // la main est rangée dans "Left Controller" / "Right Controller" (pas une main suivie)

    // Au démarrage : on crée les deux repères (point de prise et point de recherche) et on les donne à la main.
    private void Start()
    {
        main = GetComponent<NearFarInteractor>();
        surUneManette = transform.parent != null && transform.parent.name.Contains("Controller");

        pointDePrise = new GameObject("Point de prise (poignee)").transform;
        pointDePrise.SetParent(transform, false);

        // Le point de recherche, devant la manette, décalé vers l'intérieur.
        pointDeRecherche = new GameObject("Point de recherche").transform;
        pointDeRecherche.SetParent(transform, false);
        if (surUneManette && main.nearInteractionCaster is InteractionCasterBase recherche)
            recherche.castOrigin = pointDeRecherche;

        if (main.interactionAttachController != null)
            main.interactionAttachController.transformToFollow = pointDePrise; // l'objet attrapé vient se mettre là
    }

    // À chaque image : replace les deux repères par rapport à la manette.
    // Reste en Update : la position de la poignée est lue sur la manette, qui bouge tout le temps (et le décalage se règle en direct en Play).
    private void Update()
    {
        pointDePrise.localPosition = surUneManette ? PoigneeVueDuPointeur() : Vector3.zero;
        // Main droite : vers la gauche (x négatif) ; main gauche : vers la droite (comme dans un miroir).
        float cote = main.handedness == InteractorHandedness.Left ? 1f : -1f;
        pointDeRecherche.localPosition = Vector3.right * cote * decalageRecherche;
    }

    // Où est la poignée, vue depuis le bout de la manette (l'endroit où est rangée cette main).
    // Les deux poses sont lues dans la même image sur la manette : le décalage est juste, même quand la main bouge vite.
    private Vector3 PoigneeVueDuPointeur()
    {
        XRController manette = main.handedness == InteractorHandedness.Left ? XRController.leftHand : XRController.rightHand;
        Vector3Control poignee = manette?.TryGetChildControl<Vector3Control>("devicePosition");
        Vector3Control pointeur = manette?.TryGetChildControl<Vector3Control>("pointerPosition");
        QuaternionControl rotationPointeur = manette?.TryGetChildControl<QuaternionControl>("pointerRotation");
        if (poignee == null || pointeur == null || rotationPointeur == null)
            return Vector3.zero;

        Vector3 decalage = Quaternion.Inverse(rotationPointeur.ReadValue()) * (poignee.ReadValue() - pointeur.ReadValue());
        return decalage.magnitude < 0.2f ? decalage : Vector3.zero; // plus de 20 cm : valeurs pas fiables (manette perdue), on n'y touche pas
    }
}
