using UnityEngine;
using UnityEngine.InputSystem;

// FONCTIONNALITÉ : les figures communes. Pendant le vol, on appuie sur le bouton B (manette droite),
// et c'est le joystick gauche qui choisit la figure : à droite = salto, en bas = toupie, à gauche = rebond,
// en haut = fusée, joystick au milieu (B seul) = plongeon. Les mêmes pour les trois cerfs-volants :
//  - le salto  : il s'envole d'un coup vers le haut et fait un tour complet vers l'avant ;
//  - la toupie : il monte un peu et tourne 2 fois sur lui-même, à plat, comme une hélice ;
//  - le rebond : il fait 3 petits bonds vers le haut, en hochant la tête ;
//  - la fusée  : il file tout droit vers le haut (plus haut que le salto) en vrillant sur lui-même, puis redescend ;
//  - le plongeon : il pique du nez et descend un peu, puis remonte en flèche plus haut que son départ, et revient à sa place.
// Aucune figure ne l'emmène sur les côtés : il monte, il tourne, mais il reste au même endroit du ciel.
// Avec des étoiles et le son de clochettes (les mêmes que pendant la découpe, voir EtoilesFinEtape).
// (Les figures de chaque animal se font toutes seules quand les 5 oiseaux s'envolent : voir FigureAnimal.)
// À mettre sur "PieceDecoupee", avec VolCerfVolant.
// Comment ça marche : VolCerfVolant place le cerf-volant à chaque image. Nous, on AJOUTE la figure par-dessus,
// après lui (LateUpdate), et on l'ENLÈVE au début de l'image suivante, avant lui (Update) : il ne voit jamais la figure,
// donc son calcul du vol n'est pas dérangé.
[DefaultExecutionOrder(-100)] // notre Update passe avant celui de VolCerfVolant (pour enlever la figure avant son calcul)
[RequireComponent(typeof(VolCerfVolant))]
public class FiguresBoutonB : MonoBehaviour
{
    [SerializeField] private float duree = 1.2f;            // une figure dure 1,2 seconde
    private float dureeFigure = 1.2f;                        // la durée de la figure en cours (plus longue pour le décollage)
    [SerializeField] private float hauteur = 1f;            // le salto monte de 1 m (la toupie et les bonds du rebond : la moitié)
    [SerializeField] private AudioClip sonFigure;           // le son de clochettes (SonEtoiles.wav)
    [SerializeField, Range(0f, 1f)] private float volume = 0.6f;
    [SerializeField] private int nombreEtoiles = 8;         // combien d'étoiles jaillissent au départ
    [SerializeField] private float tempsEntreEtoiles = 0.12f; // pendant la figure : une étoile de plus toutes les 0,12 s (la traînée)
    [SerializeField] private float tailleEtoiles = 0.12f;   // plus grosses que pour la découpe : le cerf-volant est loin
    [SerializeField] private float vitesseEtoiles = 1.5f;   // à quelle vitesse elles s'envolent (mètres par seconde)

    // Vrai pendant la figure (FigureAnimal attend qu'elle soit finie avant de lancer la sienne).
    public bool EnCours => temps >= 0f;
    public int FiguresFaites { get; private set; } // combien de figures depuis le début (AideFigures se cache après la 1re)
    // Prévient qu'une figure vient d'être faite avec le bouton B (AideFigures s'y abonne au lieu de regarder FiguresFaites à chaque image).
    public event System.Action FigureFaite;

    private VolCerfVolant vol;
    private FigureAnimal figureAnimal; // l'autre figure (celle de l'animal), s'il y en a une : jamais les deux en même temps
    private InputAction boutonB;       // le bouton B de la manette droite
    private InputAction joystick;      // le joystick de la manette gauche (choisit la figure)
    private ParticleSystem etoiles;
    private AudioSource hautParleur;
    private int numero;                // quelle figure : 0 = salto, 1 = toupie, 2 = rebond, 3 = fusée, 4 = plongeon
    private float temps = -1f;         // depuis combien de temps la figure dure (-1 = pas de figure en cours)
    private float prochaineEtoile;     // le moment de la prochaine étoile de la traînée
    private Vector3 decalage;          // ce qu'on a ajouté à sa position à l'image d'avant
    private Quaternion tour = Quaternion.identity; // ce qu'on a ajouté à sa rotation à l'image d'avant

