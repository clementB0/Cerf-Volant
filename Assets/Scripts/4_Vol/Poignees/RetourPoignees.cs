using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// FONCTIONNALITÉ : une fois le cerf-volant parti en vol, lâcher une poignée la fait tomber, et le cerf-volant tombe avec
// (il faudra le relancer en levant les deux poignées : "Vite !", voir VolCerfVolant et MessageRelance).
// Peu après, la poignée réapparaît sur la table, à sa place de départ, dans un pouf.
// À mettre sur "PieceDecoupee", avec VolCerfVolant.
[RequireComponent(typeof(VolCerfVolant))]
public class RetourPoignees : MonoBehaviour
{
    [SerializeField] private XRGrabInteractable[] poignees;   // les deux poignées (gauche, droite)
    [SerializeField] private ParticleSystem fumeePrefab;      // le nuage de fumée (VFX/APPARITION)
    [SerializeField] private AudioClip sonPouf;               // le "pouf !" (SonFumee.wav)
    [SerializeField] private float tempsAvantRetour = 1.5f;   // le temps de la voir tomber, avant qu'elle revienne sur la table

    private VolCerfVolant vol;
    private bool aVole;              // le cerf-volant est déjà parti en vol (avant, lâcher une poignée ne fait rien de spécial)
    private Vector3[] places;        // la place de départ de chaque poignée sur la table (dans l'atelier)
    private Quaternion[] rotations;

    // Appelé une fois à la création : on retient le script du vol (OnEnable s'en sert juste après).
    private void Awake()
    {
        vol = GetComponent<VolCerfVolant>();
    }

    // Appelé une fois au début : on retient la place de chaque poignée sur la table, et on écoute le moment où on la lâche.
    private void Start()
    {
        places = new Vector3[poignees.Length];
        rotations = new Quaternion[poignees.Length];
        for (int i = 0; i < poignees.Length; i++)
        {
            places[i] = poignees[i].transform.localPosition;
            rotations[i] = poignees[i].transform.localRotation;
            int numero = i; // (copie pour la ligne suivante : chaque poignée garde son numéro)
            poignees[i].selectExited.AddListener(_ => QuandLachee(numero));
        }
    }

    // Quand le script s'allume : on écoute le vol (EtatChange), et on regarde tout de suite s'il vole déjà.
    private void OnEnable()
    {
        vol.EtatChange += NoterEnvol;
        NoterEnvol();
    }

    // Quand le script s'éteint : on arrête d'écouter le vol.
    private void OnDisable()
    {
        vol.EtatChange -= NoterEnvol;
    }

    // Appelé par VolCerfVolant quand son état change : dès qu'il vole une première fois, on s'en souvient.
    private void NoterEnvol()
    {
        if (vol.EnVol)
            aVole = true;
    }

    // Appelé par XR quand une poignée est lâchée : si le cerf-volant a déjà volé, il tombe et la poignée aussi.
    private void QuandLachee(int numero)
    {
        if (!aVole || !isActiveAndEnabled)
            return;
        vol.Tomber(); // le cerf-volant tombe avec
        StartCoroutine(TomberPuisRevenir(poignees[numero], numero));
    }

    // Coroutine lancée par QuandLachee : la poignée tombe, puis (1,5 s après) elle revient à sa place sur la table dans un pouf.
    private IEnumerator TomberPuisRevenir(XRGrabInteractable poignee, int numero)
    {
        // Elle tombe pour de vrai (d'habitude, elle ne bouge que quand on la tient).
        Rigidbody corps = poignee.GetComponent<Rigidbody>();
        corps.isKinematic = false;
        corps.useGravity = true;

        yield return new WaitForSeconds(tempsAvantRetour);
        if (poignee.isSelected)
            yield break; // rattrapée entre-temps : on la laisse dans la main (elle retombera si on la relâche)

        // Pouf là où elle est, puis elle réapparaît immobile sur la table, dans un autre pouf.
        Pouf(poignee.transform.position);
        corps.linearVelocity = Vector3.zero;
        corps.angularVelocity = Vector3.zero;
        corps.useGravity = false;
        corps.isKinematic = true;
        poignee.transform.SetLocalPositionAndRotation(places[numero], rotations[numero]);
        Pouf(poignee.transform.position);
    }

    // Un nuage de fumée et un "pouf !" à cet endroit (comme ChevaletPeinture). Appelé par TomberPuisRevenir.
    private void Pouf(Vector3 position)
    {
        if (sonPouf != null)
            AudioSource.PlayClipAtPoint(sonPouf, position, 0.6f);
        if (fumeePrefab == null)
            return;
        ParticleSystem fumee = Instantiate(fumeePrefab, position, Quaternion.identity);
        fumee.gameObject.SetActive(true); // au cas où le prefab est enregistré caché
        fumee.Play(true);
        Destroy(fumee.gameObject, 2.5f); // l'effet APPARITION dure 2,5 s
    }
}
