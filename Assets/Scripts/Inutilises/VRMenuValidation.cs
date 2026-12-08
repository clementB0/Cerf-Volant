using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.EventSystems;

// Ancienne validation du menu : viser le bouton JOUER avec le rayon et garder la gâchette appuyée.
// Elle ne fait plus rien (le menu se valide en découpant le coupon : voir BoutonJouer), et aucune scène ne l'utilise.
public class VRMenuValidation : MonoBehaviour
{
    [SerializeField] private NearFarInteractor leftInteractor;
    [SerializeField] private NearFarInteractor rightInteractor;
    [SerializeField] private Button playButton;
    [SerializeField] private BoutonJouer menuManager;
    [SerializeField] private float validationTime = 1.5f;

    private InputAction leftTrigger;
    private InputAction rightTrigger;

    // Appelée une fois à la création : prépare l'écoute des deux gâchettes.
    private void Awake()
    {
        leftTrigger = new InputAction("LeftTrigger", InputActionType.Button, "<XRController>{LeftHand}/triggerPressed");
        rightTrigger = new InputAction("RightTrigger", InputActionType.Button, "<XRController>{RightHand}/triggerPressed");
    }

    // Appelée quand l'objet apparaît : on commence à écouter les gâchettes.
    private void OnEnable()
    {
        leftTrigger.Enable();
        rightTrigger.Enable();
    }

    // Appelée quand l'objet est caché : on arrête d'écouter les gâchettes.
    private void OnDisable()
    {
        leftTrigger.Disable();
        rightTrigger.Disable();
    }

    // (L'ancien Update a été retiré : son minuteur n'avançait jamais, donc il ne validait jamais rien.)

    // Rend le bouton d'interface visé par le rayon de cette main (ou rien). Plus appelée par personne.
    private Button GetButton(NearFarInteractor interactor)
    {
        if (interactor == null)
        {
            return null;
        }

        if (interactor.TryGetCurrentUIRaycastResult(out RaycastResult hit))
        {
            return hit.gameObject.GetComponentInParent<Button>();
        }

        return null;
    }

    // Appelée quand l'objet est détruit : libère les deux écoutes de gâchettes.
    private void OnDestroy()
    {
        leftTrigger.Dispose();
        rightTrigger.Dispose();
    }
}
