# Sources des images (toutes CC0)

Licence CC0 1.0 : usage libre, sans obligation de citer. Notées quand même, pour pouvoir le prouver et les retrouver.
Fabrication : `python tools/matieres.py <dossier des sources>` et `python tools/ciels.py`. Aucune image n'est retouchée à la main.

## Matières
| Texture du jeu | Source | Site |
|---|---|---|
| Asphalt | Road012A | ambientCG |
| Brick | Bricks097 | ambientCG |
| Concrete | Concrete034 | ambientCG |
| Plaster | Plaster003 | ambientCG |
| PlasterWorn | worn_plaster_wall | Poly Haven |
| Tiles | RoofingTiles014B | ambientCG |
| Wood | weathered_brown_planks | Poly Haven |
| GrassDry | Ground037 | ambientCG |
| Dirt | Ground103 | ambientCG |
| Gravel | Ground110 | ambientCG |
| Rock | Rock030 | ambientCG |
| Bark | Bark014 | ambientCG |
| FloorTile | Tiles141 | ambientCG |
| PaintedSteel | PaintedMetal012 | ambientCG |
| Burlap | hessian_230 | Poly Haven |
| Anodized, GunWorn, BarrelSteel | Metal038, rayures de PaintedMetal004 ; huile, poussière et petites rayures calculées | ambientCG |
| Rubber | Rubber004 | ambientCG |
| Camo, Cordura | denmin_fabric_02 (tissu) ; taches calculées | Poly Haven |

Calculées par le jeu, sans source : Polymer, BirchBark, Weather, Foliage, Leaves*.

Adresses : `https://ambientcg.com/a/<nom>` et `https://polyhaven.com/a/<nom>`.

## Ciels (Poly Haven, 2K)
| Heure | Source |
|---|---|
| Aube | kloppenheim_06_puresky |
| Midi | kloofendal_48d_partly_cloudy_puresky |
| Après-midi | table_mountain_2_puresky |
| Crépuscule | belfast_sunset_puresky |
| Nuit de lune | qwantani_moon_noon_puresky |
| Nuit noire | qwantani_night_puresky |

## Combattants (CC0 1.0, grab3d.com)
| Silhouette | Modèle | Adresse |
|---|---|---|
| Homme | Soldier | https://grab3d.com/models/characters/soldier/ |
| Femme | Female Soldier | https://grab3d.com/models/characters/female-soldier/ |

Deux fichiers par silhouette : le modèle articulé (corps) et le modèle complet, textures 4096 (tête et casque).
Découpés, allégés et préparés par `tools/combattants.py` (usage en tête du fichier).

## Modèles (0.6.0)
Armes, accessoires, gants, équipement, stand, planque, meubles, voitures, avions, pièces de ville et feuillages : dessinés pour ce jeu par les programmes de `tools/blender/` (Blender 5.3), aucun modèle repris ailleurs. Leurs images (`Textures/Cuites`, `Rameau*`) sont calculées par Blender à partir de matières elles aussi écrites là. Les pièces de ville portent les matières photographiées ci-dessus.

## Logo
Dessiné par `docs/da/logo.py` (polygones, aucune police).
