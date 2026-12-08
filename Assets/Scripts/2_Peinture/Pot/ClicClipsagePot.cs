using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Quand un pot est clipsé sur le pistolet : joue un "clic" et fait vibrer la main qui l'a tourné.
[RequireComponent(typeof(LogementPot))]
public class ClicClipsagePot : MonoBehaviour
{
    [SerializeField] private AudioClip lockClick;
    [SerializeField, Range(0f, 1f)] private float volume = 0.55f;
    [SerializeField, Range(0f, 1f)] private float hapticAmplitude = 0.23f;
    [SerializeField, Min(0f)] private float hapticDuration = 0.06f;

    private LogementPot socket;

    // Quand le pistolet s'allume : on écoute le moment où un pot est clipsé.
    private void OnEnable()
    {
        socket = GetComponent<LogementPot>();
        socket.ReservoirLocked += PlayFeedback;
    }

    // Quand le pistolet s'éteint : on n'écoute plus.
    private void OnDisable()
    {
        socket.ReservoirLocked -= PlayFeedback;
    }

    // Appelée par le pistolet (LogementPot) quand un pot vient d'être clipsé : le "clic" et la vibration.
    private void PlayFeedback(IXRSelectInteractor hand)
    {
        if (lockClick != null)
            AudioSource.PlayClipAtPoint(lockClick, transform.position, volume);

        if (hand is XRBaseInputInteractor controller)
            controller.SendHapticImpulse(hapticAmplitude, hapticDuration);
    }
}
