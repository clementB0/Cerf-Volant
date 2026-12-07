using TMPro;
using UnityEngine;

// FONCTIONNALITÉ : les aides du vol.
//  1) Au début du vol, sans texte : sur les manettes, la touche B (manette droite) et le joystick gauche deviennent jaunes,
//     et une petite flèche jaune pointe chacun. Celle de B monte et descend vite (appuie) ; celle du joystick va
//     à gauche et à droite, puis devant et derrière (pousse-le). B = une figure, B + joystick = les autres (voir FigureCerfVolant).
//     Tout s'efface dès la première figure (on a compris).
//  2) Ensuite : le texte "Attrape les oiseaux !", 3,5 s, ou jusqu'au premier cercle de 5 oiseaux complet (ObstaclesOiseaux).
// À mettre sur "PieceDecoupee", avec FigureCerfVolant et VolCerfVolant (et ObstaclesOiseaux pour le texte).
[RequireComponent(typeof(FigureCerfVolant), typeof(VolCerfVolant))]
public class AideFigures : MonoBehaviour
{
    [SerializeField] private Color couleur = new Color(1f, 0.85f, 0.2f); // jaune vif, comme les autres indications
    [SerializeField] private float distance = 0.5f;                      // le texte à 50 cm devant les yeux, comme "Vite !"
    [SerializeField] private TMP_FontAsset police;                       // la police (North Kids SDF) ; vide = la police par défaut

    private const string Oiseaux = "Attrape les oiseaux !";
    private const float dureeOiseaux = 3.5f;  // "Attrape les oiseaux !" s'efface tout seul au bout de 3,5 s
    private const float tailleFleche = 0.35f; // la flèche de "Vite !" fait 4 cm : ici 1,4 cm

    // Une pièce de manette mise en jaune, avec sa flèche.
    private class Indice
    {
        public Transform piece;
        public Renderer[] rendus;
        public Transform fleche;
        public bool joystick; // la flèche du joystick bouge de côté ; celle du bouton monte et descend
    }

    private FigureCerfVolant figures;
    private VolCerfVolant vol;
    private ObstaclesOiseaux oiseaux;
    private TextMeshPro texte;
    private bool oiseauxAttrapes; // vrai après le premier cercle complet : plus d'aide
    private float tempsOiseaux;
    private Indice toucheB, joystickGauche;
    private MaterialPropertyBlock jaune;
    private bool indicesCherches, indicesMontres;

    private void Start()
    {
        figures = GetComponent<FigureCerfVolant>();
        vol = GetComponent<VolCerfVolant>();
        oiseaux = GetComponent<ObstaclesOiseaux>();
        if (oiseaux != null)
            oiseaux.CercleComplet += () => oiseauxAttrapes = true;
    }

    private void Update()
    {
        // Pendant le vol, pas pendant une chute ni quand "Vite !" est affiché.
        bool enVol = vol.EnVol && !vol.Tombe && !vol.AttendRelance && Camera.main != null;

        // 1) Avant la 1re figure : les manettes.
        MontrerIndices(enVol && figures.FiguresFaites == 0);

        // 2) Après la 1re figure : les oiseaux (s'il y en a sur ce cerf-volant) pendant 3,5 s de vol, puis plus rien.
        if (figures.FiguresFaites > 0 && vol.EnVol && !vol.Tombe)
            tempsOiseaux += Time.deltaTime;
        bool montrer = enVol && figures.FiguresFaites > 0 && oiseaux != null && !oiseauxAttrapes && tempsOiseaux < dureeOiseaux;
        if (texte == null)
        {
            if (!montrer)
                return;
            Creer(Camera.main.transform);
        }
        texte.gameObject.SetActive(montrer);
    }

    private void MontrerIndices(bool montrer)
    {
        if (montrer && !indicesCherches)
        {
            indicesCherches = true; // une seule recherche
            jaune = new MaterialPropertyBlock();
            jaune.SetColor("_BaseColor", couleur);
            toucheB = CreerIndice("Button_B", "Right", false);
            joystickGauche = CreerIndice("ThumbStick", "Left", true);
        }
        if (indicesMontres == montrer)
            return;
        indicesMontres = montrer;
        foreach (Indice indice in new[] { toucheB, joystickGauche })
        {
            if (indice == null)
                continue;
            indice.fleche.gameObject.SetActive(montrer);
            foreach (Renderer rendu in indice.rendus)
                if (rendu != null)
                    rendu.SetPropertyBlock(montrer ? jaune : null);
        }
    }

