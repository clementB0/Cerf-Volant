using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// FONCTIONNALITÉ : en main, le cutter est tenu un peu plus haut (il monte sur l'axe y de la main), comme les crayons.
// Rien à poser dans la scène : au chargement de chaque scène, tous les cutters (ceux que suit un DecoupeAuCutter) sont réglés tout seuls.
public static class CutterPlusHautEnMain
{
    private const float hauteur = 0.02f; // le cutter monte de 2 cm dans la main (à changer ici)

    // Appelée toute seule par Unity au lancement du jeu, avant la première scène : s'abonne à l'event "une scène vient d'être chargée".
    // À chaque scène chargée, le point d'attache de chaque cutter est descendu de "hauteur" (donc le cutter monte dans la main).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Brancher()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            // Plusieurs ateliers peuvent suivre le même cutter : on ne le monte qu'une fois.
            HashSet<Transform> dejaFaits = new HashSet<Transform>();
            // "Include" : aussi les ateliers encore cachés (ils apparaissent quand on choisit un cerf-volant).
            foreach (DecoupeAuCutter traceur in Object.FindObjectsByType<DecoupeAuCutter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (traceur.Pointe == null)
                    continue;
                XRGrabInteractable prise = traceur.Pointe.GetComponentInParent<XRGrabInteractable>(true);
                if (prise == null || prise.attachTransform == null)
                    continue;
                Transform attache = prise.attachTransform;
                // La main se cale sur le point d'attache : on le descend, donc le cutter monte dans la main.
                if (attache.gameObject.scene == scene && dejaFaits.Add(attache))
                    attache.position -= attache.up * hauteur;
            }
        };
    }
}
