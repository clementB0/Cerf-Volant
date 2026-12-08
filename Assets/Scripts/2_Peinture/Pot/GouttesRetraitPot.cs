using UnityEngine;
using UnityEngine.SceneManagement;

// FONCTIONNALITÉ : quand on retire un pot clipsé du pistolet à peinture, quelques gouttes de sa couleur jaillissent.
// Rien à poser dans la scène : au chargement, ce script se met tout seul sur chaque pistolet (LogementPot).
[RequireComponent(typeof(LogementPot))]
public class GouttesRetraitPot : MonoBehaviour
{
    [SerializeField] private int nombreGouttes = 14;
    [SerializeField] private float vitesse = 0.5f;         // elles partent à 50 cm/s...
    [SerializeField] private float duree = 0.6f;           // ... et vivent 0,6 seconde

    private LogementPot socket;
    private ParticleSystem gouttes;

    // Appelée toute seule par Unity au lancement du jeu : à chaque scène chargée, ajoute ce script sur chaque pistolet.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Brancher()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            // "Include" : le pistolet est caché jusqu'à l'étape de la peinture.
            foreach (LogementPot pistolet in FindObjectsByType<LogementPot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (pistolet.gameObject.scene == scene && !pistolet.TryGetComponent(out GouttesRetraitPot _))
                    pistolet.gameObject.AddComponent<GouttesRetraitPot>();
        };
    }

    // Au tout début (quand le pistolet apparaît) : crée le système de particules des gouttes, prêt à servir.
    private void Awake()
    {
        socket = GetComponent<LogementPot>();

        // Les gouttes : un système de particules à part, qu'on déclenche nous-mêmes (Emit).
        gouttes = new GameObject("GouttesRetraitPot").AddComponent<ParticleSystem>();
        gouttes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule reglages = gouttes.main;
        reglages.playOnAwake = false;
        reglages.simulationSpace = ParticleSystemSimulationSpace.World; // elles restent où elles sont lancées
        reglages.startLifetime = duree;
        reglages.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.022f); // de 1,2 à 2,2 cm
        reglages.gravityModifier = 1f;                                   // elles retombent comme de vraies gouttes
        ParticleSystem.EmissionModule emission = gouttes.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule zone = gouttes.shape;
        zone.enabled = false;
        // Elles rapetissent jusqu'à disparaître (pas de "pop" sec à la fin).
        ParticleSystem.SizeOverLifetimeModule rapetisse = gouttes.sizeOverLifetime;
        rapetisse.enabled = true;
        rapetisse.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
        // Des gouttes rondes (comme les points du spray), pas des petits carrés.
        Material matiere = new Material(Shader.Find("Sprites/Default"));
        matiere.mainTexture = Rond();
        gouttes.GetComponent<ParticleSystemRenderer>().material = matiere;
        gouttes.Play();
    }

    // Quand le pistolet s'allume : on écoute le moment où un pot clipsé est retiré.
    private void OnEnable() => socket.ReservoirRemoved += PotRetire;

    // Quand le pistolet s'éteint : on n'écoute plus.
    private void OnDisable() => socket.ReservoirRemoved -= PotRetire;

    // Appelée par le pistolet (LogementPot) quand la main vient de retirer un pot clipsé : les gouttes jaillissent.
    private void PotRetire(PotPeinture pot)
    {
        Jaillir(socket.InsertionPoint != null ? socket.InsertionPoint.position : pot.transform.position, pot.PaintColor);
    }

    // Lance les gouttes de cette couleur à cet endroit, un peu dans tous les sens et plutôt vers le haut.
    private void Jaillir(Vector3 position, Color couleur)
    {
        ParticleSystem.EmitParams goutte = new ParticleSystem.EmitParams();
        goutte.position = position;
        for (int i = 0; i < nombreGouttes; i++)
        {
            goutte.velocity = (Random.insideUnitSphere + Vector3.up * 0.8f) * vitesse;
            goutte.startColor = Color.Lerp(couleur, Color.white, Random.Range(0f, 0.25f)); // un peu plus ou moins clair
            gouttes.Emit(goutte, 1);
        }
    }

    // Dessine un rond blanc au bord un peu flou (le reste transparent) : teinté ensuite par la couleur de chaque goutte.
    // Appelée une fois par Awake.
    private static Texture2D Rond()
    {
        const int taille = 32;
        Texture2D rond = new Texture2D(taille, taille, TextureFormat.RGBA32, false);
        rond.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < taille; y++)
        {
            for (int x = 0; x < taille; x++)
            {
                // La distance au centre, de 0 (centre) à 1 (bord du carré).
                float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), Vector2.one * (taille / 2f)) / (taille / 2f);
                float opacite = Mathf.Clamp01((1f - distance) / 0.2f); // plein au milieu, s'efface sur le dernier cinquième du rayon
                rond.SetPixel(x, y, new Color(1f, 1f, 1f, opacite));
            }
        }
        rond.Apply();
        return rond;
    }

    // Quand le pistolet est supprimé : les gouttes (un objet à part) sont supprimées avec lui.
    private void OnDestroy()
    {
        if (gouttes != null)
            Destroy(gouttes.gameObject);
    }
}
