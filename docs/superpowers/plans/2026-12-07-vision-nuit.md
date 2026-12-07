# Lunettes vision nocturne ×4 puis thermique ×3 (étape 13, V3 + V4)

Date : 2026-12-07 · Branche : `feat/vision-nuit` (depuis 1d95f64)
Sources : `specs/2026-12-07-synthese-ajouts.md` (étape 13, question 18), `specs/2026-12-07-viseurs-avatar-heure-design.md` (§1c, V3, V4, §7).

## Ce qu'on obtient
- Deux lunettes de plus, `Optic.NightVision` (×4) et `Optic.Thermal` (×3), **ajoutées à la fin** de l'énum (valeurs 5 et 6 :
  les octets réseau existants ne changent pas). Rangées au départ avec la ×4, compatibles avec toutes les armes, choisies
  à la roue des viseurs comme les autres.
- Toujours **une seule** `ScopeCamera` mono (un rendu en plus, quel que soit le nombre d'yeux), active seulement quand l'œil
  est dans l'axe, comme aujourd'hui.
- **Vision nocturne** : la caméra filme la scène normale dans une texture **HDR** (ARGBHalf, avec mipmaps automatiques).
  La lentille calcule la luminance × un **gain automatique** tiré du dernier mipmap (luminance moyenne de l'image, gain borné
  1,5 à 30) : lisible la nuit, saturée le jour. Ajoute un phosphore vert, un grain animé, une vignette et un **halo** des lumières
  (mipmap flou × seuil). Pas de passe en plus.
- **Thermique** : 2ᵉ *renderer* URP (`URP_Thermal`) sur la caméra de lunette. Sa passe `RenderObjects` dessine tous les opaques
  avec un matériau de remplacement **« chaleur »** (non éclairé, sans ombres), fond froid. Chaleur d'un objet = `_Heat` de son
  bloc de propriétés, sinon chaleur ambiante : le sol tourné vers le ciel est plus chaud le jour, via `_VRFPS_Darkness`.
  La lentille applique la palette **blanc-chaud** (défaut) ou **noir-chaud**, un léger flou (mipmap 1) et du bruit.
- **Sources de chaleur** (`HeatSource`) :
  - joueurs (mains, corps) : 1,0 ;
  - **canon** : chauffe à chaque tir (abonnement à `WeaponFiring.AnyShot`, sans toucher WeaponFiring) puis refroidit ;
  - **cibles du stand** : silhouette tiède.
  Sans sources, le thermique serait un écran gris (§7).
- Bouton de la lunette (réutilise SightTuning de l'étape 10) : appui court = palette (thermique) ou phosphore vert / blanc (NV).
  Réglage publié avec les autres (SightSettingsNet passe de 4 à 6 octets).
- Hors champ : NV sur le casque (plus tard, question 18), plaques touchées qui chauffent, douilles, bots.

## Découpage (TDD à chaque étape)
1. **Core** (pur) : énum (`NightVision`, `Thermal`), `ScopeOptics.Magnification` (4 / 3) et `IsScope`. Remplace les tests
   « Scope4x || Scope8x » de `EyeBox`, `OpticView`, `ScopeCamera.TextureSize`. Ajoute les lunettes à `WeaponCatalog`, `HudLogic`,
   la roue (`Order`, `Name`) et `OpticInventory()` (départ : ×4, NV, thermique). Ajoute aussi **`HeatModel`** (chauffe par tir,
   refroidissement exponentiel, borné à 1). → EditMode.
2. **Vision nocturne** :
   - `ScopeCamera` : texture ARGBHalf + mipmaps pour la NV, ARGB32 inchangée pour les autres ;
   - `ScopeLens.shader` : `_Mode` (0 lunette, 1 NV, 2 thermique), `_Palette` ;
   - `OpticPrefabBuilder` : corps NV (boîtier épais, compartiment pile, bouton) + matériau.
   → PlayMode : format de texture selon la lunette, retour à ARGB32 en remettant une ×4.
3. **Thermique** :
   - `Shaders/Heat.shader` (remplacement) ;
   - `URP_Thermal.asset` créé par un nouvel outil d'éditeur (appelé avec les viseurs) et ajouté à la liste des renderers de `URP.asset` ;
   - `ScopeCamera` passe sur ce renderer avec un fond froid pour la thermique, et revient au renderer normal ensuite ;
   - `HeatSource` (bloc de propriétés `_Heat`) ;
   - `PlayerPrefabFactory` met une source sur les mains et le corps ; `Target` ajoute une silhouette tiède ;
   - corps thermique dans `OpticPrefabBuilder`.
   → PlayMode : **rendu réel** d'un cube chaud et d'un cube froid par une caméra thermique de test (ReadPixels : le chaud est
   plus clair), canon plus chaud après un tir puis refroidi, renderer remis après le retour à une ×4.
4. **Bouton** : palette / phosphore dans `SightReticles` / `SightSettingsBook` / `SightSettingsNet`. → EditMode + PlayMode.
5. Régénération (`SceneBuilder.BuildAll`, bruit annulé), suites complètes, README, commits.

## Fichiers touchés
Nouveaux : `Core/HeatModel.cs`, `Runtime/Sights/HeatSource.cs`, `Shaders/Heat.shader`, `Editor/ThermalRendererBuilder.cs`,
`Settings/URP_Thermal.asset`, prefabs `NightVision` / `Thermal`, tests.
Modifiés :
- **`Core/Enums.cs`** : deux valeurs en fin d'`Optic`, seulement ;
- Core : `ScopeOptics`, `EyeBox`, `WeaponCatalog`, `OpticInventory` ;
- Sights : `OpticView`, `OpticMount` (tableau à la taille de l'énum), `ScopeCamera`, `SightTuning`, `SightSettingsNet` ;
- UI : `HudLogic`, `OpticWheel` ;
- `Runtime/Range/Target.cs` ;
- `ScopeLens.shader`, `OpticPrefabBuilder`, `PlayerPrefabFactory`, `Settings/URP.asset` (liste des renderers) ;
- `TestTemplates`, `InventoryTests` (inventaire de départ), README.
Non touchés : NetStates, WeaponInventory, WeaponFiring (abonnement seulement), PlayerLoadout, LoadoutNet.

## Risques
- `Enums.cs` et `OpticInventory` sont proches de l'étape 1 : conflits possibles mais petits (deux valeurs en fin d'énum,
  une ligne pour l'inventaire de départ).
- Bloc de propriétés avec un matériau de remplacement : je le vérifie par un vrai rendu dans les tests, avant de construire
  le reste dessus. Les objets avec une source de chaleur perdent le SRP Batcher (peu d'objets).
- Texture HDR avec mipmaps : un peu plus de mémoire et de bande passante que la ×4 (768², une seule caméra active).
- Lisibilité au casque, gain de la NV, contraste du thermique : non vérifiables ici.
