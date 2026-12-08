using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Bouton Y de la manette : recharge la scène, derrière la fumée de FumeeRechargement si elle est branchée.
public class RechargerSceneBoutonY : MonoBehaviour
{
    [SerializeField]
    private InputActionReference buttonY;
    [SerializeField] private FumeeRechargement transition;

    private bool ownsAction;

    // Quand le script s'allume : écoute le bouton Y (et active l'action si personne ne l'avait encore fait).
    private void OnEnable()
    {
        var action = buttonY?.action;
        if (action == null)
            return;

        ownsAction = !action.enabled;
        action.performed += OnButtonY;
        action.Enable();
    }

    // Quand le script s'éteint : arrête d'écouter le bouton Y (et désactive l'action si c'est nous qui l'avions activée).
    private void OnDisable()
    {
        var action = buttonY?.action;
        if (action == null)
            return;

        action.performed -= OnButtonY;
        if (ownsAction)
            action.Disable();
    }

    // Appelé par l'Input System quand on appuie sur Y : recharge la scène actuelle avec la fumée.
    // Sans fumée branchée, charge la scène nommée "DecoupeTissu".
    private void OnButtonY(InputAction.CallbackContext context)
    {
        if (transition != null)
            transition.Reload(gameObject.scene.buildIndex);
        else
            SceneManager.LoadScene("DecoupeTissu");
    }
}