    // Appelé une fois au début : on retient les autres scripts, et on fabrique les étoiles et le haut-parleur des figures.
    private void Start()
    {
        vol = GetComponent<VolCerfVolant>();
        figureAnimal = GetComponent<FigureAnimal>();

        // Les étoiles et le son, rangés à côté du cerf-volant (pas dedans : les étoiles ne tournent pas avec lui).
        GameObject objet = new GameObject("EtoilesFigure");
        objet.transform.SetParent(transform.parent, false);
        etoiles = EtoilesFinEtape.CreerEtoiles(objet, vitesseEtoiles, tailleEtoiles, new Color(1f, 0.85f, 0.2f), Color.white);
        hautParleur = objet.AddComponent<AudioSource>();
        hautParleur.playOnAwake = false; // (son "2D" par défaut : on l'entend bien même si le cerf-volant est loin)
    }

    // Quand le script s'allume : on commence à écouter le bouton B et le joystick gauche.
    private void OnEnable()
    {
        // "{SecondaryButton}" = le 2e bouton de la manette : B sur la manette droite d'un Quest.
        boutonB = new InputAction(binding: "<XRController>{RightHand}/{SecondaryButton}");
        boutonB.Enable();
        // "{Primary2DAxis}" = le joystick : celui de la manette gauche.
        joystick = new InputAction(type: InputActionType.Value, binding: "<XRController>{LeftHand}/{Primary2DAxis}");
        joystick.Enable();
    }

    // Quand le script s'éteint (ou que le cerf-volant est caché) : on arrête d'écouter la manette, et la figure en cours est coupée.
    private void OnDisable()
    {
        boutonB.Dispose(); // on arrête d'écouter le bouton
        joystick.Dispose();
        temps = -1f;       // figure coupée net : rien à enlever à la prochaine apparition
        decalage = Vector3.zero;
        tour = Quaternion.identity;
    }

    // Reste en Update : la figure ajoutée à l'image d'avant doit être enlevée à chaque image, AVANT le calcul de VolCerfVolant
    // (c'est l'ordre -100 qui le garantit ; un event ne peut pas garantir cet ordre).
    // Avant VolCerfVolant : on enlève la figure de l'image d'avant, et on regarde le bouton.
    private void Update()
    {
        transform.position -= decalage;
        transform.rotation *= Quaternion.Inverse(tour);
        decalage = Vector3.zero;
        tour = Quaternion.identity;

        // Bouton B : une figure démarre, seulement s'il vole (pas tombé) et qu'aucune figure n'est déjà en cours.
        bool autreFigure = figureAnimal != null && figureAnimal.EnCours;
        if (temps < 0f && !autreFigure && boutonB.WasPressedThisFrame() && vol.EnVol && !vol.Tombe)
        {
            LancerFigure(Choisir(joystick.ReadValue<Vector2>()));
            FiguresFaites++;
            FigureFaite?.Invoke(); // "?." : seulement si quelqu'un écoute
        }
    }

    // Démarre une figure (0 = salto, 1 = toupie, 2 = rebond, 3 = fusée, 4 = plongeon), avec ses étoiles et son son.
    // Appelé par Update quand on appuie sur B.
    // "lenteur" : 2 = la figure dure deux fois plus longtemps que d'habitude.
    public void LancerFigure(int figure, float lenteur = 1f)
    {
        numero = figure;
        dureeFigure = duree * lenteur;
        temps = 0f;
        etoiles.transform.position = transform.position;
        etoiles.Emit(nombreEtoiles);
        if (sonFigure != null)
            hautParleur.PlayOneShot(sonFigure, volume);
    }

