
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// FONCTIONNALITÉ : le vol du cerf-volant. Quand les deux cordes sont accrochées et les deux poignées tenues,
// il faut lever vite les deux poignées : il décolle, puis vole au bout du fil (le vent le porte, les mains le dirigent).
// À mettre sur "PieceDecoupee". Ce script est éteint jusqu'à la fin de la peinture (c'est la scène qui l'allume).
public class VolCerfVolant : MonoBehaviour
{
    [Header("Poignées et cordes")]
    [SerializeField] private XRGrabInteractable poigneeGauche;
    [SerializeField] private XRGrabInteractable poigneeDroite;
    [SerializeField] private Transform boutCordeGauche;
    [SerializeField] private Transform boutCordeDroite;

    [Header("Paramètres du vol")]
    [SerializeField] private float longueurFil = 4f;
    [SerializeField] private Vector3 directionDuVent = Vector3.forward;
    [SerializeField] private float vitesseDuVent = 6f;
    [SerializeField] private float rafales = 0.4f;

    [Header("Portance")]
    [SerializeField] private float portanceMainsBasses = 4f;   // mains basses : il descend nettement
    [SerializeField] private float portanceMainsHautes = 13f;  // mains hautes : il monte nettement
    [SerializeField] private float frottement = 1f;
    [SerializeField] private float resistance = 3.5f;            // l'air freine ses mouvements : plus grand = il se déplace plus lentement, plus lourdement (0 = pas de frein)
    [SerializeField, Range(0f, 1f)] private float resistanceDescente = 0.85f; // quand il descend (bras qui baissent), 15 % de frein en moins : il suit un peu mieux
    [SerializeField] private float angleDAttaque = 20f;

    [Header("Direction")]
    [SerializeField] private float angleDeVirageMax = 60f;
    [SerializeField] private float sensibiliteVirage = 1.6f;      // plus grand = il tourne avec moins d'écart de hauteur entre les mains (1 = pente des mains telle quelle)
    [SerializeField] private float lissageVirage = 0.7f;          // il met environ 0,7 s à suivre un changement gauche/droite des mains (0 = tout de suite)
    [SerializeField] private float inertieMains = 0.8f;           // il met environ 0,8 s à suivre un déplacement des mains (0 = il copie les mains tout de suite)
    [SerializeField] private float amplitudeHauteurMains = 0.3f;  // de mains basses à mains hautes en 30 cm de mouvement (plus grand = le haut/bas réagit moins aux petits gestes)

    [Header("Sol et chute")]
    [SerializeField] private float hauteurDuSol = 0.3f;
    [SerializeField] private float dureeChute = 3f;        // il reste au moins 3 s au sol avant de pouvoir repartir
    [SerializeField] private float vitesseRelance = 0.7f;  // pour repartir : lever les deux poignées en même temps, à plus de 0,7 m/s

    [Header("Vibrations VR")]
    [SerializeField] private bool activerVibrations = true;

    [SerializeField, Range(0f, 1f)]
    private float intensiteVibration = 0.15f;

    [SerializeField, Min(0.01f)]
    private float dureeVibration = 0.08f;

    [SerializeField, Min(0.01f)]
    private float intervalleVibration = 0.1f;

    // Informations accessibles aux autres scripts
    public bool EnVol { get; private set; }
    public Vector3 Vent { get; private set; }
    public Vector3 VentApparent { get; private set; }
    // Poignées lâchées (RetourPoignees) : il tombe et reste au sol jusqu'à ce que le joueur le relance (en levant les deux poignées).
    public bool Tombe => aTerre;
    // Il est tombé depuis assez longtemps : il attend que le joueur lève les deux poignées (MessageRelance affiche "Vite !").
    public bool AttendRelance => aTerre && Time.time >= finDeChute;
    // Le tout premier envol : cordes accrochées et poignées tenues, il attend que le joueur le relève (même geste qu'après une chute).
    // Tant qu'il n'est pas relevé, il reste posé (EnVol reste faux) et MessageRelance affiche "Vite !".
    public bool AttendPremierEnvol { get; private set; }

