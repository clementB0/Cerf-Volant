using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// Le bouton JOUER du menu : quand son coupon est découpé, il lance le jeu
// (soit en chargeant une scène, soit en allumant le jeu dans la même scène avec MenuPuisJeu).
public class BoutonJouer : MonoBehaviour
{
    [Tooltip("Chemin ou nom d'une scène activée dans la liste de scènes du profil de build.")]
    [SerializeField] private string gameSceneName;
    [SerializeField] private CouponADecouper coupon;
    [SerializeField] private TMP_Text playLabel;
    [Tooltip("Scène finale : le jeu est dans la même scène que le menu. Rempli, on enchaîne sur le jeu au lieu de charger une scène.")]
    [SerializeField] private MenuPuisJeu menuPuisJeu;

    private bool cutValidated;

    // Appelé par l'événement de fin de découpe de PatronPointilles (réglé dans la scène), une seule fois :
    // le texte JOUER change de couleur, puis on lance la suite (LoadAfterFeedback).
    public void ChangeScene()
    {
        if (cutValidated)
            return;

        cutValidated = true;
        if (playLabel != null)
            playLabel.color = new Color(0.02f, 0.35f, 0.26f);

        if (menuPuisJeu != null)
        {
            StartCoroutine(LoadAfterFeedback(null));
            return;
        }

        string destination = gameSceneName?.Trim();
        if (string.IsNullOrEmpty(destination))
        {
            Debug.LogError("Menu : renseignez Game Scene Name sur le composant Play Button.", this);
        }
        else if (!Application.CanStreamedLevelBeLoaded(destination))
        {
            Debug.LogError($"Menu : la scène « {destination} » doit être activée dans les profils de build.", this);
            destination = null;
        }
        StartCoroutine(LoadAfterFeedback(destination));
    }

    // Coroutine lancée par ChangeScene : attend que le coupon ait fini de se séparer, puis lance le jeu
    // (MenuPuisJeu s'il est réglé, sinon chargement de la scène "destination").
    private IEnumerator LoadAfterFeedback(string destination)
    {
        if (coupon != null)
            yield return coupon.Separate();

        if (menuPuisJeu != null)
            menuPuisJeu.Lancer(); // éteint le menu (et ce composant avec) : c'est la dernière chose à faire ici
        else if (!string.IsNullOrEmpty(destination))
            SceneManager.LoadSceneAsync(destination);
    }
}
