using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// OUTIL (dans l'éditeur seulement) : menu "Outils > Scène finale : fusionner le menu et le jeu dans Ajout3D".
// Construit la scène finale dans Ajout3D (la scène 3D, dont la lumière est déjà cuite) :
//  1) on garde TOUT le décor de Ajout3D, sa lumière, ses lightmaps et ses réglages, sauf les doublons et ce qui est figé dans le ciel ;
//  2) on y apporte tout le jeu de GameScene (scripts, outils, cerfs-volants, joueur XR...), sans son décor (déjà dans Ajout3D)
//     ni ce qui ne sert plus (petits crayons, guitare) ;
//  3) on y apporte le menu de MainMenu (titre, coupon JOUER, crédits, cutter du menu) ;
//  4) le menu est rangé dans "Menu", le jeu dans "Jeu" (éteint) : MenuPuisJeu allume le jeu quand JOUER est découpé ;
//  5) Ajout3D devient la seule scène du build.
// GameScene et MainMenu ne sont PAS modifiées sur le disque (on les ouvre, on les vide en mémoire, on ne les enregistre pas).
// Le compte rendu (tout ce qui a été gardé, supprimé, rebranché) s'écrit dans la Console.
public static class FusionSceneFinale
{
    private const string Scene3D = "Assets/Scenes/Jeu/Ajout3D.unity";
    private const string SceneJeu = "Assets/Scenes/Jeu/GameScene.unity";
    private const string SceneMenu = "Assets/Scenes/Jeu/MainMenu.unity";

    // Ajout3D : tout le décor reste, sauf :
    private static readonly string[] SupprimerDe3D =
    {
        // l'ancien choix de cerf-volant (copie du menu) : celui de GameScene, complet, le remplace
        "ChoixCerfVolant", "CerfVolant Papillon", "CerfVolant Raie", "CerfVolant Dragon",
        // le joueur et les gestionnaires XR : ceux de GameScene, réglés pour le jeu, les remplacent
        "XR Origin (XR Rig)", "EventSystem", "XR Interaction Manager",
        // modèles posés sur la table, en double avec les vrais objets du jeu
        "SM_Cutter", "BOMBE_PEINTURE", "livre", "SM_Cloche", "SM_RADIO (1)", "SM_lady_bug", "SM_Boite_Crayons",
        // figés dans le ciel (modèles sans animation qui tourne)
        "SM_Poignee", "SM_birdLow", "SM_hirondelle_annimated",
    };

    // GameScene : en plus de tout le décor (les modèles 3D .fbx posés dans la scène), on enlève :
    private static readonly string[] SupprimerDeJeu =
    {
        "Directional Light", "Area Light", "Point Light", // les lumières de la scène 3D (cuites) les remplacent
        "Guitare",                                        // pas utilisée
    };

    // GameScene : ces objets restent allumés pendant le menu (le joueur, l'XR, le vent, la lumière d'appoint, le sol où l'on se tient).
    private static readonly string[] JeuToujoursAllume =
    {
        "XR Origin (XR Rig)", "EventSystem", "XR Interaction Manager", "Vent du décor",
        "Area Light - appoint temps réel", "Plane", "Radio_Modele3D", // la radio marche aussi pendant le menu
    };

    // MainMenu : on ne garde que le menu lui-même (tout le reste est en double avec Ajout3D ou GameScene).
    private static readonly string[] GarderDuMenu =
    {
        "Titre", "Crédits", "Coupon à découper", "Transition du menu", "Cutter_Menu", "Table (collision)",
    };
    private const string MenuToujoursAllume = "Hands Permissions Manager"; // autorisations du suivi des mains : gardé, hors du menu

    private const float RayonHerbeAuVent = 20f; // le vent fait bouger l'herbe à moins de 20 m du joueur

