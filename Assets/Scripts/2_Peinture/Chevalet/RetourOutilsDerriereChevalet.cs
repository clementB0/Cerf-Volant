using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// FONCTIONNALITÉ : un outil (pistolet, pot, crayon...) qui tombe derrière le chevalet du cerf-volant est hors de portée.
// "Derrière" = de l'autre côté d'une ligne tracée au pied du chevalet, sur toute la largeur de la table et aussi loin qu'il soit.
// S'il y reste 2 secondes, il fait "pouf" et revient à sa place de départ (celle de ZoneRetourObjets), dans un autre pouf.
// À mettre sur l'objet "PieceDecoupee", avec ChevaletPeinture.
[RequireComponent(typeof(ChevaletPeinture))]
public class RetourOutilsDerriereChevalet : MonoBehaviour
{
    [SerializeField] private float attente = 2f;        // 2 secondes derrière le chevalet avant de revenir
    [SerializeField] private float hauteur = 0.5f;      // jusqu'à 50 cm au-dessus de la table

    private ChevaletPeinture chevalet;
    private ZoneRetourObjets[] zones;                                       // elles savent où chaque outil est né
    private readonly Dictionary<Transform, float> arrives = new Dictionary<Transform, float>(); // depuis quand il est derrière

    // Au tout début (quand la pièce apparaît) : le script s'éteint (pas encore de chevalet) et écoute le chevalet,
    // qui prévient quand il est posé puis retiré.
    // (L'écoute est dans Awake/OnDestroy et pas OnEnable/OnDisable : elle doit continuer pendant que le script est éteint.)
    private void Awake()
    {
        chevalet = GetComponent<ChevaletPeinture>();
        zones = FindObjectsByType<ZoneRetourObjets>(FindObjectsSortMode.None);
        chevalet.EstPoseChange += ChevaletChange;
        enabled = false;
    }

    // Quand la pièce est supprimée : on n'écoute plus.
    private void OnDestroy()
    {
        chevalet.EstPoseChange -= ChevaletChange;
    }

    // Appelée par le chevalet quand il vient d'être posé ou retiré : on ne surveille les outils que tant qu'il est là.
    private void ChevaletChange()
    {
        enabled = chevalet.EstPose;
        arrives.Clear();
    }

    // Reste en Update (seulement tant que le chevalet est posé) : il faut regarder à chaque image où est chaque outil
    // et compter depuis combien de temps il est derrière le chevalet.
    private void Update()
    {
        foreach (ZoneRetourObjets zone in zones)
        {
            foreach (Transform outil in zone.Objets)
            {
                if (outil == null || !outil.gameObject.activeInHierarchy || !EstDerriere(outil.position) || RetourBloque(outil))
                {
                    arrives.Remove(outil);
                    continue;
                }
                if (!arrives.TryGetValue(outil, out float depuis))
                {
                    arrives[outil] = Time.time;
                    continue;
                }
                if (Time.time - depuis < attente)
                    continue;

                // Pouf là où il est, puis pouf à sa place de départ.
                chevalet.Pouf(outil.position);
                zone.Replacer(outil);
                chevalet.Pouf(outil.position);
                arrives.Remove(outil);
            }
        }
    }

    // Derrière la ligne du chevalet (vu du joueur), à n'importe quelle distance, sur toute la largeur, et sur la table.
    // Appelée par Update pour chaque outil.
    private bool EstDerriere(Vector3 position)
    {
        Vector3 ecart = position - chevalet.PiedChevalet;
        float loin = Vector3.Dot(ecart, chevalet.Devant);
        return loin > 0.02f && ecart.y > -0.1f && ecart.y < hauteur;
    }

    // On laisse en place les outils tenus, les pots clipsés et les outils dont le coffre a coupé la prise.
    // Appelée par Update pour chaque outil ; renvoie vrai s'il ne faut pas le ramener.
    private static bool RetourBloque(Transform outil)
    {
        if (outil.TryGetComponent(out PotPeinture pot) && pot.OnRail)
            return true;
        XRGrabInteractable prise = outil.GetComponentInChildren<XRGrabInteractable>();
        return prise != null && (prise.isSelected || !prise.enabled);
    }
}
