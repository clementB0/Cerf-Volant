using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Installe le prefab et vérifie les références de la coccinelle dans l’atelier.</summary>
public static class InstallerCoccinelle
{
    private const string Prefab = "Assets/Prefab/Coccinelle.prefab";
    private const string Scene = "Assets/Scenes/GameScene/GameScene.unity";
    private const string Verification = "CerfVolant.VerifierCoccinelle";

    [MenuItem("Tools/Cerf-Volant/Vérifier la marche et le rebond")]
    private static void VerifierEnJeu()
    {
        Exiger(EditorSceneManager.GetActiveScene().path == Scene, "Ouvre GameScene pour lancer la vérification.");
        SessionState.SetBool(Verification, true);
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    private static void EcouterLeModePlay()
    {
        EditorApplication.playModeStateChanged += etat =>
        {
            if (etat == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Verification, false))
            {
                SessionState.EraseBool(Verification);
                VerifierAnimation();
            }
        };
    }

    private static void VerifierAnimation()
    {
        var insecte = GameObject.Find("Table/Coccinelle").GetComponent<Coccinelle>();
        var visuel = insecte.transform.Find("Visuel");
        Vector3 position = insecte.transform.position;
        float hauteur = visuel.localScale.y;
        float lancement = Time.time;
        float debutCoup = -1f;
        float hauteurMin = hauteur;
        float hauteurMax = hauteur;

        // Observe les vraies mises à jour de Unity et termine le Play Mode même si une assertion échoue.
        void Observer()
        {
            try
            {
                if (debutCoup < 0f)
                {
                    if (Time.time - lancement < 2f)
                        return;
                    Exiger(Vector3.Distance(position, insecte.transform.position) > 0.025f,
                        "La coccinelle doit avoir marché sur le plateau.");
                    insecte.Ecraser();
                    debutCoup = Time.time;
                    return;
                }

                hauteurMin = Mathf.Min(hauteurMin, visuel.localScale.y);
                hauteurMax = Mathf.Max(hauteurMax, visuel.localScale.y);
                if (Time.time - debutCoup < 0.95f)
                    return;
                Exiger(hauteurMin < hauteur * 0.3f && hauteurMax > hauteur * 1.15f &&
                       Mathf.Abs(visuel.localScale.y - hauteur) < 0.01f,
                    "Le rebond doit comprimer, dépasser, puis retrouver la taille initiale.");
                Debug.Log("Coccinelle vérifiée en mode Play : marche, écrasement, rebond et retour à la forme initiale.");
            }
            catch (Exception probleme)
            {
                Debug.LogException(probleme);
            }
            EditorApplication.update -= Observer;
            EditorApplication.isPlaying = false;
        }

        EditorApplication.update += Observer;
    }

    [MenuItem("Tools/Cerf-Volant/Installer la coccinelle")]
    public static void Installer()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        var cheminModele = "Assets/3D/ASSETS/SM_lady_bug.fbx";
        var modele = AssetDatabase.LoadAssetAtPath<GameObject>(cheminModele);
        var materiau = AssetDatabase.LoadAssetAtPath<Material>("Assets/3D/Texture/Materials/M_ladybug.mat");
        Exiger(modele != null && materiau != null, "Modèle ou matériau introuvable.");
        var texture = materiau.GetTexture("_BaseColor") as Texture2D;
        Exiger(texture != null && texture.isReadable && materiau.GetTexture("_Roughness") != null,
            "Les deux textures doivent être attribuées et la couleur de base lisible.");

        // Le prefab conserve le lien au FBX. Le pivot intermédiaire déforme tout le modèle à partir des pattes.
        var racine = new GameObject("Coccinelle");
        var visuel = new GameObject("Visuel").transform;
        visuel.SetParent(racine.transform, false);
        var insecte = (GameObject)PrefabUtility.InstantiatePrefab(modele, visuel);
        insecte.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        var renderers = insecte.GetComponentsInChildren<MeshRenderer>();
        Exiger(renderers.Length == 1, "Le modèle devrait n’avoir qu’un renderer.");
        var rendu = renderers.Single();
        rendu.sharedMaterial = materiau;
        Bounds brut = rendu.bounds;
        float echelle = 0.09f / Mathf.Max(brut.size.x, brut.size.z);
        insecte.transform.localScale *= echelle;
        Bounds dimensions = rendu.bounds;
        insecte.transform.localPosition -= new Vector3(dimensions.center.x, dimensions.min.y, dimensions.center.z);
        dimensions = rendu.bounds;
        Exiger(dimensions.size.y < 0.075f, "L’orientation du modèle doit lui permettre de rester à plat.");

        var corps = racine.AddComponent<BoxCollider>();
        corps.center = dimensions.center;
        corps.size = dimensions.size;
        var rb = racine.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        var comportement = racine.AddComponent<Coccinelle>();
        var prefabProps = new SerializedObject(comportement);
        prefabProps.FindProperty("visuel").objectReferenceValue = visuel;
        prefabProps.FindProperty("carapace").objectReferenceValue = rendu;
        prefabProps.ApplyModifiedPropertiesWithoutUndo();
        var prefab = PrefabUtility.SaveAsPrefabAsset(racine, Prefab);
        UnityEngine.Object.DestroyImmediate(racine);
        Exiger(prefab != null, "Échec de l’enregistrement du prefab.");

