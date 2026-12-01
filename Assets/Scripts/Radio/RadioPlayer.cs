using UnityEngine;

/// <summary>Gère la playlist et le retour sonore des boutons de la radio.</summary>
[RequireComponent(typeof(AudioSource))]
public class RadioPlayer : MonoBehaviour
{
    [SerializeField] private AudioClip[] playlist;
    [SerializeField, Range(0f, 1f)] private float volume = 0.1f;
    [SerializeField] private AudioClip sonClic;

    private AudioSource source;
    private int index = -1;
    private bool playing;
    private bool paused;

    private void Awake() => source = GetComponent<AudioSource>();

    private void Start()
    {
        source.volume = volume;
        playing = true;
        Skip(1);
    }

    private void Update()
    {
        source.volume = volume;
        if (playing && !source.isPlaying && !AudioListener.pause)
            Skip(1);
    }

    // Le clic a sa propre lecture pour continuer si la piste est mise en pause ou remplacée.
    public void JouerClic(Vector3 position)
    {
        if (sonClic != null)
            AudioSource.PlayClipAtPoint(SonAjuste.Fort(sonClic, 2.5f), position, 1f); // clic 2,5 fois plus fort (voir SonAjuste)
    }

    // Cherche la piste suivante disponible, même si la playlist contient des cases vides.
    public void Skip(int direction)
    {
        int count = playlist?.Length ?? 0;
        for (int i = 0; i < count; i++)
        {
            index = (index + direction + count) % count;
            if (playlist[index] == null)
                continue;
            source.Stop();
            paused = false;
            source.clip = playlist[index];
            if (playing)
                source.Play();
            return;
        }
        source.Stop();
        source.clip = null;
        playing = paused = false;
        index = -1;
    }

    // Une reprise après une pause conserve la position dans le morceau.
    public void Toggle()
    {
        if (playing)
        {
            source.Pause();
            paused = true;
            playing = false;
            return;
        }
        playing = true;
        if (source.clip == null)
            Skip(1);
        else if (paused)
            source.UnPause();
        else
            source.Play();
        paused = false;
    }
}
