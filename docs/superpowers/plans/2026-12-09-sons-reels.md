# Sons réels (CC0) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans (choix de l'utilisateur : une seule session,
> pas d'agents). Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal :** remplacer, son par son, la synthèse par des enregistrements Freesound CC0 choisis à l'oreille par l'utilisateur.

**Architecture :** des scripts Python (`tools/sons/`) cherchent les candidats CC0, fabriquent la page de choix, puis
téléchargent et traitent (ffmpeg) les sons retenus dans `Assets/VRFPS/Audio/Recorded/`. `SoundBankBuilder` prend ces
enregistrements quand ils existent, sinon garde la synthèse.

**Tech Stack :** Unity 6000.4.10f1 (éditeur, EditMode), Python 3 + curl (Freesound, sans compte), ffmpeg 9.

**Spec :** `docs/superpowers/specs/2026-12-09-sons-reels-design.md`

## Global Constraints

- Licence : CC0 seulement (`creativecommons.org/publicdomain/zero/1.0` relu sur la page de chaque son retenu).
- Source : versions d'écoute HQ `https://cdn.freesound.org/previews/<id/1000>/<id>_<user>-hq.ogg`, sans compte.
- Fichiers produits : WAV PCM 48 kHz mono, `Assets/VRFPS/Audio/Recorded/<SoundId>_<n>.wav` (n à partir de 1).
- Réglages de lecture (volume, distances, gigue, importance, voix) : ceux de `SoundCatalog`, inchangés.
- Ne jamais renuméroter `SoundId`. Aucun push (pas de dépôt distant).

## Review Focus

- Son retenu dont la page n'est plus CC0 (licence changée) : le script refuse et le signale, rien n'est copié.
- Vent (`WindLoop`, `Loop`) : un enregistrement brut claque au raccord ; fondu enchaîné fin → début obligatoire.
- Tirs proches très courts dans l'enregistrement (écho coupé) : garder la queue jusqu'à −50 dB, 3 s au plus.
- Un seul fichier retenu pour un son à plusieurs variantes : accepté (la banque joue 1 variante).
- Recorded/ vide ou supprimé : la banque revient entièrement à la synthèse (test).

---

### Task 1 : la banque prend les enregistrements

**Files :** Create `Assets/VRFPS/Runtime/Audio/Synth/RecordedSounds.cs` (`#if UNITY_EDITOR`, comme `SoundCatalog`).
Modify `Assets/VRFPS/Editor/Audio/SoundBankBuilder.cs`. Test : `Tests/EditMode/RecordedSoundsTests.cs`,
`Tests/EditMode/AudioSynthTests.cs` (`Bank_ContainsEverySoundId_WithAllClips`).

**Produces :**
```csharp
public static class RecordedSounds
{
    public const string Folder = "Assets/VRFPS/Audio/Recorded";
    public const float MaxSeconds = 12f;               // vent compris
    /// Fichiers "<id>_<n>.wav" de ce son, triés par n ; vide si aucun.
    public static IReadOnlyList<string> For(SoundId id, IEnumerable<string> files);
}
```
- [ ] **Step 1 : tests** (`RecordedSoundsTests`) : `For_PicksOnlyThisSound_SortedByNumber` (`ShotRifle_2.wav`,
  `ShotRifle_10.wav`, `ShotRifle_1.wav`, `ShotRifleFar_1.wav`, `CREDITS.md` → `ShotRifle_1, _2, _10`) ;
  `For_NoFile_Empty` ; `For_IgnoresMetaAndOtherExtensions`.
- [ ] **Step 2 :** `tools/run-tests.sh EditMode VRFPS.Tests.RecordedSoundsTests` → échec de compilation.
- [ ] **Step 3 :** implémenter `RecordedSounds.For` ; dans `SoundBankBuilder.Build`, pour chaque `def` :
  enregistrements = `RecordedSounds.For(def.Id, Directory.GetFiles(Folder))` si le dossier existe ; s'il y en a, ces
  chemins (pas de synthèse écrite) ; sinon la synthèse comme aujourd'hui. `ConfigureImporter` sur les deux.
  Adapter `Bank_ContainsEverySoundId_WithAllClips` : son enregistré → autant de clips que de fichiers, durée
  ≤ `MaxSeconds` ; son de synthèse → test inchangé.
