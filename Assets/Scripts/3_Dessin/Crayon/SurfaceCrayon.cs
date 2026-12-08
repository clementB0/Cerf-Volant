using UnityEngine;

// Base commune des surfaces sur lesquelles un crayon (CrayonDessin) peut dessiner : elle sait trouver le pixel touché par la pointe.
[RequireComponent(typeof(MeshCollider))]
public abstract class SurfaceCrayon : MonoBehaviour
{
    private static readonly Vector3[] Axes =
    {
        Vector3.right, Vector3.left, Vector3.up,
        Vector3.down, Vector3.forward, Vector3.back
    };
    private MeshCollider contactCollider;

    // Vrai quand la surface accepte les crayons (une surface peut le refuser, ex. le cerf-volant en dehors de l'étape du dessin).
    protected virtual bool ReadyForPen => true;
    // Transforme une position UV (0 à 1) en pixel de la texture. Chaque surface donne sa propre version.
    protected abstract Vector2Int PixelAt(Vector2 uv);
    // Trace un trait de crayon entre deux pixels. Appelé par CrayonDessin ; renvoie vrai si le trait a été déposé.
    public abstract bool DrawPenLine(Vector2Int start, Vector2Int end, Color color);

    // Crayons de tailles différentes (rayon du trait en pixels), et la gomme. Par défaut : comme avant / rien.
    public virtual bool DrawPenLine(Vector2Int start, Vector2Int end, Color color, int rayon) => DrawPenLine(start, end, color);
    // La gomme : efface les traits de crayon entre deux pixels. Par défaut la surface n'efface rien (renvoie faux).
    public virtual bool ErasePenLine(Vector2Int start, Vector2Int end, int rayon) => false;

    // Version courte de TryGetContact, sans le détail de l'impact.
    public bool TryGetContact(Vector3 tip, float tolerance, out Vector2Int pixel,
                              out float squaredDistance)
    {
        return TryGetContact(tip, tolerance, out pixel, out squaredDistance, out _);
    }

    // Appelé par CrayonDessin à chaque image : la pointe touche-t-elle cette surface (à "tolerance" mètres près) ?
    // Lance un rayon dans les 6 directions autour de la pointe et garde l'impact le plus proche (pixel, distance au carré, impact).
    public bool TryGetContact(Vector3 tip, float tolerance, out Vector2Int pixel,
                              out float squaredDistance, out RaycastHit contact)
    {
        pixel = default;
        squaredDistance = float.PositiveInfinity;
        contact = default;
        if (!isActiveAndEnabled || !ReadyForPen)
            return false;

        if (contactCollider == null)
            contactCollider = GetComponent<MeshCollider>();
        if (!contactCollider.enabled)
            return false;

        foreach (Vector3 localAxis in Axes)
        {
            Vector3 axis = transform.TransformDirection(localAxis);
            Ray ray = new Ray(tip + axis * tolerance, -axis);
            if (!contactCollider.Raycast(ray, out var hit, tolerance * 2f))
                continue;

            float distance = (hit.point - tip).sqrMagnitude;
            if (distance < squaredDistance)
            {
                squaredDistance = distance;
                pixel = PixelAt(hit.textureCoord);
                contact = hit;
            }
        }
        return !float.IsPositiveInfinity(squaredDistance);
    }
}
