using UnityEngine;

// Les réglages du mouvement d'un morceau de papier qui se détache (durée, distance, inclinaison).
// Partagés par CouponADecouper (le coupon JOUER) et PapierDecoupeLibre (la découpe libre), pour que les deux bougent pareil.
internal static class MouvementMorceauPapier
{
    public const float Duration = 0.58f;

    // Rend l'avancement du mouvement, de 0 (début) à 1 (fini), après "elapsed" secondes : rapide au début, doux à la fin.
    public static float Progress(float elapsed)
    {
        return 1f - Mathf.Pow(1f - Mathf.Clamp01(elapsed / Duration), 3f);
    }

    // Rend le déplacement total du morceau : il s'écarte dans la direction "outward" et se décolle du papier (axe z).
    // "peel" = vrai pour le morceau qui se décolle (il part plus loin).
    public static Vector3 Offset(Vector2 outward, bool peel)
    {
        return (Vector3)outward * (peel ? 0.079f : 0.064f)
            + Vector3.back * (peel ? 0.12f : 0.027f);
    }

    // Rend l'inclinaison finale du morceau (celui qui se décolle penche plus, et dans l'autre sens).
    public static Quaternion Tilt(bool peel)
    {
        return peel ? Quaternion.Euler(22f, -27f, -16f) : Quaternion.Euler(-14f, 17f, 12f);
    }
}
