# HUD de visée « Tony Stark » — conception courte (validée le 2026-12-09)

## Pourquoi
Le HUD du viseur n'apparaît que l'œil presque parfaitement aligné (EyeBox ≥ 0,5), jamais avec la mire, et il est dessiné
dans la lentille : « il faut trop s'aligner, trop complexe ». La visière permanente (HelmetHud) n'est plus voulue.

## Décidé avec l'utilisateur
- Retirer la visière permanente (HelmetHud : panneaux à ±20°, score, réseau).
- Un seul HUD de visée, accroché à la tête (style « Tony Stark »), jamais dessiné dans la lunette.
- Toujours au premier plan (dessiné par-dessus tout : ni l'arme ni le corps de la lunette ne le cachent).
- Apparaît dès qu'on met en joue, avec une optique **et** avec la mire ; plus besoin d'être parfaitement aligné.

## Approches
- A (retenue) : HUD centré sur l'œil directeur, éléments en anneau à 14° du centre, déclenché par une détection de mise en
  joue large (œil à ≤ 6 cm de la ligne de visée, derrière elle à ≤ 60 cm, arme à ≤ 20° du regard).
- B : garder le HUD dans la lentille avec un seuil plus bas — rejetée (l'utilisateur ne veut pas être dans la lunette, et rien
  pour la mire).
- C : HUD toujours visible tant qu'une arme est en main — rejetée (« quand on le met en joue »).

## Choix laissés au constructeur (mes choix)
- Ligne de visée : optique montée → centre et axe de la lentille ; mire → RailStart + 1 cm, axe avant de l'arme.
- Contenu : haut = arme + munitions ; gauche = mode de tir ; droite = optique (« Mire ») ; bas = distance visée.
- Rendu : police TextMeshPro avec le shader « TextMeshPro/Mobile/Distance Field Overlay » (ZTest Always), matériau
  enregistré par le générateur pour qu'il soit inclus dans la build ; à 0,7 m de l'œil, sans lissage (accroché net).
- Fondu 0,15 s (HudFade existant). ReticleHud et HelmetHud supprimés, remplacés par AimHud.
