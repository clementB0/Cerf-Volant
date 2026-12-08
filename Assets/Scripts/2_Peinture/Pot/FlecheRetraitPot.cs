using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// FONCTIONNALITÉ : un pot est clipsé sur le pistolet et on approche la main pour le reprendre (on le survole) :
// une flèche jaune apparaît sous le pot, pointée à l'opposé du pot, et fait de petits allers-retours :
// "tire-le par là pour l'enlever".
// Elle est collée au fond du pot : si on penche ou retourne le pistolet, elle tourne avec lui.
// Elle disparaît dès que la main s'éloigne ou que le pot est retiré.
// Rien à poser dans la scène : au chargement, ce script se met tout seul sur chaque pistolet (LogementPot).
[RequireComponent(typeof(LogementPot))]
public class FlecheRetraitPot : MonoBehaviour
{
    private const float longueur = 0.05f;   // la flèche fait 5 cm
    private const float aile = 0.02f;       // chaque branche de la pointe : 2 cm sur le côté et 2 cm vers le haut
    private const float ecart = 0.025f;     // à 2,5 cm sous le bas du pot
    private const float amplitude = 0.015f; // elle va et vient de 1,5 cm
    private const float epaisseur = 0.006f;
    private static readonly Color couleur = new Color(1f, 0.85f, 0.2f); // jaune vif, comme les textes d'indication

    private LogementPot socket;
    private XRGrabInteractable pistolet;
    private GameObject fleche;       // contient les deux traits : la tige et la pointe
    private LineRenderer tige;
    private LineRenderer pointe;
    private PotPeinture pot;      // le pot clipsé (vide s'il n'y en a pas)
    private bool relache;            // vrai une fois que la main qui a clipsé le pot l'a lâché

    // Appelée toute seule par Unity au lancement du jeu : à chaque scène chargée, ajoute ce script sur chaque pistolet.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Brancher()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            // "Include" : le pistolet est caché jusqu'à l'étape de la peinture.
            foreach (LogementPot pistolet in FindObjectsByType<LogementPot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (pistolet.gameObject.scene == scene && !pistolet.TryGetComponent(out FlecheRetraitPot _))
                    pistolet.gameObject.AddComponent<FlecheRetraitPot>();
        };
    }

    // Au tout début (quand le pistolet apparaît) : crée la flèche (cachée), faite de deux traits.
    private void Awake()
    {
        socket = GetComponent<LogementPot>();
        pistolet = GetComponent<XRGrabInteractable>();
        if (socket.InsertionPoint == null)
        {
            enabled = false;
            return;
        }

        // La flèche : un trait droit (la tige) et un trait en "V" au bout (la pointe).
        fleche = new GameObject("Fleche retrait pot");
        fleche.transform.SetParent(transform, false);
        Material matiere = new Material(Shader.Find("Sprites/Default"));
        tige = CreerTrait(matiere, 2);
        pointe = CreerTrait(matiere, 3);
        fleche.SetActive(false);
    }

    // Crée un trait jaune de ce nombre de points. Appelée deux fois par Awake (la tige, puis la pointe).
    private LineRenderer CreerTrait(Material matiere, int points)
    {
        LineRenderer trait = new GameObject("Trait").AddComponent<LineRenderer>();
        trait.transform.SetParent(fleche.transform, false);
        trait.useWorldSpace = true; // ses points sont recalculés à chaque image à partir du pot
        trait.sharedMaterial = matiere;
        trait.startColor = trait.endColor = couleur;
        trait.widthMultiplier = epaisseur;
        trait.numCornerVertices = 3; // le coin du "V" reste bien plein
        trait.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trait.positionCount = points;
        return trait;
    }

    // Placée juste avant l'affichage (après le suivi des manettes et le LateUpdate du LogementPot) :
    // sinon elle montre la place du pot à l'image d'avant et se décolle quand on bouge le pistolet.
    // Quand le pistolet s'allume : Unity appellera Placer juste avant chaque image.
    private void OnEnable() => Application.onBeforeRender += Placer;

    // Quand le pistolet s'éteint : Unity n'appelle plus Placer.
    private void OnDisable() => Application.onBeforeRender -= Placer;

    // Reste appelée à chaque image (comme un Update, mais juste avant l'affichage) : la flèche doit suivre le pot
    // collé au pistolet, et il faut regarder à chaque image si une main survole le pot.
    [BeforeRenderOrder(int.MaxValue)]
    private void Placer()
    {
        PotPeinture clipse = socket.LockedReservoir;
        if (clipse != pot)
        {
            pot = clipse;
            relache = false; // un pot vient d'être clipsé : la main le tient encore, ce n'est pas le moment de dire "tire"
        }
        if (pot != null && !pot.Grab.isSelected)
            relache = true;

        // On la montre quand une main revient sur le pot, et tant qu'elle le tient pour le tirer.
        // La boîte de collision du pot (elle a la taille du pot) : elle sert à trouver son fond.
        BoxCollider boite = pot != null ? pot.GetComponent<BoxCollider>() : null;
        bool afficher = boite != null && relache && (pot.Grab.isSelected || MainLibreDessus());
        fleche.SetActive(afficher);
        if (!afficher)
            return;

        // Le fond du pot et la direction "vers son fond", calculés dans le repère du pot à chaque image :
        // la flèche reste collée sous le pot même si on penche ou retourne le pistolet.
        Vector3 bas = pot.transform.TransformPoint(boite.center + Vector3.down * boite.size.y / 2f);
        Vector3 versLeBas = -pot.transform.up;

        // Elle s'éloigne du fond puis revient, deux fois par seconde : le geste à faire.
        float va = Mathf.Abs(Mathf.Sin(Time.time * Mathf.PI * 2f)) * amplitude;
        Vector3 depart = bas + versLeBas * (ecart + va);
        Vector3 bout = depart + versLeBas * longueur;
        tige.SetPosition(0, depart);
        tige.SetPosition(1, bout);

        // Les deux branches de la pointe partent sur les côtés "vus par le joueur" : la flèche est toujours de face.
        Transform tete = Camera.main != null ? Camera.main.transform : transform;
        Vector3 cote = Vector3.Cross(versLeBas, tete.position - bout).normalized * aile;
        pointe.SetPosition(0, bout - versLeBas * aile + cote);
        pointe.SetPosition(1, bout);
        pointe.SetPosition(2, bout - versLeBas * aile - cote);
    }

    // Une main survole-t-elle le pot ? La main qui tient le pistolet ne compte pas : elle est toujours tout près du pot.
    private bool MainLibreDessus()
    {
        foreach (IXRHoverInteractor main in pot.Grab.interactorsHovering)
            if (!(main is IXRSelectInteractor prise && prise.IsSelecting(pistolet)))
                return true;
        return false;
    }

    // Quand le pistolet est supprimé : la flèche est supprimée avec lui.
    private void OnDestroy()
    {
        if (fleche != null)
            Destroy(fleche);
    }
}
