using UnityEngine;
using UnityEngine.InputSystem;

// FONCTIONNALITÉ : un raccourci. Bouton X (manette gauche) : on passe directement à l'étape où on accroche les fils
// au cerf-volant (le montage), sans découper, peindre ni dessiner.
// Il ne marche que si un cerf-volant a déjà été choisi, et une seule fois par partie.
// À mettre sur l'objet "ChoixCerfVolant" (à côté du script ChoixCerfVolant, qui sait quel cerf-volant a été choisi).
[RequireComponent(typeof(ChoixCerfVolant))]
public class RaccourciMontage : MonoBehaviour
{
    // Les scripts qui enchaînent les étapes tout seuls (TransitionDecoupePeinture, TransitionPeintureMontage, ChoixMotifAvantDessin) :
    // on les arrête, sinon ils feraient réapparaître les bombes ou les crayons quelques secondes plus tard.
    [SerializeField] private MonoBehaviour[] transitions;
    [SerializeField] private GameObject[] aCacher;      // les outils des étapes que le raccourci saute
    [SerializeField] private CoffreAtelier coffre;
    [SerializeField] private GameObject panneauMotif;
    [SerializeField] private Component boutonMontage;   // le bouton rouge "Passer au montage" : caché aussi

    private ChoixCerfVolant choix;
    private InputAction boutonX;   // le bouton X de la manette gauche
    private bool fait;             // vrai une fois le raccourci utilisé (il ne sert qu'une fois)

    // Au tout début : on note le script qui sait quel cerf-volant a été choisi.
    // (Awake et pas Start : le bouton peut être pressé avant que Start ne soit passé.)
    private void Awake()
    {
        choix = GetComponent<ChoixCerfVolant>();
    }

    // Quand l'objet s'allume : on crée l'écoute du bouton X, et on demande à être prévenu quand il est pressé.
    private void OnEnable()
    {
        // "{PrimaryButton}" = le 1er bouton de la manette : X sur la manette gauche d'un Quest.
        boutonX = new InputAction(binding: "<XRController>{LeftHand}/{PrimaryButton}");
        boutonX.performed += PasserAuMontage;
        boutonX.Enable();
    }

    // Quand l'objet s'éteint : on arrête d'écouter le bouton.
    private void OnDisable()
    {
        boutonX.performed -= PasserAuMontage;
        boutonX.Dispose();
    }

    // Appelée par le bouton X au moment où il est pressé (son event "performed") : saute directement au montage.
    private void PasserAuMontage(InputAction.CallbackContext contexte)
    {
        if (fait)
            return;

        // Aucun cerf-volant choisi : le bouton ne fait rien.
        GameObject atelier = choix.AtelierChoisi;
        if (atelier == null)
            return;

        // La pièce (le cerf-volant découpé) et le tissu de cet atelier. ("true" : on cherche aussi dans les objets cachés.)
        PieceDecoupee piece = atelier.GetComponentInChildren<PieceDecoupee>(true);
        PatronPointilles patron = atelier.GetComponentInChildren<PatronPointilles>(true);
        if (piece == null || patron == null || piece.PriseFinaleAutorisee)
            return; // on est déjà au montage (ou plus loin) : rien à sauter

        fait = true;

        // 1) La découpe. Si la pièce n'est pas encore apparue, on coupe d'abord ses deux petits spectacles d'arrivée
        //    (le saut de victoire et le chevalet de peinture) : ils la déplaceraient pendant qu'on essaie de l'attraper.
        if (!piece.gameObject.activeSelf)
        {
            if (piece.TryGetComponent(out SautReussiteDecoupe saut))
                saut.enabled = false;
            if (piece.TryGetComponent(out ChevaletPeinture chevalet))
                chevalet.enabled = false;
        }
        patron.FinirTout(); // comme si le dernier trait venait d'être découpé : la pièce apparaît, le tissu disparaît

        // 2) On arrête les enchaînements en cours (ex. "les bombes apparaissent dans 1 seconde").
        foreach (MonoBehaviour transition in transitions)
            if (transition != null)
                transition.StopAllCoroutines();

        // 3) Les outils déjà sortis rejoignent le coffre. Le panneau de choix reste une interface.
        if (coffre != null)
            coffre.Ranger(aCacher);
        else
            foreach (GameObject objet in aCacher)
                if (objet != null)
                    objet.SetActive(false);
        if (panneauMotif != null)
            panneauMotif.SetActive(false);
        if (boutonMontage != null)
            boutonMontage.gameObject.SetActive(false);

        // 4) Le montage : exactement ce que fait la fin de la peinture d'habitude.
        piece.GetComponent<MeshRenderer>().enabled = true; // (le choix du motif cache la pièce pendant qu'on choisit : on la remontre)
        piece.AutoriserPriseFinale();                      // on peut attraper le cerf-volant
        piece.GetComponent<VolCerfVolant>().CommencerMontage(); // les poignées et les cordes à accrocher apparaissent
    }
}
