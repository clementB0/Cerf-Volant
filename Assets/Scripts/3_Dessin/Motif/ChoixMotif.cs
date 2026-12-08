using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Le choix du motif : montre des aperçus du cerf-volant avec chaque motif en pointillés ; celui qu'on touche
// est posé comme guide sur la vraie pièce, jusqu'au montage.
[DisallowMultipleComponent]
public class ChoixMotif : MonoBehaviour
{
    [SerializeField] private XRInteractionManager interactionManager;
    [SerializeField] private Shader guideShader;
    [SerializeField] private TMP_FontAsset labelFont;
    [SerializeField] private AudioClip selectionSound;
    [SerializeField, Min(0.01f)] private float spacing = 0.24f;
    [SerializeField, Min(0.01f)] private float previewSize = 0.19f;
    [SerializeField] private bool showCreative = true;
    [SerializeField, Min(1f)] private float previewDashScale = 1f;

    private static readonly MotifCerfVolant.Style[] FullLayout =
        { MotifCerfVolant.Style.Geometric, MotifCerfVolant.Style.Symmetric, MotifCerfVolant.Style.Creative, MotifCerfVolant.Style.Blank };
    private static readonly MotifCerfVolant.Style[] CenteredBlankLayout =
        { MotifCerfVolant.Style.Geometric, MotifCerfVolant.Style.Blank, MotifCerfVolant.Style.Symmetric };
    private static readonly int GuideMap = Shader.PropertyToID("_GuideMap");

    private GameObject previews;
    private PieceDecoupee piece;
    private MeshRenderer surface;
    private MeshCollider paintCollider;
    private Material guideMaterial;
    private GameObject activeGuide;
    private Texture2D activePattern;
    private readonly List<Texture2D> previewPatterns = new();

    public bool HasChosen { get; private set; }

    // Appelée par ChoixMotifAvantDessin (ou TransitionDecoupePeinture) : cache la pièce et montre les aperçus à choisir.
    // Ne fait rien si le choix est déjà affiché ou déjà fait.
    public void Show(PieceDecoupee selectedPiece)
    {
        if (piece != null || HasChosen)
            return;

        piece = selectedPiece;
        Mesh mesh = piece.GetComponent<MeshFilter>().sharedMesh;
        surface = piece.GetComponent<MeshRenderer>();
        paintCollider = piece.GetComponent<MeshCollider>();
        guideMaterial = new Material(guideShader) { name = "Kite guide" };

        previews = new GameObject("Template previews");
        previews.SetActive(false);
        previews.transform.SetParent(transform, false);
        MotifCerfVolant.Style[] layout = showCreative ? FullLayout : CenteredBlankLayout;
        for (int i = 0; i < layout.Length; i++)
            CreatePreview(layout[i], (i - (layout.Length - 1) * 0.5f) * spacing, mesh);

        AddLabel(previews.transform, "Choisis un motif", new Vector3(0f, 0.14f, 0f), 0.38f, 0.5f);
        surface.enabled = false;
        paintCollider.enabled = false;
        previews.SetActive(true);
    }

    // Crée un aperçu cliquable : un petit cerf-volant avec son motif, son nom dessous, et une zone à toucher.
    // Appelée par Show, une fois par motif.
    private void CreatePreview(MotifCerfVolant.Style style, float positionX, Mesh mesh)
    {
        string label = MotifCerfVolant.Label(mesh, style); // chaque forme a ses propres motifs (voir MotifCerfVolant)
        GameObject option = new GameObject(label);
        option.transform.SetParent(previews.transform, false);
        option.transform.localPosition = Vector3.right * positionX;

        GameObject kite = new GameObject("Preview");
        kite.transform.SetParent(option.transform, false);
        float scale = previewSize / Mathf.Max(mesh.bounds.size.x, mesh.bounds.size.y);
        kite.transform.localScale = Vector3.one * scale;
        kite.transform.localPosition = -mesh.bounds.center * scale;

        kite.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = kite.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = surface.sharedMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;

        BoxCollider hitbox = option.AddComponent<BoxCollider>();
        hitbox.size = new Vector3(mesh.bounds.size.x * scale + 0.026f, 0.23f, 0.03f);
        hitbox.center = new Vector3(0f, -0.02f, 0f);

        if (style != MotifCerfVolant.Style.Blank)
        {
            Texture2D pattern = MotifCerfVolant.Create(mesh, style, previewDashScale);
            previewPatterns.Add(pattern);
            AddGuide(kite.transform, mesh, pattern);
        }
        AddLabel(option.transform, label, new Vector3(0f, -0.111f, -0.003f), 0.30f, spacing);

        XRSimpleInteractable interactable = option.AddComponent<XRSimpleInteractable>();
        interactable.interactionManager = interactionManager;
        interactable.colliders.Add(hitbox);

        // Survolé : il grossit (comme le choix de la forme), seulement quand la main est vraiment dessus,
        // et un seul motif à la fois (le dernier survolé) : voir SurvolUnique.
        option.AddComponent<SurvolUnique>().Regler(1.3f);
        interactable.selectEntered.AddListener(args => Choose(style, args, option.transform.position));
    }

