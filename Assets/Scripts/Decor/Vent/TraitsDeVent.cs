using UnityEngine;

// Affiche les mêmes traits blancs sur le cerf-volant et sur le moulin.
// En vol ils suivent les rafales du gameplay. Sur le moulin ils suivent l’axe et le rythme de l’hélice.
public class TraitsDeVent : MonoBehaviour
{
    [SerializeField] private float distance = 2.5f;
    [SerializeField] private float largeurZone = 0.8f;
    [SerializeField] private float traitsParSeconde = 8f;
    [SerializeField] private float longueur = 0.6f;
    [SerializeField] private float epaisseur = 0.008f;
    [SerializeField] private Color couleur = new Color(1f, 1f, 1f, 0.5f);
    [SerializeField] private Shader shaderTraits;

    private VolCerfVolant vol;
    private ParticleSystem particules;
    private Material materiau;
    private Vector3 centreMoulin;
    private Vector3 ventMoulin;

    // Appelé par HeliceMoulin à chaque image (seulement pour les traits du moulin).
    // L’hélice fournit son centre et l’axe du souffle en coordonnées du monde.
    public void SoufflerAuMoulin(Vector3 centre, Vector3 vent)
    {
        centreMoulin = centre;
        ventMoulin = vent;
    }

    // Au démarrage : on fabrique le lanceur de traits (des particules étirées), éteint pour l'instant.
    private void Start()
    {
        vol = GetComponent<VolCerfVolant>();

        // Un émetteur indépendant laisse les traits continuer tout droit quand leur cible bouge.
        particules = new GameObject("TraitsDeVent").AddComponent<ParticleSystem>();
        particules.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule reglages = particules.main;
        reglages.simulationSpace = ParticleSystemSimulationSpace.World;
        reglages.gravityModifier = 0f;
        reglages.startSize = epaisseur;
        reglages.startColor = couleur;

        ParticleSystem.EmissionModule emission = particules.emission;
        emission.rateOverTime = traitsParSeconde;
        emission.enabled = false;

        // Les traits partent d’une surface carrée et s’effacent en douceur.
        ParticleSystem.ShapeModule zone = particules.shape;
        zone.shapeType = ParticleSystemShapeType.Box;
        zone.scale = new Vector3(largeurZone, largeurZone, 0f);
        Gradient fondu = new Gradient();
        fondu.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
        ParticleSystem.ColorOverLifetimeModule couleurDansLeTemps = particules.colorOverLifetime;
        couleurDansLeTemps.enabled = true;
        couleurDansLeTemps.color = fondu;

        // Le rendu étiré transforme chaque particule en trait orienté dans le sens du vent.
        var rendu = particules.GetComponent<ParticleSystemRenderer>();
        rendu.renderMode = ParticleSystemRenderMode.Stretch;
        rendu.velocityScale = 0f;
        rendu.lengthScale = longueur / epaisseur;
        Shader shader = shaderTraits != null ? shaderTraits : Shader.Find("Sprites/Default");
        if (shader != null)
        {
            materiau = new Material(shader);
            rendu.sharedMaterial = materiau;
        }
        particules.Play();
    }

    // À chaque image : place le lanceur de traits face au vent, et règle la vitesse des traits sur celle du vent.
    // L’hélice et le vol ont déjà été mis à jour quand on place l’émetteur.
    // Reste en LateUpdate : le vent et la cible (cerf-volant ou moulin) changent à chaque image.
    private void LateUpdate()
    {
        Vector3 vent = vol != null ? (vol.EnVol ? vol.Vent : Vector3.zero) : ventMoulin;
        float vitesse = vent.magnitude;
        ParticleSystem.EmissionModule emission = particules.emission;
        emission.enabled = vitesse >= 0.1f;
        if (!emission.enabled)
            return;

        Vector3 sens = vent / vitesse;
        Vector3 cible = vol != null ? transform.position : centreMoulin;
        particules.transform.SetPositionAndRotation(cible - sens * distance, Quaternion.LookRotation(sens));

        // Un trait vit le temps de parcourir la distance jusqu’au cerf-volant ou au moulin.
        ParticleSystem.MainModule reglages = particules.main;
        reglages.startSpeed = vitesse;
        reglages.startLifetime = distance / vitesse;
    }

    // Quand le script s'éteint : plus de nouveaux traits (ceux déjà partis finissent leur course).
    private void OnDisable()
    {
        if (particules == null)
            return;
        ParticleSystem.EmissionModule emission = particules.emission;
        emission.enabled = false;
    }

    // Quand l'objet est détruit : on détruit aussi le lanceur de traits et son matériau.
    private void OnDestroy()
    {
        if (particules != null)
            Destroy(particules.gameObject);
        if (materiau != null)
            Destroy(materiau);
    }
}
