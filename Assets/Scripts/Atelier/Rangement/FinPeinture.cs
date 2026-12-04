using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Enchaîne peinture, dessin et montage. Chaque validation retire seulement les outils de la phase finie.
public class FinPeinture : MonoBehaviour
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

    public void TerminerPeinture()
    {
        TerminerPuis(null);
    }

    public void TerminerPuis(UnityEvent suite)
    {
        if (finLancee)
            return;

        finLancee = true;
        StartCoroutine(TransitionVersMontage(suite));
    }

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

    private void ValiderDessin(UnityEngine.XR.Interaction.Toolkit.SelectEnterEventArgs args)
    {
        DessinEnCours = false;
    }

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

            foreach (Pen crayon in bombe.GetComponentsInChildren<Pen>(true))
                crayon.enabled = false;

            foreach (SprayPainter peinture in
                     bombe.GetComponentsInChildren<SprayPainter>(true))
            {
                peinture.enabled = false;
            }

            foreach (SprayConeVFX effet in
                     bombe.GetComponentsInChildren<SprayConeVFX>(true))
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