    // Appelée quand on clique sur le menu "Outils > Scène finale..." : demande confirmation, propose d'enregistrer, puis fusionne.
    [MenuItem("Outils/Scène finale : fusionner le menu et le jeu dans Ajout3D")]
    private static void Lancer()
    {
        if (!EditorUtility.DisplayDialog("Scène finale",
                "Le menu (MainMenu) et le jeu (GameScene) vont être fusionnés dans la scène 3D (Ajout3D), puis Ajout3D sera enregistrée.\n\n" +
                "GameScene et MainMenu ne sont pas modifiées. Le compte rendu sera dans la Console.", "Fusionner", "Annuler"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        Fusionner();
        EditorUtility.DisplayDialog("Scène finale", "C'est fait. Le compte rendu est dans la Console (lignes « !! » = à vérifier).", "OK");
    }

    // Sans fenêtre, pour Unity en ligne de commande : -batchmode -executeMethod FusionSceneFinale.EnLigneDeCommande
    public static void EnLigneDeCommande() => Fusionner();

    // Tout le travail de fusion, dans l'ordre : ouvrir les 3 scènes, trier les objets, brancher le vent, rebrancher les références,
    // supprimer, ranger dans "Menu" et "Jeu", poser MenuPuisJeu, enregistrer. Appelée par Lancer et EnLigneDeCommande.
    private static void Fusionner()
    {
        var rapport = new StringBuilder("SCÈNE FINALE — compte rendu\n");
        try
        {
            EditorUtility.DisplayProgressBar("Scène finale", "Ouverture des scènes...", 0.1f);
            Scene scene3D = EditorSceneManager.OpenScene(Scene3D, OpenSceneMode.Single);
            Scene sceneJeu = EditorSceneManager.OpenScene(SceneJeu, OpenSceneMode.Additive);
            Scene sceneMenu = EditorSceneManager.OpenScene(SceneMenu, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene3D); // ses réglages de lumière sont ceux qui restent

            // 1) Ce qu'on supprime, scène par scène.
            EditorUtility.DisplayProgressBar("Scène finale", "Tri des objets...", 0.2f);
            var supprimer = new List<GameObject>();
            rapport.AppendLine("\n--- Ajout3D : supprimés");
            foreach (GameObject racine in scene3D.GetRootGameObjects())
                if (SupprimerDe3D.Contains(racine.name))
                    Supprimer(racine, supprimer, rapport);

            rapport.AppendLine("\n--- GameScene : supprimés");
            foreach (GameObject racine in sceneJeu.GetRootGameObjects())
            {
                bool decor = PrefabUtility.IsAnyPrefabInstanceRoot(racine)
                             && PrefabUtility.GetPrefabAssetType(racine) == PrefabAssetType.Model;
                bool solEnDouble = racine.name == "Plane" && !APourComposant(racine, "TeleportationArea");
                if (!decor && !solEnDouble && !SupprimerDeJeu.Contains(racine.name))
                    continue;
                if (decor && PorteDesScripts(racine))
                {
                    rapport.AppendLine($"  GARDÉ (porte des scripts, à vérifier) : {racine.name}");
                    continue;
                }
                Supprimer(racine, supprimer, rapport);
            }
            foreach (GameObject racine in sceneJeu.GetRootGameObjects())
                foreach (Transform objet in racine.GetComponentsInChildren<Transform>(true))
                {
                    bool petitCrayon = objet.name.StartsWith("Crayon_") && objet.name.EndsWith("_Petit");
                    bool nuageEnDouble = objet.name == "Nuages" && objet.parent != null && objet.parent.name == "Vent du décor";
                    if (petitCrayon || nuageEnDouble)
                        Supprimer(objet.gameObject, supprimer, rapport);
                }

            rapport.AppendLine("\n--- MainMenu : supprimés (en double avec Ajout3D ou GameScene)");
            foreach (GameObject racine in sceneMenu.GetRootGameObjects())
                if (!GarderDuMenu.Contains(racine.name) && racine.name != MenuToujoursAllume)
                    Supprimer(racine, supprimer, rapport);

            // 2) Le vent : sur l'herbe et les nuages de Ajout3D (ceux de GameScene sont supprimés).
            EditorUtility.DisplayProgressBar("Scène finale", "Le vent sur l'herbe de la scène 3D...", 0.35f);
            BrancherLeVent(sceneJeu, scene3D, rapport);

            // 3) Ce qui pointait vers un objet supprimé est rebranché sur son équivalent gardé (même nom, même place dans la hiérarchie).
            EditorUtility.DisplayProgressBar("Scène finale", "Rebranchement des références...", 0.5f);
            var perdus = new HashSet<GameObject>(supprimer.SelectMany(o => o.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject));
            var gardesParOrdre = new[] { scene3D, sceneJeu, sceneMenu }
                .SelectMany(s => s.GetRootGameObjects()).Where(r => !perdus.Contains(r)).ToList();
            Rebrancher(gardesParOrdre, perdus, rapport);

            foreach (GameObject objet in supprimer)
                if (objet != null)
                    Object.DestroyImmediate(objet);

            // 4) On range : "Menu" et "Jeu". On note les racines avant de tout réunir dans Ajout3D.
            EditorUtility.DisplayProgressBar("Scène finale", "Réunion dans Ajout3D...", 0.75f);
            List<GameObject> racinesJeu = sceneJeu.GetRootGameObjects().Where(r => !JeuToujoursAllume.Contains(r.name)).ToList();
            List<GameObject> racinesMenu = sceneMenu.GetRootGameObjects().Where(r => r.name != MenuToujoursAllume).ToList();
            rapport.AppendLine("\n--- Gardés de GameScene, rangés dans \"Jeu\" (éteint jusqu'à JOUER)");
            foreach (GameObject r in racinesJeu) rapport.AppendLine("  " + r.name);
            rapport.AppendLine("\n--- Gardés de GameScene, toujours allumés");
            foreach (GameObject r in sceneJeu.GetRootGameObjects().Except(racinesJeu)) rapport.AppendLine("  " + r.name);
            rapport.AppendLine("\n--- Gardés de MainMenu, rangés dans \"Menu\"");
            foreach (GameObject r in racinesMenu) rapport.AppendLine("  " + r.name);

            SceneManager.MergeScenes(sceneJeu, scene3D);
            SceneManager.MergeScenes(sceneMenu, scene3D);

            GameObject menu = new GameObject("Menu");
            GameObject jeu = new GameObject("Jeu");
            SceneManager.MoveGameObjectToScene(menu, scene3D);
            SceneManager.MoveGameObjectToScene(jeu, scene3D);
            foreach (GameObject r in racinesMenu) r.transform.SetParent(menu.transform, true);
            foreach (GameObject r in racinesJeu) r.transform.SetParent(jeu.transform, true);
            jeu.SetActive(false);

            // 5) L'enchaînement : MenuPuisJeu, et le coupon JOUER qui l'appelle au lieu de charger GameScene.
            GameObject enchainement = new GameObject("Enchaînement menu → jeu");
            SceneManager.MoveGameObjectToScene(enchainement, scene3D);
            MenuPuisJeu bascule = enchainement.AddComponent<MenuPuisJeu>();
            enchainement.AddComponent<SansDeplacement>(); // pas de déplacement ni de saut dès le menu (celui de ChoixCerfVolant n'est allumé qu'avec le jeu)
            var reglages = new SerializedObject(bascule);
            reglages.FindProperty("menu").objectReferenceValue = menu;
            reglages.FindProperty("jeu").objectReferenceValue = jeu;
            reglages.ApplyModifiedPropertiesWithoutUndo();

            BoutonJouer jouer = menu.GetComponentInChildren<BoutonJouer>(true);
            if (jouer != null)
            {
                var bouton = new SerializedObject(jouer);
                bouton.FindProperty("menuPuisJeu").objectReferenceValue = bascule;
                bouton.FindProperty("gameSceneName").stringValue = "";
                bouton.ApplyModifiedPropertiesWithoutUndo();
            }
            else
                rapport.AppendLine("\n!! BoutonJouer introuvable : le coupon JOUER ne lancera pas le jeu.");

            // 6) Enregistrement, et Ajout3D seule scène du build (les deux autres restent dans la liste, décochées).
            EditorSceneManager.MarkSceneDirty(scene3D);
            EditorSceneManager.SaveScene(scene3D);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(Scene3D, true),
                new EditorBuildSettingsScene(SceneMenu, false),
                new EditorBuildSettingsScene(SceneJeu, false),
            };
            rapport.AppendLine("\nAjout3D enregistrée, et seule scène cochée du build.");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            Debug.Log(rapport.ToString());
        }
    }

    // Note un objet comme "à supprimer" (une seule fois) et l'écrit dans le compte rendu. La vraie suppression se fait plus tard, dans Fusionner.
    private static void Supprimer(GameObject objet, List<GameObject> liste, StringBuilder rapport)
    {
        if (liste.Contains(objet))
            return;
        liste.Add(objet);
        rapport.AppendLine("  " + Chemin(objet.transform) + (objet.activeSelf ? "" : " (éteint)"));
    }

    // Vrai si l'objet porte un composant dont le type a ce nom (ex. "TeleportationArea").
    private static bool APourComposant(GameObject objet, string type) =>
        objet.GetComponents<Component>().Any(c => c != null && c.GetType().Name == type);

    // Un script du projet (pas un composant d'Unity ou d'un package) quelque part dans l'objet.
    private static bool PorteDesScripts(GameObject objet) =>
        objet.GetComponentsInChildren<MonoBehaviour>(true).Any(m => m != null && m.GetType().Assembly.GetName().Name == "Assembly-CSharp");

    // L'herbe à moins de 20 m du joueur (petite et haute herbe) bouge au vent ; les nuages de la scène 3D dérivent.
    // Elles perdent seulement le drapeau "Batching Static" (un objet fusionné ne bouge plus) : leur lumière ne change pas.
    private static void BrancherLeVent(Scene sceneJeu, Scene scene3D, StringBuilder rapport)
    {
        VentDuDecor vent = sceneJeu.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<VentDuDecor>(true)).FirstOrDefault();
        if (vent == null)
        {
            rapport.AppendLine("\n!! Vent du décor introuvable dans GameScene.");
            return;
        }
        var herbes = new List<Transform>();
        foreach (GameObject racine in scene3D.GetRootGameObjects())
            foreach (Transform objet in racine.GetComponentsInChildren<Transform>(true))
            {
                if (!PrefabUtility.IsAnyPrefabInstanceRoot(objet.gameObject))
                    continue;
                string modele = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(objet.gameObject);
                bool herbe = modele.EndsWith("SM_Small_Grass.fbx") || modele.EndsWith("SM_Tall_Grass.fbx");
                Vector3 p = objet.position;
                if (herbe && new Vector2(p.x, p.z).magnitude <= RayonHerbeAuVent)
                {
                    herbes.Add(objet);
                    PasDeFusion(objet.gameObject);
                }
            }
        GameObject nuages = scene3D.GetRootGameObjects().FirstOrDefault(r => r.name == "Nuages (1)");
        if (nuages != null)
            PasDeFusion(nuages);

        var reglages = new SerializedObject(vent);
        reglages.FindProperty("nuages").objectReferenceValue = nuages != null ? nuages.transform : null;
        SerializedProperty liste = reglages.FindProperty("herbes");
        liste.arraySize = herbes.Count;
        for (int i = 0; i < herbes.Count; i++)
            liste.GetArrayElementAtIndex(i).objectReferenceValue = herbes[i];
        reglages.ApplyModifiedPropertiesWithoutUndo();
        rapport.AppendLine($"\n--- Vent du décor : {herbes.Count} touffes d'herbe de Ajout3D (à moins de {RayonHerbeAuVent} m), nuages = {(nuages != null ? nuages.name : "aucun")}");
    }

