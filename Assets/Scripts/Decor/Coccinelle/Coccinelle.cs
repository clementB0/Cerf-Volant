using System.Collections.Generic;
using UnityEngine;

// Fait marcher la coccinelle sur l’établi et traduit les gestes du joueur en réactions visibles.
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
public class Coccinelle : MonoBehaviour
{
    public enum ModeInteraction { SuivreAtelier, Libre, Promenade, Spray, Crayon }

    [Header("Déplacement sur la table")]
    [SerializeField, Min(0f)] private float vitesse = 0.12f;
    [Tooltip("Demi-largeur et demi-profondeur autour de la position de départ, en mètres.")]
    [SerializeField] private Vector2 zone = new Vector2(0.24f, 0.22f);
    [SerializeField, Min(0f)] private float margeObstacles = 0.012f;
    [SerializeField] private LayerMask obstacles = ~0;
    [SerializeField] private Collider plateau;

    [Header("Animation de marche")]
    [Tooltip("Pivots orientés comme le corps, par paire gauche puis droite, de l’avant vers l’arrière.")]
    [SerializeField] private Transform[] pattes = System.Array.Empty<Transform>();

    [Header("Interactions")]
    [SerializeField] private ModeInteraction mode = ModeInteraction.SuivreAtelier;
    [SerializeField] private TransitionDecoupePeinture debutPeinture;
    [SerializeField] private TransitionPeintureMontage finPeinture;
    [SerializeField] private Renderer carapace;
    [Tooltip("Origine des gestes suivis dans le rig XR.")]
    [SerializeField] private Transform[] mains = System.Array.Empty<Transform>();

    [Header("Animation d’écrasement")]
    [SerializeField] private Transform visuel;
    [SerializeField] private bool coupAutorise = true;
    [SerializeField] private AudioClip sonCoup;
    [SerializeField, Min(0.05f)] private float vitesseCoup = 0.75f;
    [SerializeField, Min(0.005f)] private float rayonMain = 0.045f;
    [SerializeField, Min(0.1f)] private float dureeRebond = 0.7f;
    [Tooltip("Hauteur relative du corps au fil de l’animation. Une valeur supérieure à 1 donne le rebond.")]
    [SerializeField] private AnimationCurve hauteurRebond = new AnimationCurve(
        new Keyframe(0f, 1f), new Keyframe(0.10f, 0.12f), new Keyframe(0.28f, 0.12f),
        new Keyframe(0.56f, 1.36f), new Keyframe(0.75f, 0.83f), new Keyframe(1f, 1f));

    private static readonly int TextureCarapace = Shader.PropertyToID("_BaseColor");
    private static readonly HashSet<Coccinelle> Actives = new HashSet<Coccinelle>();
    private static readonly float[] Virages = { 0f, 45f, -45f, 90f, -90f, 135f, -135f, 180f };
    private BoxCollider corps;
    private Rigidbody deplacement;
    private Vector3 origine;
    private Vector3 direction;
    private float prochainVirage;
    private Vector3 echelleVisuelle;
    private Quaternion rotationVisuelle;
    private Vector3[] positionsPrecedentes;
    private bool[] suiviMain;
    private float debutRebond = float.NegativeInfinity;
    private Texture2D textureColoree;
    private Color[] pixelsOriginaux;
    private Color[] pixelsColores;
    private Color? derniereCouleur;
    private MaterialPropertyBlock proprietes;
    private bool avance;
    private float cyclePas;
    private float amplitudePas;

    // Vrai pendant l'animation d'écrasement (elle ne marche pas et ne peut pas être écrasée une 2e fois).
    private bool EnRebond => Time.time - debutRebond < dureeRebond;

    // À quoi la coccinelle réagit en ce moment : en mode SuivreAtelier, ça dépend de l'étape du jeu (spray, crayon, ou rien).
    private ModeInteraction ModeActuel
    {
        get
        {
            if (mode != ModeInteraction.SuivreAtelier)
                return mode;
            if (finPeinture != null && finPeinture.DessinEnCours)
                return ModeInteraction.Crayon;
            if (debutPeinture != null && debutPeinture.BombesDisponibles &&
                (finPeinture == null || !finPeinture.PeintureTerminee))
                return ModeInteraction.Spray;
            return ModeInteraction.Promenade;
        }
    }