    // Le joystick gauche choisit : à droite = salto (0), en bas = toupie (1), à gauche = rebond (2), en haut = fusée (3).
    // Au milieu (B seul) : le plongeon (4). Appelé par Update au moment où on appuie sur B.
    private int Choisir(Vector2 direction)
    {
        if (direction.magnitude < 0.5f)
            return 4;
        if (Mathf.Abs(direction.y) > Mathf.Abs(direction.x))
            return direction.y > 0f ? 3 : 1;
        return direction.x > 0f ? 0 : 2;
    }

    // Reste en LateUpdate : pendant une figure, on déplace et on tourne le cerf-volant à chaque image, APRÈS le calcul de VolCerfVolant.
    // Après VolCerfVolant : on ajoute la figure par-dessus sa position et sa rotation.
    private void LateUpdate()
    {
        if (temps < 0f)
            return; // pas de figure en cours

        temps += Time.deltaTime;
        if (temps >= dureeFigure || !vol.EnVol || vol.Tombe)
        {
            temps = -1f; // finie (ou il est tombé / on a lâché les poignées) : il reprend son vol normal
            return;
        }
        float t = temps / dureeFigure;         // de 0 (début) à 1 (fin)
        float bosse = Mathf.Sin(t * Mathf.PI); // monte de 0 à 1 puis redescend à 0 : rien au début, le plus fort au milieu, rien à la fin
        float doux = Mathf.SmoothStep(0f, 1f, t); // va de 0 à 1 comme "t", mais doucement au départ et à l'arrivée

        // Dans son repère à lui : "right" = le long de ses ailes, "up" = vers sa tête, "forward" = à travers le tissu.
        if (numero == 0)
        {
            // Le salto : il monte de "hauteur" puis redescend, en faisant un tour complet (360°) autour de ses ailes.
            decalage = Vector3.up * (hauteur * bosse);
            tour = Quaternion.AngleAxis(360f * doux, Vector3.right);
        }
        else if (numero == 1)
        {
            // La toupie : il monte un peu et fait 2 tours (720°) à plat, comme une hélice.
            decalage = Vector3.up * (hauteur * 0.5f * bosse);
            tour = Quaternion.AngleAxis(720f * doux, Vector3.forward);
        }
        else if (numero == 2)
        {
            // Le rebond : 3 petits bonds vers le haut ("Abs" garde la bosse du sinus toujours vers le haut : ça fait 3 bosses),
            // en hochant la tête d'avant en arrière à chaque bond (20° au plus fort).
            decalage = Vector3.up * (hauteur * 0.5f * Mathf.Abs(Mathf.Sin(t * Mathf.PI * 3f)));
            tour = Quaternion.AngleAxis(20f * Mathf.Sin(t * Mathf.PI * 6f) * bosse, Vector3.right);
        }
        else if (numero == 3)
        {
            // La fusée : il file vers le haut (1,5 fois la hauteur du salto) et redescend,
            // en vrillant 2 fois sur lui-même autour de son axe tête-queue, comme une fusée.
            decalage = Vector3.up * (hauteur * 1.5f * bosse);
            tour = Quaternion.AngleAxis(720f * doux, Vector3.up);
        }
        else
        {
            // Le plongeon : 1re moitié, il pique du nez et descend un peu ; 2e moitié, il remonte en flèche, le nez en l'air,
            // plus haut que son point de départ, puis revient à sa place. (Haut et bas seulement, jamais sur les côtés.)
            float vague = Mathf.Sin(t * Mathf.PI * 2f); // descend (0 à 0,5) puis remonte (0,5 à 1)
            decalage = Vector3.up * (hauteur * (vague > 0f ? -0.4f : 0.8f) * Mathf.Abs(vague));
            tour = Quaternion.AngleAxis(45f * vague, Vector3.right);
        }

        transform.position += decalage;
        transform.rotation *= tour;

        // Une petite traînée d'étoiles le suit pendant la figure (une étoile de temps en temps, pas à chaque image).
        if (Time.time >= prochaineEtoile)
        {
            prochaineEtoile = Time.time + tempsEntreEtoiles;
            etoiles.transform.position = transform.position;
            etoiles.Emit(1);
        }
    }
}
