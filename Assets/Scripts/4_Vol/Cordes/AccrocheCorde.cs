using UnityEngine;

// FONCTIONNALITÉ : un point d'accroche du cerf-volant (un des deux ronds jaunes). Il n'accepte que la corde qu'il attend.
// Rien à poser dans la scène : PointAccroche l'ajoute tout seul sur chaque rond.
public class AccrocheCorde : MonoBehaviour
{
    internal Transform CordeAttendue { private get; set; }

    // Vrai si cette corde a le droit de s'accrocher ici (c'est la corde attendue, ou aucune n'est imposée). Appelé par BoutDeCorde.
    internal bool Accepte(Transform corde)
    {
        // Les anciennes scènes de test utilisent aussi des cibles libres.
        return ReferenceEquals(CordeAttendue, null) || CordeAttendue == corde;
    }

    // Appelé par Unity quand un objet entre dans le rond : si c'est la bonne corde, on montre les enfants cachés du rond.
    private void OnTriggerEnter(Collider other)
    {
        if (other.TryGetComponent<BoutDeCorde>(out var fusion) && Accepte(fusion.transform))
        {
            foreach (Transform enfant in transform)
            {
                if (!enfant.gameObject.activeSelf)
                {
                    enfant.gameObject.SetActive(true);
                }
            }
        }
    }
}
