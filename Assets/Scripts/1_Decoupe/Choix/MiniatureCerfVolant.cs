using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// FONCTIONNALITÉ : un petit cerf-volant du menu de choix.
// Main dessus → il grossit un peu et s'éclaircit (surbrillance).
// Main dessus + bouton de prise (grip) → il est choisi, et la manette vibre légèrement.
// À mettre sur chaque miniature, avec un "XR Simple Interactable" (du template : c'est lui qui détecte la main).
[RequireComponent(typeof(MeshFilter), typeof(MeshCollider), typeof(XRSimpleInteractable))]
[ExecuteAlways] // le script tourne aussi dans l'éditeur : on voit la forme sans lancer le jeu
public class MiniatureCerfVolant : MonoBehaviour
{
    [SerializeField] private FormeCerfVolant forme;     // la forme à montrer (Papillon, Raie, Dragon...)
    [SerializeField] private GameObject atelier;        // l'atelier de découpe qui correspond (le prefab CerfVolantADecouper dans la scène)
    [SerializeField] private ChoixCerfVolant choix;     // le menu, à prévenir quand on choisit
    [SerializeField] private float grossissement = 1.3f; // de combien il grossit quand la main est dessus
    [SerializeField, Range(0.2f, 1f)] private float largeurZone = 1f; // largeur de la zone à toucher (1 = toute la forme ; 0.6 = 60 % de sa largeur)

    private XRSimpleInteractable detecteur; // détecte la main (survol) et le bouton (sélection)
    private Renderer rendu;                 // ce qui l'affiche : on change sa couleur en surbrillance
    private MaterialPropertyBlock surbrillance; // la couleur éclaircie (sans toucher au matériau partagé avec le tissu)

    // À l'apparition (dans l'éditeur ET en jeu) : on fabrique la forme, et la zone que la main peut toucher a la même forme.
    private void OnEnable()
    {
        if (forme == null)
            return; // pas encore de forme choisie dans l'Inspector : rien à afficher

        Mesh maillage = forme.CreerMaillage();
        maillage.hideFlags = HideFlags.DontSave; // refabriquée à chaque ouverture : inutile de l'enregistrer dans la scène
        GetComponent<MeshFilter>().sharedMesh = maillage;

        // La zone que la main touche : la même forme, resserrée sur les côtés si "Largeur Zone" est sous 1 (ex. la raie, très large).
        Mesh zone = maillage;
        if (largeurZone < 1f)
        {
            zone = Instantiate(maillage);
            zone.hideFlags = HideFlags.DontSave;
            Vector3[] points = zone.vertices;
            float milieu = maillage.bounds.center.x;
            for (int i = 0; i < points.Length; i++)
                points[i].x = milieu + (points[i].x - milieu) * largeurZone;
            zone.vertices = points;
            zone.RecalculateBounds();
        }
        GetComponent<MeshCollider>().sharedMesh = zone;
    }

    // Appelée une fois au lancement du jeu : prépare la surbrillance et s'abonne aux events de la miniature
    // (selectEntered = on vient de la choisir ; le survol passe par SurvolUnique).
    private void Start()
    {
        if (!Application.isPlaying)
            return; // dans l'éditeur, on ne fait qu'afficher la forme (pas de main à détecter)

        // La surbrillance = sa couleur normale mélangée à moitié avec du blanc.
        rendu = GetComponent<Renderer>();
        surbrillance = new MaterialPropertyBlock();
        surbrillance.SetColor("_BaseColor", Color.Lerp(rendu.sharedMaterial.GetColor("_BaseColor"), Color.white, 0.5f));

        // On s'abonne aux "événements" du XR Simple Interactable : il appellera nos fonctions au bon moment.
        detecteur = GetComponent<XRSimpleInteractable>();
        detecteur.selectEntered.AddListener(QuandOnChoisit);

        // Le survol (voir SurvolUnique) : seulement quand la main est vraiment dessus, et un seul choix à la fois (le dernier survolé).
        // Celui qui compte grossit et s'éclaircit ; les autres reprennent leur taille et leur couleur ("null" = couleur normale).
        SurvolUnique survol = gameObject.AddComponent<SurvolUnique>();
        survol.Regler(grossissement);
        survol.Choisissable += choisissable => rendu.SetPropertyBlock(choisissable ? surbrillance : null);
    }

    // Appelée par l'event selectEntered (main dessus + bouton de prise) : petite vibration, puis on prévient le menu du choix.
    private void QuandOnChoisit(SelectEnterEventArgs infos)
    {
        // Petite vibration dans la manette qui a choisi. (Une main suivie sans manette ne peut pas vibrer : rien ne se passe.)
        if (infos.interactorObject is XRBaseInputInteractor manette)
            manette.SendHapticImpulse(0.3f, 0.1f); // force 0,3 sur 1, pendant 0,1 seconde

        choix.Choisir(atelier, forme, transform.position);
    }
}
