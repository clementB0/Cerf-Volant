using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>Exécute la commande de la radio et anime son bouton, au toucher ou au clic XR.</summary>
[RequireComponent(typeof(XRSimpleInteractable))]
public class RadioButton : MonoBehaviour
{
    private enum Command { Previous, PlayPause, Next }

    [SerializeField] private Command command;
    [SerializeField] private Transform cap;
    [SerializeField] private Vector3 pressDirection = Vector3.down;

    private RadioPlayer player;
    private XRSimpleInteractable button;
    private BoxCollider hitbox;
    private Vector3 rest;
    private float releaseTime;

    private void Awake()
    {
        player = GetComponentInParent<RadioPlayer>();
        button = GetComponent<XRSimpleInteractable>();
        hitbox = GetComponent<BoxCollider>();
        rest = cap.localPosition;
    }

    private void OnEnable() => button.firstSelectEntered.AddListener(Press);
    private void OnDisable()
    {
        button.firstSelectEntered.RemoveListener(Press);
        cap.localPosition = rest;
        releaseTime = 0f;
    }

    private void Press(SelectEnterEventArgs args) => JouerCommande();

    // Le même retour joue pour les deux entrées. Un clic et un toucher presque simultanés ne comptent qu'une fois.
    public void JouerCommande()
    {
        if (Time.time < releaseTime)
            return;

        cap.localPosition = rest + pressDirection.normalized * 0.006f;
        releaseTime = Time.time + 0.12f;
        player.JouerClic(cap.position);
        if (command == Command.PlayPause)
            player.Toggle();
        else
            player.Skip(command == Command.Next ? 1 : -1);
    }

    // Distance à n'importe quelle face de la hitbox. Le bouton peut être touché par les côtés ou de face.
    public float DistanceAuBouton(Vector3 point) => Vector3.Distance(point, hitbox.ClosestPoint(point));

    private void LateUpdate()
    {
        if (!button.isSelected && Time.time >= releaseTime)
            cap.localPosition = rest;
    }
}
