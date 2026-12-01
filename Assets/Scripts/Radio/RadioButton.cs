using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Management;

/// <summary>Anime un bouton et joue sa commande. Le mode direct repère l'appui dans la face du bouton.</summary>
[RequireComponent(typeof(XRSimpleInteractable))]
public class RadioButton : MonoBehaviour
{
    private enum Command { Previous, PlayPause, Next }
    private enum Pointe { Aucune, Index, Manette }

    [SerializeField] private Command command;
    [SerializeField] private Transform cap;
    [SerializeField] private Vector3 pressDirection = Vector3.down;
    [SerializeField] private bool appuiDirect;
    [SerializeField] private XROrigin origineXR;
    [SerializeField] private XRPokeInteractor pointeGauche;
    [SerializeField] private XRPokeInteractor pointeDroite;

    private const float Course = 0.002f;
    private const float MargeRelachement = 0.004f;

    private struct Appui
    {
        public Pointe source;
        public Vector3 position;
        public bool maintenu;
    }

    private RadioPlayer player;
    private XRSimpleInteractable button;
    private BoxCollider hitbox;
    private Appui gauche;
    private Appui droite;
    private Vector3 rest;
    private float releaseTime;

    private void Awake()
    {
        player = GetComponentInParent<RadioPlayer>();
        button = GetComponent<XRSimpleInteractable>();
        hitbox = GetComponent<BoxCollider>();
        rest = cap.localPosition;
    }

    private void OnEnable()
    {
        if (!appuiDirect)
            button.firstSelectEntered.AddListener(Press);
    }

    private void OnDisable()
    {
        button.firstSelectEntered.RemoveListener(Press);
        gauche = droite = default;
        cap.localPosition = rest;
    }

    private void Press(SelectEnterEventArgs args) => JouerCommande();

    // Le clic, l'animation et la commande utilisent le même chemin quel que soit le mode d'entrée.
    private void JouerCommande()
    {
        cap.localPosition = rest + pressDirection.normalized * 0.006f;
        releaseTime = Time.time + 0.12f;
        player.JouerClic(cap.position);
        if (command == Command.PlayPause)
            player.Toggle();
        else
            player.Skip(command == Command.Next ? 1 : -1);
    }

    private void LateUpdate()
    {
        if (appuiDirect)
        {
            var mains = XRGeneralSettings.Instance?.Manager?.activeLoader?.GetLoadedSubsystem<XRHandSubsystem>();
            bool suiviActif = mains != null && mains.running;
            SuivrePointe(suiviActif ? mains.leftHand : default, pointeGauche, ref gauche);
            SuivrePointe(suiviActif ? mains.rightHand : default, pointeDroite, ref droite);
        }

        if (!button.isSelected && !gauche.maintenu && !droite.maintenu && Time.time >= releaseTime)
            cap.localPosition = rest;
    }

    private void SuivrePointe(XRHand main, XRPokeInteractor manette, ref Appui etat)
    {
        // L'index suivi a priorité sur la pointe de la manette du même côté. En cas de perte
        // ou de changement de source, on repart sans trajectoire pour éviter un clic fantôme.
        if (main.isTracked && main.GetJoint(XRHandJointID.IndexTip).TryGetPose(out var pose))
            Examiner(origineXR.Camera.transform.parent.TransformPoint(pose.position), Pointe.Index, ref etat);
        else if (manette != null && manette.isActiveAndEnabled)
            Examiner(manette.GetAttachTransform(null).position, Pointe.Manette, ref etat);
        else
            etat = default;
    }

    private void Examiner(Vector3 monde, Pointe source, ref Appui etat)
    {
        if (ActualiserAppui(transform.InverseTransformPoint(monde), source, ref etat))
            JouerCommande();
    }

    // Le doigt doit traverser le plan d'appui par le dessus. Ni le survol, ni un mouvement latéral
    // entre deux boutons ne comptent. Il faut relever la pointe pour réarmer le bouton.
    private bool ActualiserAppui(Vector3 position, Pointe source, ref Appui etat)
    {
        if (etat.source != source)
            etat = default;

        float surface = hitbox.center.y + hitbox.size.y * 0.5f;
        float seuil = surface - Course;
        if (position.y >= surface + MargeRelachement)
            etat.maintenu = false;

        bool traverse = etat.source == source && etat.position.y > seuil && position.y <= seuil;
        bool appuie = false;
        if (!etat.maintenu && traverse && DansFace(position))
        {
            float t = Mathf.InverseLerp(etat.position.y, position.y, seuil);
            if (DansFace(Vector3.Lerp(etat.position, position, t)))
            {
                appuie = !gauche.maintenu && !droite.maintenu;
                etat.maintenu = true;
            }
        }

        etat.position = position;
        etat.source = source;
        return appuie;
    }

    private bool DansFace(Vector3 point)
    {
        Vector3 ecart = point - hitbox.center;
        Vector3 demiTaille = hitbox.size * 0.5f;
        return Mathf.Abs(ecart.x) <= demiTaille.x && Mathf.Abs(ecart.z) <= demiTaille.z;
    }
}
