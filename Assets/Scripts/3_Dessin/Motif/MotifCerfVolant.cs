using UnityEngine;

// Dessine l'image d'un motif en pointillés (le guide à suivre) pour un cerf-volant. Pas un composant : une simple
// classe de calcul, utilisée par ChoixMotif (MotifCerfVolant.Create).
internal sealed class MotifCerfVolant
{
    internal enum Style { Geometric, Symmetric, Creative, Blank }

    private const int Resolution = 512;
    private const float Dash = 0.016f;
    private const float Period = 0.027f;
    private const float Radius = 1.45f;
    private readonly Color32[] pixels = new Color32[Resolution * Resolution];
    private readonly Vector3[] vertices;
    private readonly Bounds bounds;
    private readonly float dashScale;
    private bool fit = true; // anciens motifs : points ajustés au contour (Fit) ; motifs par forme : points en mètres, coupés au bord
    private Vector2 decalage; // motifs par forme : tout le dessin est décalé de ça (ex. le dragon, dont le milieu n'est pas pile en x = 0)

    private static readonly string[] DefaultLabels = { "Géométrique", "Symétrique", "Créatif", "Vierge" };

    // Prépare un dessin pour cette forme de cerf-volant. Appelée seulement par Create.
    private MotifCerfVolant(Mesh mesh, float dashScale)
    {
        vertices = mesh.vertices;
        bounds = mesh.bounds;
        this.dashScale = Mathf.Max(1f, dashScale);
    }

