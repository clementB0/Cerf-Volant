using UnityEngine;
using UnityEngine.SceneManagement;

// FONCTIONNALITÉ : de temps en temps, une feuille se détache d'un arbre et tombe en virevoltant, poussée par le vent.
// Les feuilles naissent dans le haut de l'arbre (son feuillage) et disparaissent en douceur en arrivant au sol.
// Rien à poser dans la scène : au chargement, ce script se met tout seul sur les arbres à feuilles
// (SM_BirchTree = bouleau, SM_OakTree = chêne ; pas sur les sapins ni sur les arbres plats du fond).
public class FeuillesQuiTombent : MonoBehaviour
{
    [SerializeField] private float feuillesParSeconde = 0.4f; // environ une feuille toutes les 2 à 3 secondes, par arbre
    [SerializeField] private float vitesseChute = 0.5f;      // elles descendent doucement : 50 cm par seconde
    [SerializeField] private Vector3 vent = new Vector3(0.4f, 0f, 0.12f); // le vent les pousse un peu sur le côté
    [SerializeField] private float tailleFeuille = 0.05f;    // 5 cm
    [SerializeField] private Color couleurA = new Color(0.45f, 0.7f, 0.2f);  // vert clair
    [SerializeField] private Color couleurB = new Color(0.2f, 0.45f, 0.12f); // vert foncé

    private ParticleSystem feuilles;

    // Appelé une fois par Unity au lancement du jeu : on s'abonne à l'event "scène chargée".
    // À chaque scène chargée, on met ce script sur les bouleaux et les chênes qui ne l'ont pas encore.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Brancher()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            foreach (GameObject racine in scene.GetRootGameObjects())
                foreach (Transform objet in racine.GetComponentsInChildren<Transform>(true))
                    if ((objet.name.StartsWith("SM_BirchTree") || objet.name.StartsWith("SM_OakTree"))
                        && !objet.TryGetComponent(out FeuillesQuiTombent _))
                        objet.gameObject.AddComponent<FeuillesQuiTombent>();
        };
    }

    // Au démarrage : on mesure l'arbre et on fabrique son lanceur de feuilles (des particules), réglé une fois pour toutes.
    // Ensuite Unity fait tomber les feuilles tout seul : pas besoin d'Update.
    private void Start()
    {
        // La boîte autour de tout l'arbre (tronc + feuillage).
        Renderer[] rendus = GetComponentsInChildren<Renderer>();
        if (rendus.Length == 0)
        {
            enabled = false;
            return;
        }
        Bounds arbre = rendus[0].bounds;
        foreach (Renderer rendu in rendus)
            arbre.Encapsulate(rendu.bounds);

        // Le feuillage : le haut de l'arbre (les 40 % du haut), un peu moins large que l'arbre.
        float hauteurFeuillage = arbre.size.y * 0.4f;
        Vector3 centreFeuillage = new Vector3(arbre.center.x, arbre.max.y - hauteurFeuillage / 2f, arbre.center.z);

        // Le lanceur de feuilles : un objet à part (pas dans l'arbre, qui peut être "Static").
        feuilles = new GameObject("Feuilles " + name).AddComponent<ParticleSystem>();
        feuilles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        feuilles.transform.position = centreFeuillage;

        ParticleSystem.MainModule reglages = feuilles.main;
        reglages.simulationSpace = ParticleSystemSimulationSpace.World;
        reglages.startSpeed = 0f;
        reglages.startSize = new ParticleSystem.MinMaxCurve(tailleFeuille * 0.7f, tailleFeuille * 1.3f);
        reglages.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        reglages.startColor = new ParticleSystem.MinMaxGradient(couleurA, couleurB); // chaque feuille entre vert clair et vert foncé
        // Elles vivent le temps de tomber jusqu'au sol (le bas de l'arbre).
        reglages.startLifetime = (centreFeuillage.y - arbre.min.y) / vitesseChute;
        reglages.maxParticles = 50;

        ParticleSystem.EmissionModule emission = feuilles.emission;
        emission.rateOverTime = feuillesParSeconde;

        ParticleSystem.ShapeModule zone = feuilles.shape;
        zone.shapeType = ParticleSystemShapeType.Box;
        zone.scale = new Vector3(arbre.size.x * 0.7f, hauteurFeuillage, arbre.size.z * 0.7f);

        // Elles descendent doucement et dérivent avec le vent...
        ParticleSystem.VelocityOverLifetimeModule mouvement = feuilles.velocityOverLifetime;
        mouvement.enabled = true;
        mouvement.space = ParticleSystemSimulationSpace.World;
        mouvement.x = vent.x;
        mouvement.y = -vitesseChute;
        mouvement.z = vent.z;

        // ... en virevoltant (des petits écarts qui changent sans à-coups)...
        ParticleSystem.NoiseModule virevolte = feuilles.noise;
        virevolte.enabled = true;
        virevolte.strength = 0.4f;
        virevolte.frequency = 0.6f;

        // ... et en tournant sur elles-mêmes.
        ParticleSystem.RotationOverLifetimeModule tourne = feuilles.rotationOverLifetime;
        tourne.enabled = true;
        tourne.z = new ParticleSystem.MinMaxCurve(-3f, 3f);

        // Elles apparaissent et disparaissent en douceur.
        Gradient fondu = new Gradient();
        fondu.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(1f, 0.85f), new GradientAlphaKey(0f, 1f) });
        ParticleSystem.ColorOverLifetimeModule couleurDansLeTemps = feuilles.colorOverLifetime;
        couleurDansLeTemps.enabled = true;
        couleurDansLeTemps.color = fondu;

        // Le dessin d'une feuille (au lieu d'un petit carré), teinté par la couleur de chaque feuille.
        Material matiere = new Material(Shader.Find("Sprites/Default"));
        matiere.mainTexture = DessinFeuille();
        feuilles.GetComponent<ParticleSystemRenderer>().material = matiere;
        feuilles.Play();
    }

    // Dessine une feuille blanche (teintée ensuite en vert) : une forme en amande, pointue aux deux bouts,
    // avec une nervure plus sombre au milieu et un petit bout de tige en bas. Le reste est transparent.
    private static Texture2D DessinFeuille()
    {
        const int taille = 32;
        Texture2D dessin = new Texture2D(taille, taille, TextureFormat.RGBA32, false);
        dessin.wrapMode = TextureWrapMode.Clamp;
        for (int py = 0; py < taille; py++)
        {
            for (int px = 0; px < taille; px++)
            {
                // x et y vont de -1 à 1 ; la feuille est dans le sens de la hauteur (y).
                float x = (px + 0.5f) / taille * 2f - 1f;
                float y = (py + 0.5f) / taille * 2f - 1f;
                float demiLargeur = 0.5f * Mathf.Sin((y + 0.85f) / 1.75f * Mathf.PI); // 0 aux deux pointes, la plus large au milieu
                bool feuille = y > -0.85f && y < 0.9f && Mathf.Abs(x) < demiLargeur;
                bool tige = y <= -0.85f && y > -1f && Mathf.Abs(x) < 0.06f;
                bool nervure = feuille && Mathf.Abs(x) < 0.05f;
                float clair = nervure || tige ? 0.6f : 1f;
                dessin.SetPixel(px, py, feuille || tige ? new Color(clair, clair, clair, 1f) : Color.clear);
            }
        }
        dessin.Apply();
        return dessin;
    }

    // Quand l'arbre est détruit : on détruit aussi son lanceur de feuilles (il n'est pas rangé dans l'arbre).
    private void OnDestroy()
    {
        if (feuilles != null)
            Destroy(feuilles.gameObject);
    }
}
