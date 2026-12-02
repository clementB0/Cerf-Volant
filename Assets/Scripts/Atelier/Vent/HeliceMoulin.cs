using UnityEngine;
using UnityEngine.SceneManagement;

// FONCTIONNALITÉ : l'hélice du moulin (l'objet "Helice" du modèle SM_Moulin) tourne doucement, comme poussée par le vent.
// Elle tourne autour de son moyeu, sur son axe le plus fin (une hélice est plate : c'est l'axe qui la traverse).
// Au chargement, le script se branche sur les hélices. Il alimente aussi TraitsDeVent si le composant est présent.
// L'hélice ne doit pas être cochée "Static" dans l'Inspector (sinon Unity la fige et elle ne peut pas tourner).
public class HeliceMoulin : MonoBehaviour
{
    [SerializeField] private float vitesse = 20f;     // en degrés par seconde : environ un tour toutes les 18 secondes
    [SerializeField] private float variation = 0.3f;  // le vent souffle plus ou moins fort : la vitesse varie de ±30 %

    private Transform forme;   // l'objet qui porte le maillage de l'hélice
    private Vector3 centre;    // le moyeu, dans le repère du maillage
    private Vector3 axe;       // l'axe de rotation, dans le repère du maillage

    private TraitsDeVent traits;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Brancher()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            foreach (Transform objet in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (objet.name == "Helice" && objet.gameObject.scene == scene && objet.parent != null
                    && objet.parent.name.Contains("Moulin") && !objet.TryGetComponent(out HeliceMoulin _))
                    objet.gameObject.AddComponent<HeliceMoulin>();
        };
    }

    private void Start()
    {
        MeshFilter filtre = GetComponentInChildren<MeshFilter>();
        if (filtre == null || filtre.sharedMesh == null)
        {
            enabled = false;
            return;
        }
        forme = filtre.transform;
        traits = GetComponent<TraitsDeVent>();
        Bounds boite = filtre.sharedMesh.bounds;
        centre = boite.center;
        // L'axe le plus fin de la boîte autour de l'hélice.
        Vector3 taille = boite.size;
        axe = taille.x <= taille.y && taille.x <= taille.z ? Vector3.right
            : taille.y <= taille.z ? Vector3.up
            : Vector3.forward;
    }

    private void Update()
    {
        // Le vent change doucement de force (Perlin = une valeur au hasard qui varie sans à-coups).
        float vent = 1f + (Mathf.PerlinNoise(Time.time * 0.15f, 0f) * 2f - 1f) * variation;
        Vector3 moyeu = forme.TransformPoint(centre);
        Vector3 axeMonde = forme.TransformDirection(axe);
        transform.RotateAround(moyeu, axeMonde, vitesse * vent * Time.deltaTime);
        if (traits != null)
        {
            // Le signe de l’axe du maillage est arbitraire. On l’oriente du moyeu vers le bâtiment.
            Vector3 versBatiment = transform.parent.position - moyeu;
            Vector3 direction = Vector3.Dot(axeMonde, versBatiment) >= 0f ? axeMonde : -axeMonde;
            traits.SoufflerAuMoulin(moyeu, direction * (4f * vent));
        }
    }
}