    // Au tout début : on retient le corps, la place de départ, la direction, et la forme normale du visuel.
    private void Awake()
    {
        corps = GetComponent<BoxCollider>();
        deplacement = GetComponent<Rigidbody>();
        origine = transform.localPosition;
        direction = transform.forward;
        if (visuel != null)
        {
            echelleVisuelle = visuel.localScale;
            rotationVisuelle = visuel.localRotation;
        }
        positionsPrecedentes = new Vector3[mains.Length];
        suiviMain = new bool[mains.Length];
    }

    // Quand le script s'allume : la coccinelle rejoint la liste de celles que le crayon peut toucher.
    private void OnEnable() => Actives.Add(this);

    // Quand le script s'éteint : elle quitte la liste, et tout revient au repos (pattes, forme, suivi des mains).
    private void OnDisable()
    {
        Actives.Remove(this);
        debutRebond = float.NegativeInfinity;
        avance = false;
        amplitudePas = 0f;
        cyclePas = 0f;
        PoserPattes();
        if (suiviMain != null)
            System.Array.Clear(suiviMain, 0, suiviMain.Length);
        if (visuel != null)
        {
            visuel.localScale = echelleVisuelle;
            visuel.localRotation = rotationVisuelle;
        }
    }

    // Quand elle est détruite : on détruit la copie colorée de sa texture.
    private void OnDestroy()
    {
        if (textureColoree != null)
            Destroy(textureColoree);
    }

    // À chaque pas de physique : elle avance d'un petit pas, en tournant si le chemin est bloqué ou sort de sa zone.
    // Reste en FixedUpdate : c'est le déplacement physique de la coccinelle, elle marche en continu.
    private void FixedUpdate()
    {
        avance = false;
        if (EnRebond || vitesse <= 0f)
            return;

        if (Time.time >= prochainVirage)
        {
            direction = Quaternion.Euler(0f, Random.Range(-45f, 45f), 0f) * direction;
            prochainVirage = Time.time + Random.Range(0.7f, 1.6f);
        }

        // On essaie d’abord de continuer tout droit. Chaque détour doit rester sur la table
        // et laisser assez de place au corps entier, y compris quand il tourne.
        foreach (float virage in Virages)
        {
            Vector3 candidate = Quaternion.Euler(0f, virage, 0f) * direction;
            float pas = vitesse * Time.fixedDeltaTime;
            Vector3 arrivee = deplacement.position + candidate * pas;
            Vector3 locale = transform.parent != null ? transform.parent.InverseTransformPoint(arrivee) : arrivee;
            Vector3 ecart = locale - origine;
            if (Mathf.Abs(ecart.x) > zone.x || Mathf.Abs(ecart.z) > zone.y || PassageBloque(candidate, pas))
                continue;

            direction = candidate;
            avance = true;
            // Un cycle correspond à quatre centimètres parcourus. Si aucun passage
            // n’est libre, le cycle s’arrête avec le déplacement.
            cyclePas = Mathf.Repeat(cyclePas + pas * (2f * Mathf.PI / 0.04f), 2f * Mathf.PI);
            deplacement.MovePosition(arrivee);
            deplacement.MoveRotation(Quaternion.RotateTowards(deplacement.rotation,
                Quaternion.LookRotation(direction), 540f * Time.fixedDeltaTime));
            break;
        }
    }

    // Appelé par FixedUpdate pour chaque direction essayée : vrai si un obstacle empêche d'avancer de "pas" mètres vers "vers".
    private bool PassageBloque(Vector3 vers, float pas)
    {
        // L’enveloppe carrée couvre aussi le corps en plein virage. Son bas passe au-dessus du support.
        Vector3 taille = Vector3.Scale(corps.size, transform.lossyScale);
        float demiLargeur = new Vector2(taille.x, taille.z).magnitude * 0.5f + margeObstacles;
        Vector3 demiTaille = new Vector3(demiLargeur, taille.y * 0.5f, demiLargeur);
        Vector3 centre = transform.TransformPoint(corps.center);
        foreach (Collider obstacle in Physics.OverlapBox(centre + vers * pas, demiTaille,
                     Quaternion.identity, obstacles, QueryTriggerInteraction.Ignore))
        {
            if (obstacle == corps || obstacle == plateau)
                continue;

            // Si un objet vient d’être posé contre elle, elle peut s’en dégager en s’en éloignant.
            Vector3 bord = obstacle is MeshCollider maillage && !maillage.convex
                ? obstacle.bounds.ClosestPoint(centre)
                : obstacle.ClosestPoint(centre);
            Vector3 versObstacle = Vector3.ProjectOnPlane(bord - centre, Vector3.up);
            if (versObstacle.sqrMagnitude < 0.000001f)
                versObstacle = Vector3.ProjectOnPlane(obstacle.bounds.center - centre, Vector3.up);
            if (Vector3.Dot(vers, versObstacle) >= 0f)
                return true;
        }

        // Le balayage couvre les objets fins qu’un pas rapide pourrait traverser.
        foreach (RaycastHit contact in Physics.BoxCastAll(centre, demiTaille, vers, Quaternion.identity,
                     pas, obstacles, QueryTriggerInteraction.Ignore))
        {
            if (contact.collider != corps && contact.collider != plateau && contact.distance > 0f)
                return true;
        }
        return false;
    }