    // Prévient les autres scripts quand EnVol, Tombe, AttendRelance ou AttendPremierEnvol vient de changer :
    // ils s'y abonnent (MessageRelance, AideFigures, RetourPoignees...) au lieu de regarder ces valeurs à chaque image.
    public event System.Action EtatChange;
    // L'état annoncé la dernière fois : on ne prévient que s'il a changé depuis.
    private bool ancienEnVol, ancienTombe, ancienAttendRelance, ancienAttendPremierEnvol;
    private bool premierEnvolFait;
    [SerializeField] private float dureeDecollage = 3f;    // pendant les 3 premières secondes du premier vol...
    [SerializeField] private float vitesseDecollage = 1.2f; // ... il ne va pas plus vite que 1,2 m/s : il monte en douceur
    private float finDecollage;
    // Les deux bouts de corde ont été accrochés au cerf-volant (BoutDeCorde les détruit en s'accrochant). Lu par PoigneesApresCordes.
    public bool CordesAccrochees => boutCordeGauche == null && boutCordeDroite == null;

    private bool aTerre;
    private float finDeChute;
    private float pencheLisse;           // la pente des mains, lissée (gauche/droite moins direct)
    private Vector3 milieuLisse;         // le milieu des deux mains, suivi avec un peu de retard (voir inertieMains)
    private float ancienneHauteurGauche; // la hauteur des poignées à l'image d'avant (pour savoir si elles montent)
    private float ancienneHauteurDroite;
    private float prochaineVibration;

    private XRGrabInteractable prise;
    private Rigidbody corps;
    private Vector3 vitesse;

    private bool cordeGaucheValidee;
    private bool cordeDroiteValidee;
    private bool assemblageAnnonce;

    // Appelé une fois, quand le script s'allume pour la première fois (à la fin de la peinture) :
    // on retient ce qui sert à attraper le cerf-volant et son Rigidbody.
    private void Start()
    {
        prise = GetComponent<XRGrabInteractable>();
        corps = GetComponent<Rigidbody>();
    }

    // Appelé par RetourPoignees quand une poignée est lâchée : le cerf-volant tombe
    public void Tomber()
    {
        aTerre = true;
        finDeChute = Time.time + dureeChute;
        PrevenirSiChange();
    }

    // Prévient les abonnés de "EtatChange" si l'état a changé depuis la dernière fois.
    // Appelé à la fin de chaque Update, et aussi par Tomber et OnDisable (qui changent l'état en dehors d'Update).
    private void PrevenirSiChange()
    {
        if (EnVol == ancienEnVol && Tombe == ancienTombe && AttendRelance == ancienAttendRelance && AttendPremierEnvol == ancienAttendPremierEnvol)
            return;
        ancienEnVol = EnVol;
        ancienTombe = Tombe;
        ancienAttendRelance = AttendRelance;
        ancienAttendPremierEnvol = AttendPremierEnvol;
        EtatChange?.Invoke(); // "?." : seulement si quelqu'un écoute
    }

    // Le début du montage : les deux poignées et les deux cordes à accrocher apparaissent, et le vol est prêt.
    // (D'habitude, c'est la fin de la peinture qui le fait, avec ses actions réglées dans l'Inspector.
    //  RaccourciMontage s'en sert pour y aller directement.)
    public void CommencerMontage()
    {
        poigneeGauche.gameObject.SetActive(true);
        poigneeDroite.gameObject.SetActive(true);
        if (boutCordeGauche != null)
            boutCordeGauche.gameObject.SetActive(true);
        if (boutCordeDroite != null)
            boutCordeDroite.gameObject.SetActive(true);
        enabled = true; // ce script est éteint jusqu'au montage
    }

