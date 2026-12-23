# Design

## Context

Voir `proposal.md`, « Why ». État du code (MGUI `b40f4ceb`, pointeur de `origin/main` de CasaEngine) :

- `UIAnimationSerializer.Serialize(UIAnimation, Func<MGElement, string> nameOf)` (`UIAnimationSerializer.cs:63`) parcourt l'arbre et appelle `nameOf(node.Owner)` pour chaque nœud qui porte un `Owner` (`UIAnimationSerializer.cs:145-155`) ; sans `Owner`, le nœud n'a pas d'`element`.
- `Owner` ne se pose hors d'une lecture que par `UIAnimation.PresetOwner`, `internal` (`UIAnimation.cs:95`), et il demande un `MGElement`, donc un `MGWindow`, un `MGDesktop` et un `IUIDesktopRuntime`.
- `UIAnimationDocumentDto` et `UIAnimationNodeDto` sont publics, mais les options JSON du format (`UIKeyFrameSerializer.JsonOptions`) sont `internal`, et les valeurs `from`, `to` et `track` y sont des chaînes déjà formatées.
- Les types de l'arbre se construisent par leur API publique, sans élément : `UISequenceAnimation`, `UIStoryboard`, `UIDelayAnimation(TimeSpan)`, `UIPropertyAnimation<T>(string property)` avec `From`, `To`, `Duration`, `RepeatCount`, `Easing`.
- Côté CasaEngine, `UIScreenAnimationData.Animation` est un `JObject` gardé tel quel ; `DataDrivenScreen` le relit par `UIScreenAnimationReader`, qui résout les noms dans le XAML de l'écran au chargement.

## Goals / Non-Goals

**Goals:**

- Écrire le document d'un arbre construit par l'API publique de MGUI, avec les noms des éléments visés, sans élément vivant, par le même code d'écriture que la surcharge existante.

**Non-Goals:**

- Aucun constructeur de document en JSON brut, aucune option JSON rendue publique.
- Aucun changement de la lecture (`Deserialize`), du format, ni du runtime de CasaEngine.
- Pas d'outil d'édition des animations dans l'éditeur (déjà couvert par l'éditeur d'écrans).

## Decisions

1. **Une surcharge `UIAnimationSerializer.Serialize(UIAnimation animation, IReadOnlyDictionary<UIAnimation, string> elementNames)`.** Un nœud présent dans `elementNames` écrit son `element` depuis ce nom. Le parcours, les contrôles et le JSON sont ceux de la surcharge existante : les deux surcharges passent par le même parcours privé, qui prend une fonction « nom de l'élément de ce nœud, ou rien ».
   - Les clés se comparent par référence, quel que soit le comparateur du dictionnaire : un nœud est nommé, pas une valeur.
   - Refus, avec le chemin du nœud (`root`, `root/0`, …) : un nom vide ou blanc ; un nœud qui porte un `Owner`, nommé ou non (sans nom, son élément disparaîtrait du document sans bruit) ; une clé qui n'est pas un nœud de l'arbre (sinon une faute de frappe dans l'outil passerait sans bruit).
   - Chaque feuille écrite est relue par le code de `Deserialize`, qui n'a pas besoin d'élément pour une feuille : un type de valeur que la cible n'attend pas ou une piste invalide est refusé à l'écriture. La surcharge existante garde son comportement (ajout après la revue indépendante du 2026-12-23).
   - Alternatives écartées :
     - rendre publique une écriture des DTO (`Serialize(UIAnimationDocumentDto)`) : l'outil formaterait lui-même les valeurs `from` / `to` et les noms d'easing, sans les contrôles de la surcharge existante ;
     - une propriété publique `UIAnimation.ElementName`, résolue à la lecture : elle ajoute au modèle d'exécution une seconde source de vérité pour l'élément visé (`Owner` et le nom), pour un besoin d'outil ;
     - rendre `PresetOwner` public : il demande toujours un `MGElement` vivant.
2. **Le document écrit est relu par la lecture existante.** Un test écrit un arbre nommé, le relit par `UIAnimationSerializer.Deserialize` avec un résolveur sur des éléments d'une fenêtre de test, et compare le JSON réécrit par la surcharge existante : les deux écritures donnent le même document.
3. **CasaEngine ne change pas de code.** Un outil passe le JSON écrit à `JObject.Parse` et le range dans `UIScreenAnimationData.Animation`, puis écrit l'enveloppe par le code d'écriture d'assets de l'éditeur, comme tout autre champ. La doc `docs/engine/data-driven-screens.md` le montre en quelques lignes, et un test de CasaEngine charge un écran dont l'animation vient de la nouvelle surcharge.
4. **ADR.** La surcharge est une API publique de MGUI : un ADR dans `MGUI/Docs/decisions/` (0048, le suivant de l'index), cité par `docs/engine/data-driven-screens.md`.
5. **Sous-module.** Le travail MGUI se fait sur une branche de `develop` de MGUI, fusionnée dans `develop`, puis le pointeur de CasaEngine monte sur ce commit (règles du sous-module).

## Risks / Trade-offs

- [Deux surcharges de `Serialize` proches, l'une par élément, l'autre par nœud] → un seul parcours privé ; la doc dit quand utiliser laquelle (écran ouvert ou outil).
- [Un nom d'élément absent du XAML n'est vu qu'au chargement de l'écran] → c'est déjà la règle du format : `UIScreenAnimationReader` refuse au chargement un nom que le XAML ne déclare pas, et l'erreur nomme l'animation.

## Migration Plan

Aucune : API ajoutée, rien de changé ni de retiré.
