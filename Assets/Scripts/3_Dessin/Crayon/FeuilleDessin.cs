using UnityEngine;

// Une feuille de dessin simple : une surface pour les crayons (SurfaceCrayon) qui peint dans la texture du script TextureDessin.
[RequireComponent(typeof(MeshCollider), typeof(TextureDessin))]
public class FeuilleDessin : SurfaceCrayon
{
    public TextureDessin Drawing { get; private set; }

    // Au lancement : retient le script TextureDessin posé sur le même objet.
    private void Awake()
    {
        Drawing = GetComponent<TextureDessin>();
    }

    // Transforme une position UV en pixel de la texture de TextureDessin (demandé par SurfaceCrayon).
    protected override Vector2Int PixelAt(Vector2 uv) => Drawing.UVToPixel(uv);

    // Appelé par CrayonDessin quand la pointe bouge sur la feuille : peint le trait dans la texture.
    public override bool DrawPenLine(Vector2Int start, Vector2Int end, Color color)
    {
        Drawing.PaintLine(start, end, color);
        return true;
    }

    // Donne le pixel touché par la pointe, s'il y en a un ("direction" ne sert pas). Aucun script ne l'appelle aujourd'hui.
    public bool TryGetPixel(Vector3 tipPosition, Vector3 direction,
                            float tolerance, out Vector2Int pixel)
    {
        return TryGetContact(tipPosition, tolerance, out pixel, out _);
    }

    // Test à la main (clic droit sur le script dans l'Inspector, en Play) : trace un trait en diagonale au centre.
    [ContextMenu("Tester un trait au centre")]
    private void TesterTrait()
    {
        if (!Application.isPlaying)
        {
            Debug.Log("Lance Play avant de tester le trait.", this);
            return;
        }

        Vector2Int debut = Drawing.UVToPixel(new Vector2(0.25f, 0.25f));
        Vector2Int fin = Drawing.UVToPixel(new Vector2(0.75f, 0.75f));
        Drawing.PaintLine(debut, fin);
        Debug.Log("Trait de test envoyé à la texture de " + gameObject.name, this);
    }
}
