using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// La gâchette d'un outil de spray : sait si on le tient en appuyant sur la gâchette (IsSpraying) et avec quelle force.
// Il n'a pas d'Update : il écoute les events de la prise XR (gâchette pressée, relâchée, outil lâché).
[RequireComponent(typeof(XRGrabInteractable))]
public class GachetteSpray : MonoBehaviour
{
    private XRGrabInteractable grab;
    [SerializeField] private LogementPot reservoirSocket;
    [SerializeField, Range(0f, 1f)] private float vibrationDeclenchement = 0.16f;
    private bool triggerHeld;

    private bool TriggerAvailable =>
        isActiveAndEnabled &&
        grab != null &&
        grab.isSelected;

    private bool HasPaint => reservoirSocket == null || reservoirSocket.LockedReservoir != null;

    public bool IsSpraying => TriggerAvailable && triggerHeld && HasPaint;

    public float TriggerPressure
    {
        get
        {
            if (!TriggerAvailable)
                return 0f;

            if (grab.firstInteractorSelecting is XRBaseInputInteractor hand &&
                hand.activateInput.TryReadValue(out float pressure))
                return Mathf.Clamp01(pressure);

            return triggerHeld ? 1f : 0f;
        }
    }

    // Au tout début : note la prise XR de l'outil.
    private void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
    }

    // Quand l'outil s'allume : on écoute la gâchette (pressée, relâchée) et le lâcher de l'outil.
    private void OnEnable()
    {
        grab.activated.AddListener(OnActivated);
        grab.deactivated.AddListener(OnDeactivated);
        grab.selectExited.AddListener(OnReleased);
    }

    // Quand l'outil s'éteint : la gâchette est considérée relâchée, et on n'écoute plus.
    private void OnDisable()
    {
        triggerHeld = false;

        grab.activated.RemoveListener(OnActivated);
        grab.deactivated.RemoveListener(OnDeactivated);
        grab.selectExited.RemoveListener(OnReleased);
    }

    // Appelée quand la main qui tient l'outil presse la gâchette : on note qu'elle est tenue, avec une petite vibration.
    private void OnActivated(ActivateEventArgs args)
    {
        if (triggerHeld || !grab.isSelected || args.interactorObject != grab.firstInteractorSelecting)
            return;

        triggerHeld = true;
        if (HasPaint && grab.firstInteractorSelecting is XRBaseInputInteractor manette)
            manette.SendHapticImpulse(vibrationDeclenchement, 0.055f);
    }

    // Appelée quand la gâchette est relâchée.
    private void OnDeactivated(DeactivateEventArgs args)
    {
        triggerHeld = false;
    }

    // Appelée quand la main lâche l'outil : la gâchette ne compte plus.
    private void OnReleased(SelectExitEventArgs args)
    {
        triggerHeld = false;
    }
}
