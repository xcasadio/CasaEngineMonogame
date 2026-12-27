# Proposal

## Why

Aucun élément de `.vfx` ne relie deux points. Un arc électrique entre deux mains, un éclair vers une cible ou un rayon tendu demandent aujourd'hui du code de jeu, ou un maillage étiré qui ne suit pas ses deux bouts.

Équivalent moderne : le faisceau de Niagara, un Ribbon Renderer dont le module `Beam Emitter Setup` donne le début et la fin, et dont la documentation fait un éclair ([How to Create a Beam Effect](https://dev.epicgames.com/documentation/en-us/unreal-engine/how-to-create-a-beam-effect-in-niagara-for-unreal-engine)). La comparaison avec Unity, Unreal et Godot est dans `design.md`.

**Cas d'usage à couvrir.** Un éclair qui descend du ciel, face à la caméra, avec quelques branches et un tracé qui dévie un peu ; il se dessine d'un bout à l'autre en moins d'une seconde ; un frémissement parcourt le ruban du haut vers le bas ; une dizaine d'éclairs à la fois, chacun différent à chaque lancer.

**Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

## What Changes

- **Un nouvel élément `beam`** de `.vfx` : un ruban face à la caméra entre deux ancres, avec largeur et couleur le long du faisceau, texture et mélange.
- **Un écart latéral aléatoire** de ses points intérieurs. La forme change à intervalle régulier, d'un coup (l'arc électrique) ou en douceur, et peut défiler d'un bout à l'autre (le frémissement). Sans écart, c'est un rayon droit.
- **Une longueur visible animée**, piste de 0 à 1 : le faisceau se dessine depuis son premier bout.
- **Des branches** facultatives, qui partent du faisceau.
- **Une texture étirée, posée par segment, ou répétée à une longueur donnée** (`tile`), que la piste `uv_offset`, déjà présente pour les maillages, fait défiler le long du faisceau.
- **Une graine tirée à chaque lancer**, facultative, pour tout l'effet : `random_seed`.
- **Format** : version 15 de `.vfx`.
- **Éditeur** : ajout, réglages, annulation, sauvegarde et aperçu.
- **Démonstration** : dix éclairs, et un arc entre les deux mains d'un personnage, dans `EffectAssetDemo`.

### Faits vérifiés (à `8741947ee`)

- Les types d'élément sont `mesh`, `particles`, `bound_meshes`, `trail`, `group_tint` et `screen_veil` (`VisualEffectElements.cs:10`). Le format est en version 12 (`VisualEffectAsset.cs:19`).
- `mesh` et `particles` ont une seconde ancre, `end_anchor`, et un trajet (`VisualEffectElements.cs:525`, ADR-0411). L'éditeur sait déjà la régler (`VisualEffectAssetInspectorPanel.cs:2101`).
- La géométrie de ruban face à la caméra et la gigue rejouable existent (`RibbonGeometry.cs:42`, `:126`, `:133`), ainsi que le paquet à plusieurs quads (`ParticleRenderPacket.cs:27`), le mélange soustractif (`ParticleRendererComponent.cs:620`) et l'intensité HDR d'un paquet.
- Un élément dessiné sur une horloge de rendu interpole déjà le temps d'un clip de morph entre deux pas (`EffectElementRenderState.cs:149`), et garde dans l'index spatial la boîte de ses deux derniers pas (`EffectElementRenderState.cs:241`).
- Deux lancers d'un même effet se ressemblent toujours : la graine est celle du fichier, sauf si le lanceur donne le paramètre `seed` (`VisualEffectRuntime.cs:216`).
- Le repère d'un trajet n'existe pas quand un bout est à la verticale de l'autre (`EffectPath.cs:36`) : un éclair vertical ne peut pas l'utiliser.
- Les éditeurs de courbe et de dégradé sont privés à l'inspecteur de particules (`ParticleAssetInspectorPanel.cs:1537`, `:1619`).

### Hors périmètre

- Un faisceau qui s'arrête sur un obstacle, ou qui éclaire la scène.
- Plus d'un niveau de branches.
- Une case d'atlas tirée par segment : un jeu met ses dessins bout à bout dans une bande de texture, répétée et défilée.
- Un faisceau courbe ou lissé, et l'effacement depuis le premier bout.
- Une largeur animée dans le temps : `opacity` et `color` couvrent l'extinction.

## Coordination

- Le trajet entre deux ancres (ADR-0411) est fusionné : le faisceau reprend sa clé `end_anchor`, son lecteur et son éditeur.
- Le faisceau prend la version 15. La 13, prévue au départ, est prise sur une branche publiée (piste d'échelle de texture), et la 14 est réservée aux captures.
- Le chantier des captures (`feat/effect-captures`) ajoute aussi des éléments et des clés au `.vfx`. Conflits probables, tous additifs : `VisualEffectElementType` et `IsAllowed` dans `VisualEffectElements.cs`, `CurrentVersion` dans `VisualEffectAsset.cs`, le choix de la version dans `VisualEffectAssetJsonWriter.cs`, le `switch` des types dans ce fichier et dans `VisualEffectAssetJsonSerializer.cs`, les `switch` de `VisualEffectValidator.cs`, `VisualEffectRuntime.Build` et la barre « Add » de `VisualEffectAssetInspectorPanel.cs`. Pour les limiter, la géométrie et le dessin du faisceau vivent dans des fichiers neufs.
- **Ordre des versions 13, 14 et 15**, à respecter dans chaque branche fusionnée ensuite :
  1. `CurrentVersion` vaut 15 dès que le faisceau est là : une branche fusionnée après lui ne le ramène pas à 13 ou à 14.
  2. À l'écriture, la dernière condition remplie l'emporte (`VisualEffectAssetJsonWriter.Save`) : les blocs des versions 13 et 14 précèdent celui de la 15. Sinon, un fichier qui a un `beam` et une capture serait écrit en 14, et son `beam` refusé à la lecture.
  3. Un test enregistre puis relit un fichier qui a un `beam` et une capture.
  4. D'ici là, la lecture refuse les versions 13 et 14, car leurs clés inconnues seraient perdues sans message. Chaque branche retire son numéro du refus quand elle fusionne (`VisualEffectAssetJsonSerializer.IsVersionOfAnotherFeature`), avec le test qui le protège.

## Capabilities

### New Capabilities

- `visual-effect-beams` : élément qui relie deux points, et graine tirée à chaque lancer.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `VisualEffectElements.cs`, `VisualEffectAsset.cs`, `VisualEffectRuntime.cs`, `VisualEffectValidator.cs`, `VisualEffectAssetJsonSerializer.cs`, `EffectElementRenderState.cs`, `CutsceneDirector.cs` (source des graines), `ParticleRendererComponent.cs` et `ParticleRenderPacket.cs` (texture répétée), `ParticleEffectAssetJsonSerializer.cs` (lecture des courbes et dégradés ouverte à l'assembly) ; nouveaux fichiers pour les données, la forme et le composant du faisceau.
- **Éditeur** : `VisualEffectAssetInspectorPanel.cs`, `VisualEffectAssetEditing.cs`, `VisualEffectPreviewPlayback.cs`, `VisualEffectPreviewAssessment.cs`, `VisualEffectPreviewViewport.cs`, l'aperçu de cutscene (graine du fichier), `ParticleAssetInspectorPanel.cs` (éditeurs de courbe et de dégradé partagés).
- **Tests** : `CasaEngine.Tests/Effects/`, `CasaEngine.Tests/EditorServices/Effects/`, `CasaEngine.Tests/Editor/Inspector/`.

## Documentation Impact

- **Engine** : `docs/engine/visual-effects.md`.
- **Editor** : les rubriques d'éditeur de `docs/engine/visual-effects.md`.
- **Architecture** : aucun changement.
- **Tutorials** : aucun changement.
- **ADR** : [ADR-0416](../../../docs/decisions/0416-visual-effect-beam-element.md), `Proposed`.
- **Screenshots** : éclairs avec branches, arc entre deux mains.
- **Examples** : `EffectAssetDemo`, `Projects/SkinnedAnimationSample/Effects`.
- **Documentation validation** : `docs/documentation-coverage.md` et les contrôles de `Tools/check_docs.py`.
