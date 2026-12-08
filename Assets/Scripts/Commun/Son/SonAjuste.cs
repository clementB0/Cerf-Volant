using System.Collections.Generic;
using UnityEngine;

// OUTIL : fabrique, une seule fois, une copie retouchée d'un son du projet (le fichier d'origine ne change pas) :
//  - Fort : le son plus fort (au-delà du volume 1 qu'Unity permet) ;
//  - SansSilence : le son sans le petit silence au début (il part pile au moment où on le joue).
// Marche avec les sons importés en "Decompress On Load" (le réglage par défaut des petits sons).
// Si le son ne peut pas être lu, on rend le son d'origine : rien ne casse.
public static class SonAjuste
{
    private static readonly Dictionary<(AudioClip, string), AudioClip> deja = new Dictionary<(AudioClip, string), AudioClip>();

    // Le son "gain" fois plus fort (2 = deux fois plus fort). Les pics trop forts sont écrêtés à 1.
    public static AudioClip Fort(AudioClip son, float gain)
    {
        return Retoucher(son, "fort" + gain, echantillons =>
        {
            for (int i = 0; i < echantillons.Length; i++)
                echantillons[i] = Mathf.Clamp(echantillons[i] * gain, -1f, 1f);
            return echantillons;
        });
    }

    // Le son sans le silence du début : il commence au premier échantillon qui s'entend (au-dessus de 2 % du maximum).
    public static AudioClip SansSilence(AudioClip son)
    {
        return Retoucher(son, "sansSilence", echantillons =>
        {
            int debut = 0;
            while (debut < echantillons.Length && Mathf.Abs(echantillons[debut]) < 0.02f)
                debut++;
            debut -= debut % son.channels; // on coupe entre deux images complètes (gauche + droite en stéréo)
            float[] reste = new float[echantillons.Length - debut];
            System.Array.Copy(echantillons, debut, reste, 0, reste.Length);
            return reste;
        });
    }

    // Le travail commun à Fort et SansSilence : lit les échantillons du son, les fait changer par "changer",
    // et en fait un nouveau son. Le résultat est gardé dans "deja" : la fois suivante, on le rend tout de suite.
    private static AudioClip Retoucher(AudioClip son, string retouche, System.Func<float[], float[]> changer)
    {
        if (son == null)
            return null;
        if (deja.TryGetValue((son, retouche), out AudioClip pret))
            return pret;

        AudioClip resultat = son;
        if (son.loadState == AudioDataLoadState.Loaded || son.LoadAudioData())
        {
            float[] echantillons = new float[son.samples * son.channels];
            if (son.GetData(echantillons, 0))
            {
                float[] nouveaux = changer(echantillons);
                if (nouveaux.Length >= son.channels)
                {
                    resultat = AudioClip.Create(son.name + " (" + retouche + ")", nouveaux.Length / son.channels, son.channels, son.frequency, false);
                    resultat.SetData(nouveaux, 0);
                }
            }
        }
        deja[(son, retouche)] = resultat;
        return resultat;
    }
}
