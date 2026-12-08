using System.Collections.Generic;
using TMPro;
using Unity.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// La découpe libre du menu efface le papier le long du passage de la lame, puis sépare les morceaux détachés.
[RequireComponent(typeof(RawImage), typeof(Mask))]
public sealed class PapierDecoupeLibre : MonoBehaviour
{
    private const float PixelsPerMeter = 1200f;
    private const float RegionCheckInterval = 0.08f;
    private const float IntervalleRetour = 0.085f;
    private const int MinimumFragmentArea = 16;

    [SerializeField] private Transform cutterTip;
    [SerializeField, Min(0f)] private float contactDepth = 0.035f;
    [SerializeField, Min(0.001f)] private float cutWidth = 0.002f;
    [SerializeField] private AudioClip cutSound;
    [SerializeField, Range(0f, 1f)] private float cutVolume = 0.35f;
    [SerializeField, Range(0f, 1f)] private float forceVibration = 0.15f;

    private sealed class Piece
    {
        public RawImage Surface;
        public RectInt SheetPixels;
        public Texture2D Texture;
        public Vector3? PreviousTip;
        public bool NeedsRegionCheck;
        public float NextRegionCheck;
        public float MoveStarted;
        public bool Moving;
        public Vector3 StartPosition;
        public Quaternion StartRotation;
        public Vector3 MoveOffset;
        public Quaternion Tilt;

        public RectTransform Rect => Surface.rectTransform;
    }

    private readonly List<Piece> pieces = new();
    private XRGrabInteractable cutter;
    private AudioSource speaker;
    private float prochainRetour;
    private RawImage originalSurface;
    private TextMeshProUGUI originalLabel;
    private Vector2Int sheetSize;
    private Vector2 unitsPerPixel;
    private float localContactDepth;
    private RegionsPapier regionMap;

    // Appelée une fois à la création : retrouve le papier, son texte et le cutter, et prépare le haut-parleur du son de découpe.
    private void Awake()
    {
        originalSurface = GetComponent<RawImage>();
        originalLabel = GetComponentInChildren<TextMeshProUGUI>();
        if (cutterTip != null)
            cutter = cutterTip.GetComponentInParent<XRGrabInteractable>();

        if (cutSound != null)
        {
            var soundObject = new GameObject("Cut sound");
            soundObject.transform.SetParent(transform, false);
            speaker = soundObject.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = 1f;
        }
    }

    // Appelée une fois au lancement : calcule la taille de l'image du papier (1200 pixels par mètre) et enregistre la feuille entière comme premier morceau.
    private void Start()
    {
        Rect rect = originalSurface.rectTransform.rect;
        Vector3 scale = transform.lossyScale;
        sheetSize = new Vector2Int(
            Mathf.Max(1, Mathf.CeilToInt(rect.width * Mathf.Abs(scale.x) * PixelsPerMeter)),
            Mathf.Max(1, Mathf.CeilToInt(rect.height * Mathf.Abs(scale.y) * PixelsPerMeter)));
        unitsPerPixel = new Vector2(rect.width / sheetSize.x, rect.height / sheetSize.y);
        localContactDepth = contactDepth / Mathf.Abs(scale.z);
        pieces.Add(new Piece
        {
            Surface = originalSurface,
            SheetPixels = new RectInt(Vector2Int.zero, sheetSize)
        });
    }

    // À chaque image, pour chaque morceau de papier : anime ceux qui se détachent, découpe sous la lame si on tient le cutter,
    // et vérifie de temps en temps si une entaille a séparé le morceau en plusieurs.
    // Reste en LateUpdate : il faut suivre la pointe du cutter à chaque image tant qu'on le tient (après que la main a bougé),
    // et les morceaux détachés bougent aussi à chaque image.
    private void LateUpdate()
    {
        bool held = cutter != null && cutter.isSelected;
        float now = Time.unscaledTime;
        for (int i = pieces.Count - 1; i >= 0; i--)
        {
            Piece piece = pieces[i];
            if (piece.Moving)
            {
                UpdateMotion(piece, now);
                continue;
            }

            if (held)
                TraceCutter(piece, now);
            else
                piece.PreviousTip = null;

            if (piece.NeedsRegionCheck && now >= piece.NextRegionCheck)
            {
                piece.NeedsRegionCheck = false;
                piece.NextRegionCheck = now + RegionCheckInterval;
                SeparateRegions(i, piece, now);
            }
        }
    }

