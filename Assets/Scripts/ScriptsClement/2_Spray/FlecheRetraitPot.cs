using UnityEngine;
using UnityEngine.SceneManagement;

// FONCTIONNALITÉ : un pot est clipsé sur le pistolet depuis 3 secondes : une petite flèche apparaît en bas du pot,
// pointée vers le bas, et fait de petits allers-retours : "tire-le vers le bas pour l'enlever".
// "En bas" = vers le sol, quelle que soit la façon dont on tient le pistolet (elle suit le bas du pot à chaque image).
// Elle disparaît dès que le pot est retiré.
// Rien à poser dans la scène : au chargement, ce script se met tout seul sur chaque pistolet (ReservoirSocket).
[RequireComponent(typeof(ReservoirSocket))]
public class FlecheRetraitPot : MonoBehaviour
{
    private const float attente = 3f;       // elle apparaît 3 secondes après le clipsage
    private const float longueur = 0.05f;   // la flèche fait 5 cm
    private const float ecart = 0.025f;     // à 2,5 cm sous le bas du pot
    private const float amplitude = 0.015f; // elle va et vient de 1,5 cm
    private const float epaisseur = 0.006f;

    private ReservoirSocket socket;
    private LineRenderer fleche;
    private PaintReservoir pot;      // le pot clipsé (vide s'il n'y en a pas)
    private float depuis;            // depuis quand il est clipsé

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Brancher()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            // "Include" : le pistolet est caché jusqu'à l'étape de la peinture.
            foreach (ReservoirSocket pistolet in FindObjectsByType<ReservoirSocket>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (pistolet.gameObject.scene == scene && !pistolet.TryGetComponent(out FlecheRetraitPot _))
                    pistolet.gameObject.AddComponent<FlecheRetraitPot>();
        };
    }

    private void Awake()
    {
        socket = GetComponent<ReservoirSocket>();
        if (socket.InsertionPoint == null)
        {
            enabled = false;
            return;
        }

        // Une flèche droite : un trait dont le bout s'élargit puis se referme en pointe (comme FlechesClipsagePot).
        fleche = new GameObject("Fleche retrait pot").AddComponent<LineRenderer>();
        fleche.transform.SetParent(transform, false);
        fleche.useWorldSpace = true; // placée dans le monde : toujours vers le sol
        fleche.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
        fleche.startColor = fleche.endColor = Color.white;
        fleche.widthMultiplier = epaisseur;
        fleche.widthCurve = new AnimationCurve(
            new Keyframe(0f, 1f), new Keyframe(0.6f, 1f), new Keyframe(0.605f, 3.5f), new Keyframe(1f, 0f));
        fleche.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        fleche.positionCount = 2;
        fleche.gameObject.SetActive(false);
    }

    private void Update()
    {
        PaintReservoir clipse = socket.LockedReservoir;
        if (clipse != pot)
        {
            pot = clipse;           // un nouveau pot clipsé (ou plus de pot) : on recompte les 3 secondes
            depuis = Time.time;
        }

        bool afficher = pot != null && Time.time - depuis >= attente;
        fleche.gameObject.SetActive(afficher);
        if (!afficher)
            return;

        // Le bas du pot (son point le plus bas, au milieu de sa largeur), à chaque image : il bouge avec le pistolet.
        Renderer[] rendus = pot.GetComponentsInChildren<Renderer>();
        if (rendus.Length == 0)
            return;
        Bounds boite = rendus[0].bounds;
        foreach (Renderer rendu in rendus)
            boite.Encapsulate(rendu.bounds);
        Vector3 bas = new Vector3(boite.center.x, boite.min.y, boite.center.z);

        // Elle va vers le bas puis revient, deux fois par seconde : le geste à faire.
        float va = Mathf.Abs(Mathf.Sin(Time.time * Mathf.PI * 2f)) * amplitude;
        Vector3 depart = bas + Vector3.down * (ecart + va);
        fleche.SetPosition(0, depart);
        fleche.SetPosition(1, depart + Vector3.down * longueur);
    }

    private void OnDestroy()
    {
        if (fleche != null)
            Destroy(fleche.gameObject);
    }
}