- [ ] **Step 4 :** `tools/run-tests.sh EditMode` → tout passe (sans enregistrement : banque identique).
- [ ] **Step 5 :** commit `feat(sons): la banque prend les enregistrements de Audio/Recorded, sinon la synthèse`.

### Task 2 : candidats CC0 et page de choix

**Files :** Create `tools/sons/sons.json` (les 33 sons : `id`, `fr` = description, `q` = mots de recherche anglais,
`far` = vrai pour les tirs lointains), `tools/sons/search.py`, `tools/sons/page.py` ; produit
`tools/sons/candidats.json` et `tools/sons/choix.html`.

- `search.py` : pour chaque son, recherche `https://freesound.org/search/?q=<q>&f=license:"Creative Commons 0"&s=Rating+desc`
  (puis sans tri si moins de 3 résultats), lit 8 résultats, ouvre la page de chacun : licence CC0 exigée, titre, auteur,
  durée, tags, URL de l'aperçu HQ. Garde 3 candidats (durée plausible pour le son, titre/tags cohérents) ; pause 1 s
  entre requêtes. En-tête `User-Agent` générique.
- `page.py` : une section par son (description française, son actuel non jouable — mention « actuel : synthèse »),
  pour chaque candidat : `<audio controls preload="none">` sur l'aperçu HQ, titre, auteur, durée, lien Freesound,
  case à cocher ; case « aucun, cherche autre chose » + champ libre « idée de recherche ». Bouton « Copier mes choix »
  → texte `ShotPistol=163456,627087;MagInRifle=aucun:metal click;…` dans le presse-papiers (et affiché).
- [ ] **Step 1 :** écrire `sons.json` (33 entrées, une par `SoundId`).
- [ ] **Step 2 :** `python tools/sons/search.py` → `candidats.json`, chaque son avec 2-3 candidats CC0 (afficher le
  compte par son ; relancer avec d'autres mots pour ceux à moins de 2).
- [ ] **Step 3 :** `python tools/sons/page.py` → `choix.html` ; vérifier : 33 sections, chaque lecteur pointe sur
  `cdn.freesound.org/previews/…-hq.ogg` (un aperçu testé au hasard répond 200).
- [ ] **Step 4 :** commit `chore(sons): candidats CC0 et page de choix`. **Arrêt : l'utilisateur écoute et colle ses
  choix** (chemin complet de la page donné).

### Task 3 : sons retenus dans le jeu

**Files :** Create `tools/sons/fetch.py`, `Assets/VRFPS/Audio/Recorded/*.wav`, `Assets/VRFPS/Audio/Recorded/CREDITS.md`.

- `fetch.py "<texte collé>"` : pour chaque id retenu, relit la licence (CC0 sinon refus signalé), télécharge l'aperçu
  HQ, puis ffmpeg : mono, 48 kHz, silence de tête coupé (−50 dB), queue coupée sous −50 dB (3 s au plus pour un tir,
  `MaxSeconds` en tout), crête normalisée au `Peak` du son (−1 dBFS par défaut ; vent −3 dBFS) puis niveau de famille
  (tirs 0 dB, mécanique −4 dB, cibles −6 dB, menus −10 dB, ambiance −12 dB), fondus 5 ms. Vent : fondu enchaîné
  de 0,5 s fin → début. Tir lointain sans choix : dérivé du tir proche retenu (passe-bas 1,5 kHz, −12 dB), noté
  « dérivé de ». Écrit `CREDITS.md` (fichier, son du jeu, titre, auteur, lien, CC0, traitement).
  Les sons « aucun » sont listés pour un deuxième tour (retour à la tâche 2 pour eux seuls).
- [ ] **Step 1 :** `python tools/sons/fetch.py "<choix>"` → fichiers + crédits ; afficher par son : fichiers, durées.
- [ ] **Step 2 :** générer la banque : `Unity.exe -batchmode -quit -projectPath . -executeMethod
  VRFPS.EditorTools.SoundBankBuilder.Build -logFile .superpowers/logs/sons.log` ; puis
  `tools/run-tests.sh EditMode` et `PlayMode` → `failed="0"`.
- [ ] **Step 3 :** commit `feat(sons): enregistrements CC0 retenus (<n> sons), crédits` ; fusion ff dans
  feat/proto-vr + master (sans push) ; mémoire ; liste de vérification au casque (chaque famille de sons, niveaux
  relatifs tir / menu, raccord du vent, sons de l'autre joueur au loin).
