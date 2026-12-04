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
        // Après la 1re figure : les oiseaux (s'il y en a sur ce cerf-volant), puis plus rien.
        string message = figures.FiguresFaites == 0 ? Commandes
                       : oiseaux != null && !oiseauxAttrapes ? Oiseaux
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
        if (texte != null)
            texte.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (texte != null)
            Destroy(texte.gameObject);
    }
}