    // Découpe ce morceau le long du chemin de la pointe depuis l'image d'avant (seulement la partie assez proche du papier).
    // Appelée par LateUpdate tant qu'on tient le cutter.
    private void TraceCutter(Piece piece, float now)
    {
        Vector3 current = piece.Rect.InverseTransformPoint(cutterTip.position);
        Vector3 previous = piece.PreviousTip ?? current;
        piece.PreviousTip = current;
        if (!ClipToDepth(previous.z, current.z, localContactDepth, out float enter, out float exit))
            return;

        Rect rect = piece.Rect.rect;
        Vector2 from = ToPixel(Vector3.LerpUnclamped(previous, current, enter), rect);
        Vector2 to = ToPixel(Vector3.LerpUnclamped(previous, current, exit), rect);
        if (CutStroke(piece, from, to))
        {
            piece.NeedsRegionCheck = true;
            SignalerDecoupe(now);
        }
    }

    // Garde seulement la partie du chemin de la pointe qui est à moins de "depth" du papier.
    // Rend faux si la pointe n'a pas touché le papier ; sinon "enter" et "exit" disent où le contact commence et finit (de 0 à 1).
    private static bool ClipToDepth(float from, float to, float depth, out float enter, out float exit)
    {
        enter = 0f;
        exit = 1f;
        float delta = to - from;
        if (Mathf.Abs(delta) < 0.00001f)
            return Mathf.Abs(from) <= depth;

        float first = (-depth - from) / delta;
        float second = (depth - from) / delta;
        enter = Mathf.Max(0f, Mathf.Min(first, second));
        exit = Mathf.Min(1f, Mathf.Max(first, second));
        return enter <= exit;
    }

    // Convertit un point du papier (en unités du panneau) en position dans son image (en pixels).
    private Vector2 ToPixel(Vector3 local, Rect rect)
    {
        return new Vector2((local.x - rect.xMin) / unitsPerPixel.x, (local.y - rect.yMin) / unitsPerPixel.y);
    }