    // Appelé par PeintureAuSpray quand le jet de peinture la touche : elle prend la couleur (si c'est l'étape peinture).
    public void RecevoirSpray(Color couleur)
    {
        ModeInteraction actuel = ModeActuel;
        if (isActiveAndEnabled && (actuel == ModeInteraction.Spray || actuel == ModeInteraction.Libre))
            Colorer(couleur);
    }

    // Appelé par CrayonDessin à chaque image : rend la coccinelle que la pointe du crayon touche (ou null).
    // Le crayon compare cette distance à celle du papier afin que seul le contact le plus proche réagisse.
    public static Coccinelle ContactCrayon(Vector3 pointe, float tolerance, float distanceMax)
    {
        Coccinelle cible = null;
        float limite = Mathf.Min(tolerance * tolerance, distanceMax);
        foreach (Coccinelle insecte in Actives)
        {
            ModeInteraction actuel = insecte.ModeActuel;
            if (actuel != ModeInteraction.Crayon && actuel != ModeInteraction.Libre)
                continue;
            float distance = (insecte.corps.ClosestPoint(pointe) - pointe).sqrMagnitude;
            if (distance > limite)
                continue;
            limite = distance;
            cible = insecte;
        }
        return cible;
    }

    // Appelé par CrayonDessin quand la pointe du crayon la touche : elle prend la couleur de la mine.
    public void RecevoirCrayon(Color couleur) => Colorer(couleur);

    // Appelé par RecevoirSpray et RecevoirCrayon : repeint les parties rouges de la carapace dans cette couleur.
    private void Colorer(Color couleur)
    {
        if (carapace == null || derniereCouleur == couleur)
            return;

        // La carte de rugosité reste sur le matériau partagé. Seule cette instance reçoit
        // une copie de sa couleur de base ; les points foncés et les zones neutres sont préservés.
        if (textureColoree == null)
        {
            var source = carapace.sharedMaterial.GetTexture(TextureCarapace) as Texture2D;
            Debug.Assert(source != null && source.isReadable, "La couleur de base de la coccinelle doit être lisible.", this);
            if (source == null || !source.isReadable)
                return;

            int mip = 0;
            while (mip + 1 < source.mipmapCount && (Mathf.Max(source.width, source.height) >> mip) > 256)
                mip++;
            pixelsOriginaux = source.GetPixels(mip);
            pixelsColores = new Color[pixelsOriginaux.Length];
            textureColoree = new Texture2D(Mathf.Max(1, source.width >> mip),
                                          Mathf.Max(1, source.height >> mip), TextureFormat.RGBA32, true);
            textureColoree.wrapMode = source.wrapMode;
            proprietes = new MaterialPropertyBlock();
        }

        for (int i = 0; i < pixelsOriginaux.Length; i++)
        {
            Color pixel = pixelsOriginaux[i];
            float rouge = pixel.r - Mathf.Max(pixel.g, pixel.b);
            Color resultat = Color.Lerp(pixel, couleur * pixel.r, Mathf.SmoothStep(0f, 1f, rouge * 4f));
            resultat.a = pixel.a;
            pixelsColores[i] = resultat;
        }
        textureColoree.SetPixels(pixelsColores);
        textureColoree.Apply();
        carapace.GetPropertyBlock(proprietes);
        proprietes.SetTexture(TextureCarapace, textureColoree);
        carapace.SetPropertyBlock(proprietes);
        derniereCouleur = couleur;
    }

