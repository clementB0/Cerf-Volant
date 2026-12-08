using System.Collections.Generic;
using UnityEngine;

// Une zone (le sol) : un objet suivi qui y entre revient à sa place de départ, dans un nuage de fumée.
[RequireComponent(typeof(BoxCollider))]
public class ZoneRetourObjets : MonoBehaviour
{
    [Tooltip("Glisse ici les objets de la scène qui doivent revenir à leur point de départ.")]
    [SerializeField] private List<GameObject> objetsAutorises = new List<GameObject>();

    [Tooltip("Optionnel : un nuage de fumée et un \"pouf !\" là où l'objet tombe et là où il réapparaît.")]
    [SerializeField] private ParticleSystem fumeePrefab;
    [SerializeField] private AudioClip sonPouf;

    private readonly Dictionary<Transform, Pose> pointsDeSpawn =
        new Dictionary<Transform, Pose>();

    // Pour RetourOutilsDerriereChevalet : les objets suivis, et les remettre à leur place de départ.
    public IEnumerable<Transform> Objets => pointsDeSpawn.Keys;

    // Remet un objet suivi à sa place de départ (appelé par RetourOutilsDerriereChevalet). Ne fait rien s'il n'est pas suivi.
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

    // Appelé par Unity dans l'éditeur quand on ajoute le script sur un objet : règle le BoxCollider en trigger.
    private void Reset()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

    // Au lancement : retient la position et la rotation de départ de chaque objet de la liste.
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

    // Appelé par Unity quand un collider entre dans la zone : si c'est un objet suivi, pouf, retour à sa place, et pouf à l'arrivée.
    private void OnTriggerEnter(Collider other)
    {
        // Le collider peut se trouver sur un enfant de l'objet choisi.
        Transform cible = other.transform;

        while (cible != null)
        {
            if (pointsDeSpawn.TryGetValue(cible, out Pose spawn))
            {
                if (cible.TryGetComponent(out PotPeinture pot) && pot.OnRail)
                    return; // clipsé sur le pistolet : il ne revient pas, donc pas de pouf
                Pouf(cible.position);
                ReplacerObjet(cible, spawn);
                Pouf(spawn.position);
                return;
            }

            cible = cible.parent;
        }
    }

    // Comme ChevaletPeinture.Pouf : le nuage APPARITION et le son, à cet endroit.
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

    // Remet l'objet à sa place : arrête sa vitesse et le téléporte.
    // Cas à part : un pot clipsé sur le pistolet ne bouge pas, et le livre retourne sur son chevalet.
    private static void ReplacerObjet(Transform cible, Pose spawn)
    {
        if (cible.TryGetComponent(out PotPeinture reservoir) && reservoir.OnRail)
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
