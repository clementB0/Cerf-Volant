using UnityEngine;
using UnityEngine.Events;

// La surface à peindre (le cerf-volant) : garde l'image de la peinture, reçoit les impacts du spray
// et les traits de crayon, et compte le pourcentage déjà peint.
[DisallowMultipleComponent]
[RequireComponent(typeof(MeshRenderer), typeof(MeshCollider))]
public class SurfaceAPeindre : SurfaceCrayon
{
    [Header("Texture de peinture")]
    [SerializeField, Range(128, 2048)]
    private int resolution = 512;

    [SerializeField]
    private Color backgroundColor = Color.white;

    [Header("Pinceau")]
    [SerializeField, Range(1, 30)]
    private int brushRadiusPixels = 5;

    [Header("Validation de la peinture")]
    [SerializeField]
    private bool suivreCouverture = false;

    [Tooltip("Pourcentage de la surface à peindre pour finir (ex. 99.99).")]
    [SerializeField, Range(10f, 100f)]
    private float couvertureRequise = 98f;

    [Tooltip("Quantité de peinture nécessaire pour compter un pixel.")]
    [SerializeField, Range(0.05f, 0.95f)]
    private float opaciteRequise = 0.5f;

    [SerializeField]
    private UnityEvent quandPeintureTerminee = new UnityEvent();

    [SerializeField] private TransitionPeintureMontage transitionFin;

    [Header("Suivi pendant le jeu — ne pas modifier")]
    [SerializeField, Range(0f, 100f)]
    private float progressionPourcent;

    [SerializeField]
    private bool peintureTerminee;

    private MeshRenderer surfaceRenderer;
    private MeshCollider surfaceCollider;

    private Material originalMaterial;
    private Material runtimeMaterial;
    private Texture2D paintTexture;

    private Color[] pixels;

    // Pixels qui appartiennent réellement au maillage.
    private bool[] masqueSurface;

    // Quantité de peinture déposée sur chaque pixel.
    private float[] depotPeinture;

    // Empêche de compter deux fois le même pixel.
    private bool[] pixelsComptes;

    private int nombrePixelsSurface;
    private int nombrePixelsPeints;

    private bool textureDirty;

    // La peinture telle qu'elle était juste avant le premier trait de crayon (pour la gomme).
    private Color[] avantCrayons;

    // Pour le message "Appuie quand tu as fini !" (MessageFinPeinture).
    public float Progression => progressionPourcent; // de 0 à 100
    public bool Terminee => peintureTerminee;

    // Levé juste après chaque envoi de l'image de peinture à l'écran (BordsPeinture s'en sert pour refaire les bords).
    public event System.Action TextureActualisee;

    // Les scènes enregistrées avant gardaient une valeur entre 0 et 1 (0.99 = 99 %) : on la passe en pourcentage.
    // Appelée par Unity quand on change une valeur dans l'Inspector, et par Start.
    private void OnValidate()
    {
        if (couvertureRequise <= 1f)
            couvertureRequise *= 100f;
    }