    // À chaque image : regarde si une main vient de taper dessus, anime les pattes, et joue l'écrasement / le rebond.
    // Reste en LateUpdate : il faut suivre le geste des mains image par image, et les pattes bougent tant qu'elle marche.
    private void LateUpdate()
    {
        // Le trajet complet entre deux images détecte aussi un geste rapide qui traverse le corps.
        for (int i = 0; i < mains.Length; i++)
        {
            Transform main = mains[i];
            if (main == null || !main.gameObject.activeInHierarchy)
            {
                suiviMain[i] = false;
                continue;
            }
            Vector3 position = main.position;
            if (suiviMain[i] && coupAutorise && !EnRebond)
            {
                Vector3 depart = positionsPrecedentes[i];
                Vector3 geste = position - depart;
                if (geste.y < -vitesseCoup * Time.deltaTime && geste.sqrMagnitude < 0.35f * 0.35f)
                {
                    Vector3 centre = corps.bounds.center;
                    float fraction = Mathf.Clamp01(Vector3.Dot(centre - depart, geste) / geste.sqrMagnitude);
                    Vector3 proche = depart + geste * fraction;
                    if ((corps.ClosestPoint(proche) - proche).sqrMagnitude <= rayonMain * rayonMain)
                        Ecraser();
                }
            }
            positionsPrecedentes[i] = position;
            suiviMain[i] = true;
        }

        amplitudePas = Mathf.MoveTowards(amplitudePas, avance && !EnRebond ? 1f : 0f, Time.deltaTime * 14f);
        PoserPattes();

        if (visuel == null)
            return;

        // Le pivot est au niveau des pattes : le corps s’élargit à ras du sol puis rebondit.
        float temps = Mathf.Clamp01((Time.time - debutRebond) / dureeRebond);
        float hauteur = Mathf.Max(0.05f, hauteurRebond.Evaluate(temps));
        float largeur = 1f + (1f - hauteur) * 0.55f;
        visuel.localScale = Vector3.Scale(echelleVisuelle, new Vector3(largeur, hauteur, largeur));
        visuel.localRotation = rotationVisuelle * Quaternion.Euler(0f, 0f,
            Mathf.Sin(temps * Mathf.PI * 7f) * Mathf.Sin(temps * Mathf.PI) * 13f);
    }

    // Appelé par LateUpdate à chaque image (et par OnDisable pour les remettre au repos).
    // Trois pattes soutiennent le corps pendant que les trois autres avancent.
    // Les pivots ont une pose de repos sans rotation, définie dans le prefab.
    private void PoserPattes()
    {
        for (int i = 0; i < pattes.Length; i++)
        {
            if (pattes[i] == null)
                continue;
            int cote = i % 2;
            float miroir = cote == 0 ? -1f : 1f;
            float phase = cyclePas + ((i / 2 + cote) % 2) * Mathf.PI;
            float balancement = Mathf.Sin(phase) * 24f;
            float levee = Mathf.Max(0f, Mathf.Cos(phase)) * 14f;
            pattes[i].localRotation = Quaternion.Euler(0f,
                balancement * amplitudePas * miroir, levee * amplitudePas * miroir);
        }
    }

    // Appelé par LateUpdate quand une main tape dessus (ou par le menu du composant, pour tester) :
    // note l'heure du coup et joue le son. L'animation elle-même est faite par LateUpdate.
    [ContextMenu("Tester le rebond en mode Play")]
    public void Ecraser()
    {
        // Le même garde-fou évite de relancer le son et le rebond pendant l’animation.
        if (Application.isPlaying && isActiveAndEnabled && !EnRebond)
        {
            debutRebond = Time.time;
            if (sonCoup != null)
                AudioSource.PlayClipAtPoint(SonAjuste.SansSilence(sonCoup), transform.position, 0.8f); // sans le silence du début : pile avec l'écrasement
        }
    }

    // Dans l'éditeur seulement, quand la coccinelle est sélectionnée : dessine en jaune la zone où elle a le droit de marcher.
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        if (transform.parent != null)
            Gizmos.matrix = transform.parent.localToWorldMatrix;
        Gizmos.DrawWireCube(Application.isPlaying ? origine : transform.localPosition,
                            new Vector3(zone.x * 2f, 0.002f, zone.y * 2f));
        Gizmos.matrix = Matrix4x4.identity;
    }
}
