using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// FONCTIONNALITÉ : pendant qu'on tient une bombe de peinture, les zones du cerf-volant pas encore peintes s'illuminent
// (un voile lumineux qui pulse, seulement là où il n'y a pas encore de peinture). Il s'éteint à mesure qu'on peint.
// On lit la peinture déjà posée dans l'image de la pièce (celle du script de peinture) : là où elle est encore blanche, ce n'est pas peint.
// À mettre sur l'objet "PieceDecoupee". Il trouve tout seul les bombes de la scène.
public class ZonesAPeindre : MonoBehaviour
{
    [SerializeField] private Color couleur = Color.white;          // la couleur du voile
    [SerializeField, Range(0f, 1f)] private float opacite = 0.6f;  // le voile au plus fort (il pulse en dessous)
    [SerializeField] private int resolution = 128;                 // la finesse du voile, en pixels (plus = plus précis, plus lent)
    [SerializeField] private float rafraichissement = 0.25f;       // il se met à jour 4 fois par seconde

    private GachetteSpray[] bombes;
    private Renderer rendu;        // l'affichage de la pièce (son matériau contient l'image de la peinture)
    private VolCerfVolant vol;     // allumé à la fin de la peinture : on arrête alors
    private GameObject voile;      // une copie de la forme de la pièce, juste devant elle
    private Material matiereVoile;
    private Texture2D masque;      // blanc là où ce n'est pas peint, transparent ailleurs
    private Color32[] pixelsMasque;
    private float prochaineMiseAJour;

    // Au tout début (quand la pièce apparaît) : on cherche les bombes de la scène, même celles encore cachées.
    private void Awake()
    {
        bombes = FindObjectsByType<GachetteSpray>(FindObjectsInactive.Include, FindObjectsSortMode.None);
    }

    // Quand la pièce s'allume : on écoute chaque bombe pour savoir quand une main l'attrape.
    private void OnEnable()
    {
        foreach (GachetteSpray bombe in bombes)
            if (bombe != null)
                bombe.GetComponent<XRGrabInteractable>().selectEntered.AddListener(BombePrise);
        if (voile != null)
            StartCoroutine(Eclairer()); // rallumée : une bombe est peut-être déjà en main
    }

    // Quand la pièce s'éteint : on n'écoute plus les bombes, et on cache le voile.
    private void OnDisable()
    {
        foreach (GachetteSpray bombe in bombes)
            if (bombe != null)
                bombe.GetComponent<XRGrabInteractable>().selectEntered.RemoveListener(BombePrise);
        StopAllCoroutines();
        if (voile != null)
            voile.SetActive(false);
    }

    // Au lancement : crée le voile lumineux (caché), une copie de la forme de la pièce posée juste devant elle.
    private void Start()
    {
        rendu = GetComponent<Renderer>();
        vol = GetComponent<VolCerfVolant>();

        masque = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
        masque.wrapMode = TextureWrapMode.Clamp;
        pixelsMasque = new Color32[resolution * resolution];
        matiereVoile = new Material(Shader.Find("Sprites/Default")); // un matériau simple qui gère la transparence, visible des deux côtés
        matiereVoile.mainTexture = masque;

        // Le voile : la même forme que la pièce, rangée dedans, à peine devant sa face peinte (son côté -z).
        voile = new GameObject("ZonesAPeindre");
        voile.transform.SetParent(transform, false);
        voile.transform.localPosition = new Vector3(0f, 0f, -0.003f);
        voile.AddComponent<MeshFilter>().sharedMesh = GetComponent<MeshFilter>().sharedMesh;
        voile.AddComponent<MeshRenderer>().sharedMaterial = matiereVoile;
        voile.SetActive(false);
        StartCoroutine(Eclairer()); // au cas où une bombe est déjà en main quand la pièce apparaît
    }

    // Appelée par une bombe (son event "selectEntered") quand une main vient de l'attraper : on allume le voile.
    private void BombePrise(SelectEnterEventArgs args)
    {
        if (voile == null)
            return; // Start n'est pas encore passé : il lancera Eclairer lui-même
        StopAllCoroutines();
        StartCoroutine(Eclairer());
    }

    // Coroutine : tant qu'une bombe est en main et que la peinture n'est pas finie, montre le voile, le fait pulser
    // à chaque image et le remet à jour 4 fois par seconde. Ensuite elle le cache et s'arrête toute seule.
    private IEnumerator Eclairer()
    {
        while (BombeEnMain() && !(vol != null && vol.enabled))
        {
            voile.SetActive(true);

            // Il pulse doucement, pour bien attirer l'œil.
            matiereVoile.color = new Color(couleur.r, couleur.g, couleur.b, opacite * (0.55f + 0.45f * Mathf.Sin(Time.time * 4f)));

            if (Time.time >= prochaineMiseAJour)
            {
                prochaineMiseAJour = Time.time + rafraichissement;
                MettreAJourMasque();
            }
            yield return null;
        }
        voile.SetActive(false);
    }

    // Une bombe de peinture (allumée) est-elle tenue par une main ?
    private bool BombeEnMain()
    {
        foreach (GachetteSpray bombe in bombes)
            if (bombe != null && bombe.isActiveAndEnabled && bombe.GetComponent<XRGrabInteractable>().isSelected)
                return true;
        return false;
    }

    // Regarde l'image de la peinture : chaque pixel encore blanc (pas peint) devient visible dans le voile.
    // Appelée par Eclairer, 4 fois par seconde.
    private void MettreAJourMasque()
    {
        Material matiere = rendu.sharedMaterial;
        Texture2D peinture = (matiere.HasProperty("_BaseMap") ? matiere.GetTexture("_BaseMap") : matiere.mainTexture) as Texture2D;
        if (peinture == null || !peinture.isReadable)
            return; // pas encore d'image de peinture

        Color32[] source = peinture.GetPixels32();
        int largeur = peinture.width, hauteur = peinture.height;
        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                Color32 c = source[(y * hauteur / resolution) * largeur + x * largeur / resolution];
                bool pasPeint = c.r > 235 && c.g > 235 && c.b > 235; // encore blanc = le fond, pas de peinture
                pixelsMasque[y * resolution + x] = new Color32(255, 255, 255, pasPeint ? (byte)255 : (byte)0);
            }
        }
        masque.SetPixels32(pixelsMasque);
        masque.Apply();
    }
}