    // Retire le drapeau "Batching Static" de l'objet et de tous ses enfants, pour qu'ils puissent bouger. Appelée par BrancherLeVent.
    private static void PasDeFusion(GameObject racine)
    {
        foreach (Transform objet in racine.GetComponentsInChildren<Transform>(true))
        {
            StaticEditorFlags drapeaux = GameObjectUtility.GetStaticEditorFlags(objet.gameObject);
            if ((drapeaux & StaticEditorFlags.BatchingStatic) != 0)
                GameObjectUtility.SetStaticEditorFlags(objet.gameObject, drapeaux & ~StaticEditorFlags.BatchingStatic);
        }
    }

    // Toute référence (dans un script, un Canvas...) vers un objet supprimé est remplacée par l'objet gardé
    // au même chemin dans la hiérarchie (ex. la caméra du joueur de MainMenu -> celle du joueur de GameScene).
    // Sans équivalent, elle est vidée et signalée (« !! ») dans le compte rendu.
    private static void Rebrancher(List<GameObject> gardes, HashSet<GameObject> perdus, StringBuilder rapport)
    {
        var parChemin = new Dictionary<string, GameObject>();
        foreach (GameObject racine in gardes)
            foreach (Transform objet in racine.GetComponentsInChildren<Transform>(true))
                if (!perdus.Contains(objet.gameObject))
                    parChemin.TryAdd(Chemin(objet), objet.gameObject); // le premier trouvé gagne : Ajout3D d'abord

        rapport.AppendLine("\n--- Références rebranchées");
        int rebranchees = 0, videes = 0;
        foreach (GameObject racine in gardes)
            foreach (Component composant in racine.GetComponentsInChildren<Component>(true))
            {
                if (composant == null || composant is Transform || perdus.Contains(composant.gameObject))
                    continue;
                var objet = new SerializedObject(composant);
                SerializedProperty p = objet.GetIterator();
                bool modifie = false;
                while (p.Next(true))
                {
                    if (p.propertyType != SerializedPropertyType.ObjectReference || p.objectReferenceValue == null)
                        continue;
                    Object cible = p.objectReferenceValue;
                    GameObject go = cible as GameObject ?? (cible as Component)?.gameObject;
                    if (go == null || !perdus.Contains(go))
                        continue;

                    Object remplacant = null;
                    if (parChemin.TryGetValue(Chemin(go.transform), out GameObject pareil))
                        remplacant = cible is Component ? pareil.GetComponent(cible.GetType()) : pareil;
                    p.objectReferenceValue = remplacant;
                    modifie = true;
                    string ligne = $"{Chemin(composant.transform)} ({composant.GetType().Name}.{p.propertyPath}) -> {Chemin(go.transform)}";
                    if (remplacant != null) { rebranchees++; rapport.AppendLine("  " + ligne + " : rebranchée"); }
                    else { videes++; rapport.AppendLine("  !! " + ligne + " : vidée (pas d'équivalent)"); }
                }
                if (modifie)
                    objet.ApplyModifiedPropertiesWithoutUndo();
            }
        rapport.AppendLine($"  ({rebranchees} rebranchée(s), {videes} vidée(s))");
    }

    // Rend le chemin complet d'un objet dans la hiérarchie (ex. "Parent/Enfant/Objet").
    private static string Chemin(Transform t) => t.parent == null ? t.name : Chemin(t.parent) + "/" + t.name;
}
