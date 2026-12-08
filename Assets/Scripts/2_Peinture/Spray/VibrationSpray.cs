using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// La manette qui tient le pistolet ou la bombe reçoit de petites impulsions pendant la pulvérisation.
// Les outils déjà présents dans la scène reçoivent ce composant au chargement.
public class VibrationSpray : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] private float force = 0.24f;
    [SerializeField, Min(0.01f)] private float intervalle = 0.06f;

    private GachetteSpray spray;
    private ParticulesSpray jet;
    private XRGrabInteractable prise;
    private ChargeBombe reservoir;
    private float prochaine;

    // Appelée toute seule par Unity au lancement du jeu : à chaque scène chargée, ajoute ce script sur chaque outil de spray.
    // Inclut les bombes cachées qui seront activées à leur étape de jeu.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Brancher()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            foreach (GachetteSpray objet in FindObjectsByType<GachetteSpray>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (objet.gameObject.scene == scene && !objet.TryGetComponent(out VibrationSpray _))
                    objet.gameObject.AddComponent<VibrationSpray>();
        };
    }

    // Au tout début : note les autres scripts de l'outil (gâchette, jet, prise, charge).
    private void Awake()
    {
        spray = GetComponent<GachetteSpray>();
        jet = GetComponent<ParticulesSpray>();
        prise = GetComponent<XRGrabInteractable>();
        reservoir = GetComponent<ChargeBombe>();
    }

    // Reste en Update : tant qu'on appuie sur la gâchette, il faut renvoyer une petite impulsion à intervalles réguliers.
    private void Update()
    {
        if (!spray.IsSpraying || jet == null || !jet.isActiveAndEnabled || (reservoir != null && reservoir.Charge <= 0f))
        {
            prochaine = 0f;
            return;
        }

        if (Time.time < prochaine || prise.firstInteractorSelecting is not XRBaseInputInteractor manette)
            return;

        // Le léger chevauchement évite une coupure entre deux images. Une main suivie seule ne peut pas vibrer.
        manette.SendHapticImpulse(force, intervalle * 1.5f);
        prochaine = Time.time + intervalle;
    }
}
