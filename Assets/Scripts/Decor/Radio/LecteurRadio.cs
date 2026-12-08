using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Management;

// Gère la playlist et le contact avec les boutons de la radio.
[RequireComponent(typeof(AudioSource))]
public class LecteurRadio : MonoBehaviour
{
    [SerializeField] private AudioClip[] playlist;
    [SerializeField, Range(0f, 1f)] private float volume = 0.1f;
    [SerializeField] private AudioClip sonClic;

    [Header("Contact des mains")]
    [SerializeField] private XROrigin origineXR;
    [SerializeField] private XRPokeInteractor pointeGauche;
    [SerializeField] private XRPokeInteractor pointeDroite;

    private const float MargeRelachement = 0.005f;
    private const float RayonDoigt = 0.012f;
    private const float RayonPaume = 0.024f;
    private const float RayonManette = 0.020f;

    private AudioSource source;
    private BoutonRadio[] boutons;
    private bool contactGauche;
    private bool contactDroite;
    private int index = -1;
    private bool playing;
    private bool paused;

    // Au tout début : on retient le haut-parleur et les boutons de la radio.
    private void Awake()
    {
        source = GetComponent<AudioSource>();
        boutons = GetComponentsInChildren<BoutonRadio>();
    }

    // Quand le script s'éteint : on oublie les contacts en cours (pour qu'un nouveau toucher compte au rallumage).
    private void OnDisable() => contactGauche = contactDroite = false;

    // À chaque image : regarde si la main gauche ou la main droite touche un bouton.
    // Reste en LateUpdate : il faut suivre la position des mains (doigts, paume ou manette) image par image.
    private void LateUpdate()
    {
        if (origineXR == null)
            return;

        var mains = XRGeneralSettings.Instance?.Manager?.activeLoader?.GetLoadedSubsystem<XRHandSubsystem>();
        bool suiviActif = mains != null && mains.running;
        Transform espaceSuivi = origineXR.Camera.transform.parent;
        SuivreContact(suiviActif ? mains.leftHand : default, pointeGauche, espaceSuivi, ref contactGauche);
        SuivreContact(suiviActif ? mains.rightHand : default, pointeDroite, espaceSuivi, ref contactDroite);
    }

    // Appelé par LateUpdate, une fois par main : si la main vient de toucher un bouton, lance sa commande.
    // Les articulations et la paume comptent comme surfaces de contact. Une main choisit le
    // bouton le plus proche et doit quitter la rangée avant de pouvoir déclencher un nouvel appui.
    private void SuivreContact(XRHand main, XRPokeInteractor manette, Transform espaceSuivi, ref bool contact)
    {
        BoutonRadio cible = null;
        float distanceMin = float.PositiveInfinity;
        float marge = contact ? MargeRelachement : 0f;
        if (main.isTracked)
        {
            for (var id = XRHandJointID.BeginMarker; id < XRHandJointID.EndMarker; id++)
            {
                if (!main.GetJoint(id).TryGetPose(out var pose))
                    continue;

                float rayon = id == XRHandJointID.Palm || id == XRHandJointID.Wrist ? RayonPaume : RayonDoigt;
                ChoisirBouton(espaceSuivi.TransformPoint(pose.position), rayon + marge, ref cible, ref distanceMin);
            }
        }
        else if (manette != null && manette.isActiveAndEnabled)
        {
            ChoisirBouton(manette.GetAttachTransform(null).position, RayonManette + marge, ref cible, ref distanceMin);
        }

        if (!contact && cible != null)
            cible.JouerCommande();
        contact = cible != null;
    }

    // Appelé par SuivreContact pour chaque point de la main : retient le bouton le plus proche de ce point, s'il le touche.
    private void ChoisirBouton(Vector3 position, float rayon, ref BoutonRadio cible, ref float distanceMin)
    {
        foreach (var bouton in boutons)
        {
            float distance = bouton.DistanceAuBouton(position);
            if (distance <= rayon && distance < distanceMin)
            {
                cible = bouton;
                distanceMin = distance;
            }
        }
    }

    // Au démarrage : la radio joue tout de suite le premier morceau.
    private void Start()
    {
        source.volume = volume;
        playing = true;
        Skip(1);
    }

    // À chaque image : applique le volume, et passe au morceau suivant quand le morceau est fini.
    // Reste en Update : Unity n'a pas d'event "morceau terminé", il faut regarder si le haut-parleur joue encore
    // (et le volume peut se régler en direct dans l'Inspector).
    private void Update()
    {
        source.volume = volume;
        if (playing && !source.isPlaying && !AudioListener.pause)
            Skip(1);
    }

    // Appelé par BoutonRadio à chaque appui : joue le son de clic à l'endroit du bouton.
    // Le clic a sa propre lecture pour continuer si la piste est mise en pause ou remplacée.
    public void JouerClic(Vector3 position)
    {
        if (sonClic != null)
            AudioSource.PlayClipAtPoint(SonAjuste.Fort(sonClic, 2.5f), position, 1f); // clic 2,5 fois plus fort (voir SonAjuste)
    }

    // Appelé par les boutons Suivant (+1) et Précédent (-1), au démarrage, et par Update à la fin d'un morceau.
    // Cherche la piste suivante disponible, même si la playlist contient des cases vides.
    public void Skip(int direction)
    {
        int count = playlist?.Length ?? 0;
        for (int i = 0; i < count; i++)
        {
            index = (index + direction + count) % count;
            if (playlist[index] == null)
                continue;
            source.Stop();
            paused = false;
            source.clip = playlist[index];
            if (playing)
                source.Play();
            return;
        }
        source.Stop();
        source.clip = null;
        playing = paused = false;
        index = -1;
    }

    // Appelé par le bouton Lecture/Pause : met en pause si ça joue, relance sinon.
    // Une reprise après une pause conserve la position dans le morceau.
    public void Toggle()
    {
        if (playing)
        {
            source.Pause();
            paused = true;
            playing = false;
            return;
        }
        playing = true;
        if (source.clip == null)
            Skip(1);
        else if (paused)
            source.UnPause();
        else
            source.Play();
        paused = false;
    }
}
