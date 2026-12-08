using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using System.Collections;
// Remet l'objet à sa place de départ dès qu'on le lâche. (Sur les crayons et le cutter, OutilLancable coupe ce script.)
public class RetourAuLacher : MonoBehaviour
{
    
    private XRGrabInteractable grab;
    private Rigidbody rb;

    private Transform initialParent;
    private Vector3 initialPosition;
    private Quaternion initialRotation;
    private Vector3 initialScale;

    private bool initialKinematic;

    // Au lancement : retient la prise XR, le Rigidbody et la place de départ de l'objet.
    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        rb = GetComponent<Rigidbody>();

        // On mémorise la position de départ
        initialParent = transform.parent;
        initialPosition = transform.localPosition;
        initialRotation = transform.localRotation;
        initialScale = transform.localScale;

        initialKinematic = rb.isKinematic;

    }

    // Quand le script s'allume : écoute le lâcher (selectExited) de la prise XR.
    void OnEnable()
    {
        grab.selectExited.AddListener(OnReleased);
    }

    // Quand le script s'éteint : arrête d'écouter le lâcher.
    void OnDisable()
    {
        grab.selectExited.RemoveListener(OnReleased);
    }

    // Appelé par XR quand la main lâche l'objet : lance le retour à la place de départ.
    void OnReleased(SelectExitEventArgs args)
    {
        StartCoroutine(ReturnToStart());
    }


    // Coroutine lancée au lâcher : fige l'objet, le remet à sa place (parent, position, rotation, taille),
    // puis lui rend sa physique de départ.
    IEnumerator ReturnToStart()
    {
        // On attend la prochaine étape physique
        yield return new WaitForFixedUpdate();

        // On arrête les mouvements
        if (!rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }

        // On restaure la hiérarchie et la position
        transform.SetParent(initialParent, false);
        transform.localPosition = initialPosition;
        transform.localRotation = initialRotation;
        transform.localScale = initialScale;

        // On synchronise avec le Rigidbody
        rb.position = transform.position;
        rb.rotation = transform.rotation;

        Physics.SyncTransforms();

        // On laisse Unity actualiser les collisions
        yield return new WaitForFixedUpdate();

        // On réactive la physique
        rb.isKinematic = initialKinematic;

        if (!rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
    }

}

