using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// FONCTIONNALITÉ : pour les menus de choix (forme du cerf-volant, motif) :
//  - le choix ne réagit que si la main est vraiment dessus (à quelques cm), pas dès qu'elle passe à 20 cm comme pour attraper ;
//  - celui qu'on survole grossit ;
//  - un seul à la fois : si les deux mains sont sur deux choix différents, c'est le dernier survolé qui compte
//    (lui seul est grossi, et lui seul peut être choisi).
// Les choix d'un même menu sont rangés sous le même parent : c'est ce qui fait un "groupe".
// Pas à poser à la main : MiniatureCerfVolant et ChoixMotif l'ajoutent et le règlent (Regler).
[RequireComponent(typeof(XRBaseInteractable))]
public class SurvolUnique : MonoBehaviour
{
    private const float distanceMax = 0.04f; // la main doit être à moins de 4 cm de la zone du choix

    // Le choix survolé en dernier, pour chaque groupe (chaque menu).
    private static readonly Dictionary<Transform, SurvolUnique> courants = new Dictionary<Transform, SurvolUnique>();
    // Tous les choix de chaque groupe (pour rapetisser les autres).
    private static readonly Dictionary<Transform, List<SurvolUnique>> groupes = new Dictionary<Transform, List<SurvolUnique>>();

    // Prévient quand ce choix devient (vrai) ou cesse d'être (faux) celui qui compte (ex. MiniatureCerfVolant éclaircit sa couleur).
    public event Action<bool> Choisissable;

    private XRBaseInteractable detecteur;
    private Transform groupe;
    private Vector3 tailleDeBase;
    private float grossissement = 1.3f;
    private bool regle;

    // À appeler juste après l'avoir ajouté : de combien il grossit quand c'est lui qui compte.
    // C'est ici qu'il rejoint son groupe et s'abonne aux events de survol (hoverEntered / hoverExited).
    public void Regler(float grossir)
    {
        if (regle)
            return;
        regle = true;
        grossissement = grossir;
        detecteur = GetComponent<XRBaseInteractable>();
        groupe = transform.parent;
        tailleDeBase = transform.localScale;

        if (!groupes.TryGetValue(groupe, out List<SurvolUnique> membres))
            groupes[groupe] = membres = new List<SurvolUnique>();
        membres.Add(this);

        // XR demande à ces "filtres" si une main peut survoler / choisir : non si elle est trop loin,
        // et pour choisir, il faut en plus être le dernier survolé du groupe.
        detecteur.hoverFilters.Add(new XRHoverFilterDelegate((main, _) => MainDessus(main)));
        detecteur.selectFilters.Add(new XRSelectFilterDelegate((main, _) => MainDessus(main) && EstCourant));
        detecteur.hoverEntered.AddListener(_ => Devenir(this));
        detecteur.hoverExited.AddListener(_ => QuandLaMainPart());
    }

    // Vrai si ce choix est le dernier survolé de son groupe (celui qui compte).
    private bool EstCourant => courants.TryGetValue(groupe, out SurvolUnique courant) && courant == this;

    // La main (là où elle tient les objets) est-elle à moins de "distanceMax" de la zone du choix ?
    private bool MainDessus(IXRInteractor main)
    {
        Vector3 position = main.GetAttachTransform(detecteur).position;
        foreach (Collider zone in detecteur.colliders)
            if (zone != null && zone.enabled && zone.bounds.SqrDistance(position) <= distanceMax * distanceMax)
                return true;
        return false;
    }

    // Appelé par l'event hoverExited, quand une main quitte ce choix : s'il comptait, on passe le relais.
    private void QuandLaMainPart()
    {
        if (!EstCourant || detecteur.isHovered)
            return;
        // Plus aucune main sur lui : c'est un autre choix encore survolé qui compte (s'il y en a un), sinon aucun.
        SurvolUnique autre = null;
        foreach (SurvolUnique membre in groupes[groupe])
            if (membre != this && membre.detecteur.isHovered)
                autre = membre;
        Devenir(autre);
    }

    // "nouveau" devient le choix qui compte dans ce groupe (null = aucun) : lui grossit, les autres reprennent leur taille.
    private void Devenir(SurvolUnique nouveau)
    {
        courants[groupe] = nouveau;
        foreach (SurvolUnique membre in groupes[groupe])
        {
            bool estLui = membre == nouveau;
            membre.transform.localScale = membre.tailleDeBase * (estLui ? membre.grossissement : 1f);
            membre.Choisissable?.Invoke(estLui);
        }
    }

    // Quand ce choix est détruit : on le retire de son groupe (et le groupe vide est oublié).
    private void OnDestroy()
    {
        if (groupe == null)
            return;
        if (groupes.TryGetValue(groupe, out List<SurvolUnique> membres))
        {
            membres.Remove(this);
            if (membres.Count == 0)
                groupes.Remove(groupe);
        }
        if (EstCourant)
            courants.Remove(groupe);
    }
}