    // Ajoute un texte jaune (le titre, ou le nom d'un motif) sous ce parent.
    private void AddLabel(Transform parent, string text, Vector3 position, float size, float width)
    {
        var label = new GameObject(text).AddComponent<TextMeshPro>();
        label.transform.SetParent(parent, false);
        label.transform.localPosition = position;
        label.font = labelFont;
        label.text = text;
        label.fontSize = size;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(1f, 0.85f, 0.2f); // jaune vif, comme les autres indications
        label.rectTransform.sizeDelta = new Vector2(width, 0.036f);
        label.textWrappingMode = TextWrappingModes.NoWrap;
    }

    // Appelée quand une main touche un aperçu (son event "selectEntered") : vibration, son, le motif choisi est posé
    // sur la pièce, les aperçus disparaissent et la pièce redevient visible.
    private void Choose(MotifCerfVolant.Style style, SelectEnterEventArgs args, Vector3 selectionPosition)
    {
        if (HasChosen)
            return;

        HasChosen = true;
        if (args.interactorObject is XRBaseInputInteractor controller)
            controller.SendHapticImpulse(0.3f, 0.1f);
        if (selectionSound != null)
            AudioSource.PlayClipAtPoint(selectionSound, selectionPosition, 0.6f);

        if (style != MotifCerfVolant.Style.Blank)
        {
            Mesh mesh = piece.GetComponent<MeshFilter>().sharedMesh;
            activePattern = MotifCerfVolant.Create(mesh, style);
            activeGuide = AddGuide(piece.transform, mesh, activePattern);
            // Le motif sera retiré quand la pièce deviendra attrapable (début du montage).
            piece.QuandPriseFinaleAutorisee += RetirerMotif;
            if (piece.PriseFinaleAutorisee)
                RetirerMotif();
        }

        previews.SetActive(false);
        Destroy(previews);
        ReleasePreviewPatterns();
        surface.enabled = true;
        paintCollider.enabled = true;
    }

    // Pose le motif juste devant une forme (une copie du maillage, 2 mm devant). Sert pour les aperçus et pour la vraie pièce.
    private GameObject AddGuide(Transform parent, Mesh mesh, Texture2D pattern)
    {
        var guide = new GameObject("Paint guide");
        guide.transform.SetParent(parent, false);
        guide.transform.localPosition = Vector3.back * 0.002f;
        guide.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = guide.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = guideMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        var properties = new MaterialPropertyBlock();
        properties.SetTexture(GuideMap, pattern);
        renderer.SetPropertyBlock(properties);
        return guide;
    }

    // Appelée par l'event "QuandPriseFinaleAutorisee" de la pièce (début du montage) : retire le motif posé dessus.
    private void RetirerMotif()
    {
        if (activeGuide != null)
        {
            activeGuide.SetActive(false);
            Destroy(activeGuide);
        }
    }

    // Quand l'objet est supprimé : supprime le motif posé, les images et le matériau créés par ce script.
    private void OnDestroy()
    {
        if (piece != null)
            piece.QuandPriseFinaleAutorisee -= RetirerMotif;
        if (activeGuide != null)
            Destroy(activeGuide);
        ReleasePreviewPatterns();
        Destroy(activePattern);
        Destroy(guideMaterial);
    }

    // Supprime les images des aperçus (elles ne servent plus une fois le motif choisi).
    private void ReleasePreviewPatterns()
    {
        foreach (Texture2D pattern in previewPatterns)
            Destroy(pattern);
        previewPatterns.Clear();
    }
}
