using System.Collections;
using TMPro;
using UnityEngine;

// FONCTIONNALITÉ : les aides du vol.
//  1) Au début du vol, sans texte : sur les manettes, la touche B (manette droite) et le joystick gauche deviennent jaunes,
//     et une petite flèche jaune pointe chacun. Celle de B monte et descend vite (appuie) ; celle du joystick va
//     à gauche et à droite, puis devant et derrière (pousse-le). B = une figure, B + joystick = les autres (voir FiguresBoutonB).
//     Tout s'efface dès la première figure (on a compris).
//  2) Ensuite : le texte "Attrape les oiseaux !", 3,5 s, ou jusqu'au premier cercle de 5 oiseaux complet (OiseauxAAttraper).
// À mettre sur "PieceDecoupee", avec FiguresBoutonB et VolCerfVolant (et OiseauxAAttraper pour le texte).
[RequireComponent(typeof(FiguresBoutonB), typeof(VolCerfVolant))]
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

    private FiguresBoutonB figures;
    private VolCerfVolant vol;
    private OiseauxAAttraper oiseaux;
    private TextMeshPro texte;
    private bool oiseauxAttrapes; // vrai après le premier cercle complet : plus d'aide
    private float tempsOiseaux;
    private Indice toucheB, joystickGauche;
    private MaterialPropertyBlock jaune;
    private bool indicesCherches, indicesMontres;
    private Coroutine compteur; // le minuteur de "Attrape les oiseaux !" en cours (null = arrêté)

    // Appelé une fois à la création : on retient les autres scripts du cerf-volant (OnEnable s'en sert juste après),
    // et on écoute les oiseaux (le premier cercle complet).
    private void Awake()
    {
        figures = GetComponent<FiguresBoutonB>();
        vol = GetComponent<VolCerfVolant>();
        oiseaux = GetComponent<OiseauxAAttraper>();
        if (oiseaux != null)
            oiseaux.CercleComplet += QuandCercleComplet;
    }

    // Appelé par OiseauxAAttraper quand le cercle de 5 oiseaux est complet : le texte "Attrape les oiseaux !" ne sert plus.
    private void QuandCercleComplet()
    {
        oiseauxAttrapes = true;
        if (texte != null)
            texte.gameObject.SetActive(false);
    }

    // Appelé quand quelque chose change : l'état du vol (EtatChange), une figure faite (FigureFaite), la fin du minuteur,
    // ou quand ce script s'allume. Montre ou cache les aides.
    private void Actualiser()
    {
        // Pendant le vol, pas pendant une chute ni quand "Vite !" est affiché.
        bool enVol = vol.EnVol && !vol.Tombe && !vol.AttendRelance && Camera.main != null;

        // 1) Avant la 1re figure : les manettes.
        MontrerIndices(enVol && figures.FiguresFaites == 0);

        // 2) Après la 1re figure : les oiseaux (s'il y en a sur ce cerf-volant) pendant 3,5 s de vol, puis plus rien.
        if (figures.FiguresFaites > 0 && tempsOiseaux < dureeOiseaux && compteur == null && gameObject.activeInHierarchy)
            compteur = StartCoroutine(CompterTempsOiseaux());
        bool montrer = enVol && figures.FiguresFaites > 0 && oiseaux != null && !oiseauxAttrapes && tempsOiseaux < dureeOiseaux;
        if (texte == null)
        {
            if (!montrer)
                return;
            Creer(Camera.main.transform);
        }
        texte.gameObject.SetActive(montrer);
    }

    // Coroutine lancée par Actualiser après la 1re figure : compte 3,5 s de vol (le temps passé tombé ne compte pas),
    // puis s'arrête toute seule et fait cacher le texte.
    private IEnumerator CompterTempsOiseaux()
    {
        while (tempsOiseaux < dureeOiseaux)
        {
            if (vol.EnVol && !vol.Tombe)
                tempsOiseaux += Time.deltaTime;
            yield return null; // on attend l'image suivante
        }
        compteur = null;
        Actualiser();
    }

    // Allume ou éteint les aides des manettes (touche B et joystick en jaune, avec leurs flèches). Appelé par Actualiser et OnDisable.
    // La première fois qu'on les montre, on cherche les pièces des manettes dans la scène.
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
    // Fabrique aussi sa flèche (cachée). Appelé une seule fois par MontrerIndices.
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
            fleche.gameObject.AddComponent<MeshFilter>().sharedMesh = ChargeBombe.MaillageFleche();
            fleche.gameObject.AddComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Sprites/Default")) { color = couleur };
            fleche.gameObject.SetActive(false);
            return new Indice { piece = objet, rendus = rendus, fleche = fleche, joystick = joystick };
        }
        return null; // pas de manette dessinée (mains suivies) : pas d'indice
    }

    // Vrai si un des parents de l'objet porte "Right" (ou "Left") dans son nom : il est sur cette manette. Appelé par CreerIndice.
    private static bool SurLaManette(Transform objet, string cote)
    {
        for (Transform parent = objet.parent; parent != null; parent = parent.parent)
            if (parent.name.Contains(cote))
                return true;
        return false;
    }

    // Quand le script s'allume : on écoute le vol et les figures (au lieu de les regarder à chaque image),
    // et on se met tout de suite dans le bon état.
    private void OnEnable()
    {
        Application.onBeforeRender += PlacerFleches;
        vol.EtatChange += Actualiser;
        figures.FigureFaite += Actualiser;
        Actualiser();
    }

    // Placées juste avant l'image, après la mise à jour des manettes : elles ne traînent pas derrière les mains.
    // (Appelé par Unity avant chaque image, tant que ce script est allumé ; ne fait rien si les aides sont cachées.)
    [BeforeRenderOrder(int.MaxValue)]
    private void PlacerFleches()
    {
        if (!indicesMontres || Camera.main == null)
            return;
        Placer(toucheB);
        Placer(joystickGauche);
    }

    // Pose la flèche d'une aide au-dessus de sa pièce de manette, en la faisant bouger. Appelé par PlacerFleches.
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

    // Crée le texte "Attrape les oiseaux !", accroché à la tête, placé comme "Vite !" (MessageRelance) : bien dans le champ de vision.
    // Appelé une seule fois par Actualiser, la première fois qu'on doit l'afficher.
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

    // Quand le script s'éteint (ou que le cerf-volant est caché) : on arrête d'écouter, on arrête le minuteur et on cache les aides.
    private void OnDisable()
    {
        Application.onBeforeRender -= PlacerFleches;
        vol.EtatChange -= Actualiser;
        figures.FigureFaite -= Actualiser;
        if (compteur != null)
            StopCoroutine(compteur);
        compteur = null;
        if (texte != null)
            texte.gameObject.SetActive(false);
        MontrerIndices(false);
    }

    // Quand le cerf-volant est détruit : on arrête d'écouter les oiseaux et on détruit le texte et les flèches (des objets à part).
    private void OnDestroy()
    {
        if (oiseaux != null)
            oiseaux.CercleComplet -= QuandCercleComplet;
        if (texte != null)
            Destroy(texte.gameObject);
        foreach (Indice indice in new[] { toucheB, joystickGauche })
            if (indice != null && indice.fleche != null)
                Destroy(indice.fleche.gameObject);
    }
}
