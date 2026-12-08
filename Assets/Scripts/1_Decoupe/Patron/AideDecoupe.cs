using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// FONCTIONNALITÉ : une aide pour découper. Dès qu'on prend le cutter dans la main (ou avant, si "Montrer Avant Prise" est coché) :
//  - un petit segment lumineux avance lentement le long des pointillés qui restent à découper ;
//  - un cutter "fantôme" (transparent) le suit, la lame posée sur le tissu, pour montrer le geste.
// Tout disparaît dès que le joueur découpe un trait, et revient après quelques secondes sans découper.
// À mettre sur l'objet "Tissu", avec PatronPointilles et DecoupeAuCutter.
[RequireComponent(typeof(PatronPointilles), typeof(DecoupeAuCutter))]
public class AideDecoupe : MonoBehaviour
{
    [SerializeField] private bool montrerAvantPrise;
    [SerializeField] private float attente = 5f;             // l'aide revient après 5 secondes sans découper
    [SerializeField] private float vitesse = 0.05f;          // le segment avance de 5 cm par seconde (lentement)
    [SerializeField] private float longueurSegment = 0.04f;  // il fait 4 cm de long
    [SerializeField] private Color couleurSegment = new Color(1f, 0.55f, 0.1f); // orange vif : il se voit sur le tissu blanc
    [SerializeField, Range(0f, 1f)] private float opaciteFantome = 0.35f;     // le fantôme est transparent

    private PatronPointilles patron;
    private Transform pointe;         // le bout de la lame du vrai cutter
    private Transform cutter;         // le vrai cutter (l'objet qu'on attrape)
    private XRGrabInteractable prise; // sait si on tient le cutter
    private Vector3 pointeDansLeCutter; // où est la pointe, vue depuis le cutter (pour placer le fantôme pareil)
    private Quaternion repereLame;      // les axes de la lame, vus depuis le cutter : avant = vers la pointe, haut = côté tranchant
    private GameObject segment;
    private GameObject fantome;
    private float avance;             // la distance déjà parcourue par le segment le long des pointillés

    // Appelée une fois, quand le tissu apparaît : retrouve le cutter, puis fabrique le segment lumineux et le cutter fantôme (cachés au départ).
    private void Start()
    {
        patron = GetComponent<PatronPointilles>();
        pointe = GetComponent<DecoupeAuCutter>().Pointe;
        prise = pointe != null ? pointe.GetComponentInParent<XRGrabInteractable>() : null;
        if (prise == null)
        {
            enabled = false; // pas de cutter à suivre : pas d'aide
            return;
        }
        cutter = prise.transform;
        pointeDansLeCutter = cutter.InverseTransformPoint(pointe.position);

        // Le segment lumineux : un petit bâton allongé, couleur unie et vive.
        segment = GameObject.CreatePrimitive(PrimitiveType.Cube);
        segment.name = "AideDecoupe_Segment";
        Destroy(segment.GetComponent<Collider>());
        Material lumiere = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        lumiere.color = couleurSegment;
        segment.GetComponent<Renderer>().material = lumiere;
        segment.SetActive(false);

        // Le fantôme : une copie des formes du cutter (sans ses scripts), en bleu clair transparent.
        fantome = new GameObject("AideDecoupe_CutterFantome");
        Material transparent = new Material(Shader.Find("Sprites/Default")); // un matériau simple qui gère la transparence
        transparent.color = new Color(0.45f, 0.65f, 1f, opaciteFantome); // bleu clair : il se voit sur le tissu blanc
        foreach (MeshFilter forme in cutter.GetComponentsInChildren<MeshFilter>(true))
        {
            GameObject morceau = new GameObject(forme.name);
            morceau.transform.SetParent(fantome.transform, false);
            // Même place, même orientation et même taille que dans le vrai cutter (vues depuis le cutter).
            morceau.transform.localPosition = cutter.InverseTransformPoint(forme.transform.position);
            morceau.transform.localRotation = Quaternion.Inverse(cutter.rotation) * forme.transform.rotation;
            Vector3 taille = forme.transform.lossyScale, tailleCutter = cutter.lossyScale;
            morceau.transform.localScale = new Vector3(taille.x / tailleCutter.x, taille.y / tailleCutter.y, taille.z / tailleCutter.z);
            morceau.AddComponent<MeshFilter>().sharedMesh = forme.sharedMesh;
            morceau.AddComponent<MeshRenderer>().sharedMaterial = transparent;
        }
        fantome.SetActive(false);

        repereLame = RepereDeLaLame();
    }

