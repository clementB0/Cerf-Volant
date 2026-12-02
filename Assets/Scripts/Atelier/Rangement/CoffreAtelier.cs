using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Reçoit les outils des phases terminées et joue leur trajet vers l’ouverture du coffre.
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
        // XR termine le lâcher en fin d’image. On fixe ensuite les corps pour éviter qu’un
        // lâcher hérité (par exemple celui du cutter) ne rétablisse la physique pendant le trajet.
        yield return null;

        var departs = new Vector3[outils.Count];
        var echelles = new Vector3[outils.Count];
        for (int i = 0; i < outils.Count; i++)
        {
            Transform outil = outils[i];
            var corps = outil.GetComponent<Rigidbody>();
            corps.isKinematic = true;
            corps.useGravity = false;
            corps.detectCollisions = false;
            corps.interpolation = RigidbodyInterpolation.None;
            departs[i] = outil.localPosition;
            echelles[i] = outil.localScale;
        }

        const float duree = 0.6f;
        const float intervalle = 0.035f;
        float debut = Time.time;
        bool enCours;
        do
        {
            enCours = false;
            for (int i = 0; i < outils.Count; i++)
            {
                Transform outil = outils[i];
                if (!outil.gameObject.activeSelf)
                    continue;

                float t = Mathf.Clamp01((Time.time - debut - i * intervalle) / duree);
                // Deux courbes simples font d’abord passer l’outil au-dessus du rebord,
                // puis le font descendre dans le coffre, même si on le lâche près du sol.
                Vector3 ouverture = Vector3.up * 0.35f;
                if (t < 0.74f)
                {
                    float approche = t / 0.74f;
                    outil.localPosition = Vector3.Lerp(departs[i], ouverture, approche) +
                        Vector3.up * (Mathf.Sin(Mathf.PI * approche) * 0.18f);
                }
                else
                {
                    float descente = (t - 0.74f) / 0.26f;
                    outil.localPosition = Vector3.Lerp(ouverture, Vector3.zero, descente);
                    outil.localScale = Vector3.Lerp(echelles[i], echelles[i] * 0.15f, descente);
                }

                if (t >= 1f)
                    outil.gameObject.SetActive(false);
                else
                    enCours = true;
            }

            if (enCours)
                yield return null;
        }
        while (enCours);
    }
}
