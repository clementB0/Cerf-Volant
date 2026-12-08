using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// FONCTIONNALITÉ : un outil qui a son propre son quand on l'attrape (à la place du "pop" commun de SonPrise).
// À mettre sur l'outil, à côté de son XRGrabInteractable.
[DisallowMultipleComponent]
[RequireComponent(typeof(XRGrabInteractable))]
public class SonPriseOutil : MonoBehaviour
{
    [SerializeField] private AudioClip sonPrise;                  // le son de cet outil quand on l'attrape
    [SerializeField, Range(0f, 1f)] private float volume = 0.8f;

    private XRGrabInteractable prise;
    private AudioSource source;

    // Au tout début : on retient la prise de l'outil et on lui crée son haut-parleur.
    private void Awake()
    {
        prise = GetComponent<XRGrabInteractable>();
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0.4f;
        source.dopplerLevel = 0f;
    }

    // Quand le script s'allume : on écoute l'event "attrapé" (selectEntered) de l'outil.
    private void OnEnable() => prise.selectEntered.AddListener(Jouer);

    // Quand le script s'éteint : on n'écoute plus.
    private void OnDisable() => prise.selectEntered.RemoveListener(Jouer);

    // Appelé par l'event selectEntered, quand une main attrape l'outil : joue son son.
    private void Jouer(SelectEnterEventArgs args)
    {
        if (sonPrise != null)
            source.PlayOneShot(sonPrise, volume);
    }
}
