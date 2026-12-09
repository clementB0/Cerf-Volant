# Cerf-Volant VR : dossier de projet

Équipe : Clément (CB), Louis (LV), Romain (RG), LD, DM
Période : du 17 novembre au 8 décembre 2026
Outils : Unity, XR Interaction Toolkit, GitHub, Figma

## 1. Idéation

Le point de départ : fabriquer son propre cerf-volant en réalité virtuelle, puis le faire voler. Le joueur passe par toutes les étapes d'un atelier, avec ses mains, sans menu à l'écran.

Le premier jour, nous avons découpé l'expérience en quatre gestes que la VR rend agréables : couper du tissu au cutter, peindre à la bombe, dessiner au crayon, tirer sur des cordes. Chaque geste est devenu une scène, et l'ordre de l'atelier a donné l'ordre du jeu.

Références visuelles : [à compléter : moodboard, jeux et images de référence].
Premières intentions : [à compléter : mind map, croquis du premier jour].

## 2. Conception

Nous avons fixé une règle simple : tout se fait avec les objets de la table. Le joueur choisit sa forme de cerf-volant en prenant une miniature, découpe en suivant des pointillés, clipse un pot de peinture sur la bombe, choisit un motif avant de dessiner, puis accroche les cordes aux poignées.

Pour que le joueur sache toujours quoi faire, chaque étape donne un retour immédiat : son, vibration de la manette, étoiles à la fin d'une découpe, flèches et halos sur les points d'accroche. Le tutoriel prend la forme d'un livre posé dans la scène, avec une page par étape, au lieu d'un texte flottant devant les yeux.

Côté direction artistique, nous voulions un décor de plein air calme : arbres, nuages, montagnes, oiseaux animés et une coccinelle, avec une lumière précalculée (bake) pour garder de bonnes performances dans le casque.

## 3. Production

Le code est rangé par étape du jeu : 0_Menu, 1_Decoupe, 2_Peinture, 3_Dessin, 4_Vol, plus un dossier Commun pour la prise en main, le retour des objets et les sons.

La première semaine a servi à prototyper chaque mécanique dans des scènes de test séparées : découpe au cutter, spray multicolore, peinture au pixel, crayon, vol du cerf-volant. La deuxième semaine, nous avons assemblé les scènes, ajouté les transitions entre étapes, le menu principal et les sons. La troisième semaine a été consacrée au décor (set dress, végétation, nuages, textures), aux effets visuels et au livre tutoriel.

Répartition : Clément sur la découpe, le vol et les figures ; Louis sur le spray, le crayon, les transitions, le menu et le livre ; Romain sur les assets 3D, les VFX et le logo ; LD sur le son, la musique et le menu ; DM sur le décor et les textures.

[Captures : 01-Menu-et-formes, 02-Decoupe, 03-Peinture, 04-Dessin, 05-Vol]

## 4. Échanges

Nous avons travaillé sur un seul dépôt GitHub, avec plus de 250 commits préfixés par les initiales de chacun. Ce préfixe nous a permis de savoir qui avait touché à quoi quand une scène cassait après une fusion.

Deux sessions de playtest, le 27 et le 30 novembre, ont produit une liste de retours. Nous avons corrigé la plupart dans les jours suivants : position du crayon et du cutter dans la main, réapparition des objets tombés, flèches sur la bombe de peinture, envol du cerf-volant plus lisible.

Retours des intervenants : [à compléter : remarques reçues et décisions prises].

## 5. Itérations

Le crayon a été le point le plus difficile. Le dessin au pixel ne marchait pas au début, et il a fallu plusieurs jours de correctifs avant qu'il trace correctement sur la feuille.

Le système de déplacement du joueur a été retiré le 23 novembre : tout se passe autour de la table, et bouger dans la scène ajoutait de l'inconfort sans rien apporter.

Les scènes de test en 2D ont été refaites en 3D. Le HUD de tutoriel et le menu de validation ont été abandonnés au profit du livre, plus cohérent avec l'idée de ne rien afficher hors du monde. Nous avons aussi ajouté une bombe blanche et un crayon noir après avoir vu que les joueurs voulaient corriger leurs erreurs.

## 6. Rendus

Version finale du 8 décembre : un menu avec un coupon à découper pour lancer la partie, quatre étapes jouables à la suite, un décor complet avec lumière précalculée, une bande-son, et un livre qui explique chaque étape en images.

Le joueur repart avec un cerf-volant qu'il a découpé, peint et dessiné lui-même, et qu'il fait voler en réalisant des figures guidées par des flèches.

Rendus intermédiaires : prototypes de la première semaine, version assemblée du 24 novembre, versions de playtest du 27 et du 30 novembre.
