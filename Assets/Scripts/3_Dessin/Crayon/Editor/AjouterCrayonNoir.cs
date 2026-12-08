using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// OUTIL (dans l'éditeur seulement) : menu "Clement > Crayons : ajouter un crayon noir".
// Dans la scène ouverte, il duplique le dernier crayon de la rangée des grands ("Crayon_06_Grand", comme Ctrl+D),
// le nomme "Crayon_07_Grand", lui met le corps noir (M_crayon_noir) et un trait noir, et le pose 7 cm plus loin dans la rangée.
// La copie est ajoutée partout où le crayon d'origine est listé (ex. le respawn du sol).
// Tout s'annule avec Ctrl+Z. Après : Ctrl+S pour enregistrer la scène.
public static class AjouterCrayonNoir
{
    private const float ecart = 0.07f; // distance entre deux crayons de la rangée (7 cm)
    private const string materiau = "Assets/3D/Texture/Materials/M_crayon_noir.mat";

    // Appelé par le menu : copie "Crayon_06_Grand" en "Crayon_07_Grand", noir, 7 cm plus loin dans la rangée.
    [MenuItem("Clement/Crayons : ajouter un crayon noir")]
    private static void Lancer()
    {
        Scene scene = SceneManager.GetActiveScene();
        CrayonDessin modele = null;
        foreach (CrayonDessin crayon in Object.FindObjectsByType<CrayonDessin>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (crayon.gameObject.scene != scene)
                continue;
            if (crayon.name == "Crayon_07_Grand")
            {
                EditorUtility.DisplayDialog("Crayon noir", "Il y a déjà un \"Crayon_07_Grand\" dans la scène.", "OK");
                return;
            }
            if (crayon.name == "Crayon_06_Grand")
                modele = crayon;
        }
        Material noir = AssetDatabase.LoadAssetAtPath<Material>(materiau);
        if (modele == null || noir == null)
        {
            EditorUtility.DisplayDialog("Crayon noir", modele == null ? "Pas de \"Crayon_06_Grand\" dans la scène ouverte." : "Matériau introuvable : " + materiau, "OK");
            return;
        }

        Undo.SetCurrentGroupName("Ajouter un crayon noir");
        int groupe = Undo.GetCurrentGroup();

        // La copie (comme Ctrl+D : même parent), ajoutée aux mêmes listes que le modèle.
        Selection.activeGameObject = modele.gameObject;
        Unsupported.DuplicateGameObjectsUsingPasteboard();
        GameObject copie = Selection.activeGameObject;
        OutilCouleursPots.AjouterAuxListes(scene, modele.gameObject, copie);

        Undo.RecordObject(copie, "Nom du crayon");
        copie.name = "Crayon_07_Grand";

        // Le trait (et le repère de couleur) en noir.
        SerializedObject champs = new SerializedObject(copie.GetComponent<CrayonDessin>());
        champs.FindProperty("couleurMine").colorValue = new Color(0.08f, 0.08f, 0.08f);
        champs.ApplyModifiedProperties();

        // Le corps du crayon en noir (seulement son propre maillage, pas le repère de couleur).
        Renderer corps = copie.GetComponent<Renderer>();
        if (corps != null)
        {
            Undo.RecordObject(corps, "Corps du crayon");
            corps.sharedMaterial = noir;
        }

        // 7 cm plus loin dans la rangée (vers la droite de la rangée, comme les autres crayons).
        Undo.RecordObject(copie.transform, "Place du crayon");
        copie.transform.localPosition = modele.transform.localPosition + Vector3.right * ecart;

        Undo.CollapseUndoOperations(groupe);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Crayon noir ajouté au bout de la rangée des grands. Fais Ctrl+S pour enregistrer la scène.");
    }
}
