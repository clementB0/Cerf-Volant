using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Guide la prise du cutter puis indique le premier pointillé encore à découper de l’étape en cours.
[RequireComponent(typeof(PatronPointilles), typeof(TraceurCutter))]
public class AideDecoupe : MonoBehaviour
{
    [SerializeField] private bool montrerAvantPrise;
    [SerializeField, Min(0f)] private float attente = 5f;
    [SerializeField, Min(0.01f)] private float longueurSegment = 0.04f;
    [SerializeField] private Color couleurSegment = new Color(0.15f, 0.85f, 1f);

    private PatronPointilles patron;
    private XRGrabInteractable prise;
    private LineRenderer fleche;
    private TextMeshPro consigne;
    private Material materiauFleche;

    private void Start()
    {
        patron = GetComponent<PatronPointilles>();
        Transform pointe = GetComponent<TraceurCutter>().Pointe;
        if (pointe == null || (prise = pointe.GetComponentInParent<XRGrabInteractable>()) == null)
        {
            enabled = false;
            return;
        }

        // Les deux indices partagent un parent, mais sont positionnés en mètres pour rester lisibles sur tous les tissus.
        fleche = new GameObject("Aide à la découpe").AddComponent<LineRenderer>();
        fleche.transform.SetParent(transform, true);
        fleche.useWorldSpace = true;
        fleche.positionCount = 3;
        fleche.widthMultiplier = 0.0035f;
        fleche.numCapVertices = 3;
        materiauFleche = new Material(Shader.Find("Sprites/Default"));
        fleche.sharedMaterial = materiauFleche;
        fleche.startColor = fleche.endColor = couleurSegment;

        consigne = new GameObject("Consigne").AddComponent<TextMeshPro>();
        consigne.transform.SetParent(fleche.transform, true);
        consigne.rectTransform.sizeDelta = new Vector2(0.75f, 0.12f);
        consigne.alignment = TextAlignmentOptions.Center;
        consigne.fontSize = 0.32f;
        consigne.fontStyle = FontStyles.Bold;
        consigne.outlineWidth = 0.18f;
        fleche.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        var traits = patron.TraitsEnCours;
        bool tenu = prise.isSelected;
        bool montrer = prise.isActiveAndEnabled && traits != null && traits.Count > 0 &&
            (tenu || montrerAvantPrise) && Time.time - patron.DerniereDecoupe >= attente;
        fleche.gameObject.SetActive(montrer);
        if (!montrer)
            return;

        var camera = Camera.main;
        Vector3 cible;
        if (tenu)
        {
            // Le premier vrai pointillé guide la reprise, même si des traits ont déjà été coupés plus loin.
            Transform trait = traits[0];
            Vector3 dessus = -transform.forward;
            Vector3 direction = trait.right;
            if (traits.Count > 1 && Vector3.Dot(direction, traits[1].position - trait.position) < 0f)
                direction = -direction;
            cible = trait.position;
            PlacerFleche(cible + dessus * 0.005f, direction, Vector3.Cross(dessus, direction));
            consigne.text = "Suis les pointillés avec la pointe";
        }
        else
        {
            Transform poignee = prise.attachTransform != null ? prise.attachTransform : prise.transform;
            cible = poignee.position;
            float rebond = 0.025f + 0.008f * Mathf.Sin(Time.time * 5f);
            Vector3 cote = camera != null ? camera.transform.right : Vector3.right;
            PlacerFleche(cible + Vector3.up * rebond, Vector3.down, cote);
            consigne.text = "Prends le cutter";
        }

        Vector3 positionTexte = cible + Vector3.up * 0.105f;
        Vector3 regard = camera != null ? positionTexte - camera.transform.position : transform.forward;
        if (regard.sqrMagnitude > 0.0001f)
            consigne.transform.rotation = Quaternion.LookRotation(regard);
        consigne.transform.position = positionTexte;
    }

    // La pointe du chevron désigne le trait. Ses deux branches restent juste au-dessus du support.
    private void PlacerFleche(Vector3 pointe, Vector3 direction, Vector3 cote)
    {
        Vector3 dos = pointe - direction.normalized * longueurSegment;
        Vector3 largeur = cote.normalized * (longueurSegment * 0.33f);
        fleche.SetPosition(0, dos - largeur);
        fleche.SetPosition(1, pointe);
        fleche.SetPosition(2, dos + largeur);
    }

    private void OnDisable()
    {
        if (fleche != null)
            fleche.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (materiauFleche != null)
            Destroy(materiauFleche);
    }
}