    // Appelé par BoutDeCorde au moment où un bout de corde s'accroche au cerf-volant : on note laquelle des deux cordes c'est.
    internal void ConfirmerConnexion(Transform bout)
    {
        if (bout == boutCordeGauche)
            cordeGaucheValidee = true;
        else if (bout == boutCordeDroite)
            cordeDroiteValidee = true;
    }

    // Levé quand ce script s'allume : c'est le signal "la peinture est finie, le montage commence".
    public event System.Action Allume;

    // Quand le script s'allume (fin de la peinture, par la scène ou par CommencerMontage) : on prévient les autres scripts.
    private void OnEnable()
    {
        Allume?.Invoke(); // "?." : seulement si quelqu'un écoute
    }

    // Quand le script s'éteint (ou que le cerf-volant est caché) : il ne vole plus, et on prévient les autres scripts.
    private void OnDisable()
    {
        EnVol = false;
        PrevenirSiChange();
    }

    // Le geste de relance : les deux poignées montent vite en même temps (plus de "Vitesse Relance" m/s).
    // (À appeler avant que l'Update mette à jour les anciennes hauteurs des poignées.)
    private bool Releve()
    {
        if (Time.deltaTime <= 0f)
            return false;
        float monteeGauche = (poigneeGauche.transform.position.y - ancienneHauteurGauche) / Time.deltaTime;
        float monteeDroite = (poigneeDroite.transform.position.y - ancienneHauteurDroite) / Time.deltaTime;
        return monteeGauche > vitesseRelance && monteeDroite > vitesseRelance;
    }

