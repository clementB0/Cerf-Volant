using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// FONCTIONNALITÉ : un objet tenu dans une main ne peut pas être attrapé par l'autre main (on ne se le "vole" pas).
// Il faut le lâcher d'abord. (Par défaut, Unity le fait passer dans la nouvelle main.)
// À mettre sur l'objet qui a le XRGrabInteractable (ex. le pistolet de peinture).
[RequireComponent(typeof(XRGrabInteractable))]
public class PriseUneSeuleMain : MonoBehaviour, IXRSelectFilter
{
    private XRGrabInteractable prise;

    // XR ne consulte ce filtre que si le script est allumé (décocher le script = l'objet repasse d'une main à l'autre).
    public bool canProcess => isActiveAndEnabled;

    // Au tout début : on s'ajoute aux "filtres" de l'objet (XR nous demandera avant chaque prise).
    private void Awake()
    {
        prise = GetComponent<XRGrabInteractable>();
        prise.selectFilters.Add(this);
    }

    // Quand l'objet est détruit : on se retire des filtres.
    private void OnDestroy()
    {
        if (prise != null)
            prise.selectFilters.Remove(this);
    }

    // Appelé par XR chaque fois qu'une main veut prendre l'objet : répond oui ou non.
    // Une main peut le prendre s'il n'est tenu par personne, ou si c'est elle qui le tient déjà.
    public bool Process(IXRSelectInteractor main, IXRSelectInteractable objet)
    {
        return !objet.isSelected || objet.interactorsSelecting.Contains(main);
    }
}
