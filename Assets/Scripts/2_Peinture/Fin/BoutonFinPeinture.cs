using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// FONCTIONNALITÉ : le bouton rouge "Passer au montage" apparaît dès le début de la peinture (quand les outils de peinture apparaissent).
// Appuyer dessus termine la peinture (elle ne finit plus toute seule au pourcentage).
// Ensuite il reste sur la table pour les crayons : TransitionPeintureMontage l'écoute à son tour pour "Passer au montage".
// À mettre sur l'objet "GestionTransitionCutToTag" (toujours actif, à côté de TransitionPeintureMontage et TransitionDecoupePeinture).
[RequireComponent(typeof(TransitionDecoupePeinture))]
public class BoutonFinPeinture : MonoBehaviour
{
    // (Plus lu par le code : c'est TransitionDecoupePeinture qui prévient. Gardé pour ne pas casser le réglage de la scène.)
    [SerializeField] private GameObject outilPeinture;   // un des outils de peinture (le pistolet)
    [SerializeField, FormerlySerializedAs("coccinelle")]
    private XRBaseInteractable bouton;                    // le bouton rouge "Passer au montage"

    private TransitionDecoupePeinture transition;         // prévient quand les outils de peinture apparaissent
    private bool apparu;
    private bool finie;

    // Quand l'objet s'allume : on écoute la transition, qui prévient quand les outils de peinture apparaissent.
    private void OnEnable()
    {
        transition = GetComponent<TransitionDecoupePeinture>();
        transition.BombesApparues += MontrerBouton;
        if (transition.BombesDisponibles)
            MontrerBouton(); // les outils étaient déjà là avant qu'on écoute
    }

    // Quand l'objet s'éteint : on n'écoute plus.
    private void OnDisable()
    {
        transition.BombesApparues -= MontrerBouton;
    }

    // Appelée quand les outils de peinture apparaissent : montre le bouton rouge et écoute son appui (une seule fois).
    private void MontrerBouton()
    {
        if (apparu)
            return;
        apparu = true;
        bouton.selectEntered.AddListener(FinirPeinture);
        bouton.gameObject.SetActive(true);
    }

    // Appelée quand on appuie sur le bouton rouge pendant la peinture : termine la peinture (une seule fois).
    private void FinirPeinture(SelectEnterEventArgs args)
    {
        if (finie)
            return;
        finie = true;
        bouton.selectEntered.RemoveListener(FinirPeinture); // le prochain appui sera pour les crayons

        // Le cerf-volant qu'on peint : celui de l'atelier choisi (les autres ateliers sont cachés).
        SurfaceAPeindre peinture = FindFirstObjectByType<SurfaceAPeindre>();
        if (peinture != null)
            peinture.Terminer();
    }
}