    // Au lancement (quand la pièce apparaît) : vérifie le maillage et le matériau, crée l'image de peinture
    // toute blanche et la met sur la pièce à la place de sa texture d'origine.
    private void Start()
    {
        OnValidate(); // aussi dans le jeu compilé, où OnValidate n'est jamais appelé
        // La pièce construit son maillage dans Awake.
        // On initialise donc la peinture dans Start.
        surfaceRenderer = GetComponent<MeshRenderer>();
        surfaceCollider = GetComponent<MeshCollider>();

        originalMaterial = surfaceRenderer.sharedMaterial;
        Mesh mesh = surfaceCollider.sharedMesh;

        if (originalMaterial == null ||
            mesh == null ||
            surfaceRenderer.sharedMaterials.Length != 1 ||
            surfaceCollider.convex)
        {
            Debug.LogError(
                "SurfaceAPeindre : il faut un seul matériau et " +
                "un MeshCollider non Convex avec un maillage.",
                this
            );

            enabled = false;
            return;
        }

        if (!mesh.isReadable)
        {
            Debug.LogError(
                "SurfaceAPeindre : le maillage doit être lisible.",
                this
            );

            enabled = false;
            return;
        }

        Vector2[] uv = mesh.uv;

        if (uv.Length != mesh.vertexCount)
        {
            Debug.LogError(
                "SurfaceAPeindre : le maillage ne possède pas d'UV valides.",
                this
            );

            enabled = false;
            return;
        }

        string textureProperty =
            originalMaterial.HasProperty("_BaseMap")
                ? "_BaseMap"
                : "_MainTex";

        if (!originalMaterial.HasProperty(textureProperty))
        {
            Debug.LogError(
                "SurfaceAPeindre : le matériau doit posséder " +
                "une texture _BaseMap ou _MainTex.",
                this
            );

            enabled = false;
            return;
        }

        int nombrePixels = resolution * resolution;

        pixels = new Color[nombrePixels];
        masqueSurface = new bool[nombrePixels];
        depotPeinture = new float[nombrePixels];
        pixelsComptes = new bool[nombrePixels];

        for (int i = 0; i < nombrePixels; i++)
            pixels[i] = backgroundColor;

        ConstruireMasque(uv, mesh.triangles);

        if (nombrePixelsSurface == 0)
        {
            Debug.LogError(
                "SurfaceAPeindre : aucune surface détectée dans les UV.",
                this
            );

            enabled = false;
            return;
        }

        runtimeMaterial = new Material(originalMaterial);

        paintTexture = new Texture2D(
            resolution,
            resolution,
            TextureFormat.RGBA32,
            false
        );

        paintTexture.name = name + "_Paint";
        paintTexture.wrapMode = TextureWrapMode.Clamp;
        paintTexture.filterMode = FilterMode.Bilinear;

        runtimeMaterial.SetTexture(textureProperty, paintTexture);
        runtimeMaterial.SetTextureScale(textureProperty, Vector2.one);
        runtimeMaterial.SetTextureOffset(textureProperty, Vector2.zero);

        if (runtimeMaterial.HasProperty("_BaseColor"))
            runtimeMaterial.SetColor("_BaseColor", Color.white);

        if (runtimeMaterial.HasProperty("_Color"))
            runtimeMaterial.SetColor("_Color", Color.white);

        surfaceRenderer.sharedMaterial = runtimeMaterial;

        progressionPourcent = 0f;
        peintureTerminee = false;

        textureDirty = true;
        ActualiserTexture();
    }

    // Appelée une fois par Start : note quels pixels de l'image sont vraiment sur la forme du cerf-volant
    // (seuls ceux-là peuvent être peints et comptent dans le pourcentage).
    private void ConstruireMasque(Vector2[] uv, int[] triangles)
    {
        // Parcourt les triangles dans la texture.
        // Seuls les pixels à l'intérieur sont comptabilisés.
        for (int t = 0; t < triangles.Length; t += 3)
        {
            Vector2 a = uv[triangles[t]];
            Vector2 b = uv[triangles[t + 1]];
            Vector2 c = uv[triangles[t + 2]];

            float aire = ProduitCroise(b - a, c - a);

            if (Mathf.Abs(aire) < 0.00000001f)
                continue;

            int minX = Mathf.Clamp(
                Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) * resolution),
                0, resolution - 1
            );

