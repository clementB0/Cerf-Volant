using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// FONCTIONNALITÉ : quand un pot de peinture est bien clipsé sur le pistolet, un petit son de réussite confirme
// (en plus du "clic" de ClicClipsagePot, qu'on n'entendait pas assez).
// À mettre sur le pistolet, à côté de LogementPot.
[RequireComponent(typeof(LogementPot))]
public class SonClipsage : MonoBehaviour
{
    [SerializeField] private AudioClip sonConfirmation;          // le son "c'est bon !" (SonChoix.wav)
    [SerializeField, Range(0f, 1f)] private float volume = 1f; // au maximum : on ne l'entendait pas assez

    private LogementPot socket;

    // Quand le pistolet s'allume : on écoute le moment où un pot est clipsé.
    private void OnEnable()
    {
        socket = GetComponent<LogementPot>();
        socket.ReservoirLocked += Confirmer;
    }

    // Quand le pistolet s'éteint : on n'écoute plus.
    private void OnDisable()
    {
        socket.ReservoirLocked -= Confirmer;
    }

    // Appelée par le pistolet (LogementPot) quand un pot vient d'être clipsé : joue le son de réussite.
    private void Confirmer(IXRSelectInteractor main)
    {
        if (sonConfirmation != null)
            AudioSource.PlayClipAtPoint(sonConfirmation, transform.position, volume);
    }
}
