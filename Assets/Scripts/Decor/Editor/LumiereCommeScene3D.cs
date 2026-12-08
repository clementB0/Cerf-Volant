using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.SceneManagement;

// OUTIL (dans l'éditeur seulement) : menu "Clement > Lumière : comme la scène 3D, puis cuire".
// Pour la scène ouverte (GameScene, MainMenu...) :
//  1) chaque lumière qui existe aussi dans la scène 3D (Ajout3D : "Directional Light", "Area Light"...) prend exactement
//     ses réglages (couleur, intensité, ombres...) et sa place ; une lumière "cuite" passe en "mixte" (voir plus bas) ;
//  2) la scène est enregistrée, puis la lumière est "cuite" (Generate Lighting) : elle est calculée une fois pour toutes
//     et rangée dans des textures (lightmaps), comme dans la scène 3D. La cuisson peut prendre plusieurs minutes
//     (la barre de progression est en bas à droite d'Unity) ; la scène est enregistrée toute seule à la fin.
// Les lumières en plus dans la scène ouverte (ex. "Point Light") ne sont pas touchées.
public static class LumiereCommeScene3D
{
    private const string scene3D = "Assets/Scenes/Jeu/Ajout3D.unity";

    // Appelé quand on clique sur le menu : copie les lumières de la scène 3D dans la scène ouverte, enregistre, puis lance la cuisson.
    [MenuItem("Clement/Lumière : comme la scène 3D, puis cuire")]
    private static void Lancer()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path == scene3D)
        {
            EditorUtility.DisplayDialog("Lumière", "Ouvre la scène à régler (GameScene, MainMenu...), pas la scène 3D elle-même.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return; // l'utilisateur a annulé

        // 1) La scène 3D, ouverte à côté le temps de copier ses lumières.
        Scene modele = EditorSceneManager.OpenScene(scene3D, OpenSceneMode.Additive);
        int copiees = 0;
        foreach (GameObject racine in modele.GetRootGameObjects())
        {
            foreach (Light lumiere in racine.GetComponentsInChildren<Light>(true))
            {
                Light cible = Trouver(scene, lumiere.name);
                if (cible == null)
                    continue;
                Undo.RecordObject(cible, "Lumière comme la scène 3D");
                Undo.RecordObject(cible.transform, "Lumière comme la scène 3D");
                ComponentUtility.CopyComponent(lumiere);
                ComponentUtility.PasteComponentValues(cible);
                cible.transform.SetPositionAndRotation(lumiere.transform.position, lumiere.transform.rotation);
                // Une lumière "cuite" n'éclaire plus rien tant que la cuisson n'est pas finie et enregistrée (tout devient noir).
                // En "mixte", elle éclaire tout de suite, et la cuisson ajoute en plus la lumière qui rebondit.
                if (cible.lightmapBakeType == LightmapBakeType.Baked && cible.type != LightType.Rectangle && cible.type != LightType.Disc)
                    cible.lightmapBakeType = LightmapBakeType.Mixed;
                copiees++;
            }
        }
        EditorSceneManager.CloseScene(modele, true);
        SceneManager.SetActiveScene(scene);

        if (copiees == 0)
        {
            EditorUtility.DisplayDialog("Lumière", "Aucune lumière de la scène 3D n'a le même nom dans cette scène.", "OK");
            return;
        }

        // 2) On enregistre, puis on cuit. À la fin de la cuisson, on enregistre encore (la scène garde ses lightmaps).
        EditorSceneManager.SaveScene(scene);
        Lightmapping.bakeCompleted += Fin;
        if (!Lightmapping.BakeAsync())
        {
            Lightmapping.bakeCompleted -= Fin;
            EditorUtility.DisplayDialog("Lumière", copiees + " lumière(s) réglée(s), mais la cuisson n'a pas pu démarrer.", "OK");
            return;
        }
        Debug.Log(copiees + " lumière(s) réglée(s) comme la scène 3D. Cuisson en cours (barre en bas à droite)...");
    }

    // Appelé par l'event "cuisson terminée" (bakeCompleted) : on se désabonne et on enregistre la scène.
    private static void Fin()
    {
        Lightmapping.bakeCompleted -= Fin;
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        Debug.Log("Lumière cuite et scène enregistrée.");
    }

    // La lumière de ce nom dans la scène (n'importe où dans la hiérarchie).
    private static Light Trouver(Scene scene, string nom)
    {
        foreach (GameObject racine in scene.GetRootGameObjects())
            foreach (Light lumiere in racine.GetComponentsInChildren<Light>(true))
                if (lumiere.name == nom)
                    return lumiere;
        return null;
    }
}
