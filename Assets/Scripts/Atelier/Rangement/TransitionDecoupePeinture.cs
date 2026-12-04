using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Retire le cutter à la fin de la découpe, puis rend les outils de peinture disponibles.
public class TransitionDecoupePeinture : MonoBehaviour
{
    [Header("Outils")]
    [SerializeField] private GameObject cutter;
    [SerializeField, InspectorName("Outils de peinture")] private GameObject[] bombes;
    [SerializeField] private TemplateChoice templateChoice;
    [SerializeField] private CoffreAtelier coffre;

    [Header("Effet")]
    [SerializeField] private ParticleSystem fumeePrefab;
    [SerializeField, Min(0f)] private float delaiBascule = 0.2f;
    [SerializeField, Min(0.1f)] private float dureeFumee = 1.2f;
    [SerializeField, Min(0f)] private float attenteBombes = 1f; // les bombes apparaissent 1 s plus tard

    private bool transitionLancee;
    public bool BombesDisponibles { get; private set; }

    private void Start()
    {
        // Les bombes attendent la fin de la découpe.
        foreach (GameObject bombe in bombes)
        {
            if (bombe != null)
                bombe.SetActive(false);
        }
    }

    // À ajouter aux événements de fin de découpe existants.
    public void TerminerDecoupe()
    {
        TerminerDecoupe(null);
    }

    public void TerminerDecoupeAvecTemplate(PieceDecoupee piece)
    {
        TerminerDecoupe(piece);
    }

    private void TerminerDecoupe(PieceDecoupee piece)
    {
        if (transitionLancee)
            return;

        if (cutter == null || fumeePrefab == null)
        {
            Debug.LogError(
                "Transition : assigne le Cutter et le Fumee Prefab.",
                this
            );

            return;
        }

        if (templateChoice != null && (piece == null || !piece.EstConstruite))
        {
            Debug.LogError("Transition : la sélection de template attend la pièce découpée.", this);
            return;
        }

        transitionLancee = true;
        StartCoroutine(Transition(piece));
    }

    private IEnumerator Transition(PieceDecoupee piece)
    {
        // Laisse les événements de découpe finir leur travail.
        yield return null;

        if (coffre != null)
            yield return coffre.Ranger(cutter);
        else
            yield return CacherCutterDansLaFumee();

        if (templateChoice != null)
        {
            templateChoice.Show(piece);
            yield return new WaitUntil(() => templateChoice.HasChosen);
        }

        yield return new WaitForSeconds(attenteBombes);

        // Un nuage à l'emplacement de chaque bombe.
        foreach (GameObject bombe in bombes)
        {
            if (bombe != null)
                CreerFumee(bombe.transform.position);
        }

        yield return new WaitForSeconds(delaiBascule);

        foreach (GameObject bombe in bombes)
        {
            if (bombe != null)
                bombe.SetActive(true);
        }
        // Les réactions au spray commencent quand les bombes deviennent utilisables.
        BombesDisponibles = true;
    }

    // Dans les scènes sans coffre, le cutter garde sa transition d’origine.
    private IEnumerator CacherCutterDansLaFumee()
    {
        XRGrabInteractable grab =
            cutter.GetComponent<XRGrabInteractable>();

        // Libère le cutter s'il est encore tenu.
        if (grab != null)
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

        yield return new WaitForEndOfFrame();

        // Maintient le cutter sur place pendant sa disparition.
        Rigidbody corps = cutter.GetComponent<Rigidbody>();

        if (corps != null)
            corps.isKinematic = true;

        CreerFumee(cutter.transform.position);

        yield return new WaitForSeconds(delaiBascule);

        cutter.SetActive(false);

        yield return new WaitForSeconds(
            Mathf.Max(0f, dureeFumee - delaiBascule)
        );

    }

    private void CreerFumee(Vector3 position)
    {
        ParticleSystem fumee = Instantiate(
            fumeePrefab,
            position,
            Quaternion.identity
        );

        // Fonctionne aussi si le prefab était enregistré inactif.
        fumee.gameObject.SetActive(true);

        fumee.Stop(
            true,
            ParticleSystemStopBehavior.StopEmittingAndClear
        );

        fumee.Play(true);

        Destroy(
            fumee.gameObject,
            Mathf.Max(dureeFumee, delaiBascule + 0.1f)
        );
    }
}
