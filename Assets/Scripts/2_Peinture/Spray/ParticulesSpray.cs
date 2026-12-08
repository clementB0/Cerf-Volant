using UnityEngine;

// Le jet visible de l'outil de spray : un cône de particules de la couleur de la peinture, allumé tant qu'on appuie.
[DisallowMultipleComponent]
[RequireComponent(typeof(GachetteSpray))]
[RequireComponent(typeof(CouleurSpray))]
public class ParticulesSpray : MonoBehaviour
{
    [Header("Référence")]
    [SerializeField]
    private ParticleSystem sprayParticles;
    [SerializeField]
    private ParticleSystem sprayEffectPrefab;

    [Header("Forme du jet")]
    [SerializeField, Range(1f, 30f)]
    private float coneHalfAngle = 10f;

    [SerializeField, Min(0.1f)]
    private float sprayRange = 1.5f;

    [SerializeField, Min(0.1f)]
    private float particleSpeed = 8f;

    [Header("Aspect du jet")]
    [SerializeField, Min(1f)]
    private float particlesPerSecond = 400f;

    [SerializeField, Min(0.001f)]
    private float particleSize = 0.018f;

    private GachetteSpray sprayInput;
    private CouleurSpray sprayColor;
    private ParticleSystemRenderer tintedRenderer;
    private MaterialPropertyBlock tintProperties;
    private static readonly int EffectTint = Shader.PropertyToID("_COULEUR");

    // Le script de peinture lit ces mêmes réglages.
    public float ConeHalfAngle => coneHalfAngle;
    public float SprayRange => sprayRange;

    public Transform SprayOrigin =>
        sprayParticles != null
            ? sprayParticles.transform
            : null;

    // Au tout début : prépare le système de particules du jet (forme en cône, taille, fondu), arrêté pour l'instant.
    private void Awake()
    {
        sprayInput = GetComponent<GachetteSpray>();
        sprayColor = GetComponent<CouleurSpray>();

        if (sprayParticles == null)
        {
            Debug.LogError(
                "ParticulesSpray : assigne SprayParticles.",
                this
            );

            enabled = false;
            return;
        }

        if (sprayEffectPrefab != null)
        {
            ParticleSystem oldParticles = sprayParticles;
            Transform nozzle = oldParticles.transform;
            sprayParticles = Instantiate(sprayEffectPrefab, nozzle.parent, false);
            sprayParticles.transform.SetLocalPositionAndRotation(nozzle.localPosition, nozzle.localRotation);
            oldParticles.gameObject.SetActive(false);
        }

        StopSpray();

        var main = sprayParticles.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace =
            ParticleSystemSimulationSpace.World;

        main.gravityModifier = 0f;
        main.maxParticles = 1000;
        if (sprayEffectPrefab != null)
        {
            var noise = sprayParticles.noise;
            noise.strength = 0.025f;
        }

        var emission = sprayParticles.emission;
        emission.enabled = true;
        emission.SetBursts(new ParticleSystem.Burst[0]);

        var shape = sprayParticles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.radius = 0.003f;

        // Seuls les jets en billboard utilisent l'atlas de pigment.
        var sheet = sprayParticles.textureSheetAnimation;
        var particleRenderer = sprayParticles.GetComponent<ParticleSystemRenderer>();
        if (particleRenderer.sharedMaterial != null && particleRenderer.sharedMaterial.HasProperty(EffectTint))
        {
            tintedRenderer = particleRenderer;
            tintProperties = new MaterialPropertyBlock();
            tintedRenderer.GetPropertyBlock(tintProperties);
        }
        sheet.enabled = particleRenderer.renderMode != ParticleSystemRenderMode.Mesh;
        sheet.mode = ParticleSystemAnimationMode.Grid;
        sheet.numTilesX = 2;
        sheet.numTilesY = 2;
        sheet.animation = ParticleSystemAnimationType.WholeSheet;
        sheet.frameOverTime = 0f;
        sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);

        var expansion = sprayParticles.sizeOverLifetime;
        expansion.enabled = true;
        expansion.separateAxes = false;
        expansion.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.18f),
            new Keyframe(0.35f, 0.65f),
            new Keyframe(1f, 1.45f)
        ));
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 2f * Mathf.PI);

        var fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[]
            {
                new GradientAlphaKey(0.92f, 0f),
                new GradientAlphaKey(0.68f, 0.5f),
                new GradientAlphaKey(0f, 1f)
            }
        );

        var colorOverLifetime = sprayParticles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        colorOverLifetime.color = fade;
    }

    // Reste en Update : à chaque image, le jet reprend la couleur du pot (elle peut changer) et s'allume ou
    // s'éteint selon la gâchette (qui dépend aussi de la prise en main et du pot clipsé).
    private void Update()
    {
        ApplySettings();

        if (sprayInput.IsSpraying)
        {
            if (!sprayParticles.isEmitting)
                sprayParticles.Play();
        }
        else if (sprayParticles.isEmitting)
        {
            sprayParticles.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    // Recopie les réglages (couleur, vitesse, taille, portée, débit, angle) dans le système de particules.
    // Appelée par Update à chaque image.
    private void ApplySettings()
    {
        var main = sprayParticles.main;
        Color paint = sprayColor.PaintColor;
        main.startColor = paint;
        if (tintedRenderer != null)
        {
            tintProperties.SetColor(EffectTint, paint);
            tintedRenderer.SetPropertyBlock(tintProperties);
        }
        main.startSpeed = new ParticleSystem.MinMaxCurve(particleSpeed * 0.78f, particleSpeed);
        main.startSize = new ParticleSystem.MinMaxCurve(particleSize * 0.65f, particleSize);

        main.startLifetime =
            sprayRange / Mathf.Max(0.1f, particleSpeed);

        var emission = sprayParticles.emission;
        emission.rateOverTime = particlesPerSecond;

        var shape = sprayParticles.shape;
        shape.angle = coneHalfAngle;
    }

    // Arrête le jet et efface tout de suite ses particules. Appelée par Awake et OnDisable.
    private void StopSpray()
    {
        if (sprayParticles == null)
            return;

        sprayParticles.Stop(
            true,
            ParticleSystemStopBehavior.StopEmittingAndClear
        );
    }

    // Quand le script s'éteint (outil rangé, peinture finie) : le jet s'arrête.
    private void OnDisable()
    {
        StopSpray();
    }
}
