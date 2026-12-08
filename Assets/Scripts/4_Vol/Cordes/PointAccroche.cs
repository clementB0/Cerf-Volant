using UnityEngine;

// FONCTIONNALITÉ : les deux ronds jaunes sur le cerf-volant, là où on accroche les cordes (gauche et droite).
// Chaque rond n'accepte que sa corde (script AccrocheCorde) et disparaît quand elle est accrochée.
// À mettre sur "PieceDecoupee".
public class PointAccroche : MonoBehaviour
{
    [SerializeField] private Transform[] boutsDesCordes; // Gauche, puis droite.
    [SerializeField] private float rayon = 0.03f;
    [SerializeField] private Color couleur = new Color(1f, 0.85f, 0.2f, 0.8f);

    private GameObject[] points;
    private Material matiere;

    // Les bouts des cordes (gauche, puis droite) : lus par IndicationsCordes pour placer "Gauche" et "Droite".
    internal Transform[] BoutsDesCordes => boutsDesCordes;

    private MeshFilter forme; // la forme du cerf-volant (pour trouver son centre)

    // Les deux ronds, symétriques autour du centre du cerf-volant (pas sur les ailes), assez écartés pour ne pas se toucher.
    // Le centre = le milieu de la forme, pas forcément son point (0, 0) : la raie, par exemple, est plus large d'un côté.
    // (Aussi utilisé par HalosAideCordes et IndicationsCordes.)
    internal Vector3 PositionLocale(int indice)
    {
        Vector3 centre = forme != null && forme.sharedMesh != null ? forme.sharedMesh.bounds.center : Vector3.zero;
        return new Vector3(centre.x + (indice == 0 ? -0.07f : 0.07f), centre.y, 0f);
    }

    // Appelé une fois à la création : on retient la forme du cerf-volant (PositionLocale s'en sert).
    private void Awake()
    {
        forme = GetComponent<MeshFilter>();
    }

    // Appelé une fois au début : fabrique les deux ronds (cachés), chacun avec le script AccrocheCorde qui attend sa corde.
    private void Start()
    {
        matiere = new Material(Shader.Find("Sprites/Default")) { color = couleur };
        points = new GameObject[boutsDesCordes.Length];
        for (int i = 0; i < points.Length; i++)
        {
            GameObject point = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            point.SetActive(false);
            point.name = i == 0 ? "Accroche gauche" : "Accroche droite";
            point.transform.SetParent(transform, false);
            point.GetComponent<Collider>().isTrigger = true;
            point.GetComponent<Renderer>().sharedMaterial = matiere;
            point.AddComponent<AccrocheCorde>().CordeAttendue = boutsDesCordes[i];
            points[i] = point;
        }
    }

    // Reste en LateUpdate : c'est la scène qui fait apparaître les cordes (pas d'event), et la forme du cerf-volant
    // peut être construite après nous. Le script s'éteint tout seul quand les deux cordes sont accrochées.
    // À chaque image : montre le rond de chaque corde pas encore accrochée, à la bonne place et à la bonne taille.
    private void LateUpdate()
    {
        Vector3 echelle = transform.lossyScale;
        bool resteUneCorde = false; // faux quand toutes les cordes sont accrochées (leur bout libre est détruit)
        for (int i = 0; i < points.Length; i++)
        {
            if (boutsDesCordes[i] != null)
                resteUneCorde = true;
            bool disponible = boutsDesCordes[i] != null && boutsDesCordes[i].gameObject.activeInHierarchy;
            points[i].SetActive(disponible);
            if (!disponible)
                continue;
            points[i].transform.localPosition = PositionLocale(i); // à chaque image : la forme peut être construite après nous
            points[i].transform.localScale = new Vector3(2f * rayon / echelle.x, 2f * rayon / echelle.y, 2f * rayon / echelle.z);
        }

        // Toutes les cordes sont accrochées : les ronds sont cachés pour de bon, on éteint ce script.
        if (!resteUneCorde)
            enabled = false;
    }

    // Quand le cerf-volant est détruit : on supprime la matière jaune créée pour les ronds.
    private void OnDestroy()
    {
        if (matiere != null)
            Destroy(matiere);
    }
}