        var scene = EditorSceneManager.OpenScene(Scene);
        var table = GameObject.Find("Table");
        var plateau = table.transform.Find("Plateau").GetComponent<Collider>();
        var transition = GameObject.Find("GestionTransitionCutToTag");
        var rig = GameObject.Find("XR Origin (XR Rig)");
        var etape = transition.GetComponent<TransitionDecoupePeinture>();
        var fin = transition.GetComponent<FinPeinture>();
        Exiger(plateau != null && etape != null && fin != null, "Références de l’atelier manquantes.");

        var ancienne = table.transform.Find("Coccinelle");
        if (ancienne != null)
            UnityEngine.Object.DestroyImmediate(ancienne.gameObject);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, table.transform);
        var position = table.transform.TransformPoint(new Vector3(0.50f, 0f, -0.13f));
        position.y = plateau.bounds.max.y + 0.004f;
        instance.transform.position = position;
        var script = instance.GetComponent<Coccinelle>();
        var props = new SerializedObject(script);
        props.FindProperty("plateau").objectReferenceValue = plateau;
        props.FindProperty("debutPeinture").objectReferenceValue = etape;
        props.FindProperty("finPeinture").objectReferenceValue = fin;
        var mains = props.FindProperty("mains");
        mains.arraySize = 2;
        var transforms = rig.GetComponentsInChildren<Transform>(true);
        mains.GetArrayElementAtIndex(0).objectReferenceValue = transforms.Single(t => t.name == "Left Controller");
        mains.GetArrayElementAtIndex(1).objectReferenceValue = transforms.Single(t => t.name == "Right Controller");
        props.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.RecordPrefabInstancePropertyModifications(script);
        PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);

        // Vérifie les modes sur la scène branchée et qu’un objet placé dans le trajet bloque le passage.
        const BindingFlags prive = BindingFlags.Instance | BindingFlags.NonPublic;
        var mode = typeof(Coccinelle).GetProperty("ModeActuel", prive);
        Exiger((Coccinelle.ModeInteraction)mode.GetValue(script) == Coccinelle.ModeInteraction.Promenade,
            "La coccinelle doit se promener au début.");
        typeof(TransitionDecoupePeinture).GetProperty("BombesDisponibles").SetValue(etape, true);
        Exiger((Coccinelle.ModeInteraction)mode.GetValue(script) == Coccinelle.ModeInteraction.Spray,
            "Le spray doit être disponible à l’étape peinture.");
        typeof(FinPeinture).GetProperty("DessinEnCours").SetValue(fin, true);
        Exiger((Coccinelle.ModeInteraction)mode.GetValue(script) == Coccinelle.ModeInteraction.Crayon,
            "Le crayon doit prendre le relais à l’étape dessin.");
        typeof(FinPeinture).GetProperty("DessinEnCours").SetValue(fin, false);
        typeof(FinPeinture).GetField("finLancee", prive).SetValue(fin, true);
        Exiger((Coccinelle.ModeInteraction)mode.GetValue(script) == Coccinelle.ModeInteraction.Promenade,
            "Les outils doivent être désactivés après le dessin.");
        typeof(FinPeinture).GetField("finLancee", prive).SetValue(fin, false);
        typeof(TransitionDecoupePeinture).GetProperty("BombesDisponibles").SetValue(etape, false);
        typeof(Coccinelle).GetField("corps", prive).SetValue(script, instance.GetComponent<BoxCollider>());
        var obstacle = new GameObject("Obstacle de vérification");
        obstacle.transform.position = position + new Vector3(0f, 0.04f, 0.14f);
        obstacle.AddComponent<BoxCollider>().size = Vector3.one * 0.08f;
        Physics.SyncTransforms();
        var passage = typeof(Coccinelle).GetMethod("PassageBloque", prive);
        Exiger((bool)passage.Invoke(script, new object[] { Vector3.forward, 0.10f }),
            "Un objet placé sur la trajectoire doit bloquer le passage.");
        UnityEngine.Object.DestroyImmediate(obstacle);
        Physics.SyncTransforms();
        props.FindProperty("mode").enumValueIndex = (int)Coccinelle.ModeInteraction.Libre;
        props.ApplyModifiedPropertiesWithoutUndo();
        script.RecevoirSpray(Color.blue);
        var champTexture = typeof(Coccinelle).GetField("textureColoree", prive);
        var texturePeinte = (Texture2D)champTexture.GetValue(script);
        Exiger(texturePeinte != null && texturePeinte.GetPixels().Any(pixel => pixel.b > pixel.r + 0.1f),
            "Le spray bleu doit recolorer les pixels rouges.");
        script.RecevoirCrayon(Color.green);
        Exiger(texturePeinte.GetPixels().Any(pixel => pixel.g > pixel.r + 0.1f),
            "Le crayon vert doit changer la couleur déposée par le spray.");
        instance.GetComponentInChildren<Renderer>().SetPropertyBlock(null);
        UnityEngine.Object.DestroyImmediate(texturePeinte);
        champTexture.SetValue(script, null);
        props.FindProperty("mode").enumValueIndex = (int)Coccinelle.ModeInteraction.SuivreAtelier;
        props.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.RecordPrefabInstancePropertyModifications(script);
        Debug.Log($"Coccinelle vérifiée : taille {dimensions.size}, position {position}, phases, obstacle et couleurs.");

        Exiger(EditorSceneManager.SaveScene(scene), "Échec de l’enregistrement de GameScene.");
        Selection.activeGameObject = instance;
        EditorGUIUtility.PingObject(instance);
    }

    private static void Exiger(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
