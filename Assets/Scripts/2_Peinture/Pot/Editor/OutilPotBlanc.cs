using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// OUTIL (dans l'éditeur seulement) : menu "Clement > Peinture : ajouter un pot blanc".
// Dans la scène ouverte, il duplique le pot de peinture le plus à droite (comme Ctrl+D : même prefab, mêmes réglages),
// le nomme "MHS_Reservoir blanc", le met en blanc et le pose 13 cm plus à droite, dans la même rangée.
// La copie est ajoutée partout où le pot d'origine est listé (le pistolet, les transitions, TransitionPeintureMontage, le respawn...).
// Les autres pots ne changent pas. Tout s'annule avec Ctrl+Z. Après : Ctrl+S pour enregistrer la scène.
public static class OutilPotBlanc
{
    private const float ecart = 0.13f; // distance entre deux pots (13 cm, comme les autres)

    // Appelée quand on clique sur le menu "Clement > Peinture : ajouter un pot blanc" :
    // duplique le pot le plus à droite, le met en blanc et le pose à côté.
    [MenuItem("Clement/Peinture : ajouter un pot blanc")]
    private static void Lancer()
    {
        Scene scene = SceneManager.GetActiveScene();

        // Le pot le plus à droite (et on vérifie qu'il n'y a pas déjà un pot blanc).
        PotPeinture modele = null;
        foreach (GameObject racine in scene.GetRootGameObjects())
        {
            if (!racine.name.StartsWith("MHS_Reservoir") || !racine.TryGetComponent(out PotPeinture pot))
                continue;
            if (racine.name == "MHS_Reservoir blanc")
            {
                EditorUtility.DisplayDialog("Pot blanc", "Il y a déjà un \"MHS_Reservoir blanc\" dans la scène.", "OK");
                return;
            }
            if (modele == null || pot.transform.position.x > modele.transform.position.x)
                modele = pot;
        }
        if (modele == null)
        {
            EditorUtility.DisplayDialog("Pot blanc", "Pas de \"MHS_Reservoir ...\" dans la scène ouverte.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Ajouter un pot blanc");
        int groupe = Undo.GetCurrentGroup();

        // La copie (comme Ctrl+D), ajoutée aux mêmes listes que le modèle.
        Selection.activeGameObject = modele.gameObject;
        Unsupported.DuplicateGameObjectsUsingPasteboard();
        GameObject copie = Selection.activeGameObject;
        OutilCouleursPots.AjouterAuxListes(scene, modele.gameObject, copie);

        // Son nom, sa couleur (blanc), sa place.
        Undo.RecordObject(copie, "Nom du pot");
        copie.name = "MHS_Reservoir blanc";
        SerializedObject champs = new SerializedObject(copie.GetComponent<PotPeinture>());
        champs.FindProperty("paintColor").colorValue = Color.white;
        champs.ApplyModifiedProperties();
        Undo.RecordObject(copie.transform, "Place du pot");
        copie.transform.position = modele.transform.position + Vector3.right * ecart;

        Undo.CollapseUndoOperations(groupe);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Pot blanc ajouté à droite de \"" + modele.name + "\". Fais Ctrl+S pour enregistrer la scène.");
    }
}
