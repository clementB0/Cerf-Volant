using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// FONCTIONNALITÉ : en main, le crayon est tenu un peu plus haut (il monte sur l'axe y de la main).
// Rien à poser dans la scène : au chargement de chaque scène, tous les crayons (CrayonDessin) sont réglés tout seuls.
public static class CrayonPlusHautEnMain
{
    private const float hauteur = 0.02f; // le crayon monte de 2 cm dans la main (à changer ici)

    // Appelé tout seul par Unity au lancement du jeu, avant la première scène.
    // À chaque scène chargée : descend le point d'attache de chaque crayon de cette scène.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Brancher()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            // "Include" : aussi les crayons encore cachés (ils apparaissent à leur étape).
            foreach (CrayonDessin crayon in Object.FindObjectsByType<CrayonDessin>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!crayon.TryGetComponent(out XRGrabInteractable prise) || prise.attachTransform == null)
                    continue;
                Transform attache = prise.attachTransform;
                // La main se cale sur le point d'attache : on le descend, donc le crayon monte dans la main.
                if (attache.gameObject.scene == scene) // seulement la scène qui vient d'arriver (pas deux fois le même crayon)
                    attache.position -= attache.up * hauteur;
            }
        };
    }
}