    // Reste en Update : la physique du vol se calcule à chaque image (vent, fil, position), et le geste de relance
    // compare la hauteur des poignées d'une image à l'autre. (Ce script est éteint jusqu'à la fin de la peinture.)
    // À chaque image : regarde si les cordes sont accrochées et les poignées tenues, gère le décollage, la chute et la relance,
    // puis calcule le vol (étapes 1 à 8). À la fin, prévient les autres scripts si l'état a changé (EtatChange).
    private void Update()
    {
        // Vérifier que les deux cordes sont accrochées
        // et que les deux poignées sont tenues.
        bool cordesAccrochees = CordesAccrochees;

        if (cordesAccrochees && cordeGaucheValidee && cordeDroiteValidee && !assemblageAnnonce)
        {
            assemblageAnnonce = true;
            if (TryGetComponent<EtoilesCordesAccrochees>(out var feedback) && feedback.isActiveAndEnabled)
                feedback.Lancer();
        }

        bool poigneesTenues =
            cordesAccrochees &&
            poigneeGauche.isSelected &&
            poigneeDroite.isSelected;

        // Le premier envol : il faut lever les deux poignées vite en même temps ; il s'envole alors doucement.
        AttendPremierEnvol = poigneesTenues && !premierEnvolFait;
        bool decolle = AttendPremierEnvol && Releve();
        if (decolle)
        {
            premierEnvolFait = true;
            AttendPremierEnvol = false;
            finDecollage = Time.time + dureeDecollage;
        }

        EnVol = poigneesTenues && premierEnvolFait;

        // Empêcher d'attraper le cerf-volant pendant le vol
        prise.enabled = !EnVol;

        // En vol, c'est ce script qui place le cerf-volant à chaque image. Le réglage "Interpolate" de son Rigidbody
        // le ramenait un peu en arrière entre deux images (il rejouait d'anciennes positions) : le vol saccadait. On le coupe.
        if (EnVol && corps != null)
            corps.interpolation = RigidbodyInterpolation.None;

        // La hauteur des poignées, gardée pour l'image suivante (pour savoir si elles montent).
        float hauteurGauche = poigneeGauche.transform.position.y;
        float hauteurDroite = poigneeDroite.transform.position.y;

        if (!EnVol)
        {
            // Tombé (oiseau, ou poignées lâchées : voir RetourPoignees) et personne ne le tient :
            // il continue de tomber jusqu'au sol, au lieu de rester figé en l'air.
            if (aTerre && !prise.isSelected && transform.position.y > hauteurDuSol)
            {
                vitesse += Physics.gravity * Time.deltaTime;
                Vector3 chute = transform.position + vitesse * Time.deltaTime;
                if (chute.y <= hauteurDuSol)
                {
                    chute.y = hauteurDuSol;
                    vitesse = Vector3.zero;
                }
                transform.position = chute;
            }
            else
            {
                vitesse = Vector3.zero;
            }
            ancienneHauteurGauche = hauteurGauche;
            ancienneHauteurDroite = hauteurDroite;
            // Pas en vol : le point d'attache du fil reste sur les mains (prêt pour le prochain décollage).
            milieuLisse = (poigneeGauche.transform.position + poigneeDroite.transform.position) / 2f;
            PrevenirSiChange();
            return;
        }

        // Relance après une chute : les deux poignées montent vite en même temps (le geste de tirer le cerf-volant vers le ciel).
        if (AttendRelance && Releve())
            aTerre = false;
        ancienneHauteurGauche = hauteurGauche;
        ancienneHauteurDroite = hauteurDroite;

        // =========================================
        // VIBRATIONS DES MANETTES
        // =========================================

        if (activerVibrations && !Tombe)
        {
            if (Time.time >= prochaineVibration)
            {
                if (poigneeGauche.firstInteractorSelecting
                    is XRBaseInputInteractor mainGauche)
                {
                    mainGauche.SendHapticImpulse(
                        intensiteVibration,
                        dureeVibration
                    );
                }

                if (poigneeDroite.firstInteractorSelecting
                    is XRBaseInputInteractor mainDroite)
                {
                    mainDroite.SendHapticImpulse(
                        intensiteVibration,
                        dureeVibration
                    );
                }

                prochaineVibration =
                    Time.time + intervalleVibration;
            }
        }

        // =========================================
        // SIMULATION DU VOL
        // =========================================

        float dt = Mathf.Min(Time.deltaTime, 0.03f);

        // Position des deux poignées
        Vector3 gauche = poigneeGauche.transform.position;
        Vector3 droite = poigneeDroite.transform.position;
        Vector3 milieu = (gauche + droite) / 2f;

        // Le fil est accroché à un point qui suit le milieu des mains avec un peu de retard :
        // le cerf-volant ne copie plus chaque petit geste, il a du poids au bout du fil.
        milieuLisse = inertieMains > 0f ? Vector3.Lerp(milieuLisse, milieu, 1f - Mathf.Exp(-dt / inertieMains)) : milieu;
        milieu = milieuLisse;

        // =========================================
        // 1. VENT ET RAFALES
        // =========================================

        float rafale =
            Mathf.PerlinNoise(Time.time * 0.3f, 0f) * 2f - 1f;

        float deviation =
            (Mathf.PerlinNoise(0f, Time.time * 0.2f) * 2f - 1f) * 15f;

        Vent =
            Quaternion.AngleAxis(deviation, Vector3.up) *
            directionDuVent.normalized *
            vitesseDuVent *
            (1f + rafale * rafales);

        // =========================================
        // 2. DIRECTION DU FIL
        // =========================================

        Vector3 fil = transform.position - milieu;

        fil = fil.magnitude > 0.01f
            ? fil.normalized
            : Vent.normalized;

        fil.y = Mathf.Max(fil.y, 0.3f);
        fil.Normalize();

        // =========================================
        // 3. ORIENTATION DU CERF-VOLANT
        // =========================================

        Vector3 tete =
            Vector3.ProjectOnPlane(Vector3.up, fil).normalized;

        if (tete == Vector3.zero)
        {
            tete = -Vent.normalized;
        }

        // =========================================
        // 4. CONTRÔLE AVEC LES POIGNÉES
        // =========================================

        // Une main un peu plus basse que l'autre suffit : la pente des mains est amplifiée (sensibiliteVirage),
        // ex. 10 cm d'écart de hauteur (mains à 40 cm l'une de l'autre) = déjà plus de la moitié du virage maximum.
        float penche = Mathf.Clamp(-(droite - gauche).normalized.y * sensibiliteVirage, -1f, 1f);
        // Lissé : le gauche/droite suit les mains en douceur, sans copier chaque petit mouvement.
        pencheLisse = lissageVirage > 0f ? Mathf.Lerp(pencheLisse, penche, 1f - Mathf.Exp(-dt / lissageVirage)) : penche;
        float virage = pencheLisse * angleDeVirageMax;

        float azimut = Vector3.SignedAngle(
            Vector3.ProjectOnPlane(Vent, Vector3.up),
            Vector3.ProjectOnPlane(fil, Vector3.up),
            Vector3.up
        );

        Vector3 cote = Vector3.Cross(tete, fil);

        float inclinaison = Mathf.Clamp(
            (virage - azimut) * 2f // il suit le virage demandé sans à-coup
            - Vector3.Dot(vitesse, cote) * 25f,
            -60f,
            60f
        );

        tete = Quaternion.AngleAxis(-inclinaison, fil) * tete;

        // =========================================
        // 5. ANGLE D'ATTAQUE
        // =========================================

        float attaque = angleDAttaque * Mathf.Deg2Rad;

        Vector3 dos =
            fil * Mathf.Cos(attaque) +
            tete * Mathf.Sin(attaque);

        // =========================================
        // 6. FORCES DU VENT
        // =========================================

        VentApparent = Vent - vitesse;

        float mainsHautes = 0.55f;

        if (Camera.main != null)
        {
            // Les mains au milieu = 50 cm sous les yeux. De là, monter ou descendre les mains de la moitié de
            // "amplitudeHauteurMains" (15 cm) suffit pour la portance la plus forte ou la plus faible.
            float milieuMains = Camera.main.transform.position.y - 0.5f;
            mainsHautes = Mathf.InverseLerp(
                milieuMains - amplitudeHauteurMains / 2f,
                milieuMains + amplitudeHauteurMains / 2f,
                milieu.y
            );
        }

        float portance = Mathf.Lerp(
            portanceMainsBasses,
            portanceMainsHautes,
            mainsHautes
        );

        Vector3 pousseeDuVent =
            dos * (Vector3.Dot(VentApparent, dos) * portance);

        if (Tombe)
        {
            pousseeDuVent = Vector3.zero;
        }

        Vector3 frein = VentApparent * frottement;

        // "- vitesse * resistance" : l'air le freine, d'autant plus fort qu'il va vite (il ne file plus d'un bord à l'autre).
        // En descente, un peu moins de frein : il suit mieux les bras qui baissent.
        float freinAir = vitesse.y < 0f ? resistance * resistanceDescente : resistance;
        vitesse +=
            (pousseeDuVent + frein + Physics.gravity - vitesse * freinAir) * dt;

        // =========================================
        // 7. POSITION DU CERF-VOLANT
        // =========================================

        if (Time.time < finDecollage)
            vitesse = Vector3.ClampMagnitude(vitesse, vitesseDecollage); // le décollage : il monte en douceur
        Vector3 position = transform.position + vitesse * dt;

        position = milieu + Vector3.ClampMagnitude(
            position - milieu,
            longueurFil
        );

        position.y = Mathf.Max(position.y, hauteurDuSol);

        vitesse = (position - transform.position) / dt;

        transform.position = position;

        // =========================================
        // 8. ROTATION DU CERF-VOLANT
        // =========================================

        Quaternion orientation =
            Quaternion.LookRotation(dos, tete);

        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            orientation,
            10f * Time.deltaTime
        );

        PrevenirSiChange();
    }
}
