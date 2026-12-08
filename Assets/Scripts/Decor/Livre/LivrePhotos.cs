using UnityEngine;

using System.Collections;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Le livre posé sur son chevalet affiche le guide de fabrication (la page se tourne toute seule quand le joueur
// passe à l'étape suivante), reçoit les photos de l'appareil, et on peut le prendre en main.
// Les illustrations du guide suivent l'ordre des étapes défini dans l'inspecteur.
public class LivrePhotos : MonoBehaviour
{
    [SerializeField] private ParticleSystem fumeePrefab; // le nuage de fumée (VFX/APPARITION)
    [SerializeField] private AudioClip sonPouf;          // le "pouf !" (SonFumee.wav)
    [SerializeField] private Texture2D[] pagesGuide;
    [SerializeField] private AudioClip sonTournePage;
    [SerializeField] private Shader shaderPapier;

    [Header("Présentoir (le même chevalet que le cerf-volant)")]
    [SerializeField] private Material materiauPresentoir;   // Table.mat : bois marron
    [SerializeField] private float echelle = 0.7f;          // le livre est réduit pour tenir sur le petit chevalet
    [SerializeField] private float inclinaison = 15f;       // penché vers l'arrière, comme la toile du cerf-volant
    [SerializeField] private float hauteurRebord = 0.05f;   // le rebord qui porte le livre, au-dessus de la table
    [SerializeField] private float distanceAimant = 0.2f;   // lâché à moins de 20 cm de sa place, il se remet sur le chevalet

    private const float LargeurPage = 0.162f;
    private const float HauteurPage = 0.229f;
    private const float DureeTournePage = 0.32f;
    private const int NombreFeuilles = 30;     // livre magique : une trentaine de feuilles défilent avant la bonne page
    private const float EcartFeuilles = 0.05f; // une nouvelle feuille part toutes les 0,05 s (en tout : 1,8 s)
    private const int FeuillesEnVol = 8;       // au plus 7 feuilles en l'air à la fois (0,32 / 0,05) : on en prépare 8

    private XRGrabInteractable prise;
    private Rigidbody corps;
    private Pose poseTable;
    private GameObject guide;
    private Transform[] feuilles;
    private Material pageGauche;
    private Material pageDroite;
    private Material[] rectos;
    private Material[] versos;
    private Coroutine tournePage;
    private int pageActuelle;
    private int phaseSuivie;
    private bool dessinCommence;
    private ChoixCerfVolant choix;
    private TransitionDecoupePeinture decoupe;
    private TransitionPeintureMontage peinture;

    // Les 4 places des photos sur les pages (gauche haut, gauche bas, droite haut, droite bas), au-dessus du papier.
    private readonly Vector3[] places =
    {
        new Vector3(-0.083f, 0.018f, 0.05f), new Vector3(-0.083f, 0.018f, -0.05f),
        new Vector3(0.083f, 0.018f, 0.05f), new Vector3(0.083f, 0.018f, -0.05f),
    };
    private GameObject[] photos = new GameObject[4];
    private int nombre; // combien de photos sont déjà arrivées
    private Material papier;

    // Au démarrage : on monte le livre sur son chevalet, on installe le guide (s'il a des pages), puis on dessine le livre.
    private void Start()
    {
        papier = new Material(shaderPapier != null ? shaderPapier : Shader.Find("Universal Render Pipeline/Unlit"));
        papier.color = Color.white;

        // Avant le guide : sa "place sur la table" devient la place sur le chevalet.
        PoserSurPresentoir();

        if (pagesGuide != null && pagesGuide.Length != 0)
            InstallerGuide();

        // Le livre ouvert, en formes simples : la couverture, deux pages crème, et le pli au milieu.
        Bloc(new Vector3(0.36f, 0.012f, 0.25f), new Vector3(0f, 0.006f, 0f), new Color(0.72f, 0.23f, 0.23f), prise == null);
        Bloc(new Vector3(0.165f, 0.01f, 0.23f), new Vector3(-0.087f, 0.016f, 0f), new Color(1f, 0.97f, 0.9f), false);
        Bloc(new Vector3(0.165f, 0.01f, 0.23f), new Vector3(0.087f, 0.016f, 0f), new Color(1f, 0.97f, 0.9f), false);
        Bloc(new Vector3(0.004f, 0.011f, 0.23f), new Vector3(0f, 0.017f, 0f), new Color(0.5f, 0.45f, 0.4f), false);
    }

    // Appelé une fois par Start.
    // Le livre ouvert est relevé sur un petit chevalet, là où il était posé : pages face au joueur,
    // le haut des pages (son axe z) vers le haut, penché vers l'arrière, le bas posé sur le rebord.
    private void PoserSurPresentoir()
    {
        Vector3 surTable = transform.position;
        Vector3 devant = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized; // du joueur vers le livre
        if (devant == Vector3.zero)
            devant = Vector3.forward;
        Vector3 droite = Vector3.Cross(Vector3.up, devant);
        float angle = inclinaison * Mathf.Deg2Rad;
        Vector3 hautToile = Vector3.up * Mathf.Cos(angle) + devant * Mathf.Sin(angle);
        Vector3 dosToile = devant * Mathf.Cos(angle) - Vector3.up * Mathf.Sin(angle);

        transform.localScale *= echelle;
        float s = transform.lossyScale.x;
        const float demiHauteurLivre = 0.125f; // la couverture fait 25 cm de haut (axe z)
        const float demiLargeurLivre = 0.18f;  // et 36 cm de large ouverte
        Vector3 rebord = surTable + Vector3.up * hauteurRebord;
        Vector3 centre = rebord + hautToile * (demiHauteurLivre * s);
        // Le dessous de la couverture (son y = 0) contre le bois : les pages (y > 0) regardent le joueur.
        transform.SetPositionAndRotation(centre, Quaternion.LookRotation(hautToile, -dosToile));

        ChevaletPeinture.ConstruirePresentoir(surTable, rebord, centre + hautToile * (demiHauteurLivre * s), droite, devant,
            hautToile, dosToile, demiLargeurLivre * s, materiauPresentoir, 0.015f).transform.SetParent(transform.parent, true);
    }

    // Appelé une fois par Start, s'il y a des pages de guide : rend le livre attrapable
    // (events "pris" = selectEntered et "lâché" = selectExited), retrouve les scripts des étapes, et crée les pages.
    private void InstallerGuide()
    {
        // La prise XR utilise la couverture seule, avant la création des pages décoratives.
        poseTable = new Pose(transform.position, transform.rotation);
        BoxCollider couverture = gameObject.AddComponent<BoxCollider>();
        couverture.size = new Vector3(0.36f, 0.022f, 0.25f);
        couverture.center = Vector3.up * 0.011f;
        gameObject.AddComponent<MarquesEphemeres>(); // tag et crayon sur le livre, effacés en 1,29 s
        corps = gameObject.AddComponent<Rigidbody>();
        // Pas cinématique (sinon XRI le remet cinématique au lâcher et il ne vole pas) :
        // tout bloqué tant qu'il est sur le chevalet, qui n'a pas de collision.
        corps.constraints = RigidbodyConstraints.FreezeAll;
        prise = gameObject.AddComponent<XRGrabInteractable>();
        prise.selectEntered.AddListener(_ => corps.constraints = RigidbodyConstraints.None);
        prise.selectExited.AddListener(_ => StartCoroutine(PoserPresDuChevalet()));
        prise.useDynamicAttach = true; // garde la pose du livre au moment où la main le saisit
        prise.throwOnDetach = true;     // on peut le jeter, comme les bombes
        choix = FindFirstObjectByType<ChoixCerfVolant>(FindObjectsInactive.Include);
        decoupe = FindFirstObjectByType<TransitionDecoupePeinture>(FindObjectsInactive.Include);
        peinture = FindFirstObjectByType<TransitionPeintureMontage>(FindObjectsInactive.Include);
        // Suivi par les zones de réapparition, comme les crayons et les bombes. (Pas dans leur liste de l'Inspector :
        // elles notent les places dans Awake, avant que le livre monte sur son chevalet.)
        foreach (ZoneRetourObjets zone in FindObjectsByType<ZoneRetourObjets>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            zone.Suivre(transform);

        guide = new GameObject("Guide de fabrication");
        guide.transform.SetParent(transform, false);
        pageGauche = CreerPage("Page gauche", guide.transform, new Vector3(-0.083f, 0.024f, 0f), true);
        pageDroite = CreerPage("Page droite", guide.transform, new Vector3(0.083f, 0.024f, 0f), false);

        // Les feuilles qui tournent : le recto emporte la page droite et le verso découvre la page gauche suivante.
        // Chacune un rien plus haut que la précédente, pour qu'elles ne se mélangent pas à l'écran quand elles se croisent.
        feuilles = new Transform[FeuillesEnVol];
        rectos = new Material[FeuillesEnVol];
        versos = new Material[FeuillesEnVol];
        for (int i = 0; i < FeuillesEnVol; i++)
        {
            feuilles[i] = new GameObject("Pli de la feuille " + i).transform;
            feuilles[i].SetParent(guide.transform, false);
            feuilles[i].localPosition = Vector3.up * (0.0255f + i * 0.0002f);
            rectos[i] = CreerPage("Recto", feuilles[i], Vector3.right * 0.083f, false);
            versos[i] = CreerPage("Verso", feuilles[i], new Vector3(0.083f, -0.0005f, 0f), true, true);
        }
        AfficherGuide();

        // Chaque étape du jeu prévient le livre avec son event : c'est là qu'il regarde s'il faut tourner la page.
        if (choix != null)
            choix.QuandCerfVolantChoisi += ActualiserPage;
        if (decoupe != null)
            decoupe.BombesApparues += ActualiserPage;
        if (peinture != null)
        {
            peinture.PeintureValidee += ActualiserPage;
            peinture.DessinCommence += ActualiserPage;
            peinture.DessinFini += ActualiserPage;
        }
        ActualiserPage(); // au cas où une étape est déjà passée
    }

    // Appelé par InstallerGuide : crée une face de page (un rectangle) et rend sa matière, pour pouvoir changer son image.
    private Material CreerPage(string nom, Transform parent, Vector3 position, bool gauche, bool dos = false)
    {
        GameObject surface = GameObject.CreatePrimitive(PrimitiveType.Quad);
        surface.name = nom;
        Collider obstacle = surface.GetComponent<Collider>();
        obstacle.enabled = false;
        Destroy(obstacle);
        surface.transform.SetParent(parent, false);
        surface.transform.localPosition = position;
        surface.transform.localRotation = Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, dos ? 180f : 0f, 0f);
        surface.transform.localScale = new Vector3(LargeurPage, HauteurPage, 1f);

        // Les deux moitiés viennent de la même planche 2048 × 1024, cadrée sur les pages imprimées.
        // Les annotations de travail sont en dehors de ce rectangle.
        Material matiere = new Material(papier);
        matiere.mainTextureScale = new Vector2(695f / 2048f, 983f / 1024f);
        matiere.mainTextureOffset = new Vector2((gauche ? 198f : 893f) / 2048f, 12f / 1024f);
        surface.GetComponent<Renderer>().sharedMaterial = matiere;
        return matiere;
    }

    // Quand le script se rallume : on rattrape les étapes passées pendant qu'il était éteint.
    private void OnEnable()
    {
        ActualiserPage();
    }

    // Regarde à quelle étape en est le joueur, et tourne la page du guide quand il est passé à la suivante.
    // Appelée par les events des étapes (cerf-volant choisi, bombes apparues, peinture validée, dessin commencé, dessin fini),
    // à la fin du feuilletage, et quand le script se rallume.
    private void ActualiserPage()
    {
        // Une transition reprend la main sur le feuilletage libre une seule fois.
        // Si les feuilles tournent déjà, on attend la fin avant de rejoindre la nouvelle étape (AnimerFeuille rappelle cette méthode).
        if (guide != null && isActiveAndEnabled)
        {
            if (peinture != null && peinture.DessinEnCours)
                dessinCommence = true;

            int phase = 0;
            if (dessinCommence && !peinture.DessinEnCours) phase = 4;
            else if (peinture != null && peinture.PeintureTerminee) phase = 3;
            else if (decoupe != null && decoupe.BombesDisponibles) phase = 2;
            else if (choix != null && choix.AtelierChoisi != null) phase = 1;

            if (phase > phaseSuivie && tournePage == null && phase < pagesGuide.Length)
            {
                phaseSuivie = phase;
                if (phase != pageActuelle)
                    tournePage = StartCoroutine(AnimerFeuille(phase));
            }
        }
    }

    // Coroutine lancée par l'event selectExited, quand on lâche le livre. Elle s'arrête toute seule après une image.
    // Lâché près du chevalet : il se remet dessus. Ailleurs, il tombe et reste où on l'a posé.
    // XR termine le lâcher en fin d'image : on attend une image.
    private IEnumerator PoserPresDuChevalet()
    {
        yield return null;
        if (prise.isSelected || Vector3.Distance(transform.position, poseTable.position) > distanceAimant)
            yield break;
        RemettreSurChevalet();
    }

    // Remis à sa place sur le chevalet, et bloqué (le chevalet n'a pas de collision).
    // Aussi appelé par ZoneRetourObjets : tombé par terre ou derrière le chevalet du cerf-volant (RetourOutilsDerriereChevalet),
    // il revient comme les crayons et les bombes.
    public void RemettreSurChevalet()
    {
        corps.linearVelocity = Vector3.zero;
        corps.angularVelocity = Vector3.zero;
        corps.constraints = RigidbodyConstraints.FreezeAll;
        transform.SetPositionAndRotation(poseTable.position, poseTable.rotation);
        corps.position = poseTable.position;
        corps.rotation = poseTable.rotation;
    }

    // Affiche la page actuelle du guide, sans animation (et cache les photos).
    // Appelé à l'installation du guide, et quand le script s'éteint en plein tourné de page.
    private void AfficherGuide()
    {
        if (tournePage != null)
        {
            StopCoroutine(tournePage);
            tournePage = null;
        }

        // Au chargement ou après interruption, les deux faces fixes affichent la même étape.
        foreach (Transform feuille in feuilles)
            feuille.gameObject.SetActive(false);
        pageGauche.mainTexture = pagesGuide[pageActuelle];
        pageDroite.mainTexture = pagesGuide[pageActuelle];
        guide.SetActive(true);
        foreach (GameObject photo in photos)
        {
            if (photo != null)
                photo.SetActive(false);
        }
    }

    // Coroutine lancée par ActualiserPage quand l'étape change : le livre magique feuillette tout seul.
    // Une trentaine de feuilles tournent de droite à gauche à la suite (pages du guide au hasard),
    // et la dernière découvre la bonne page de l'étape.
    private IEnumerator AnimerFeuille(int destination)
    {
        // Les planches dans l'ordre où elles défilent : l'actuelle, des pages au hasard, puis la bonne.
        Texture2D[] planches = new Texture2D[NombreFeuilles + 1];
        planches[0] = pagesGuide[pageActuelle];
        for (int i = 1; i < NombreFeuilles; i++)
            planches[i] = pagesGuide[Random.Range(0, pagesGuide.Length)];
        planches[NombreFeuilles] = pagesGuide[destination];
        pageActuelle = destination;

        int lancees = 0, posees = 0;
        for (float temps = 0f; posees < NombreFeuilles; temps += Time.deltaTime)
        {
            // D'abord les feuilles en l'air : elles avancent, et celles arrivées à gauche se posent
            // (avant de relancer leur place pour une nouvelle feuille).
            for (int i = posees; i < lancees; i++)
            {
                float avance = (temps - i * EcartFeuilles) / DureeTournePage;
                Transform feuille = feuilles[i % FeuillesEnVol];
                if (avance < 1f)
                {
                    feuille.localRotation = Quaternion.AngleAxis(Mathf.SmoothStep(0f, 180f, avance), Vector3.forward);
                    continue;
                }
                pageGauche.mainTexture = planches[i + 1];
                feuille.gameObject.SetActive(false);
                posees = i + 1;
            }

            // Puis les nouvelles feuilles qui partent de la droite (la page de dessous change avec elles).
            for (; lancees < NombreFeuilles && temps >= lancees * EcartFeuilles; lancees++)
            {
                int place = lancees % FeuillesEnVol;
                rectos[place].mainTexture = planches[lancees];
                versos[place].mainTexture = planches[lancees + 1];
                pageDroite.mainTexture = planches[lancees + 1];
                feuilles[place].localRotation = Quaternion.identity;
                feuilles[place].gameObject.SetActive(true);
                if (sonTournePage != null && lancees % 6 == 0) // le froissement revient toutes les 6 feuilles
                    AudioSource.PlayClipAtPoint(sonTournePage, transform.position, 0.75f);
            }
            yield return null;
        }

        tournePage = null;
        ActualiserPage(); // une autre étape a pu passer pendant que les feuilles tournaient
    }

    // Quand le script s'éteint : on arrête le feuilletage et on affiche la page directement.
    private void OnDisable()
    {
        if (guide != null)
            AfficherGuide();
    }

    // Quand le livre est détruit : on détruit les matières créées par le script.
    private void OnDestroy()
    {
        // On arrête d'écouter les étapes du jeu.
        if (choix != null)
            choix.QuandCerfVolantChoisi -= ActualiserPage;
        if (decoupe != null)
            decoupe.BombesApparues -= ActualiserPage;
        if (peinture != null)
        {
            peinture.PeintureValidee -= ActualiserPage;
            peinture.DessinCommence -= ActualiserPage;
            peinture.DessinFini -= ActualiserPage;
        }

        Destroy(pageGauche);
        Destroy(pageDroite);
        foreach (Material matiere in rectos ?? new Material[0])
            Destroy(matiere);
        foreach (Material matiere in versos ?? new Material[0])
            Destroy(matiere);
        Destroy(papier);
    }

    // Appelé par AppareilPhoto : la photo apparaît dans le livre avec un "pouf".
    public void AjouterPhoto(Texture2D image)
    {
        int place = nombre % places.Length;
        nombre++;
        if (photos[place] != null)
            Destroy(photos[place]); // le livre est plein : on remplace la plus ancienne

        // Un cadre blanc (comme un polaroid) avec la photo dessus, couché sur la page, un peu de travers.
        GameObject cadre = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(cadre.GetComponent<Collider>());
        cadre.transform.SetParent(transform, false);
        cadre.transform.localPosition = places[place];
        // Couché face au ciel (un Quad se voit du côté -z : on le tourne de 90 degrés), le haut de la photo loin du joueur.
        cadre.transform.localRotation = Quaternion.Euler(90f, Random.Range(-8f, 8f), 0f);
        cadre.transform.localScale = new Vector3(0.075f, 0.085f, 1f);
        cadre.GetComponent<Renderer>().sharedMaterial = papier;

        GameObject dessin = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(dessin.GetComponent<Collider>());
        dessin.transform.SetParent(cadre.transform, false);
        dessin.transform.localPosition = new Vector3(0f, 0.07f, -0.002f); // un peu plus haut (le bas du cadre est plus large) et juste au-dessus du blanc
        dessin.transform.localScale = new Vector3(0.85f, 0.72f, 1f);
        Material matiere = new Material(papier);
        matiere.mainTexture = image;
        dessin.GetComponent<Renderer>().material = matiere;

        photos[place] = cadre;
        if (guide != null && guide.activeSelf)
            cadre.SetActive(false);
        Pouf(cadre.transform.position);
    }

    // Appelé par Start pour chaque morceau du livre (couverture, pages, pli).
    // Crée un bloc (un cube) du livre, d'une couleur plate.
    private void Bloc(Vector3 taille, Vector3 place, Color couleur, bool garderCollider)
    {
        GameObject bloc = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bloc.transform.SetParent(transform, false);
        bloc.transform.localPosition = place;
        bloc.transform.localScale = taille;
        if (!garderCollider)
        {
            Collider obstacle = bloc.GetComponent<Collider>();
            obstacle.enabled = false;
            Destroy(obstacle); // seule la couverture participe aux collisions
        }
        Material matiere = new Material(papier);
        matiere.color = couleur;
        bloc.GetComponent<Renderer>().material = matiere;
    }

    // Appelé par AjouterPhoto : joue le "pouf" et fait un nuage de fumée à cet endroit.
    private void Pouf(Vector3 position)
    {
        if (sonPouf != null)
            AudioSource.PlayClipAtPoint(sonPouf, position, 0.6f);
        if (fumeePrefab == null)
            return;
        ParticleSystem fumee = Instantiate(fumeePrefab, position, Quaternion.identity);
        fumee.gameObject.SetActive(true);
        fumee.Play(true);
        Destroy(fumee.gameObject, 2.5f); // l'effet APPARITION dure 2,5 s
    }
}
