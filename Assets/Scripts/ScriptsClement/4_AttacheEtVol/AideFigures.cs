using TMPro;
using UnityEngine;

// FONCTIONNALITÉ : les aides du vol, un petit texte devant les yeux.
//  1) Au début du vol : les commandes, en simple (B = une figure, B + joystick = les autres, voir FigureCerfVolant).
//     Il disparaît dès la première figure (on a compris).
//  2) Ensuite : "Attrape les oiseaux !", jusqu'au premier cercle de 5 oiseaux complet (ObstaclesOiseaux).
// À mettre sur "PieceDecoupee", avec FigureCerfVolant et VolCerfVolant (et ObstaclesOiseaux pour le 2e texte).
[RequireComponent(typeof(FigureCerfVolant), typeof(VolCerfVolant))]
public class AideFigures : MonoBehaviour
{
    [SerializeField] private Color couleur = new Color(1f, 0.85f, 0.2f); // jaune vif, comme les autres indications
    [SerializeField] private float distance = 0.5f;                      // à 50 cm devant les yeux, comme "Vite !"
    [SerializeField] private TMP_FontAsset police;                       // la police (North Kids SDF) ; vide = la police par défaut

    private const string Commandes = "Appuie sur B :\nune figure !\n<size=70%>B + joystick : d'autres figures</size>";
    private const string Oiseaux = "Attrape les oiseaux !";

    private FigureCerfVolant figures;
    private VolCerfVolant vol;
    private ObstaclesOiseaux oiseaux;
    private TextMeshPro texte;
    private bool oiseauxAttrapes; // vrai après le premier cercle complet : plus d'aide
    private const float dureeOiseaux = 3.5f; // "Attrape les oiseaux !" s'efface tout seul au bout de 3,5 s
    private float tempsOiseaux;
    private Transform toucheB;              // la touche B du modèle de manette droite
    private Renderer rendusToucheB;
    private MaterialPropertyBlock toucheJaune;
    private Transform flecheB;              // la petite flèche qui la pointe
    private bool toucheBMontree;
    private bool toucheBCherchee;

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
        // Après la 1re figure : les oiseaux (s'il y en a sur ce cerf-volant) pendant 3,5 s de vol, puis plus rien.
        if (figures.FiguresFaites > 0 && vol.EnVol && !vol.Tombe)
            tempsOiseaux += Time.deltaTime;
        string message = figures.FiguresFaites == 0 ? Commandes
                       : oiseaux != null && !oiseauxAttrapes && tempsOiseaux < dureeOiseaux ? Oiseaux
                       : null;

        // Pendant le vol, pas pendant une chute ni quand "Vite !" est affiché.
        bool montrer = message != null && vol.EnVol && !vol.Tombe && !vol.AttendRelance && Camera.main != null;
        if (texte == null)
        {
            if (!montrer)
                return;
            Creer(Camera.main.transform);
        }
        texte.gameObject.SetActive(montrer);
        if (montrer)
            texte.text = message;
        MontrerToucheB(montrer && message == Commandes);
    }

    // Pendant "Appuie sur B" : la touche B de la manette droite devient jaune, une petite flèche la pointe.
    private void MontrerToucheB(bool montrer)
    {
        if (montrer && !toucheBCherchee)
        {
            toucheBCherchee = true; // une seule recherche
            CreerFlecheB();
        }
        if (flecheB == null || toucheBMontree == montrer)
            return;
        toucheBMontree = montrer;
        flecheB.gameObject.SetActive(montrer);
        if (rendusToucheB != null)
            rendusToucheB.SetPropertyBlock(montrer ? toucheJaune : null);
    }

    private void CreerFlecheB()
    {
        // La touche "Button_B" du modèle de manette XRI (XR Controller Right).
        foreach (Transform objet in FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (objet.name == "Button_B" && objet.TryGetComponent(out Renderer rendu))
            {
                toucheB = objet;
                rendusToucheB = rendu;
                break;
            }
        }
        if (toucheB == null)
            return; // pas de manette dessinée (mains suivies) : seulement le texte

        toucheJaune = new MaterialPropertyBlock();
        toucheJaune.SetColor("_BaseColor", couleur);
        flecheB = new GameObject("FlecheToucheB").transform;
        flecheB.gameObject.layer = 5; // calque "UI" : l'appareil photo ne la filme pas
        flecheB.localScale = Vector3.one * 0.5f; // la flèche de "Vite !" fait 4 cm : ici 2 cm
        flecheB.gameObject.AddComponent<MeshFilter>().sharedMesh = ReservoirBombe.MaillageFleche();
        flecheB.gameObject.AddComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Sprites/Default")) { color = couleur };
        flecheB.gameObject.SetActive(false);
    }

    private void OnEnable() => Application.onBeforeRender += PlacerFlecheB;

    // Placée juste avant l'image, après la mise à jour de la manette : elle ne traîne pas derrière la main.
    [BeforeRenderOrder(int.MaxValue)]
    private void PlacerFlecheB()
    {
        if (flecheB == null || toucheB == null || !flecheB.gameObject.activeSelf || Camera.main == null)
            return;
        Vector3 haut = toucheB.up; // le dessus de la manette
        // Au-dessus de la touche, pointe vers elle, avec un va-et-vient rapide (4 mm, trois fois par seconde).
        float bouge = Mathf.Sin(Time.time * Mathf.PI * 6f) * 0.004f;
        Vector3 bout = toucheB.position + haut * (0.008f + bouge);
        Vector3 versYeux = Vector3.ProjectOnPlane(bout - Camera.main.transform.position, haut);
        if (versYeux == Vector3.zero)
            versYeux = toucheB.forward;
        flecheB.rotation = Quaternion.LookRotation(versYeux, -haut); // de face pour les yeux, la pointe vers la touche
        flecheB.position = bout + haut * 0.02f; // la pointe est à 2 cm de la base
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
    }

    private void OnDisable()
    {
        Application.onBeforeRender -= PlacerFlecheB;
        if (texte != null)
            texte.gameObject.SetActive(false);
        MontrerToucheB(false);
    }

    private void OnDestroy()
    {
        if (texte != null)
            Destroy(texte.gameObject);
        if (flecheB != null)
            Destroy(flecheB.gameObject);
    }
}
