using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Exécute la commande de la radio et anime son bouton, au toucher ou au clic XR.
[RequireComponent(typeof(XRSimpleInteractable))]
public class BoutonRadio : MonoBehaviour
{
    private enum Command { Previous, PlayPause, Next }

    [SerializeField] private Command command;
    [SerializeField] private Transform cap;
    [SerializeField] private Vector3 pressDirection = Vector3.down;

    private LecteurRadio player;
    private XRSimpleInteractable button;
    private BoxCollider hitbox;
    private Vector3 rest;
    private float releaseTime;

    // Au tout début : on retient la radio, le bouton XR, sa zone de contact, et la position de repos du capuchon.
    private void Awake()
    {
        player = GetComponentInParent<LecteurRadio>();
        button = GetComponent<XRSimpleInteractable>();
        hitbox = GetComponent<BoxCollider>();
        rest = cap.localPosition;
    }

    // Quand le script s'allume : on écoute l'event "clic XR" (firstSelectEntered).
    // (Et si le capuchon était resté enfoncé pendant que le script était éteint, on le fait remonter.)
    private void OnEnable()
    {
        button.firstSelectEntered.AddListener(Press);
        StartCoroutine(Relacher());
    }

    // Quand le script s'éteint : on n'écoute plus, et le capuchon remonte tout de suite.
    private void OnDisable()
    {
        button.firstSelectEntered.RemoveListener(Press);
        StopAllCoroutines();
        cap.localPosition = rest;
        releaseTime = 0f;
    }

    // Appelé par l'event firstSelectEntered, quand on clique sur le bouton avec le rayon ou le doigt XR.
    private void Press(SelectEnterEventArgs args) => JouerCommande();

    // Appelé par Press (clic XR) ou par LecteurRadio (une main touche le bouton) : enfonce le capuchon, joue le clic, lance la commande.
    // Le même retour joue pour les deux entrées. Un clic et un toucher presque simultanés ne comptent qu'une fois.
    public void JouerCommande()
    {
        if (Time.time < releaseTime)
            return;

        cap.localPosition = rest + pressDirection.normalized * 0.006f;
        releaseTime = Time.time + 0.12f;
        if (isActiveAndEnabled)
        {
            StopAllCoroutines(); // une seule attente à la fois
            StartCoroutine(Relacher());
        }
        player.JouerClic(cap.position);
        if (command == Command.PlayPause)
            player.Toggle();
        else
            player.Skip(command == Command.Next ? 1 : -1);
    }

    // Appelé par LecteurRadio à chaque image, pour savoir si une main touche ce bouton.
    // Distance à n'importe quelle face de la hitbox. Le bouton peut être touché par les côtés ou de face.
    public float DistanceAuBouton(Vector3 point) => Vector3.Distance(point, hitbox.ClosestPoint(point));

    // Coroutine lancée à chaque appui (remplace l'ancien LateUpdate) : attend la fin du temps d'appui (0,12 s)
    // et que le clic XR soit relâché, puis fait remonter le capuchon. Elle s'arrête toute seule.
    private IEnumerator Relacher()
    {
        while (button.isSelected || Time.time < releaseTime)
            yield return null;
        cap.localPosition = rest;
    }
}
