using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Reçoit les outils des phases terminées et les cache dans le coffre (sans animation).
// Les objets de décor et les outils encore utiles à la phase suivante restent sur la table.
[DisallowMultipleComponent]
public sealed class CoffreAtelier : MonoBehaviour
{
    [SerializeField] private Transform interieur;

    // Le coffre pilote sa propre animation pour qu’un raccourci de phase ne l’interrompe pas.
    // Appelée par les transitions (fin de découpe, fin de peinture, raccourci) : range ces outils dans le coffre.
    public Coroutine Ranger(params GameObject[] groupes)
    {
        var outils = new List<Transform>();
        foreach (GameObject groupe in groupes)
        {
            if (groupe == null || !groupe.activeInHierarchy)
                continue;

            // Le cutter, le pistolet et les pots sont des objets autonomes. Le groupe de dessin
            // sert uniquement à montrer ou cacher ensemble tous les crayons.
            if (groupe.TryGetComponent(out XRGrabInteractable _))
                Preparer(groupe.transform, outils);
            else
            {
                foreach (CrayonDessin crayon in groupe.GetComponentsInChildren<CrayonDessin>())
                    Preparer(crayon.transform, outils);
                groupe.SetActive(false);
            }
        }

        return outils.Count > 0 ? StartCoroutine(AnimerRangement(outils)) : null;
    }

    // Appelée par Ranger pour chaque outil : éteint ses scripts, le fait lâcher par la main, coupe ses collisions
    // et le range sous "interieur".
    private void Preparer(Transform outil, List<Transform> outils)
    {
        // Un outil déjà pris en charge peut être transmis une seconde fois par le raccourci.
        if (outil.IsChildOf(interieur))
            return;

        if (outil.TryGetComponent(out RetourAuLacher retour))
        {
            retour.StopAllCoroutines();
            retour.enabled = false;
        }
        if (outil.TryGetComponent(out OutilLancable lancer))
            lancer.enabled = false;
        if (outil.TryGetComponent(out LogementPot logement))
            logement.enabled = false; // libère le pot clipsé avant de figer les outils
        if (outil.TryGetComponent(out CrayonDessin crayon))
            crayon.enabled = false;
        foreach (PeintureAuSpray peinture in outil.GetComponentsInChildren<PeintureAuSpray>())
            peinture.enabled = false;
        foreach (ParticulesSpray effet in outil.GetComponentsInChildren<ParticulesSpray>())
            effet.enabled = false;

        // Désinscrire la prise XR libère aussi la main qui tient l’outil. Les collisions sont
        // coupées pour que le trajet animé ne déclenche ni respawn, ni choc avec la table.
        var prise = outil.GetComponent<XRGrabInteractable>();
        prise.throwOnDetach = false;
        prise.enabled = false;
        foreach (Collider collision in outil.GetComponentsInChildren<Collider>())
            collision.enabled = false;

        outil.SetParent(interieur, true);
        outils.Add(outil);
    }

    // Coroutine lancée par Ranger : attend une image (le temps que la main lâche), puis cache les outils.
    private IEnumerator AnimerRangement(List<Transform> outils)
    {
        // XR termine le lâcher en fin d’image : on attend une image avant de cacher les outils.
        yield return null;

        // Pas de trajet vers le coffre (retiré à la demande de Clément le 04/12) : les outils disparaissent tout de suite.
        foreach (Transform outil in outils)
            outil.gameObject.SetActive(false);
    }
}
