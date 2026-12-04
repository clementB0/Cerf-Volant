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
                foreach (Pen crayon in groupe.GetComponentsInChildren<Pen>())
                    Preparer(crayon.transform, outils);
                groupe.SetActive(false);
            }
        }

        return outils.Count > 0 ? StartCoroutine(AnimerRangement(outils)) : null;
    }

    private void Preparer(Transform outil, List<Transform> outils)
    {
        // Un outil déjà pris en charge peut être transmis une seconde fois par le raccourci.
        if (outil.IsChildOf(interieur))
            return;

        if (outil.TryGetComponent(out Return retour))
        {
            retour.StopAllCoroutines();
            retour.enabled = false;
        }
        if (outil.TryGetComponent(out CrayonsLancables lancer))
            lancer.enabled = false;
        if (outil.TryGetComponent(out ReservoirSocket logement))
            logement.enabled = false; // libère le pot clipsé avant de figer les outils
        if (outil.TryGetComponent(out Pen crayon))
            crayon.enabled = false;
        foreach (SprayPainter peinture in outil.GetComponentsInChildren<SprayPainter>())
            peinture.enabled = false;
        foreach (SprayConeVFX effet in outil.GetComponentsInChildren<SprayConeVFX>())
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

    private IEnumerator AnimerRangement(List<Transform> outils)
    {
        // XR termine le lâcher en fin d’image : on attend une image avant de cacher les outils.
        yield return null;

        // Pas de trajet vers le coffre (retiré à la demande de Clément le 04/12) : les outils disparaissent tout de suite.
        foreach (Transform outil in outils)
            outil.gameObject.SetActive(false);
    }
}
