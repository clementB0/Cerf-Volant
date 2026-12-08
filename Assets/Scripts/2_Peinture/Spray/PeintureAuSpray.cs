using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(GachetteSpray))]
[RequireComponent(typeof(CouleurSpray))]
[RequireComponent(typeof(ParticulesSpray))]
// Distribue la couleur du jet aux surfaces fixes et à la coccinelle, selon le premier contact.
public class PeintureAuSpray : MonoBehaviour
{
    [Header("Surfaces autorisées")]
    [Tooltip("Glisse ici les objets de la scène possédant SurfaceAPeindre.")]
    [SerializeField]
    private List<SurfaceAPeindre> paintableSurfaces =
        new List<SurfaceAPeindre>();

    [Header("Obstacles")]
    [Tooltip("Inclure tous les obstacles, même ceux non peignables.")]
    [SerializeField]
    private LayerMask obstacleMask = ~0;

    [Header("Pulvérisation")]
    [SerializeField, Range(1, 100)]
    private int raysPerTick = 40;

    [SerializeField, Range(1f, 60f)]
    private float ticksPerSecond = 30f;

    [SerializeField, Range(0.01f, 1f)]
    private float opacityPerImpact = 0.3f;

    [Tooltip("Part de l’opacité conservée à la portée maximale du jet. À 1, la distance ne change pas le dépôt.")]
    [SerializeField, Range(0.01f, 1f)]
    private float densiteEnBoutDeJet = 0.25f;

    private GachetteSpray sprayInput;
    private CouleurSpray sprayColor;
    private ParticulesSpray cone;

    private float nextPaintTime;

    // Au tout début : note les autres scripts de l'outil (gâchette, couleur, jet).
    private void Awake()
    {
        sprayInput = GetComponent<GachetteSpray>();
        sprayColor = GetComponent<CouleurSpray>();
        cone = GetComponent<ParticulesSpray>();
    }

    // Reste en Update : tant qu'on appuie sur la gâchette, il faut lancer une rafale de rayons de peinture
    // plusieurs fois par seconde (ticksPerSecond), là où l'outil pointe à ce moment-là.
    private void Update()
    {
        if (!sprayInput.IsSpraying)
        {
            nextPaintTime = 0f;
            return;
        }

        if (!cone.isActiveAndEnabled)
            return;

        Transform origin = cone.SprayOrigin;

        if (origin == null ||
            Time.time < nextPaintTime)
        {
            return;
        }

        nextPaintTime =
            Time.time + 1f / Mathf.Max(1f, ticksPerSecond);

        PaintCone(origin);
    }

    // Appelée par Update à chaque rafale : tire des rayons au hasard dans le cône du jet ; chaque rayon peint
    // le premier objet qu'il touche (le livre, la coccinelle ou une surface autorisée).
    private void PaintCone(Transform origin)
    {
        // Les rayons du cône traitent la coccinelle comme une cible mobile qui peut être masquée par le décor.
        float spread = Mathf.Tan(
            cone.ConeHalfAngle * Mathf.Deg2Rad
        );

        for (int i = 0; i < raysPerTick; i++)
        {
            Vector2 offset =
                i == 0
                    ? Vector2.zero
                    : Random.insideUnitCircle;

            Vector3 localDirection = new Vector3(
                offset.x * spread,
                offset.y * spread,
                1f
            ).normalized;

            Vector3 direction =
                origin.rotation * localDirection;

            RaycastHit[] hits = Physics.RaycastAll(
                origin.position,
                direction,
                cone.SprayRange,
                obstacleMask,
                QueryTriggerInteraction.Ignore
            );

            bool found = false;
            RaycastHit closestHit = default;
            float closestDistance = float.PositiveInfinity;

            foreach (RaycastHit hit in hits)
            {
                // La bombe ne bloque pas son propre spray.
                if (hit.collider.transform.IsChildOf(transform))
                    continue;

                if (hit.distance >= closestDistance)
                    continue;

                closestDistance = hit.distance;
                closestHit = hit;
                found = true;
            }

            if (!found)
                continue;

            if (closestHit.collider.TryGetComponent<MarquesEphemeres>(out var livre))
            {
                livre.Spray(closestHit.point, sprayColor.PaintColor);
                continue;
            }

            if (closestHit.collider.TryGetComponent<Coccinelle>(out var coccinelle))
            {
                coccinelle.RecevoirSpray(sprayColor.PaintColor);
                continue;
            }

            SurfaceAPeindre surface =
                closestHit.collider.GetComponent<SurfaceAPeindre>();

            // Le premier obstacle bloque le rayon,
            // même s'il n'est pas autorisé à recevoir de peinture.
            if (surface == null ||
                !paintableSurfaces.Contains(surface))
            {
                continue;
            }

            surface.Paint(
                closestHit,
                sprayColor.PaintColor,
                OpaciteSelonDistance(closestHit.distance, cone.SprayRange)
            );
        }
    }

    // Le cône élargit déjà la trace. On réduit aussi le dépôt de chaque impact au-delà de la zone proche.
    // Appelée pour chaque impact sur une surface : renvoie la force de la peinture selon la distance.
    private float OpaciteSelonDistance(float distance, float portee)
    {
        float eloignement = Mathf.InverseLerp(portee * 0.15f, portee, distance);
        return opacityPerImpact * Mathf.Lerp(1f, densiteEnBoutDeJet, eloignement);
    }
}
