using UnityEngine;

// FONCTIONNALITÉ : la scène finale (Ajout3D) commence par le menu, puis enchaîne sur le jeu, sans changer de scène.
// "Menu" (titre, coupon JOUER, crédits, cutter du menu) est visible au lancement ; "Jeu" (tout ce qui venait de GameScene) est éteint.
// Quand le coupon JOUER est découpé (BoutonJouer), le menu s'éteint et le jeu s'allume : ses scripts démarrent à ce moment-là,
// comme si GameScene venait d'être chargée.
// Après un rechargement en cours de partie (Y + gâchette : RechargerEnClignant), on repart directement dans le jeu, comme avant.
// Mis en place par l'outil "Outils > Scène finale : fusionner le menu et le jeu dans Ajout3D".
public class MenuPuisJeu : MonoBehaviour
{
    [SerializeField] private GameObject menu;
    [SerializeField] private GameObject jeu;

    private static bool menuPasse; // vrai dès que JOUER est découpé, et le reste même quand la scène est rechargée

    // Appelée toute seule par Unity à chaque lancement du jeu, avant tout le reste.
    // En Play dans l'éditeur sans rechargement du code, on repart bien du menu à chaque fois.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reinitialiser() => menuPasse = false;

    // Appelée à chaque chargement de la scène : affiche le menu et éteint le jeu, sauf si JOUER a déjà été découpé (on va droit au jeu).
    private void Awake()
    {
        if (menuPasse)
        {
            Lancer();
            return;
        }
        menu.SetActive(true);
        jeu.SetActive(false);
    }

    // Appelé par BoutonJouer quand le coupon JOUER est découpé (et par Awake après un rechargement) : éteint le menu, allume le jeu.
    public void Lancer()
    {
        menuPasse = true;
        menu.SetActive(false);
        jeu.SetActive(true);
    }
}
