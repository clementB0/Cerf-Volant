using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class RespawnZone : MonoBehaviour
{
    [Tooltip("Glisse ici les objets de la scène qui doivent revenir à leur point de départ.")]
    [SerializeField] private List<GameObject> objetsAutorises = new List<GameObject>();

    [Tooltip("Optionnel : un nuage de fumée et un \"pouf !\" là où l'objet tombe et là où il réapparaît.")]
    [SerializeField] private ParticleSystem fumeePrefab;
    [SerializeField] private AudioClip sonPouf;

    private readonly Dictionary<Transform, Pose> pointsDeSpawn =
        new Dictionary<Transform, Pose>();

    // Pour ObjetsDerriereChevalet : les objets suivis, et les remettre à leur place de départ.
    public IEnumerable<Transform> Objets => pointsDeSpawn.Keys;

    public void Replacer(Transform cible)
    {
        if (pointsDeSpawn.TryGetValue(cible, out Pose spawn))
            ReplacerObjet(cible, spawn);
    }

    // Pour un objet qui prend sa place de départ après le lancement (le livre, posé sur son chevalet dans son Start).
    public void Suivre(Transform cible)
    {
        pointsDeSpawn[cible] = new Pose(cible.position, cible.rotation);
    }

    private void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

    private void Awake()
    {
        foreach (GameObject objet in objetsAutorises)
        {
            if (objet == null)
                continue;

            Transform cible = objet.transform;
            pointsDeSpawn[cible] = new Pose(cible.position, cible.rotation);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        // Le collider peut se trouver sur un enfant de l'objet choisi.
        Transform cible = other.transform;

        while (cible != null)
        {
            if (pointsDeSpawn.TryGetValue(cible, out Pose spawn))
            {
                if (cible.TryGetComponent(out PaintReservoir pot) && pot.OnRail)
                    return; // clipsé sur le pistolet : il ne revient pas, donc pas de pouf
                Pouf(cible.position);
                ReplacerObjet(cible, spawn);
                Pouf(spawn.position);
                return;
            }

            cible = cible.parent;
        }
    }

    // Comme PresentoirCerfVolant.Pouf : le nuage APPARITION et le son, à cet endroit.
    private void Pouf(Vector3 position)
    {
        if (sonPouf != null)
            AudioSource.PlayClipAtPoint(sonPouf, position);
        if (fumeePrefab == null)
            return;
        ParticleSystem fumee = Instantiate(fumeePrefab, position, Quaternion.identity);
        fumee.gameObject.SetActive(true); // au cas où le prefab est enregistré caché
        fumee.Play(true);
        Destroy(fumee.gameObject, 2.5f); // l'effet APPARITION dure 2,5 s
    }

    private static void ReplacerObjet(Transform cible, Pose spawn)
    {
        if (cible.TryGetComponent(out PaintReservoir reservoir) && reservoir.OnRail)
            return;
        if (cible.TryGetComponent(out LivrePhotos livre))
        {
            livre.RemettreSurChevalet(); // sinon il tomberait de son chevalet, qui n'a pas de collision
            return;
        }

        if (cible.TryGetComponent(out Rigidbody rb))
        {
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }

            rb.position = spawn.position;
            rb.rotation = spawn.rotation;
        }
        else
        {
            cible.SetPositionAndRotation(spawn.position, spawn.rotation);
        }
    }
}