    // Fabrique l'image du motif demandé pour cette forme. Appelée par ChoixMotif (aperçus, puis motif choisi).
    internal static Texture2D Create(Mesh mesh, Style style, float dashScale = 1f)
    {
        var pattern = new MotifCerfVolant(mesh, dashScale);
        if (!pattern.ShapeMotif(mesh.name, style))
        switch (style)
        {
            case Style.Geometric:
                pattern.Stroke(false, new(0f, 0.71f), new(0.82f, 0.22f), new(0f, -0.46f),
                    new(-0.82f, 0.22f), new(0f, 0.71f));
                pattern.Stroke(false, new(-0.82f, 0.22f), new(0.82f, 0.22f));
                break;
            case Style.Symmetric:
                pattern.Stroke(false, new(0f, -0.39f), new(0f, 0.72f));
                pattern.Wing(-1f);
                pattern.Wing(1f);
                break;
            case Style.Creative:
                pattern.Stroke(true, new(-0.84f, 0.17f), new(-0.5f, 0.54f), new(-0.04f, 0.30f),
                    new(0.31f, -0.22f), new(0.63f, -0.01f), new(0.8f, 0.43f));
                pattern.Stroke(true, new(-0.35f, -0.37f), new(-0.51f, -0.13f), new(-0.36f, 0.08f),
                    new(-0.2f, -0.13f), new(-0.35f, -0.37f));
                break;
        }

        var texture = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, true, true)
        {
            name = style + " guide",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear
        };
        texture.SetPixels32(pattern.pixels);
        texture.Apply(true, true);
        return texture;
    }

    // Dessine le contour d'une aile de l'ancien motif "Symétrique" (side = -1 à gauche, 1 à droite).
    private void Wing(float side)
    {
        Stroke(true, new(0.13f * side, -0.2f), new(0.46f * side, 0.02f),
            new(0.82f * side, 0.43f), new(0.52f * side, 0.56f), new(0.13f * side, 0.30f));
    }

    // The workshop mesh is a planar fan. Vertex zero is its center and the
    // remaining vertices are the ordered contour. Fit each row to that contour.
    // (Anciens motifs : transforme un point donné de -1 à 1 en un point réel, resserré pour rester dans le contour.)
    private Vector2 Fit(Vector2 point)
    {
        float y = point.y * (point.y < 0f ? -bounds.min.y : bounds.max.y);
        float axis = bounds.center.x;
        float halfWidth = bounds.extents.x;
        for (int i = 1; i < vertices.Length; i++)
        {
            Vector3 a = vertices[i];
            Vector3 b = vertices[i + 1 < vertices.Length ? i + 1 : 1];
            if ((a.y > y) == (b.y > y))
                continue;

            float x = Mathf.Lerp(a.x, b.x, (y - a.y) / (b.y - a.y));
            halfWidth = Mathf.Min(halfWidth, Mathf.Abs(x - axis));
        }

        return new Vector2(axis + point.x * halfWidth, y);
    }

    // Trace une ligne en pointillés qui passe par ces points (droite entre eux, ou arrondie si "curved").
    private void Stroke(bool curved, params Vector2[] points)
    {
        Vector2 previous = fit ? Fit(points[0]) : points[0];
        float dashLength = Dash * dashScale;
        float period = Period * dashScale;
        float phase = 0f;
        for (int i = 0; i < points.Length - 1; i++)
        {
            Vector2 a = points[Mathf.Max(0, i - 1)];
            Vector2 b = points[i];
            Vector2 c = points[i + 1];
            Vector2 d = points[Mathf.Min(points.Length - 1, i + 2)];
            for (int sample = 1; sample <= 16; sample++)
            {
                float t = sample / 16f;
                Vector2 point = curved ? Curve(a, b, c, d, t) : Vector2.Lerp(b, c, t);
                Vector2 next = fit ? Fit(point) : point;
                float length = Vector2.Distance(previous, next);
                for (float start = -phase; start < length; start += period)
                {
                    float from = Mathf.Max(0f, start);
                    float to = Mathf.Min(length, start + dashLength);
                    if (to > from)
                        Rasterize(Vector2.Lerp(previous, next, from / length),
                            Vector2.Lerp(previous, next, to / length));
                }
                phase = (phase + length) % period;
                previous = next;
            }
        }
    }

    // Calcule un point d'une courbe lisse entre b et c (a et d donnent la direction d'arrivée et de départ). Utilisée par Stroke.
    private static Vector2 Curve(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t)
    {
        return b + 0.5f * t * (c - a + t * (2f * a - 5f * b + 4f * c - d
            + t * (3f * b - a - 3f * c + d)));
    }

    // Remplit les pixels d'un petit trait plein entre deux points (un tiret). Appelée par Stroke et les petits outils de dessin.
    private void Rasterize(Vector2 from, Vector2 to)
    {
        if (!fit)
        {
            from += decalage;
            to += decalage;
        }
        // PieceDecoupee maps local XY to its painting UV with a half-unit offset.
        Vector2 a = (from + Vector2.one * 0.5f) * Resolution;
        Vector2 b = (to + Vector2.one * 0.5f) * Resolution;
        Vector2 delta = b - a;
        float lengthSquared = delta.sqrMagnitude;
        float corePadding = Radius * dashScale + 0.5f;
        float padding = corePadding; // pas de marge en plus : le shader la dessinait en halo blanc autour des pointillés
        int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - padding));
        int maxX = Mathf.Min(Resolution - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + padding));
        int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - padding));
        int maxY = Mathf.Min(Resolution - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + padding));
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                Vector2 pixel = new Vector2(x + 0.5f, y + 0.5f);
                if (!fit && !Inside(pixel / Resolution - Vector2.one * 0.5f))
                    continue; // motif par forme : rien en dehors du cerf-volant
                float t = lengthSquared > 0f ? Mathf.Clamp01(Vector2.Dot(pixel - a, delta) / lengthSquared) : 0f;
                float distance = Vector2.Distance(pixel, a + delta * t);
                // Red holds the dark stroke. Alpha includes the light outline.
                byte core = (byte)Mathf.RoundToInt(Mathf.Clamp01(corePadding - distance) * 255f);
                byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(padding - distance) * 255f);
                int index = y * Resolution + x;
                if (core > pixels[index].r)
                    pixels[index].r = core;
                if (alpha > pixels[index].a)
                    pixels[index].a = alpha;
            }
        }
    }

    // ---------- MOTIFS PROPRES À CHAQUE FORME ----------
    // Le nom du maillage = le nom du fichier Forme (Papillon, Raie, Dragon : voir PieceDecoupee).
    // Chaque forme a ses deux motifs, à la place de "Géométrique" (motif 1) et "Symétrique" (motif 2).
    // Une autre forme garde les anciens motifs. Tous les points sont en mètres sur la pièce (comme les coins de la Forme).

    // Le nom affiché sous l'aperçu du motif.
    internal static string Label(Mesh mesh, Style style)
    {
        bool premier = style == Style.Geometric, second = style == Style.Symmetric;
        switch (mesh.name)
        {
            case "Papillon": if (premier) return "Nervures"; if (second) return "Patchwork"; break;
            case "Raie": if (premier) return "Vagues"; if (second) return "Taches"; break;
            case "Dragon": if (premier) return "Ailes"; if (second) return "Flammes"; break;
        }
        return DefaultLabels[(int)style];
    }

    // Dessine le motif de cette forme. Renvoie faux si la forme n'a pas ses propres motifs.
    private bool ShapeMotif(string forme, Style style)
    {
        if (style != Style.Geometric && style != Style.Symmetric)
            return false;
        bool premier = style == Style.Geometric;
        fit = false;
        switch (forme)
        {
            case "Papillon": if (premier) PapillonNervures(); else PapillonPatchwork(); return true;
            case "Raie": if (premier) RaieVagues(); else RaieTaches(); return true;
            case "Dragon":
                decalage = new Vector2(XDeLaQueue(), 0f); // son axe de symétrie passe par la tête et la queue
                if (premier) DragonAiles(); else DragonFlammes();
                return true;
        }
        fit = true;
        return false;
    }

    // Raccourci pour écrire un point (x, y) plus court dans les listes de points ci-dessous.
    private static Vector2 V(float x, float y) => new Vector2(x, y);

    // Le corps du papillon (un long ovale au milieu), commun à ses deux motifs.
    private static readonly Vector2[] CorpsPapillon =
        { V(0f, 0.255f), V(0.032f, 0.2f), V(0.04f, 0.05f), V(0.034f, -0.12f), V(0f, -0.2f), V(-0.034f, -0.12f), V(-0.04f, 0.05f), V(-0.032f, 0.2f) };

    // Papillon 1 : le corps, un contour intérieur dans chaque aile, et des nervures qui partent du corps.
    private void PapillonNervures()
    {
        Fermee(true, CorpsPapillon);
        // Ailes du haut : le contour intérieur, puis trois nervures.
        DeuxCotes(true, true, V(0.06f, 0.195f), V(0.13f, 0.172f), V(0.2f, 0.15f), V(0.3f, 0.128f), V(0.385f, 0.124f), V(0.355f, 0.055f),
            V(0.322f, 0f), V(0.29f, -0.037f), V(0.24f, -0.068f), V(0.15f, -0.048f), V(0.062f, -0.022f), V(0.056f, 0.08f));
        DeuxCotes(true, false, V(0.058f, 0.125f), V(0.18f, 0.13f), V(0.32f, 0.126f));
        DeuxCotes(true, false, V(0.058f, 0.06f), V(0.2f, 0.065f), V(0.36f, 0.07f));
        DeuxCotes(true, false, V(0.06f, 0f), V(0.17f, -0.01f), V(0.285f, -0.035f));
        // Ailes du bas : le contour intérieur, puis deux nervures.
        DeuxCotes(true, true, V(0.058f, -0.085f), V(0.15f, -0.09f), V(0.245f, -0.118f), V(0.3f, -0.158f), V(0.312f, -0.2f), V(0.29f, -0.242f),
            V(0.23f, -0.272f), V(0.15f, -0.277f), V(0.09f, -0.256f), V(0.055f, -0.212f), V(0.05f, -0.14f));
        DeuxCotes(true, false, V(0.052f, -0.13f), V(0.17f, -0.155f), V(0.3f, -0.19f));
        DeuxCotes(true, false, V(0.056f, -0.18f), V(0.14f, -0.225f), V(0.2f, -0.275f));
    }

    // Papillon 2 : de grandes pièces de tissu cousues (avec spirale ou étoile dedans), le corps rayé, de petits "#".
    private void PapillonPatchwork()
    {
        Fermee(true, CorpsPapillon);
        foreach (float y in new[] { 0.15f, 0.05f, -0.05f, -0.13f })
            Stroke(false, V(-0.04f, y), V(0.04f, y));

        // Aile du haut à gauche : un carré avec une spirale.
        Vector2[] a = { V(-0.33f, 0.165f), V(-0.17f, 0.18f), V(-0.175f, 0.03f), V(-0.32f, 0.03f) };
        Fermee(false, a); Ticks(a[1], a[2], 4); Ticks(a[2], a[3], 3);
        Spiral(V(-0.245f, 0.105f), 0.055f, 2.5f);

        // Aile du haut à droite : un carré penché avec une étoile.
        Vector2[] b = { V(0.15f, 0.17f), V(0.3f, 0.14f), V(0.31f, 0f), V(0.17f, 0.02f) };
        Fermee(false, b); Ticks(b[0], b[3], 4); Ticks(b[3], b[2], 3);
        Star(V(0.232f, 0.085f), 0.052f);
        Hash(V(0.36f, 0.08f), 0.018f);
        Hash(V(-0.1f, -0.02f), 0.016f);

        // Aile du bas à gauche : un carré avec une étoile.
        Vector2[] c = { V(-0.29f, -0.13f), V(-0.13f, -0.12f), V(-0.12f, -0.26f), V(-0.27f, -0.27f) };
        Fermee(false, c); Ticks(c[0], c[1], 4); Ticks(c[1], c[2], 3);
        Star(V(-0.205f, -0.195f), 0.045f);

        // Aile du bas à droite : deux pièces qui se chevauchent, et une spirale.
        Vector2[] d = { V(0.09f, -0.12f), V(0.22f, -0.11f), V(0.23f, -0.23f), V(0.1f, -0.24f) };
        Fermee(false, d); Ticks(d[1], d[2], 3);
        Vector2[] e = { V(0.18f, -0.18f), V(0.31f, -0.17f), V(0.3f, -0.29f), V(0.17f, -0.29f) };
        Fermee(false, e); Ticks(e[2], e[3], 3); Ticks(e[0], e[1], 3);
        Spiral(V(0.155f, -0.175f), 0.035f, 2f);
    }

    // Raie 1 : deux contours emboîtés qui suivent la forme de la raie (comme des vagues), deux yeux, une ligne cousue sur la queue.
    private void RaieVagues()
    {
        Vector2 centre = V(0.056f, 0.03f);
        Vector2[] raie = { V(-0.305f, 0.044f), V(-0.057f, 0.168f), V(0.056f, 0.258f), V(0.169f, 0.168f), V(0.441f, 0.027f), V(0.183f, -0.158f), V(0.056f, -0.21f), V(-0.072f, -0.158f) };
        foreach (float taille in new[] { 0.72f, 0.42f })
        {
            Vector2[] vague = new Vector2[raie.Length];
            for (int i = 0; i < raie.Length; i++)
                vague[i] = centre + (raie[i] - centre) * taille;
            Fermee(true, vague);
        }
        Stroke(false, V(0.056f, -0.17f), V(0.056f, -0.43f));
        Ticks(V(0.056f, -0.17f), V(0.056f, -0.43f), 5);
        Circle(V(0f, 0.14f), 0.012f);
        Circle(V(0.112f, 0.14f), 0.012f);
    }

    // Raie 2 : de grandes taches rondes sur les ailes (avec une étoile), une rangée de taches sur le dos et la queue.
    private void RaieTaches()
    {
        foreach (float cote in new[] { -1f, 1f })
        {
            float milieu = 0.056f;
            Circle(V(milieu + cote * 0.17f, 0.04f), 0.058f, 0.048f);
            Star(V(milieu + cote * 0.18f, 0.04f), 0.022f);
            Circle(V(milieu + cote * 0.28f, 0.02f), 0.03f, 0.026f);
            Circle(V(milieu + cote * 0.1f, -0.07f), 0.032f, 0.028f);
        }
        Circle(V(0.056f, 0.12f), 0.035f);
        Circle(V(0.056f, 0.01f), 0.042f);
        Circle(V(0.056f, -0.1f), 0.028f);
        Circle(V(0.056f, -0.25f), 0.012f);
        Circle(V(0.056f, -0.33f), 0.009f);
    }

    // Dragon 1 : les os de l'aile en lignes droites depuis l'épaule, la membrane tendue entre leurs bouts,
    // trois grosses écailles sur le dos, une ligne sur la queue et deux yeux.
    private void DragonAiles()
    {
        Vector2 epaule = V(0.055f, 0.12f);
        foreach (Vector2 bout in new[] { V(0.385f, 0.128f), V(0.34f, 0.02f), V(0.24f, -0.012f) })
            DeuxCotes(false, false, epaule, bout);
        DeuxCotes(true, false, V(0.385f, 0.128f), V(0.335f, 0.085f), V(0.34f, 0.02f));
        DeuxCotes(true, false, V(0.34f, 0.02f), V(0.28f, 0.025f), V(0.24f, -0.012f));
        DeuxCotes(true, false, V(0.24f, -0.012f), V(0.15f, 0.01f), V(0.06f, 0f));
        foreach (float y in new[] { 0.16f, 0.06f, -0.04f })
            Stroke(true, V(-0.035f, y), V(-0.03f, y - 0.03f), V(0f, y - 0.05f), V(0.03f, y - 0.03f), V(0.035f, y));
        Stroke(false, V(0f, -0.1f), V(0f, -0.24f));
        Circle(V(-0.022f, 0.235f), 0.009f);
        Circle(V(0.022f, 0.235f), 0.009f);
    }

    // Dragon 2 : une flamme nette à deux langues dans chaque aile, des losanges le long du dos, deux yeux.
    private void DragonFlammes()
    {
        DeuxCotes(true, true, V(0.08f, 0.05f), V(0.13f, 0.11f), V(0.22f, 0.13f), V(0.33f, 0.12f), V(0.25f, 0.08f), V(0.31f, 0.035f),
            V(0.2f, 0.03f), V(0.12f, 0.02f));
        DeuxCotes(true, true, V(0.12f, 0.06f), V(0.17f, 0.09f), V(0.23f, 0.09f), V(0.18f, 0.06f));
        for (int i = 0; i < 6; i++)
        {
            float y = 0.19f - i * 0.07f;
            Fermee(false, V(0f, y + 0.03f), V(0.022f, y), V(0f, y - 0.03f), V(-0.022f, y)); // une colonne de losanges sur le dos
        }
        Circle(V(-0.022f, 0.235f), 0.009f);
        Circle(V(0.022f, 0.235f), 0.009f);
    }

    // ---------- Petits outils de dessin (tout en mètres sur la pièce) ----------

    // Un tracé en pointillés qui revient à son point de départ.
    private void Fermee(bool courbe, params Vector2[] points)
    {
        Vector2[] tour = new Vector2[points.Length + 1];
        points.CopyTo(tour, 0);
        tour[points.Length] = points[0];
        Stroke(courbe, tour);
    }

    // Le même tracé à droite, et en miroir à gauche (le cerf-volant est symétrique).
    private void DeuxCotes(bool courbe, bool ferme, params Vector2[] points)
    {
        Vector2[] miroir = new Vector2[points.Length];
        for (int i = 0; i < points.Length; i++)
            miroir[i] = V(-points[i].x, points[i].y);
        if (ferme)
        {
            Fermee(courbe, points);
            Fermee(courbe, miroir);
        }
        else
        {
            Stroke(courbe, points);
            Stroke(courbe, miroir);
        }
    }

    // Des points de couture : de petits traits pleins en travers du bord, de a à b.
    private void Ticks(Vector2 a, Vector2 b, int nombre)
    {
        Vector2 travers = Vector2.Perpendicular(b - a).normalized * 0.012f;
        for (int i = 1; i <= nombre; i++)
        {
            Vector2 p = Vector2.Lerp(a, b, i / (nombre + 1f));
            Rasterize(p - travers, p + travers);
        }
    }

    // Une spirale en pointillés, qui part du centre.
    private void Spiral(Vector2 centre, float rayon, float tours)
    {
        int n = Mathf.CeilToInt(tours * 32f);
        Vector2[] points = new Vector2[n + 1];
        for (int i = 0; i <= n; i++)
        {
            float angle = i / (float)n * tours * Mathf.PI * 2f;
            points[i] = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (rayon * i / n);
        }
        Stroke(false, points);
    }

    // Une étoile à 5 branches, en trait plein.
    private void Star(Vector2 centre, float rayon)
    {
        Vector2 precedent = Vector2.zero;
        for (int i = 0; i <= 10; i++)
        {
            float angle = Mathf.PI / 2f + i * Mathf.PI / 5f;
            Vector2 p = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (i % 2 == 0 ? rayon : rayon * 0.45f);
            if (i > 0)
                Rasterize(precedent, p);
            precedent = p;
        }
    }

    // Un rond (ou un ovale si la hauteur est différente) en pointillés.
    private void Circle(Vector2 centre, float rayon, float hauteur = -1f)
    {
        if (hauteur < 0f)
            hauteur = rayon;
        Vector2[] points = new Vector2[25];
        for (int i = 0; i <= 24; i++)
        {
            float angle = i / 24f * Mathf.PI * 2f;
            points[i] = centre + new Vector2(Mathf.Cos(angle) * rayon, Mathf.Sin(angle) * hauteur);
        }
        Stroke(false, points);
    }

    // Un petit "#" penché, en trait plein.
    private void Hash(Vector2 centre, float taille)
    {
        Vector2 x = new Vector2(1f, 0.25f) * taille, y = new Vector2(-0.25f, 1f) * taille;
        Rasterize(centre - x + y * 0.4f, centre + x + y * 0.4f);
        Rasterize(centre - x - y * 0.4f, centre + x - y * 0.4f);
        Rasterize(centre - y + x * 0.4f, centre + y + x * 0.4f);
        Rasterize(centre - y - x * 0.4f, centre + y - x * 0.4f);
    }

    // Le x du bout de la queue (le point le plus bas de la forme) : le milieu du cerf-volant.
    private float XDeLaQueue()
    {
        Vector3 queue = vertices[1];
        for (int i = 2; i < vertices.Length; i++)
            if (vertices[i].y < queue.y)
                queue = vertices[i];
        return queue.x;
    }

    // Ce point (en mètres) est-il dans la forme ? (on compte combien de bords on traverse en allant vers la droite)
    private bool Inside(Vector2 p)
    {
        bool dedans = false;
        for (int i = 1; i < vertices.Length; i++)
        {
            Vector3 a = vertices[i];
            Vector3 b = vertices[i + 1 < vertices.Length ? i + 1 : 1];
            if ((a.y > p.y) != (b.y > p.y) && p.x < Mathf.Lerp(a.x, b.x, (p.y - a.y) / (b.y - a.y)))
                dedans = !dedans;
        }
        return dedans;
    }
}
