using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// FONCTIONNALITÉ : la manette vibre un peu tant qu'on peint (pistolet à peinture et bombes).
// Rien à poser dans la scène : au chargement, ce script se met tout seul sur chaque objet qui peint (SprayInput).
public class VibrationSpray : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] private float force = 0.08f; // une petite vibration
    [SerializeField] private float intervalle = 0.08f;           // une impulsion toutes les 0,08 s : ça fait une vibration continue

    private SprayInput spray;             // sait si on est en train de peindre
    private XRGrabInteractable prise;     // sait quelle main tient l'objet
    private ReservoirBombe reservoir;     // une bombe vide ne vibre plus (facultatif)
    private float prochaine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Brancher()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            // "Include" : aussi les bombes encore cachées (elles apparaissent à leur étape).
            foreach (SprayInput objet in FindObjectsByType<SprayInput>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (objet.gameObject.scene == scene && !objet.TryGetComponent(out VibrationSpray _))
                    objet.gameObject.AddComponent<VibrationSpray>();
        };
    }

    private void Awake()
    {
        spray = GetComponent<SprayInput>();
        prise = GetComponent<XRGrabInteractable>();
        reservoir = GetComponent<ReservoirBombe>();
    }

    private void Update()
    {
        if (!spray.IsSpraying || Time.time < prochaine || (reservoir != null && reservoir.Charge <= 0f))
            return;
        if (prise.firstInteractorSelecting is XRBaseInputInteractor manette)
            manette.SendHapticImpulse(force, intervalle * 1.5f); // un peu plus longue que l'intervalle : pas de trou entre deux
        prochaine = Time.time + intervalle;
    }
}