            int maxX = Mathf.Clamp(
                Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) * resolution),
                0, resolution - 1
            );

            int minY = Mathf.Clamp(
                Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y)) * resolution),
                0, resolution - 1
            );

            int maxY = Mathf.Clamp(
                Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y)) * resolution),
                0, resolution - 1
            );

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    Vector2 point = new Vector2(
                        (x + 0.5f) / resolution,
                        (y + 0.5f) / resolution
                    );

                    float poidsA = ProduitCroise(b - point, c - point) / aire;
                    float poidsB = ProduitCroise(c - point, a - point) / aire;
                    float poidsC = 1f - poidsA - poidsB;

                    if (poidsA < -0.000001f ||
                        poidsB < -0.000001f ||
                        poidsC < -0.000001f)
                    {
                        continue;
                    }

                    int index = y * resolution + x;

                    if (!masqueSurface[index])
                    {
                        masqueSurface[index] = true;
                        nombrePixelsSurface++;
                    }
                }
            }
        }
    }

    // Petit calcul (produit croisé de deux flèches) : sert à savoir si un point est dans un triangle.
    private static float ProduitCroise(Vector2 a, Vector2 b)
    {
        return a.x * b.y - a.y * b.x;
    }

    // Appelée par le spray (PeintureAuSpray) pour chaque rayon qui touche la pièce : dépose une tache de couleur à cet endroit.
    public void Paint(RaycastHit hit, Color color, float opacity)
    {
        if (!isActiveAndEnabled ||
            paintTexture == null ||
            peintureTerminee ||
            hit.collider != surfaceCollider)
        {
            return;
        }

        Vector2Int centre = PixelAt(hit.textureCoord);
        Stamp(centre.x, centre.y, Mathf.Max(1, brushRadiusPixels), color, opacity);
    }

    // Les crayons peuvent-ils dessiner ? Oui pendant l'étape du dessin (ou, sans TransitionPeintureMontage, tant que la peinture n'est pas finie).
    protected override bool ReadyForPen => paintTexture != null &&
        (transitionFin != null ? transitionFin.DessinEnCours : !peintureTerminee);

    // Transforme une position sur la pièce (UV, de 0 à 1) en numéro de pixel dans l'image. Utilisée par le spray et les crayons.
    protected override Vector2Int PixelAt(Vector2 uv)
    {
        int x = Mathf.Clamp(
            Mathf.FloorToInt(uv.x * resolution),
            0, resolution - 1
        );

        int y = Mathf.Clamp(
            Mathf.FloorToInt(uv.y * resolution),
            0, resolution - 1
        );

        return new Vector2Int(x, y);
    }

    // Appelée par un crayon : trace un trait entre deux pixels, avec l'épaisseur par défaut (4 pixels).
    public override bool DrawPenLine(Vector2Int start, Vector2Int end, Color color)
    {
        return DrawPenLine(start, end, color, 4);
    }

    // Le crayon (rayon selon sa taille). Au tout premier trait, on garde une copie de la peinture :
    // la gomme s'en sert pour effacer les traits de crayon sans toucher à la peinture.
    public override bool DrawPenLine(Vector2Int start, Vector2Int end, Color color, int rayon)
    {
        if (avantCrayons == null)
            avantCrayons = (Color[])pixels.Clone();

        bool depose = false;
        int steps = Mathf.Max(Mathf.Abs(end.x - start.x), Mathf.Abs(end.y - start.y));
        for (int i = 0; i <= steps; i++)
        {
            float t = steps == 0 ? 0f : (float)i / steps;
            depose |= Stamp(Mathf.RoundToInt(Mathf.Lerp(start.x, end.x, t)),
                            Mathf.RoundToInt(Mathf.Lerp(start.y, end.y, t)), Mathf.Max(1, rayon), color, 1f);
        }
        return depose;
    }

    // La gomme : remet la peinture d'avant les crayons sous la gomme (les traits de crayon s'effacent, la peinture reste).
    public override bool ErasePenLine(Vector2Int start, Vector2Int end, int rayon)
    {
        if (avantCrayons == null)
            return false; // aucun trait de crayon : rien à gommer

        bool efface = false;
        int steps = Mathf.Max(Mathf.Abs(end.x - start.x), Mathf.Abs(end.y - start.y));
        for (int i = 0; i <= steps; i++)
        {
            float t = steps == 0 ? 0f : (float)i / steps;
            int cx = Mathf.RoundToInt(Mathf.Lerp(start.x, end.x, t));
            int cy = Mathf.RoundToInt(Mathf.Lerp(start.y, end.y, t));
            for (int y = -rayon; y <= rayon; y++)
                for (int x = -rayon; x <= rayon; x++)
                {
                    int px = cx + x, py = cy + y;
                    if (px < 0 || px >= resolution || py < 0 || py >= resolution || x * x + y * y > rayon * rayon)
                        continue;
                    int index = py * resolution + px;
                    if (pixels[index] == avantCrayons[index])
                        continue;
                    pixels[index] = avantCrayons[index];
                    efface = true;
                }
        }
        textureDirty |= efface;
        return efface;
    }

    // Dépose un rond de couleur (plus fort au centre) autour d'un pixel, seulement sur la forme, et compte les pixels peints.
    // Appelée par Paint (spray) et DrawPenLine (crayon). Renvoie vrai si au moins un pixel a changé.
    private bool Stamp(int centreX, int centreY, int rayon, Color color, float opacity)
    {
        bool depose = false;
        for (int y = -rayon; y <= rayon; y++)
        {
            for (int x = -rayon; x <= rayon; x++)
            {
                int pixelX = centreX + x;
                int pixelY = centreY + y;

                if (pixelX < 0 || pixelX >= resolution ||
                    pixelY < 0 || pixelY >= resolution)
                {
                    continue;
                }

                float distance = Mathf.Sqrt(x * x + y * y) / rayon;

                if (distance >= 1f)
                    continue;

                int index = pixelY * resolution + pixelX;

                if (!masqueSurface[index])
                    continue;

                float force = Mathf.Clamp01(
                    opacity * color.a * (1f - distance)
                );

                if (force <= 0f)
                    continue;

                Color couleurCible = new Color(
                    color.r,
                    color.g,
                    color.b,
                    pixels[index].a
                );

                pixels[index] = Color.Lerp(
                    pixels[index],
                    couleurCible,
                    force
                );

                if (suivreCouverture)
                {
                    // Même du blanc sur du blanc dépose de la peinture.
                    depotPeinture[index] =
                        1f - (1f - depotPeinture[index]) * (1f - force);

                    if (!pixelsComptes[index] &&
                        depotPeinture[index] >= opaciteRequise)
                    {
                        pixelsComptes[index] = true;
                        nombrePixelsPeints++;
                    }
                }

                depose = true;
            }
        }
        textureDirty |= depose;
        return depose;
    }

    // Reste en LateUpdate : le spray dépose des dizaines d'impacts par image ; on les regroupe ici pour n'envoyer
    // l'image à l'écran qu'une seule fois par image, puis on recalcule le pourcentage peint.
    private void LateUpdate()
    {
        ActualiserTexture();

        if (!suivreCouverture ||
            peintureTerminee ||
            nombrePixelsSurface == 0)
        {
            return;
        }

        float couverture =
            (float)nombrePixelsPeints / nombrePixelsSurface;

        progressionPourcent = couverture * 100f;
        // (La peinture ne finit plus toute seule au pourcentage : c'est l'appui sur le bouton rouge (BoutonFinPeinture) qui appelle Terminer.)
    }

    // Fin de la peinture : appelée quand on appuie sur le bouton rouge (BoutonFinPeinture).
    public void Terminer()
    {
        if (peintureTerminee)
            return;

        peintureTerminee = true;

        Debug.Log(
            "Peinture du cerf-volant terminée !",
            this
        );

        if (transitionFin != null)
            transitionFin.TerminerPuis(quandPeintureTerminee);
        else
            quandPeintureTerminee.Invoke();
    }

    // Si la peinture a changé depuis le dernier envoi : envoie l'image à l'écran, puis prévient ceux qui écoutent.
    // Appelée par Start (image blanche du début) et par LateUpdate.
    private void ActualiserTexture()
    {
        if (!textureDirty || paintTexture == null)
            return;

        paintTexture.SetPixels(pixels);
        paintTexture.Apply(false, false);

        textureDirty = false;
        TextureActualisee?.Invoke();
    }

    // Quand la pièce est supprimée : remet le matériau d'origine et supprime l'image et le matériau créés par Start.
    private void OnDestroy()
    {
        if (surfaceRenderer != null &&
            runtimeMaterial != null &&
            surfaceRenderer.sharedMaterial == runtimeMaterial)
        {
            surfaceRenderer.sharedMaterial = originalMaterial;
        }

        if (runtimeMaterial != null)
            Destroy(runtimeMaterial);

        if (paintTexture != null)
            Destroy(paintTexture);
    }
}
