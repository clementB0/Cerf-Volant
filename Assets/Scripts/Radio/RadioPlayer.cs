using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Management;

/// <summary>Gère la playlist et le contact avec les boutons de la radio.</summary>
[RequireComponent(typeof(AudioSource))]
public class RadioPlayer : MonoBehaviour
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
    private RadioButton[] boutons;
    private bool contactGauche;
    private bool contactDroite;
    private int index = -1;
    private bool playing;
    private bool paused;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        boutons = GetComponentsInChildren<RadioButton>();
    }

    private void OnDisable() => contactGauche = contactDroite = false;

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

    // Les articulations et la paume comptent comme surfaces de contact. Une main choisit le
    // bouton le plus proche et doit quitter la rangée avant de pouvoir déclencher un nouvel appui.
    private void SuivreContact(XRHand main, XRPokeInteractor manette, Transform espaceSuivi, ref bool contact)
    {
        RadioButton cible = null;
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

    private void ChoisirBouton(Vector3 position, float rayon, ref RadioButton cible, ref float distanceMin)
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

    private void Start()
    {
        source.volume = volume;
        playing = true;
        Skip(1);
    }

    private void Update()
    {
        source.volume = volume;
        if (playing && !source.isPlaying && !AudioListener.pause)
            Skip(1);
    }

    // Le clic a sa propre lecture pour continuer si la piste est mise en pause ou remplacée.
    public void JouerClic(Vector3 position)
    {
        if (sonClic != null)
            AudioSource.PlayClipAtPoint(SonAjuste.Fort(sonClic, 2.5f), position, 1f); // clic 2,5 fois plus fort (voir SonAjuste)
    }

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
