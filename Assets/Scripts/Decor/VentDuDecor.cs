using UnityEngine;

// Anime les objets de décor renseignés dans la scène. Les nuages dérivent et les herbes restent ancrées au sol.
public sealed class VentDuDecor : MonoBehaviour
{
    [SerializeField] private Transform nuages;
    [SerializeField] private Transform[] herbes = System.Array.Empty<Transform>();
    [SerializeField, Min(0f)] private float deriveNuages = 10f;
    [SerializeField, Range(0f, 5f)] private float inclinaisonHerbe = 1.2f;

    private Vector3 positionNuages;
    private Quaternion[] rotationsHerbes;
    private float[] phasesHerbes;

    private void Awake()
    {
        if (nuages != null)
            positionNuages = nuages.localPosition;

        rotationsHerbes = new Quaternion[herbes.Length];
        phasesHerbes = new float[herbes.Length];
        for (int i = 0; i < herbes.Length; i++)
        {
            rotationsHerbes[i] = herbes[i].localRotation;
            // La position décale chaque touffe pour éviter que tout le champ oscille en bloc.
            var position = herbes[i].position;
            phasesHerbes[i] = position.x * 0.8f + position.z * 0.45f;
        }
    }

    private void Update() => Animer(Time.time);

    // Repart toujours des poses de la scène, pour que l’animation ne dérive jamais au fil du temps.
    private void Animer(float temps)
    {
        if (nuages != null)
            nuages.localPosition = positionNuages + Vector3.right * (deriveNuages * Mathf.Sin(temps * 0.085f));

        float arriveeDuVent = Mathf.Clamp01(temps);
        for (int i = 0; i < herbes.Length; i++)
        {
            float angle = inclinaisonHerbe * arriveeDuVent * Mathf.Sin(temps * 1.1f + phasesHerbes[i]);
            herbes[i].localRotation = rotationsHerbes[i] * Quaternion.AngleAxis(angle, Vector3.forward);
        }
    }

    private void OnDisable()
    {
        if (nuages != null)
            nuages.localPosition = positionNuages;
        if (rotationsHerbes == null)
            return;
        for (int i = 0; i < herbes.Length; i++)
            if (herbes[i] != null)
                herbes[i].localRotation = rotationsHerbes[i];
    }
}
