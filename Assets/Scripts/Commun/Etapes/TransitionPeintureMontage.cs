using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Enchaîne peinture, dessin et montage. Chaque validation retire seulement les outils de la phase finie.
public class TransitionPeintureMontage : MonoBehaviour
{
    [SerializeField] private GameObject[] bombes;
    [SerializeField] private GameObject[] crayons;
    [SerializeField] private XRBaseInteractable boutonMontage;
    [SerializeField] private ParticleSystem fumeePrefab;
    [SerializeField] private CoffreAtelier coffre;

    [SerializeField, Min(0f)]
    private float delaiDisparition = 0.2f;

    [SerializeField, Min(0.1f)]
    private float dureeFumee = 1.2f;

    private bool finLancee;
    // Le spray cesse d’affecter la coccinelle dès la validation, avant la fin de l’animation de retrait.
    public bool PeintureTerminee => finLancee;
    public bool DessinEnCours { get; private set; }

    // Levé au moment où le dessin commence : les crayons et le bouton "Passer au montage" viennent d'apparaître.
    public event System.Action DessinCommence;
    // Levé quand la peinture est validée (PeintureTerminee devient vrai).
    public event System.Action PeintureValidee;
    // Levé quand on appuie sur "Passer au montage" : le dessin est fini (DessinEnCours redevient faux).
    public event System.Action DessinFini;

    // Termine la peinture sans rien enchaîner après. (Publique : peut être appelée par un événement réglé dans l'Inspector.)
    public void TerminerPeinture()
    {
        TerminerPuis(null);
    }

    // Appelée par SurfaceAPeindre quand on valide la peinture : lance la suite (une seule fois),
    // et "suite" (les actions réglées dans l'Inspector) sera joué tout à la fin, au moment du montage.
    public void TerminerPuis(UnityEvent suite)
    {
        if (finLancee)
            return;

        finLancee = true;
        StartCoroutine(TransitionVersMontage(suite));
        PeintureValidee?.Invoke();
    }

    // Coroutine lancée par TerminerPuis : range les outils de peinture, sort les crayons, attend qu'on appuie
    // sur le bouton "Passer au montage", range les crayons, puis joue "suite" (le montage commence).
    private IEnumerator TransitionVersMontage(UnityEvent suite)
    {
        yield return RetirerOutils(bombes);

        if (boutonMontage != null)
        {
            foreach (var crayon in crayons)
                if (crayon != null)
                    CreerFumee(crayon.transform.position);

            yield return new WaitForSeconds(delaiDisparition);
            foreach (var crayon in crayons)
                if (crayon != null)
                    crayon.SetActive(true);

            DessinEnCours = true;
            boutonMontage.selectEntered.AddListener(ValiderDessin);
            boutonMontage.gameObject.SetActive(true);
            DessinCommence?.Invoke();
            yield return new WaitUntil(() => !DessinEnCours);
            boutonMontage.selectEntered.RemoveListener(ValiderDessin);
            // Le dernier appui est visible pendant le rangement. On ferme la prise XR
            // tout de suite pour éviter qu’un nouvel appui fasse sonner la clochette.
            boutonMontage.enabled = false;
            yield return RetirerOutils(crayons);
            boutonMontage.gameObject.SetActive(false);
            boutonMontage.enabled = true;
        }

        suite?.Invoke();
    }

    // Appelée quand on appuie sur le bouton "Passer au montage" pendant le dessin : le dessin est fini.
    private void ValiderDessin(UnityEngine.XR.Interaction.Toolkit.SelectEnterEventArgs args)
    {
        DessinEnCours = false;
        DessinFini?.Invoke();
    }

    // Coroutine : range ces outils dans le coffre. Sans coffre (scènes de test), elle les fait lâcher,
    // les fige, puis les cache derrière un nuage de fumée.
    private IEnumerator RetirerOutils(GameObject[] outils)
    {
        if (coffre != null)
        {
            yield return coffre.Ranger(outils);
            yield break;
        }

        // Les scènes de test dépourvues de coffre conservent le retrait dans la fumée.
        yield return null;

        foreach (GameObject bombe in outils)
        {
            if (bombe == null)
                continue;

            foreach (CrayonDessin crayon in bombe.GetComponentsInChildren<CrayonDessin>(true))
                crayon.enabled = false;

            foreach (PeintureAuSpray peinture in
                     bombe.GetComponentsInChildren<PeintureAuSpray>(true))
            {
                peinture.enabled = false;
            }

            foreach (ParticulesSpray effet in
                     bombe.GetComponentsInChildren<ParticulesSpray>(true))
            {
                effet.enabled = false;
            }

            foreach (XRGrabInteractable grab in
                     bombe.GetComponentsInChildren<XRGrabInteractable>(true))
            {
                if (grab.interactionManager != null)
                {
                    for (int i = grab.interactorsSelecting.Count - 1;
                         i >= 0;
                         i--)
                    {
                        grab.interactionManager.SelectExit(
                            grab.interactorsSelecting[i],
                            grab
                        );
                    }
                }

                grab.enabled = false;
            }
        }

        yield return new WaitForEndOfFrame();

        foreach (GameObject bombe in outils)
        {
            if (bombe == null)
                continue;

            foreach (Rigidbody corps in bombe.GetComponentsInChildren<Rigidbody>(true))
                corps.isKinematic = true;

            CreerFumee(bombe.transform.position);
        }

        yield return new WaitForSeconds(delaiDisparition);

        foreach (GameObject bombe in outils)
        {
            if (bombe != null)
                bombe.SetActive(false);
        }
    }

    // Fait apparaître un nuage de fumée à cet endroit, qui se supprime tout seul.
    private void CreerFumee(Vector3 position)
    {
        if (fumeePrefab == null)
            return;

        var fumee = Instantiate(fumeePrefab, position, Quaternion.identity);
        fumee.gameObject.SetActive(true);
        fumee.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        fumee.Play(true);
        Destroy(fumee.gameObject, Mathf.Max(dureeFumee, delaiDisparition + 0.1f));
    }
}