    // Efface les pixels du morceau le long du trait "from" → "to" (rend ces pixels transparents). Rend vrai si quelque chose a été effacé.
    // Au premier trait, l'image du morceau est créée, toute pleine.
    private bool CutStroke(Piece piece, Vector2 from, Vector2 to)
    {
        float radius = cutWidth * PixelsPerMeter * 0.5f;
        int width = piece.SheetPixels.width;
        int height = piece.SheetPixels.height;
        int left = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(from.x, to.x) - radius));
        int right = Mathf.Min(width - 1, Mathf.FloorToInt(Mathf.Max(from.x, to.x) + radius));
        int bottom = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(from.y, to.y) - radius));
        int top = Mathf.Min(height - 1, Mathf.FloorToInt(Mathf.Max(from.y, to.y) + radius));
        if (left > right || bottom > top)
            return false;

        if (piece.Texture == null)
        {
            piece.Texture = CreateMask(width, height);
            var initialPixels = piece.Texture.GetRawTextureData<Color32>();
            var white = new Color32(255, 255, 255, 255);
            for (int i = 0; i < initialPixels.Length; i++)
                initialPixels[i] = white;
            piece.Texture.Apply(false);
            piece.Surface.texture = piece.Texture;
        }

        var pixels = piece.Texture.GetRawTextureData<Color32>();
        Vector2 direction = to - from;
        float lengthSquared = direction.sqrMagnitude;
        float radiusSquared = radius * radius;
        var transparent = new Color32(255, 255, 255, 0);
        bool changed = false;
        for (int y = bottom; y <= top; y++)
        {
            for (int x = left; x <= right; x++)
            {
                int index = y * width + x;
                if (pixels[index].a == 0)
                    continue;

                Vector2 offset = new Vector2(x + 0.5f, y + 0.5f) - from;
                float t = lengthSquared > 0f ? Mathf.Clamp01(Vector2.Dot(offset, direction) / lengthSquared) : 0f;
                if ((offset - t * direction).sqrMagnitude > radiusSquared)
                    continue;

                pixels[index] = transparent;
                changed = true;
            }
        }

        if (changed)
            piece.Texture.Apply(false);
        return changed;
    }

    // Regarde si l'entaille a coupé ce morceau en plusieurs. Si oui : chaque partie devient un nouveau morceau qui s'écarte,
    // et l'ancien morceau disparaît. Les miettes (moins de 16 pixels) sont juste effacées. Appelée par LateUpdate après une entaille.
    private void SeparateRegions(int index, Piece source, float now)
    {
        regionMap ??= new RegionsPapier(sheetSize.x * sheetSize.y);
        var pixels = source.Texture.GetRawTextureData<Color32>();
        IReadOnlyList<RegionsPapier.Region> regions = regionMap.Find(pixels, source.SheetPixels.width, source.SheetPixels.height);
        if (regions.Count == 1)
            return;

        var largest = default(RegionsPapier.Region);
        var secondLargest = default(RegionsPapier.Region);
        foreach (var region in regions)
        {
            if (region.Area > largest.Area)
            {
                secondLargest = largest;
                largest = region;
            }
            else if (region.Area > secondLargest.Area)
            {
                secondLargest = region;
            }
        }

        if (largest.Area > 0 && secondLargest.Area < MinimumFragmentArea)
        {
            // Remove isolated pixels at the edge of the slit without detaching a fragment.
            for (int i = 0; i < pixels.Length; i++)
            {
                if (regionMap.LabelAt(i) != largest.Id)
                    pixels[i] = new Color32(255, 255, 255, 0);
            }
            source.Texture.Apply(false);
            return;
        }

        foreach (var region in regions)
        {
            if (region.Area < MinimumFragmentArea)
                continue;

            bool peel = region.Id != largest.Id;
            Vector2 outward = region.Center - (peel ? largest.Center : secondLargest.Center);
            if (outward.sqrMagnitude < 0.001f)
                outward = peel ? Vector2.down : Vector2.up;

            pieces.Add(CreateFragment(source, region, pixels, outward.normalized, peel, now));
        }

        if (regions.Count > 1)
            SignalerDecoupe(now);

        if (source.Surface == originalSurface)
        {
            originalSurface.texture = null;
            originalSurface.enabled = false;
            GetComponent<Mask>().enabled = false;
            if (originalLabel != null)
                originalLabel.gameObject.SetActive(false);
        }
        else
        {
            source.Surface.gameObject.SetActive(false);
            Destroy(source.Surface.gameObject);
        }
        Destroy(source.Texture);
        pieces.RemoveAt(index);
    }

    // Fabrique un nouveau morceau de papier (image, objet d'interface, copie du texte) à partir d'une région du morceau "source",
    // et prépare son mouvement d'écartement. Appelée par SeparateRegions.
    private Piece CreateFragment(Piece source, RegionsPapier.Region region, NativeArray<Color32> sourcePixels,
        Vector2 outward, bool peel, float now)
    {
        RectInt bounds = region.Bounds;
        RectInt sheetPixels = new RectInt(source.SheetPixels.position + bounds.position, bounds.size);
        Texture2D texture = CreateMask(bounds.width, bounds.height);
        var pixels = texture.GetRawTextureData<Color32>();
        var transparent = new Color32(255, 255, 255, 0);
        for (int y = 0; y < bounds.height; y++)
        {
            int sourceRow = (bounds.yMin + y) * source.SheetPixels.width + bounds.xMin;
            for (int x = 0; x < bounds.width; x++)
            {
                int sourceIndex = sourceRow + x;
                pixels[y * bounds.width + x] = regionMap.LabelAt(sourceIndex) == region.Id
                    ? sourcePixels[sourceIndex] : transparent;
            }
        }
        texture.Apply(false);

        var fragment = new GameObject("Paper fragment", typeof(RectTransform), typeof(RawImage), typeof(Mask));
        fragment.layer = gameObject.layer;
        var surface = fragment.GetComponent<RawImage>();
        surface.color = originalSurface.color;
        surface.raycastTarget = false;
        surface.texture = texture;
        RectTransform rect = surface.rectTransform;
        rect.SetParent(transform, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = Vector2.Scale(bounds.size, unitsPerPixel);

        Vector2 fromSourceCenter = bounds.center - (Vector2)source.SheetPixels.size * 0.5f;
        Vector2 localCenter = source.Rect.rect.center + Vector2.Scale(fromSourceCenter, unitsPerPixel);
        Vector3 startPosition = source.Rect.TransformPoint(localCenter);
        Quaternion startRotation = source.Rect.rotation;
        rect.SetPositionAndRotation(startPosition, startRotation);

        if (originalLabel != null)
        {
            TextMeshProUGUI label = Instantiate(originalLabel, rect, false);
            Vector2 fromFragmentCenter = (Vector2)sheetSize * 0.5f - sheetPixels.center;
            label.rectTransform.anchoredPosition += Vector2.Scale(fromFragmentCenter, unitsPerPixel);
            label.gameObject.SetActive(true);
        }

        return new Piece
        {
            Surface = surface,
            SheetPixels = sheetPixels,
            Texture = texture,
            Moving = true,
            MoveStarted = now,
            StartPosition = startPosition,
            StartRotation = startRotation,
            MoveOffset = startRotation * MouvementMorceauPapier.Offset(outward, peel),
            Tilt = MouvementMorceauPapier.Tilt(peel)
        };
    }

    // Crée une image vide de cette taille pour un morceau de papier (pixel plein = papier, pixel transparent = découpé).
    private static Texture2D CreateMask(int width, int height)
    {
        return new Texture2D(width, height, TextureFormat.RGBA32, false, true)
        {
            name = "Menu paper mask",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
    }

    // Fait avancer le mouvement d'un morceau qui se détache (il s'écarte et penche), et l'arrête à la fin. Appelée par LateUpdate.
    private static void UpdateMotion(Piece piece, float now)
    {
        float elapsed = now - piece.MoveStarted;
        float travel = MouvementMorceauPapier.Progress(elapsed);
        piece.Rect.SetPositionAndRotation(piece.StartPosition + piece.MoveOffset * travel,
            piece.StartRotation * Quaternion.Slerp(Quaternion.identity, piece.Tilt, travel));
        piece.Moving = elapsed < MouvementMorceauPapier.Duration;
    }

    // Le retour signale une nouvelle entaille ou la séparation d’un fragment. Un intervalle évite de saturer les manettes.
    private void SignalerDecoupe(float now)
    {
        if (now < prochainRetour)
            return;

        prochainRetour = now + IntervalleRetour;
        if (cutter.firstInteractorSelecting is XRBaseInputInteractor manette)
            manette.SendHapticImpulse(forceVibration, 0.04f);

        if (speaker == null)
            return;
        speaker.transform.position = cutterTip.position;
        speaker.pitch = Random.Range(0.9f, 1.2f);
        speaker.PlayOneShot(cutSound, cutVolume);
    }

    // Appelée quand le panneau est caché : on oublie la dernière position de la pointe (pas de faux trait au retour).
    private void OnDisable()
    {
        foreach (Piece piece in pieces)
            piece.PreviousTip = null;
    }

    // Appelée quand le panneau est détruit : supprime les images fabriquées pour les morceaux.
    private void OnDestroy()
    {
        foreach (Piece piece in pieces)
            if (piece.Texture != null)
                Destroy(piece.Texture);
    }
}
