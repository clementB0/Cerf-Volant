using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Le pot se pose sur le pistolet (au point d'insertion), puis on le tourne sur lui-même
// (d'un côté ou de l'autre, un petit geste suffit) pour le clipser. Pour l'enlever : on le reprend et on le tire.
// Méthode rapide : pistolet en main, on tape un pot posé (pas tenu) avec le logement : il se clipse tout seul.
[DisallowMultipleComponent]
public class LogementPot : MonoBehaviour
{
    [SerializeField] private Transform insertionPoint;  // là où le pot est posé ; on tourne autour de son axe "up"
    [SerializeField] private Collider gunCollider;
    [SerializeField] private PotPeinture[] compatibleReservoirs;
    [SerializeField, Min(0.01f)] private float captureRadius = 0.065f;
    [SerializeField, Range(5f, 180f)] private float clipAngle = 15f;    // de combien tourner pour clipser
    [SerializeField, Min(0.01f)] private float pullDistance = 0.04f;   // de combien tirer (en m) pour l'enlever
    [SerializeField] private Vector3 boiteContact = new Vector3(0.08f, 0.08f, 0.08f); // la boîte autour du logement qui clipse un pot tapé

    [Header("Retour sonore")]
    [SerializeField] private AudioClip sonRetrait;

    private XRGrabInteractable gunGrab;
    private XRSelectFilterDelegate potFirst;
    private PotPeinture attached;
    private PotPeinture lastRemoved;
    private PotPeinture retireRecemment;                    // pas reclipsé au contact tant qu'il n'est pas sorti de la boîte
    private readonly Collider[] touches = new Collider[16];  // ce que la boîte de contact touche (réutilisé à chaque image)
    private IXRSelectInteractor twistingHand;
    private Quaternion lastHandRotation;
    private Vector3 handStart;
    private bool waitForRelease;
    private bool locked;
    private float twist;      // degrés tournés par la main depuis qu'elle a posé le pot
    private float seatAngle;  // angle du pot une fois clipsé (+clipAngle ou -clipAngle)

    public PotPeinture LockedReservoir =>
        locked && attached != null && attached.isActiveAndEnabled ? attached : null;

    // Pot posé mais pas encore clipsé (pour les flèches "tourne").
    public PotPeinture PendingReservoir => locked ? null : attached;
    public Transform InsertionPoint => insertionPoint;

    // Levé quand un pot vient d'être clipsé (avec la main qui l'a tourné).
    public event Action<IXRSelectInteractor> ReservoirLocked;

    // Levé quand un pot vient d'être posé sur le pistolet, pas encore clipsé (FlechesClipsagePot montre ses flèches).
    public event Action ReservoirPlaced;

    // Levé quand un pot clipsé vient d'être retiré en le tirant (GouttesRetraitPot fait jaillir des gouttes).
    public event Action<PotPeinture> ReservoirRemoved;

    // Reste en LateUpdate : à chaque image, il cherche un pot tenu près du pistolet, mesure de combien la main
    // a tourné ou tiré, et recolle le pot à sa place (après le suivi des manettes, d'où "Late").
    private void LateUpdate()
    {
        if (attached == null)
        {
            FindCandidate();
            if (attached == null)
                ClipserAuContact();
            return;
        }

        if (!attached.isActiveAndEnabled)
        {
            Detach();
            return;
        }

        var hand = attached.Grab.firstInteractorSelecting;
        if (hand == null)
        {
            if (!locked)
            {
                Detach();
                return;
            }

            // Lâché : le pot reste clipsé.
            twistingHand = null;
            waitForRelease = false;
        }
        else if (!waitForRelease && hand != twistingHand)
        {
            BeginTwist(hand);
        }
        else if (!waitForRelease && !locked)
        {
            twist += HandTwistDelta(hand);
            if (Mathf.Abs(twist) >= clipAngle)
            {
                locked = true;
                seatAngle = Mathf.Sign(twist) * clipAngle;
                // La main doit lâcher puis reprendre le pot pour l'enlever.
                waitForRelease = true;
                ReservoirLocked?.Invoke(hand);
            }
        }
        else if (!waitForRelease &&
                 (hand.GetAttachTransform(attached.Grab).position - handStart).sqrMagnitude >= pullDistance * pullDistance)
        {
            // Seul le retrait volontaire d’un pot clipsé déclenche le son.
            if (sonRetrait != null)
                AudioSource.PlayClipAtPoint(sonRetrait, insertionPoint.position, 0.8f);
            lastRemoved = retireRecemment = attached;
            Detach();
            ReservoirRemoved?.Invoke(lastRemoved);
            return;
        }

        PlaceInSeat();
    }

    // Appelée à chaque image tant qu'aucun pot n'est posé : prend le pot compatible tenu en main le plus proche
    // du point d'insertion (s'il est assez près) et le pose sur le pistolet.
    private void FindCandidate()
    {
        float bestDistance = captureRadius * captureRadius;
        if (lastRemoved != null && (!lastRemoved.Grab.isSelected ||
            (lastRemoved.transform.position - insertionPoint.position).sqrMagnitude >= bestDistance))
        {
            lastRemoved = null;
        }

        PotPeinture closest = null;
        foreach (var reservoir in compatibleReservoirs)
        {
            if (reservoir == null || reservoir == lastRemoved ||
                !reservoir.isActiveAndEnabled || reservoir.OnRail ||
                !reservoir.Grab.isSelected)
                continue;

            float distance = (reservoir.transform.position - insertionPoint.position).sqrMagnitude;
            if (distance < bestDistance)
            {
                closest = reservoir;
                bestDistance = distance;
            }
        }

        if (closest == null)
            return;

        attached = closest;
        attached.SetOnRail(true);
        Physics.IgnoreCollision(gunCollider, attached.GrabCollider, true);
        BeginTwist(attached.Grab.firstInteractorSelecting);
        PlaceInSeat();
        ReservoirPlaced?.Invoke();
    }

    // Appelée à chaque image tant qu'aucun pot n'est posé : si le pistolet est en main et que sa boîte de contact
    // touche un pot posé (pas tenu), le pot est clipsé d'un coup, sans geste de torsion.
    private void ClipserAuContact()
    {
        if (gunGrab == null || !gunGrab.isSelected)
            return;
        int nombre = Physics.OverlapBoxNonAlloc(insertionPoint.position, boiteContact * 0.5f, touches,
            insertionPoint.rotation, ~0, QueryTriggerInteraction.Collide);
        if (retireRecemment != null && Array.IndexOf(touches, retireRecemment.GrabCollider, 0, nombre) < 0)
            retireRecemment = null; // sorti de la boîte : il pourra de nouveau être clipsé en le tapant

        foreach (var reservoir in compatibleReservoirs)
        {
            if (reservoir == null || reservoir == retireRecemment || !reservoir.isActiveAndEnabled ||
                reservoir.OnRail || reservoir.Grab.isSelected ||
                Array.IndexOf(touches, reservoir.GrabCollider, 0, nombre) < 0)
                continue;

            attached = reservoir;
            attached.SetOnRail(true);
            Physics.IgnoreCollision(gunCollider, attached.GrabCollider, true);
            locked = true;
            seatAngle = clipAngle;
            PlaceInSeat();
            ReservoirLocked?.Invoke(gunGrab.firstInteractorSelecting); // le clic et la vibration dans la main du pistolet
            return;
        }
    }

    // Note la rotation et la position de la main au départ du geste (pour mesurer ensuite la torsion et le tirage).
    // Appelée quand un pot est posé, et quand une autre main reprend le pot.
    private void BeginTwist(IXRSelectInteractor hand)
    {
        twistingHand = hand;
        lastHandRotation = RotationMainDansLogement(hand);
        handStart = hand.GetAttachTransform(attached.Grab).position;
    }

    // Le geste est mesuré par rapport au pistolet pour que bouger les deux mains ensemble ne clipse pas le pot.
    private Quaternion RotationMainDansLogement(IXRSelectInteractor hand) =>
        Quaternion.Inverse(insertionPoint.rotation) * hand.GetAttachTransform(attached.Grab).rotation;

    // Dans le repère du logement, seule la torsion autour de Y fait tourner le pot.
    // Renvoie de combien de degrés la main a tourné depuis l'image d'avant. Appelée à chaque image tant que le pot n'est pas clipsé.
    private float HandTwistDelta(IXRSelectInteractor hand)
    {
        Quaternion rotation = RotationMainDansLogement(hand);
        Quaternion delta = rotation * Quaternion.Inverse(lastHandRotation);
        lastHandRotation = rotation;
        float angle = 2f * Mathf.Atan2(delta.y, delta.w) * Mathf.Rad2Deg;
        return Mathf.DeltaAngle(0f, angle);
    }

    // Recolle le pot au point d'insertion, tourné de l'angle du geste. Appelée à chaque image tant qu'un pot est posé.
    private void PlaceInSeat()
    {
        // Le pot suit le geste dès la pose, puis conserve le même angle après le clic.
        float angle = locked ? seatAngle : Mathf.Clamp(twist, -clipAngle, clipAngle);
        attached.transform.SetPositionAndRotation(
            insertionPoint.position, insertionPoint.rotation * Quaternion.AngleAxis(angle, Vector3.up));
    }

    // Libère le pot (il redevient un objet normal) et remet tout à zéro. Appelée quand le pot est lâché avant
    // d'être clipsé, retiré en tirant, caché, ou quand le pistolet s'éteint.
    private void Detach()
    {
        if (attached != null)
        {
            Physics.IgnoreCollision(gunCollider, attached.GrabCollider, false);
            attached.SetOnRail(false);
        }

        attached = null;
        twistingHand = null;
        waitForRelease = false;
        twist = 0f;
        seatAngle = 0f;
        locked = false;
    }

    // Quand le pistolet s'allume : ajoute la règle "une main posée sur le pot clipsé prend le pot, pas le pistolet".
    private void OnEnable()
    {
        gunGrab = GetComponent<XRGrabInteractable>();
        potFirst = new XRSelectFilterDelegate((hand, _) => !IsOnLockedPot(hand));
        gunGrab.selectFilters.Add(potFirst);
    }

    // Quand le pistolet s'éteint : retire cette règle et libère le pot.
    private void OnDisable()
    {
        gunGrab.selectFilters.Remove(potFirst);
        Detach();
    }

    // Une main qui touche le pot clipsé prend le pot, pas le pistolet (sauf si elle tient déjà le pistolet).
    private bool IsOnLockedPot(IXRSelectInteractor hand) =>
        LockedReservoir != null && !hand.IsSelecting(gunGrab) &&
        hand is IXRHoverInteractor hover && LockedReservoir.Grab.IsHovered(hover);
}
