using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// FONCTIONNALITÉ : les crayons (et le cutter de la découpe) se lancent comme les bombes de peinture : lâchés, ils tombent (plus de retour instantané à leur place).
// Derrière le présentoir : pouf et retour après 2 s (ObjetsDerriereChevalet). Par terre : retour à leur place (RespawnZone).
// Au repos, ils sont immobiles (pas de physique) : sinon, serrés sur la table, ils se poussent et "dansent".
// Ils ne deviennent physiques qu'au moment où on les lâche, puis redeviennent immobiles dès qu'ils se sont arrêtés.
// Rien à poser dans la scène : au chargement, ce script se met tout seul sur chaque crayon (Pen) et sur le cutter de la découpe.
public class CrayonsLancables : MonoBehaviour
{
    [SerializeField] private float vitesseRepos = 0.05f;  // en dessous de 5 cm/s, il est considéré comme arrêté
    [SerializeField] private float tempsRepos = 0.2f;     // arrêté pendant 0,2 s (pas juste en haut d'un lancer) : il se fige
    [SerializeField] private float dureeMax = 4f;         // au bout de 4 s après le lâcher, il se fige quoi qu'il arrive

    private Rigidbody corps;
    private XRGrabInteractable prise;
    private bool enChute;   // lâché, il bouge avec la physique
    private float lache;    // le moment où on l'a lâché
    private float calme;    // depuis combien de temps il ne bouge presque plus

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Brancher()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            // "Include" : aussi les crayons encore cachés (ils apparaissent à leur étape).
            List<GameObject> objets = new List<GameObject>();
            foreach (Pen crayon in FindObjectsByType<Pen>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                objets.Add(crayon.gameObject);
            // Le cutter aussi (il ne revient plus à sa place à chaque étape de la découpe),
            // mais seulement s'il est suivi par un respawn (RespawnZone) : tombé par terre, il revient sur la table.
            foreach (TraceurCutter traceur in FindObjectsByType<TraceurCutter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                XRGrabInteractable cutter = traceur.Pointe != null ? traceur.Pointe.GetComponentInParent<XRGrabInteractable>(true) : null;
                if (cutter != null && !objets.Contains(cutter.gameObject) && SuiviParUnRespawn(cutter.transform))
                    objets.Add(cutter.gameObject);
            }

            foreach (GameObject crayon in objets)
            {
                if (crayon.scene != scene || crayon.TryGetComponent(out CrayonsLancables _))
                    continue;
                if (!crayon.TryGetComponent(out Rigidbody _) || !crayon.TryGetComponent(out XRGrabInteractable _))
                    continue;
                // Le script qui le remettait à sa place dès qu'on le lâchait.
                if (crayon.TryGetComponent(out Return retour))
                    retour.enabled = false;
                crayon.AddComponent<CrayonsLancables>();
            }
        };
    }

    private static bool SuiviParUnRespawn(Transform objet)
    {
        foreach (RespawnZone zone in FindObjectsByType<RespawnZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            foreach (Transform suivi in zone.Objets)
                if (suivi == objet)
                    return true;
        return false;
    }

    private void Awake()
    {
        corps = GetComponent<Rigidbody>();
        prise = GetComponent<XRGrabInteractable>();
        corps.isKinematic = true;   // immobile sur la table
        corps.useGravity = true;    // (servira une fois lâché)
        prise.throwOnDetach = true; // il garde l'élan de la main quand on le lâche : on peut le lancer
        prise.selectExited.AddListener(_ => Lacher());
    }

    // Lâché : XR vient de le remettre immobile (comme avant la prise) ; on le rend physique pour qu'il tombe ou vole.
    private void Lacher()
    {
        corps.isKinematic = false;
        enChute = true;
        lache = Time.time;
        calme = 0f;
    }

    private void FixedUpdate()
    {
        if (!enChute || prise.isSelected)
            return;

        // Il ne bouge presque plus (posé, ou remis à sa place par RespawnZone / ObjetsDerriereChevalet) ?
        calme = corps.linearVelocity.sqrMagnitude < vitesseRepos * vitesseRepos ? calme + Time.fixedDeltaTime : 0f;
        if (calme < tempsRepos && Time.time - lache < dureeMax)
            return;

        // Arrêté : il redevient immobile.
        corps.linearVelocity = Vector3.zero;
        corps.angularVelocity = Vector3.zero;
        corps.isKinematic = true;
        enChute = false;
    }
}