    // La pièce du modèle de manette XRI ("Button_B", "ThumbStick") sur la bonne manette : les deux manettes ont
    // des pièces du même nom, on prend celle dont un parent porte "Right" ou "Left" dans son nom.
    private Indice CreerIndice(string nom, string cote, bool joystick)
    {
        foreach (Transform objet in FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            // (Sans tenir compte des majuscules : "Thumbstick" à gauche, "ThumbStick" à droite.)
            if (!string.Equals(objet.name, nom, System.StringComparison.OrdinalIgnoreCase) || !SurLaManette(objet, cote))
                continue;
            Renderer[] rendus = objet.GetComponentsInChildren<Renderer>();
            if (rendus.Length == 0)
                continue;

            Transform fleche = new GameObject("Fleche " + nom).transform;
            fleche.gameObject.layer = 5; // calque "UI" : l'appareil photo ne la filme pas
            fleche.localScale = Vector3.one * tailleFleche;
            fleche.gameObject.AddComponent<MeshFilter>().sharedMesh = ReservoirBombe.MaillageFleche();
            fleche.gameObject.AddComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Sprites/Default")) { color = couleur };
            fleche.gameObject.SetActive(false);
            return new Indice { piece = objet, rendus = rendus, fleche = fleche, joystick = joystick };
        }
        return null; // pas de manette dessinée (mains suivies) : pas d'indice
    }

    private static bool SurLaManette(Transform objet, string cote)
    {
        for (Transform parent = objet.parent; parent != null; parent = parent.parent)
            if (parent.name.Contains(cote))
                return true;
        return false;
    }

    private void OnEnable() => Application.onBeforeRender += PlacerFleches;

    // Placées juste avant l'image, après la mise à jour des manettes : elles ne traînent pas derrière les mains.
    [BeforeRenderOrder(int.MaxValue)]
    private void PlacerFleches()
    {
        if (!indicesMontres || Camera.main == null)
            return;
        Placer(toucheB);
        Placer(joystickGauche);
    }

    private void Placer(Indice indice)
    {
        if (indice == null || indice.piece == null)
            return;
        Transform piece = indice.piece;
        Vector3 haut = piece.up; // le dessus de la manette
        Vector3 bout;
        if (!indice.joystick)
        {
            // Au-dessus de la touche : va-et-vient rapide vers elle (3 mm, trois fois par seconde) : appuie !
            bout = piece.position + haut * (0.008f + Mathf.Sin(Time.time * Mathf.PI * 6f) * 0.003f);
        }
        else
        {
            // Au-dessus du joystick : 1 s à gauche et à droite, puis 1 s devant et derrière (6 mm de chaque côté) : pousse-le !
            Vector3 axe = Mathf.FloorToInt(Time.time) % 2 == 0 ? piece.right : piece.forward;
            bout = piece.position + haut * 0.02f + axe * (Mathf.Sin(Time.time * Mathf.PI * 4f) * 0.006f);
        }
        Vector3 versYeux = Vector3.ProjectOnPlane(bout - Camera.main.transform.position, haut);
        if (versYeux == Vector3.zero)
            versYeux = piece.forward;
        indice.fleche.rotation = Quaternion.LookRotation(versYeux, -haut); // de face pour les yeux, la pointe vers la pièce
        indice.fleche.position = bout + haut * (0.04f * tailleFleche);    // la base, au-dessus de la pointe
    }

    // Accroché à la tête, placé comme "Vite !" (MessageRelance) : bien dans le champ de vision.
    private void Creer(Transform tete)
    {
        texte = new GameObject("AideFigures").AddComponent<TextMeshPro>();
        texte.gameObject.layer = 5; // calque "UI" : l'appareil photo ne le filme pas
        texte.transform.SetParent(tete, false);
        texte.transform.localPosition = new Vector3(0f, -0.05f, distance);
        texte.rectTransform.sizeDelta = new Vector2(0.45f, 0.25f);
        texte.fontSize = 0.35f; // environ 3,5 cm de haut, à 50 cm des yeux
        if (police != null)
            texte.font = police;
        texte.fontStyle = FontStyles.Bold;
        texte.alignment = TextAlignmentOptions.Center;
        texte.color = couleur;
        texte.text = Oiseaux;
    }

    private void OnDisable()
    {
        Application.onBeforeRender -= PlacerFleches;
        if (texte != null)
            texte.gameObject.SetActive(false);
        MontrerIndices(false);
    }

    private void OnDestroy()
    {
        if (texte != null)
            Destroy(texte.gameObject);
        foreach (Indice indice in new[] { toucheB, joystickGauche })
            if (indice != null && indice.fleche != null)
                Destroy(indice.fleche.gameObject);
    }
}
