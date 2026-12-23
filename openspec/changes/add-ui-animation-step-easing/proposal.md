# Proposal

## Règle moteur moderne

Toute décision suit cette règle : il faut implémenter le jeu et les features comme si on le faisait dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX, on ne rajoute pas au moteur d'exception de feature qui ne soit pas « moderne », et on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

## Questions pour l'auteur

L'auteur a accepté la préparation de ce plan le 2026-12-23. Le plan lui-même attend son approbation : aucun code avant.

**Q1. Quel nom porte le saut de valeur ?**
- A (recommandée) : `Step`. C'est déjà le mot de CasaEngine pour les clips 3D, les animations 2D et les effets visuels.
- B : `Constant`, le mot de Unity et de Unreal. Connu des utilisateurs de ces moteurs, mais il ferait deux mots pour la même idée ici.

**Q2. Un easing inconnu sur une clé doit-il arrêter le chargement ?**
- A (recommandée) : oui. Aujourd'hui `"Stepp"` donne une interpolation linéaire sans rien dire. Partout ailleurs, un easing inconnu est refusé. Un fichier qui contient une telle faute ne se chargerait plus ; aucun des 20 `.uiscreen` examinés n'en contient.
- B : non. On garde la tolérance et on la documente.

## Why

Une piste de clés ne sait qu'interpoler. Pour qu'une valeur saute d'un coup, il faut écrire deux clés presque au même instant, et une image tombée entre les deux montre une valeur intermédiaire. Unity, Unreal et Godot ont tous trois un mode de clé sans interpolation.

## What Changes

### Faits vérifiés

MGUI, lu au commit `b33cb5ff0`, celui que référence ce dépôt :

- L'easing d'une clé s'applique au segment qui **se termine** sur elle (`MGUI.Core/UI/Animation/KeyFrames/UIKeyFrameTrack.cs:8`). La valeur est `Lerp(from, to, easing(progression du segment))` (`UIKeyFrameAnimation.cs:60-69`).
- Au temps exact d'une clé, la progression du segment vaut 1 (`UIKeyFrameTrack.FindSegment`).
- Deux clés au même instant sont impossibles : la seconde remplace la première (`UIKeyFrameTrack.cs:54`).
- Il existe dix-neuf easings intégrés, tous progressifs (`MGUI.Core/UI/Animation/Easing/UIEasing.cs`). Aucun ne garde la valeur.
- Un easing inconnu est refusé sur un nœud `Property` (`UIAnimationSerializer.cs:562-576`), mais une clé inconnue devient linéaire (`UIKeyFrameTrack.cs:12-13`). `Docs/animation-architecture.md` écrit cette tolérance ; la doc XML de `Deserialize` annonce au contraire une erreur.
- La progression ne dépend que du temps écoulé (`UIAnimation.ComputeProgress`).

Équivalents cherchés dans l'existant :

| Existant | Pourquoi il ne suffit pas |
|---|---|
| Nœuds `Property` de durée nulle dans une `Sequence` (`Projects/PixelUiSample/Screens/splash.uiscreen`) | Un nœud par changement. D'après le code, un enfant lancé pendant une image n'avance qu'à la suivante : le saut arriverait une image après son instant. Déduit, non mesuré. |
| `animate` avec `duration_seconds` 0 et `delay_seconds` | Une action par changement, hors de la piste. |
| Cible `Background.Texture.Frame` | Images d'une planche, pour un fond en texture seulement. |
| Interpolation de `int?` | Bascule à mi-segment, pour ce type seulement. |
| Visibilité | Aucune cible d'animation ne la porte. |
| `UIEasing.Register` | Une application peut ajouter son easing. L'outil qui écrit le fichier, l'aperçu et le jeu devraient alors tous l'enregistrer avant la lecture. |

Aucun ne remplace une clé qui saute. Le besoin était déjà noté dans l'archive `2026-12-23-add-ui-screen-animations` (`tasks.md:156`).

Mot déjà employé : `AnimationInterpolationMode.Step` (`CasaEngine/Framework/Animations/AnimationInterpolationMode.cs:13`), `Animation2dInterpolationMode.Step`, `EffectTrackInterpolation.Step`.

Besoin, dans dbz-legends-decomp (changement DBZ `add-options-menu-and-saves`) : `ButtonScreenUiWriter.cs:317` écrit les clés 0, 0,999 et 1 pour changer une opacité à la fin d'un glissement.

