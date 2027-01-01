## Why

Un personnage déplacé par son animation (root motion) finit tourné quand il passe plusieurs fois du repos à la marche, par un graphe ou par un fondu. L'ADR-0579 l'a écrit comme limite, avec 5,7° au plus. Une nouvelle mesure montre beaucoup plus quand le rythme se répète.

Faits vérifiés sur `d7474c7ac` :

- Chaque clip donne la rotation de sa racine pour la mise à jour ; `BlendRootMotion` la multiplie par le poids du mélange (`CasaEngine/Framework/Animations/AnimationController.cs:827`). Le graphe (`AnimationGraphRootMotion.TryBlend`) et le fondu (`AnimationController.cs:549`) passent par là.
- Une racine qui se balance revient à zéro à la fin d'un tour. Mais pendant que le poids change, l'aller et le retour du balancement ne reçoivent pas le même poids : la somme ne revient plus à zéro. Il manque le produit « balancement × changement de poids ».
- Mesure du 2027-01-01, moteur compilé en Release : repos et marche à 2 unités par seconde, racine qui se balance de ±5° par tour d'une seconde, huit allers-retours, rampes de 0,2 s, 60 mises à jour par seconde. Le maintien et le repos sont les durées à poids 1, avant le tour mesuré, puis à poids 0.

| Maintien / repos | Écart au repos | Écart de la direction de marche |
| --- | --- | --- |
| 0,10 s / 0,50 s | 3,2° | 2,6° |
| 0,35 s / 0,25 s | 49,5° | 45,9° |
| 0,60 s / 1,00 s | 44,0° | 41,0° |
| 0,80 s / 0,80 s | 0,0° | 2,6° |

- Le graphe et le fondu donnent les mêmes nombres. Dans le premier cas, la somme « poids × rotation », refaite à la main, donne les mêmes 3,17° que le moteur, et le terme manquant aussi.
- L'image est juste ; seuls l'orientation et le déplacement donnés au jeu sont faux.

Non mesuré : l'effet avec un vrai clip de marche.

## What Changes

- Le balancement d'un clip en boucle suit le poids du mélange, comme la pose : il ne laisse plus de rotation quand le clip s'en va.
- Un clip qui tourne vraiment le personnage garde le calcul actuel.
- **Comportement modifié** pour un jeu qui lit le root motion pendant un mélange. Aucune API publique ni aucun format ne change.

Hors périmètre : couches qui écrivent la racine, nœuds écrits par un jeu, événements d'un graphe, synchronisation des pas entre deux clips de durées différentes.

## Capabilities

### New Capabilities

- `skeletal-animation-playback` : ajoute l'orientation gardée pendant un mélange. La capacité est créée par `repair-animation-and-layer-playback`, pas encore archivé.

### Modified Capabilities

Aucune.

## Impact

`AnimationController.cs`, `AnimationClipNode.cs`, `AnimationGraphRootMotion.cs`, `IAnimationGraphRootMotionNode.cs` et les quatre nœuds de mélange de `CasaEngine/Framework/Animations/`. L'interface touchée est interne.

## Documentation Impact

- **Engine** : `docs/engine/skeletal-animation.md`, règle du mélange et limite restante.
- **Editor** : aucun, l'aperçu utilise le même calcul.
- **Architecture** : `docs/architecture/skeletal-animation.md`, calcul du déplacement.
- **Tutorials** : aucun.
- **ADR** : nouvel ADR, numéro à attribuer ; il remplace la limite « facing in a graph » de l'ADR-0579.
- **Screenshots** : aucune dans les documents.
- **Examples** : `AnimationBlendDemo`, sans changement de code prévu.
- **Documentation validation** : `check_docs.py --strict`, et la ligne S14 de la couverture.
