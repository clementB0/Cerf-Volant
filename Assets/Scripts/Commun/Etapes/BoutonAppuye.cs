using System.Collections;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Management;

// FONCTIONNALITÉ : la sonnette (le bouton rouge "Passer au montage") s'appuie dès que la main la touche,
// et on le sent et on l'entend : un son de réussite, une vibration dans la manette, et le bouton "rebondit".
// La zone de contact entoure le bouton de quelques centimètres (doigts, paume ou bout de manette, comme la radio) :
// plus besoin de l'enfoncer à fond. Le doigt XR (XRPokeInteractor) ne peut plus le sélectionner lui-même,
// pour ne pas compter deux fois le même appui.
// À mettre sur le bouton rouge "Passer au montage", à côté de son XRSimpleInteractable.
[RequireComponent(typeof(XRSimpleInteractable))]
public class BoutonAppuye : MonoBehaviour, IXRSelectFilter
{
    [SerializeField] private AudioClip son;                       // le son "c'est validé !" (SonReussite.wav)
    [SerializeField, Range(0f, 1f)] private float volume = 0.7f;
    [SerializeField] private Transform visuel;                    // ce qui rebondit (l'objet "Visuals" du bouton)
    [SerializeField] private float rebond = 0.15f;                // il grossit de 15 %
    [SerializeField] private float dureeRebond = 0.25f;
    [SerializeField] private float zone = 0.02f;                  // la main appuie dès qu'elle arrive à 2 cm du bouton

    private const float MargeRelachement = 0.01f; // pour un nouvel appui, la main doit d'abord s'éloigner de 1 cm de plus

    private XRSimpleInteractable bouton;
    private Vector3 tailleDepart;
    private XROrigin origine;
    private readonly List<XRPokeInteractor> pointes = new List<XRPokeInteractor>();
    private bool contactGauche, contactDroite;

    // Au tout début : on retient le bouton et la taille normale de son visuel.
    private void Awake()
    {
        bouton = GetComponent<XRSimpleInteractable>();
        if (visuel != null)
            tailleDepart = visuel.localScale;
    }

    // Au démarrage : on retrouve le joueur (pour les mains suivies) et les bouts de doigt XR des deux mains.
    private void Start()
    {
        origine = FindFirstObjectByType<XROrigin>();
        pointes.AddRange(FindObjectsByType<XRPokeInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None));
    }

    // Quand le script s'allume : on écoute l'event "bouton enfoncé" (selectEntered), et on empêche le doigt XR de sélectionner.
    private void OnEnable()
    {
        bouton.selectEntered.AddListener(Appuye);
        bouton.selectFilters.Add(this);
    }

    // Quand le script s'éteint : on n'écoute plus, et le visuel reprend sa taille normale.
    private void OnDisable()
    {
        bouton.selectEntered.RemoveListener(Appuye);
        bouton.selectFilters.Remove(this);
        contactGauche = contactDroite = false;
        if (visuel != null)
            visuel.localScale = tailleDepart; // (caché en plein rebond : on le remet droit)
    }

    // Filtre de sélection XR : refuse le doigt XR (la zone de contact s'en charge), laisse passer le reste.
    public bool canProcess => isActiveAndEnabled;
    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) => !(interactor is XRPokeInteractor);

    // À chaque image : regarde si la main gauche ou la main droite vient de toucher la sonnette.
    // Reste en LateUpdate : il faut suivre la position des mains image par image, après leur mise à jour.
    private void LateUpdate()
    {
        if (!bouton.isActiveAndEnabled) // sonnette cachée ou bloquée (choix du motif) : pas d'appui
        {
            contactGauche = contactDroite = false;
            return;
        }
        var mains = XRGeneralSettings.Instance?.Manager?.activeLoader?.GetLoadedSubsystem<XRHandSubsystem>();
        bool suivi = mains != null && mains.running && origine != null;
        SuivreContact(suivi ? mains.leftHand : default, InteractorHandedness.Left, ref contactGauche);
        SuivreContact(suivi ? mains.rightHand : default, InteractorHandedness.Right, ref contactDroite);
    }

    // Appelé par LateUpdate, une fois par main : si la main entre dans la zone, la sonnette est appuyée.
    // Elle doit ressortir de la zone avant de pouvoir appuyer encore.
    private void SuivreContact(XRHand main, InteractorHandedness cote, ref bool contact)
    {
        float rayon = zone + (contact ? MargeRelachement : 0f);
        bool touche = false;
        if (main.isTracked)
        {
            Transform espaceSuivi = origine.Camera.transform.parent;
            for (var id = XRHandJointID.BeginMarker; id < XRHandJointID.EndMarker && !touche; id++)
                touche = main.GetJoint(id).TryGetPose(out Pose pose) && Distance(espaceSuivi.TransformPoint(pose.position)) <= rayon;
        }

        XRPokeInteractor pointe = null;
        foreach (XRPokeInteractor p in pointes)
        {
            if (p == null || !p.isActiveAndEnabled || p.handedness != cote)
                continue;
            pointe = p;
            if (!main.isTracked && Distance(p.GetAttachTransform(null).position) <= rayon)
                touche = true;
        }

        if (touche && !contact)
            Declencher(pointe);
        contact = touche;
    }

    // La distance entre un point de la main et la surface du bouton (0 si la main est dedans).
    private float Distance(Vector3 point)
    {
        float distance = float.PositiveInfinity;
        foreach (Collider forme in bouton.colliders)
            if (forme != null && forme.enabled)
                distance = Mathf.Min(distance, Vector3.Distance(point, forme.ClosestPoint(point)));
        return distance;
    }

    // Appelé par SuivreContact quand une main touche la sonnette : on lance l'event "bouton enfoncé", comme un vrai appui,
    // pour tous ceux qui l'écoutent (ce script, les étapes du jeu). La vibration part dans la manette de cette main.
    private void Declencher(XRPokeInteractor pointe)
    {
        IXRSelectInteractor qui = pointe;
        if (pointe != null && pointe.transform.parent != null)
        {
            XRBaseInputInteractor manette = pointe.transform.parent.GetComponentInChildren<XRBaseInputInteractor>();
            if (manette != null)
                qui = manette;
        }
        bouton.selectEntered.Invoke(new SelectEnterEventArgs { manager = bouton.interactionManager, interactorObject = qui, interactableObject = bouton });
    }

    // Appelé par l'event selectEntered, quand la sonnette est appuyée : son, vibration, et le rebond démarre.
    private void Appuye(SelectEnterEventArgs args)
    {
        if (son != null)
            AudioSource.PlayClipAtPoint(son, transform.position, volume);
        if (args.interactorObject is XRBaseInputInteractor main)
            main.SendHapticImpulse(0.5f, 0.12f);
        if (visuel != null && isActiveAndEnabled)
            StartCoroutine(Rebondir());
    }

    // Coroutine lancée par Appuye : le visuel grossit puis revient à sa taille, puis elle s'arrête toute seule.
    private IEnumerator Rebondir()
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / dureeRebond)
        {
            visuel.localScale = tailleDepart * (1f + rebond * Mathf.Sin(t * Mathf.PI)); // monte puis redescend
            yield return null;
        }
        visuel.localScale = tailleDepart;
    }
}