### Comparaison avec les moteurs modernes

| Moteur | Ce que dit la documentation officielle |
|---|---|
| Unity | [Tangente Constant](https://docs.unity3d.com/Manual/EditingCurves.html) : la courbe garde une valeur constante entre deux clés, celle de la clé de gauche. |
| Unreal | [Constant](https://dev.epicgames.com/documentation/en-us/unreal-engine/animation-curve-editor-in-unreal-engine) : la clé garde sa valeur jusqu'à la clé suivante. [`CIM_Constant`](https://dev.epicgames.com/documentation/en-us/unreal-engine/API/Runtime/Core/EInterpCurveMode) : valeur gardée, puis saut. |
| Godot | [`UPDATE_DISCRETE`](https://docs.godotengine.org/en/stable/classes/class_animation.html) met à jour aux clés seulement ; `INTERPOLATION_NEAREST` n'interpole pas. Le mode se règle par piste. |

La page [Animating UMG Widgets](https://dev.epicgames.com/documentation/en-us/unreal-engine/animating-umg-widgets-in-unreal-engine) d'Unreal ne parle pas de ce mode pour les widgets : l'usage dans UMG n'est pas confirmé par les pages lues.

Différence à documenter : Unity et Unreal règlent le mode sur la clé de **départ**. MGUI porte l'easing sur la clé d'**arrivée**.

### Périmètre

- Un easing intégré `Step` dans MGUI : il garde la valeur de départ, puis prend celle d'arrivée à l'instant exact de la clé.
- Le refus d'un easing de clé inconnu, si Q2 = A.
- La mise à jour de la référence du sous-module, un exemple, la documentation.

`Step` est un nom d'easing : il marche aussi, sans code de plus, pour l'action `animate`, les transitions XAML et les clips.

### Hors périmètre

- Easing à plusieurs marches (`steps(n)`), cible d'animation de la visibilité, éditeur de courbes.
- Correction du décalage d'une image des nœuds de durée nulle.
- Changement du convertisseur de dbz-legends-decomp : il se fait dans ce dépôt, après ce changement.

## Capabilities

### New Capabilities

Aucune.

### Modified Capabilities

- `ui-screen-animations` : une clé peut faire sauter la valeur ; un easing de clé inconnu est refusé (Q2).

## Impact

- **MGUI, sous-module** : **oui, il doit changer.** `UIEasing.cs`, la lecture des clés (Q2), les tests, `Docs/animation-architecture.md`, un ADR de MGUI. Le commit se fait dans le sous-module, selon ses règles, puis la référence est mise à jour ici.
- **Runtime et éditeur de CasaEngine** : aucun code prévu. Le jeu et l'aperçu lisent les animations par le même lecteur MGUI.
- **Format** : aucun champ nouveau, version 1 inchangée. `"easing": "Step"` est une valeur de plus. Avec une version antérieure de MGUI, ce nom serait lu comme linéaire sur une clé.
- **Fichiers existants** : inchangés, sauf un easing de clé mal écrit si Q2 = A.
- **API publique** : un membre de plus, `UIEasing.Step`.
- **Dépendances** : aucune avec `add-ui-screen-open-parameters`. L'implémentation demande un sous-module MGUI initialisé, et l'accord de l'auteur pour tout push de MGUI.

## Documentation Impact

- **Engine** : `docs/engine/data-driven-screens.md` (`ui_animations`, `animate`, écriture par un outil).
- **Editor** : aucun ; aucun contrôle nouveau dans l'aperçu.
- **Architecture** : `Docs/animation-architecture.md` dans MGUI.
- **Tutorials** : aucun ; aucun tutoriel ne traite des pistes de clés d'un écran.
- **ADR** : un ADR dans MGUI, numéro pris au moment de l'écrire. Pas d'ADR en double dans CasaEngine, dont ni le format ni l'API ne changent.
- **Screenshots** : aucun ; une image fixe ne montre pas un saut.
- **Examples** : `Projects/PixelUiSample`, clignotement de l'écran de démarrage, et son `README.md`.
- **Documentation validation** : relecture contre le code, `Tools/check-docs.sh --strict`, ligne S24 de `docs/documentation-coverage.md`.
