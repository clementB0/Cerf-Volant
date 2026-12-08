using UnityEngine;

// Fait bouger la gâchette du pistolet (le petit objet 3D) selon la pression du doigt sur la manette.
[RequireComponent(typeof(GachetteSpray))]
public class AnimationGachette : MonoBehaviour
{
    [SerializeField] private Transform trigger;
    [SerializeField] private Vector3 pressedOffset;
    [SerializeField] private Vector3 pressedEulerAngles;
    [SerializeField, Min(0.01f)] private float travelTime = 0.07f;

    private GachetteSpray input;
    private Vector3 restPosition;
    private Quaternion restRotation;
    private float travel;

    // Au tout début : note la position et la rotation de la gâchette au repos.
    private void Awake()
    {
        input = GetComponent<GachetteSpray>();
        restPosition = trigger.localPosition;
        restRotation = trigger.localRotation;
    }

    // Reste en LateUpdate : la pression de la gâchette est une valeur qui change en continu (de 0 à 1),
    // il faut la relire à chaque image pour que la gâchette suive le doigt en douceur.
    private void LateUpdate()
    {
        travel = Mathf.MoveTowards(travel, input.TriggerPressure, Time.deltaTime / travelTime);
        trigger.localPosition = restPosition + pressedOffset * travel;
        trigger.localRotation = restRotation *
            Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(pressedEulerAngles), travel);
    }
}
