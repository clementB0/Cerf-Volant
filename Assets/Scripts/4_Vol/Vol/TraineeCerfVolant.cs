using UnityEngine;

// FONCTIONNALITÉ : de petites traînées blanches, très légères, derrière le cerf-volant pendant qu'il vole.
// Il y a deux points : un en haut (la tête) et un en bas (la queue).
//  - quand le cerf-volant monte, la traînée part du point du bas (elle reste derrière lui, en dessous) ;
//  - quand il descend, elle part du point du haut ;
//  - quand il ne monte ni ne descend, pas de traînée.
// Chaque traînée part fine et presque transparente, et s'efface en un peu plus d'une demi-seconde.
// À mettre sur l'objet "PieceDecoupee", à côté de VolCerfVolant (c'est lui qui sait s'il vole).
public class TraineeCerfVolant : MonoBehaviour
{
    [SerializeField] private float duree = 0.6f;     // la traînée s'efface en 0,6 s (plus grand = plus longue)
    [SerializeField] private float largeur = 0.05f;  // 5 cm au départ, puis elle s'affine jusqu'à 0
    [SerializeField] private Color couleur = new Color(1f, 1f, 1f, 0.15f); // blanc presque transparent (0,15)
    [SerializeField] private float vitesseMin = 0.15f; // il doit monter ou descendre à plus de 15 cm/s pour laisser une traînée

    private VolCerfVolant vol;
    private TrailRenderer haut;   // la traînée du point du haut (quand il descend)
    private TrailRenderer bas;    // la traînée du point du bas (quand il monte)
    private bool pointsPlaces;    // les deux points sont posés sur la forme (elle est construite après nous)
    private float ancienneHauteur;
    private float vitesseVerticale; // lissée : la traînée ne clignote pas à chaque petit à-coup

    // Appelé une fois au début : fabrique les deux traînées (éteintes) et retient la hauteur de départ.
    private void Start()
    {
        vol = GetComponent<VolCerfVolant>();
        haut = CreerTrainee("Trainee haut");
        bas = CreerTrainee("Trainee bas");
        ancienneHauteur = transform.position.y;
    }

    // Fabrique une traînée. Appelé par Start, une fois pour le haut et une fois pour le bas.
    // Un objet ne peut avoir qu'un seul "Renderer" (le cerf-volant a déjà le sien) : chaque traînée est sur un enfant.
    private TrailRenderer CreerTrainee(string nom)
    {
        GameObject porteur = new GameObject(nom);
        porteur.transform.SetParent(transform, false);
        TrailRenderer trainee = porteur.AddComponent<TrailRenderer>();

        trainee.time = duree;
        trainee.widthMultiplier = largeur;
        trainee.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f); // large au cerf-volant, pointue au bout
        trainee.minVertexDistance = 0.02f;                           // un point tous les 2 cm : une courbe bien lisse
        trainee.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trainee.receiveShadows = false;

        // Elle s'efface vers le bout (transparente au bout).
        Gradient fondu = new Gradient();
        fondu.SetKeys(
            new[] { new GradientColorKey(couleur, 0f), new GradientColorKey(couleur, 1f) },
            new[] { new GradientAlphaKey(couleur.a, 0f), new GradientAlphaKey(0f, 1f) });
        trainee.colorGradient = fondu;

        // Le même matériau tout simple que TraitsDeVent (il gère la transparence).
        trainee.material = new Material(Shader.Find("Sprites/Default"));
        trainee.emitting = false;
        return trainee;
    }

    // Reste en LateUpdate : la vitesse de montée ou de descente se mesure d'une image à l'autre, en continu
    // (si on l'arrêtait avant le vol, la première mesure serait fausse et une traînée partirait pour rien).
    // LateUpdate : après que le vol a déplacé le cerf-volant.
    private void LateUpdate()
    {
        // Les deux points : le haut et le bas de la forme (sa tête et sa queue), au milieu de sa largeur.
        if (!pointsPlaces)
        {
            MeshFilter forme = GetComponent<MeshFilter>();
            if (forme == null || forme.sharedMesh == null)
                return;
            Bounds boite = forme.sharedMesh.bounds;
            haut.transform.localPosition = new Vector3(boite.center.x, boite.max.y, 0f);
            bas.transform.localPosition = new Vector3(boite.center.x, boite.min.y, 0f);
            haut.Clear();
            bas.Clear();
            pointsPlaces = true;
        }

        // Monte-t-il ou descend-il ? (vitesse lissée sur environ 0,15 s)
        if (Time.deltaTime > 0f)
        {
            float vitesse = (transform.position.y - ancienneHauteur) / Time.deltaTime;
            vitesseVerticale = Mathf.Lerp(vitesseVerticale, vitesse, 1f - Mathf.Exp(-Time.deltaTime / 0.15f));
        }
        ancienneHauteur = transform.position.y;

        bool enVol = vol.EnVol && !vol.Tombe;
        Emettre(bas, enVol && vitesseVerticale > vitesseMin);    // il monte : traînée en bas
        Emettre(haut, enVol && vitesseVerticale < -vitesseMin);  // il descend : traînée en haut
    }

    // Allume ou éteint une traînée. Appelé par LateUpdate à chaque image, pour celle du haut et celle du bas.
    private static void Emettre(TrailRenderer trainee, bool oui)
    {
        // Quand elle repart, on efface l'ancienne (sinon un trait relierait l'ancienne place à la nouvelle).
        if (oui && !trainee.emitting)
            trainee.Clear();
        trainee.emitting = oui;
    }
}
