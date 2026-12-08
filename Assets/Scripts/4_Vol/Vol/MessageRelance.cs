using System.Collections;
using TMPro;
using UnityEngine;

// FONCTIONNALITÉ : après une chute (une poignée a été lâchée), "Vite !" s'affiche tout près des yeux,
// avec une flèche vers le haut de chaque côté qui fait un va-et-vient rapide : il faut lever les deux poignées d'un coup pour le faire repartir.
// Le message disparaît dès que le cerf-volant repart (voir VolCerfVolant : AttendRelance).
// Il s'affiche aussi pour le tout premier envol : cordes accrochées, poignées en main, il faut le relever (AttendPremierEnvol).
// À mettre sur "PieceDecoupee", avec VolCerfVolant.
[RequireComponent(typeof(VolCerfVolant))]
public class MessageRelance : MonoBehaviour
{
    [SerializeField] private Color couleur = new Color(1f, 0.85f, 0.2f); // jaune vif, comme les autres indications
    [SerializeField] private float distance = 0.5f;                      // le message flotte à 50 cm devant les yeux
    private const float ecartFleches = 0.13f;                            // les flèches, juste à gauche et à droite du mot
    [SerializeField] private TMP_FontAsset police;                             // la police du message (North Kids SDF) ; vide = la police par défaut

    private VolCerfVolant vol;
    private Transform message;                              // "Vite !" + les deux flèches (accroché à la tête)
    private readonly Transform[] fleches = new Transform[2]; // à gauche, puis à droite du mot
    private Coroutine affichage;                             // l'animation du message en cours (null = message caché)

    // Appelé une fois à la création : on retient le script du vol (OnEnable s'en sert juste après).
    private void Awake()
    {
        vol = GetComponent<VolCerfVolant>();
    }

    // Quand le script s'allume : on écoute le vol (EtatChange), et on se met tout de suite dans le bon état.
    private void OnEnable()
    {
        vol.EtatChange += Actualiser;
        Actualiser();
    }

    // Appelé par VolCerfVolant quand son état change : on montre le message ou on le cache.
    private void Actualiser()
    {
        // On le montre quand le cerf-volant attend d'être relancé et qu'on tient les deux poignées.
        bool montrer = (vol.AttendRelance && vol.EnVol) || vol.AttendPremierEnvol; // après une chute, ou pour le tout premier envol
        if (!montrer)
            Cacher();
        else if (affichage == null && gameObject.activeInHierarchy)
            affichage = StartCoroutine(Afficher());
    }

    // Coroutine lancée par Actualiser : tourne à chaque image tant que le message est affiché (Cacher l'arrête).
    // Elle crée le message la première fois, puis fait bouger les flèches.
    private IEnumerator Afficher()
    {
        while (true)
        {
            if (message == null && Camera.main != null)
                Creer(Camera.main.transform);
            if (message != null)
            {
                message.gameObject.SetActive(true);

                // Les flèches font un va-et-vient rapide vers le haut et le bas (2 cm), trois fois par seconde : le geste à faire, vite !
                float bouge = Mathf.Sin(Time.time * Mathf.PI * 6f) * 0.02f;
                for (int i = 0; i < 2; i++)
                    fleches[i].localPosition = new Vector3(i == 0 ? -ecartFleches : ecartFleches, -0.03f + bouge, 0f);
            }
            yield return null; // on attend l'image suivante
        }
    }

    // Arrête l'animation et cache le message. Appelé par Actualiser et par OnDisable.
    private void Cacher()
    {
        if (affichage != null)
            StopCoroutine(affichage);
        affichage = null;
        if (message != null)
            message.gameObject.SetActive(false);
    }

    // Crée le message, accroché à la tête : il suit le regard, toujours au même endroit dans la vue.
    // Appelé une seule fois, la première fois qu'on doit l'afficher.
    private void Creer(Transform tete)
    {
        message = new GameObject("MessageRelance").transform;
        message.gameObject.layer = 5; // calque "UI" : l'appareil photo ne le filme pas
        message.SetParent(tete, false);
        message.localPosition = new Vector3(0f, -0.05f, distance);

        TextMeshPro texte = new GameObject("Texte").AddComponent<TextMeshPro>();
        texte.gameObject.layer = 5;
        texte.transform.SetParent(message, false);
        texte.rectTransform.sizeDelta = new Vector2(0.3f, 0.1f);
        texte.text = "Vite !";
        texte.fontSize = 0.6f; // environ 6 cm de haut
        if (police != null)
            texte.font = police; // la police choisie dans l'Inspector
        texte.fontStyle = FontStyles.Bold;
        texte.alignment = TextAlignmentOptions.Center;
        texte.color = couleur;

        // Deux flèches vers le haut (la même que pour les bombes, un peu plus grande).
        Mesh forme = ChargeBombe.MaillageFleche();
        Material matiere = new Material(Shader.Find("Sprites/Default")) { color = couleur };
        for (int i = 0; i < 2; i++)
        {
            GameObject fleche = new GameObject(i == 0 ? "FlecheGauche" : "FlecheDroite");
            fleche.layer = 5;
            fleche.transform.SetParent(message, false);
            fleche.transform.localScale = Vector3.one * 1.5f;
            fleche.AddComponent<MeshFilter>().sharedMesh = forme;
            fleche.AddComponent<MeshRenderer>().sharedMaterial = matiere;
            fleches[i] = fleche.transform;
        }
    }

    // Quand le script s'éteint (ou que le cerf-volant est caché) : on arrête d'écouter le vol et on cache le message.
    private void OnDisable()
    {
        vol.EtatChange -= Actualiser;
        Cacher();
    }

    // Quand le cerf-volant est détruit : on détruit aussi le message (il est accroché à la tête, pas au cerf-volant).
    private void OnDestroy()
    {
        if (message != null)
            Destroy(message.gameObject);
    }
}