    // Trouve les axes de la lame dans le cutter, à partir de sa forme :
    //  - sa longueur (l'axe le plus long), tournée vers la pointe ;
    //  - son épaisseur (l'axe le plus fin) : la lame est à plat dans les deux autres axes ;
    //  - le côté tranchant = le troisième axe, du côté de la pointe (sur une lame de cutter, la pointe est du côté qui coupe).
    private Quaternion RepereDeLaLame()
    {
        bool premier = true;
        Bounds boite = new Bounds();
        foreach (MeshFilter forme in cutter.GetComponentsInChildren<MeshFilter>(true))
        {
            if (forme.sharedMesh == null)
                continue;
            Bounds b = forme.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 coin = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = cutter.InverseTransformPoint(forme.transform.TransformPoint(coin));
                if (premier) { boite = new Bounds(p, Vector3.zero); premier = false; }
                else boite.Encapsulate(p);
            }
        }
        // Les tailles en vrais mètres (le cutter peut être étiré différemment selon les axes).
        Vector3 taille = Vector3.Scale(boite.size, cutter.lossyScale);
        int[] axes = { 0, 1, 2 };
        System.Array.Sort(axes, (a, b) => taille[a].CompareTo(taille[b])); // du plus fin au plus long
        Vector3 versPointe = pointeDansLeCutter - boite.center;
        Vector3 longueur = Vector3.zero, tranchant = Vector3.zero;
        longueur[axes[2]] = versPointe[axes[2]] >= 0f ? 1f : -1f;
        tranchant[axes[1]] = versPointe[axes[1]] >= 0f ? 1f : -1f;
        return Quaternion.LookRotation(longueur, tranchant);
    }

    // À chaque image : décide si l'aide doit se voir, puis fait avancer le segment et le fantôme le long des pointillés restants.
    // Reste en Update : le segment et le fantôme avancent à chaque image, et l'aide revient toute seule après un temps sans découper
    // (un minuteur qui dépend à la fois du cutter tenu, de l'étape en cours et du dernier trait découpé).
    private void Update()
    {
        List<Transform> traits = patron.TraitsEnCours;
        // L'aide revient après une pause dans la découpe.
        bool montrer = traits != null && traits.Count > 0 && cutter.gameObject.activeInHierarchy
                       && (prise.isSelected || montrerAvantPrise)
                       && Time.time - patron.DerniereDecoupe > attente;
        segment.SetActive(montrer);
        fantome.SetActive(montrer);
        if (!montrer)
        {
            avance = 0f; // la prochaine fois, il repartira du début des pointillés
            return;
        }

        // La longueur du chemin : d'un trait restant au suivant, dans l'ordre du contour.
        float longueur = 0f;
        for (int i = 1; i < traits.Count; i++)
            longueur += Vector3.Distance(traits[i - 1].position, traits[i].position);

        // Le segment avance lentement, et repart du début une fois arrivé au bout.
        avance += vitesse * Time.deltaTime;
        if (avance > longueur)
            avance = 0f;

        // Où est-il sur le chemin, et dans quelle direction va-t-il ?
        Vector3 ici = traits[0].position, direction = traits.Count > 1 ? traits[1].position - traits[0].position : transform.right;
        float reste = avance;
        for (int i = 1; i < traits.Count; i++)
        {
            Vector3 a = traits[i - 1].position, b = traits[i].position;
            float morceau = Vector3.Distance(a, b);
            if (reste <= morceau || i == traits.Count - 1)
            {
                ici = Vector3.Lerp(a, b, morceau > 0f ? Mathf.Clamp01(reste / morceau) : 0f);
                direction = b - a;
                break;
            }
            reste -= morceau;
        }
        if (direction.sqrMagnitude < 1e-8f)
            direction = transform.right;
        direction.Normalize();

        // Le dessus du tissu (son côté visible) : à l'opposé de son axe z.
        Vector3 dessus = -transform.forward;

        // Le segment, couché sur les pointillés, juste au-dessus du tissu.
        segment.transform.SetPositionAndRotation(ici + dessus * 0.003f, Quaternion.LookRotation(direction, dessus));
        segment.transform.localScale = new Vector3(0.008f, 0.004f, longueurSegment);

        // Le fantôme, comme une vraie coupe : la lame à plat dans le sens des pointillés (elle les suit quand ils tournent),
        // la pointe plantée dans le tissu un peu en arrière, le manche penché vers l'avant (on tire le cutter),
        // et le côté tranchant tourné vers l'avant, là où il va couper.
        Vector3 versPointe = (-dessus - direction * 0.7f).normalized;
        Vector3 versTranchant = Vector3.ProjectOnPlane(direction, versPointe).normalized;
        Quaternion pose = Quaternion.LookRotation(versPointe, versTranchant) * Quaternion.Inverse(repereLame);
        fantome.transform.localScale = cutter.lossyScale;
        fantome.transform.rotation = pose;
        fantome.transform.position = ici - pose * Vector3.Scale(pointeDansLeCutter, cutter.lossyScale);
    }

    // Appelée quand le tissu est caché (fin de la découpe) : l'aide disparaît avec lui.
    private void OnDisable()
    {
        if (segment != null) segment.SetActive(false);
        if (fantome != null) fantome.SetActive(false);
    }

    // Appelée quand le tissu est détruit (ex. la scène est rechargée).
    private void OnDestroy()
    {
        // Ce sont des objets à part : on les supprime avec le tissu.
        if (segment != null) Destroy(segment);
        if (fantome != null) Destroy(fantome);
    }
}
