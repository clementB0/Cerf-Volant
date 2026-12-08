using System.Collections.Generic;
using UnityEngine;

// FONCTIONNALITÉ : on peut taguer (bombe de peinture) et dessiner (crayons) sur le livre, mais rien ne reste :
// chaque marque disparaît en fondu au bout de 1,29 seconde.
// Une marque = une petite tache ronde posée à plat sur les pages (des particules, qui suivent le livre quand on le bouge).
// Branché dans PeintureAuSpray (le jet) et dans CrayonDessin (la pointe du crayon). LivrePhotos l'ajoute tout seul sur le livre.
[RequireComponent(typeof(BoxCollider))]
public class MarquesEphemeres : MonoBehaviour
{
    [SerializeField] private float duree = 1.29f;          // le temps qu'une marque met à disparaître
    [SerializeField] private float tailleSpray = 0.012f;    // une goutte de peinture : 1,2 cm
    [SerializeField] private float opaciteSpray = 0.35f;    // les gouttes se superposent : la couleur monte vite
    [SerializeField] private float tailleParPixel = 0.0012f; // trait de crayon : rayon 4 (crayon moyen) = environ 5 mm
    [SerializeField] private float ecartPoints = 0.0015f;   // un point tous les 1,5 mm le long du trait : une ligne continue
    [SerializeField] private float audessus = 0.006f;       // posées juste au-dessus des pages (dans le repère du livre)

    private static readonly List<MarquesEphemeres> toutes = new List<MarquesEphemeres>();

    private BoxCollider boite;
    private ParticleSystem marques;
    private Texture2D rond;
    private Material matiere;
    private Vector3 dernierPoint;   // le dernier point du crayon, pour relier les points en ligne
    private float dernierTemps = -1f;

    // Au tout début : on retient la boîte du livre et on fabrique le système de taches.
    private void Awake()
    {
        boite = GetComponent<BoxCollider>();
        CreerParticules();
    }

    // Quand le script s'allume : ce livre rejoint la liste des livres sur lesquels les crayons peuvent écrire.
    private void OnEnable() => toutes.Add(this);

    // Quand le script s'éteint : il quitte la liste.
    private void OnDisable() => toutes.Remove(this);

    // Quand le livre est détruit : on détruit le dessin de la tache et sa matière.
    private void OnDestroy()
    {
        Destroy(rond);
        Destroy(matiere);
    }

    // Le jet de la bombe touche le livre (appelé par PeintureAuSpray pour chaque rayon qui le touche).
    public void Spray(Vector3 impact, Color couleur)
    {
        if (SurLesPages(impact, 0.02f, out Vector3 point))
            Poser(point, couleur, opaciteSpray, tailleSpray);
    }

    // La pointe d'un crayon (appelé par CrayonDessin à chaque image) : si elle touche les pages d'un livre, elle y laisse un trait.
    public static void Crayon(Vector3 pointe, float tolerance, Color couleur, int rayonTrait)
    {
        foreach (MarquesEphemeres livre in toutes)
            if (livre.SurLesPages(pointe, tolerance, out Vector3 point))
                livre.Trait(point, couleur, rayonTrait);
    }

    // Appelé par Crayon : pose des taches du dernier point jusqu'à celui-ci, pour faire un trait continu.
    private void Trait(Vector3 point, Color couleur, int rayonTrait)
    {
        float taille = rayonTrait * tailleParPixel;
        // La pointe a bougé depuis la dernière image : des points tout le long, pour un trait sans trous.
        bool suite = Time.time - dernierTemps < 0.1f;
        int nombre = suite ? Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(dernierPoint, point) / ecartPoints), 1, 50) : 1;
        for (int i = 1; i <= nombre; i++)
            Poser(suite ? Vector3.Lerp(dernierPoint, point, i / (float)nombre) : point, couleur, 1f, taille);
        dernierPoint = point;
        dernierTemps = Time.time;
    }

    // Le point est-il sur le dessus du livre (côté pages), à moins de "tolerance" ? Si oui : le point posé à plat sur les pages.
    private bool SurLesPages(Vector3 position, float tolerance, out Vector3 point)
    {
        point = default;
        Transform livre = boite.transform;
        Vector3 local = livre.InverseTransformPoint(position) - boite.center;
        Vector3 demi = boite.size * 0.5f;
        if (Mathf.Abs(local.x) > demi.x || Mathf.Abs(local.z) > demi.z)
            return false;
        float hauteur = (local.y - demi.y) * livre.lossyScale.y; // en vrais mètres, au-dessus de la couverture
        if (hauteur > tolerance || hauteur < -boite.size.y * livre.lossyScale.y)
            return false;
        point = livre.TransformPoint(boite.center + new Vector3(local.x, demi.y + audessus, local.z));
        return true;
    }

    // Pose une tache (une particule) à cet endroit. Unity l'efface tout seul au bout de "duree" : pas besoin d'Update.
    private void Poser(Vector3 point, Color couleur, float opacite, float taille)
    {
        couleur.a = opacite;
        var parametres = new ParticleSystem.EmitParams
        {
            position = marques.transform.InverseTransformPoint(point),
            startColor = couleur,
            startSize = taille / marques.transform.lossyScale.x, // le livre est mis à l'échelle : on compte en vrais mètres
            startLifetime = duree,
            velocity = Vector3.zero,
            rotation = Random.Range(0f, 360f),
            applyShapeToPosition = false,
        };
        marques.Emit(parametres, 1);
    }

    // Appelé une fois par Awake : fabrique le système de particules des taches.
    // Des taches rondes, à plat sur les pages (pas tournées vers le joueur), qui suivent le livre et s'effacent en fondu.
    private void CreerParticules()
    {
        GameObject objet = new GameObject("Marques (tag et crayon)");
        objet.SetActive(false);
        objet.transform.SetParent(transform, false);
        objet.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // les taches couchées sur les pages (le haut du livre = son axe y)
        marques = objet.AddComponent<ParticleSystem>();
        marques.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var reglages = marques.main;
        reglages.playOnAwake = false;
        reglages.loop = false;
        reglages.simulationSpace = ParticleSystemSimulationSpace.Local; // elles bougent avec le livre
        reglages.scalingMode = ParticleSystemScalingMode.Hierarchy;     // positions et tailles dans le repère du livre
        reglages.startSpeed = 0f;
        reglages.gravityModifier = 0f;
        reglages.maxParticles = 4000;

        var emission = marques.emission;
        emission.enabled = false;
        var forme = marques.shape;
        forme.enabled = false;

        // Le fondu : pleine couleur au départ, invisible au bout de "duree".
        var fondu = marques.colorOverLifetime;
        fondu.enabled = true;
        var degrade = new Gradient();
        degrade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                        new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        fondu.color = degrade;

        // Une tache ronde aux bords doux.
        rond = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                float d = new Vector2(x - 15.5f, y - 15.5f).magnitude / 15.5f;
                rond.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * 3f)));
            }
        rond.Apply();
        matiere = new Material(Shader.Find("Sprites/Default")) { mainTexture = rond }; // transparence, visible des deux côtés

        var rendu = objet.GetComponent<ParticleSystemRenderer>();
        rendu.sharedMaterial = matiere;
        rendu.renderMode = ParticleSystemRenderMode.Billboard;
        rendu.alignment = ParticleSystemRenderSpace.Local; // à plat, dans le plan du système (pas face à la caméra)
        rendu.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rendu.receiveShadows = false;

        objet.SetActive(true);
        marques.Play();
    }
}
