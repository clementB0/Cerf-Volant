using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// FONCTIONNALITÉ : on ne peut pas attraper les poignées tant que les deux cordes ne sont pas accrochées au cerf-volant.
// (Pas de contour non plus quand la main approche : ContourPrise ne l'affiche que pour ce qu'on peut attraper.)
// À mettre sur "PieceDecoupee", avec VolCerfVolant.
[RequireComponent(typeof(VolCerfVolant))]
public class PoigneesApresCordes : MonoBehaviour
{
    [SerializeField] private XRGrabInteractable[] poignees; // les deux poignées (gauche, droite)

    private VolCerfVolant vol;
    private XRSelectFilterDelegate filtre;

    // Appelé une fois à la création : prépare le filtre qui dit si on a le droit d'attraper une poignée.
    private void Awake()
    {
        vol = GetComponent<VolCerfVolant>();
        // Un "filtre" demandé par XR à chaque essai de prise : non tant que les cordes ne sont pas accrochées.
        filtre = new XRSelectFilterDelegate((main, poignee) => vol.CordesAccrochees);
    }

    // Quand le script s'allume : on pose le filtre sur les deux poignées.
    private void OnEnable()
    {
        foreach (XRGrabInteractable poignee in poignees)
            poignee.selectFilters.Add(filtre);
    }

    // Quand le script s'éteint : on enlève le filtre (les poignées redeviennent attrapables normalement).
    private void OnDisable()
    {
        foreach (XRGrabInteractable poignee in poignees)
            if (poignee != null)
                poignee.selectFilters.Remove(filtre);
    }
}
