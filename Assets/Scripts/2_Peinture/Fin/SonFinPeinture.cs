using UnityEngine;

// FONCTIONNALITÉ : un "ta-da !" quand la peinture est finie.
// À mettre sur l'objet "PieceDecoupee", à côté de VolCerfVolant.
// Comment on sait que la peinture est finie : dans la scène, la fin de la peinture allume le script VolCerfVolant
// (il est éteint pendant la peinture). Quand il s'allume, il lève son event "Allume" et on joue le son.
public class SonFinPeinture : MonoBehaviour
{
    [SerializeField] private AudioClip sonFinPeinture;   // le "ta-da !" (SonFinPeinture.wav)
    [SerializeField] private float volume = 0.7f;

    private VolCerfVolant vol;

    // Au lancement : on écoute l'allumage de VolCerfVolant.
    // (Dans Start et pas OnEnable : s'il est déjà allumé au départ, scène sans peinture, on ne joue pas le son.)
    private void Start()
    {
        vol = GetComponent<VolCerfVolant>();
        vol.Allume += JouerSon;
    }

    // Appelée par l'event "Allume" de VolCerfVolant : la peinture est finie, on joue le son (une seule fois).
    private void JouerSon()
    {
        vol.Allume -= JouerSon;
        if (sonFinPeinture != null)
            AudioSource.PlayClipAtPoint(sonFinPeinture, transform.position, volume);
    }

    // Quand l'objet est détruit : on arrête d'écouter.
    private void OnDestroy()
    {
        if (vol != null)
            vol.Allume -= JouerSon;
    }
}
