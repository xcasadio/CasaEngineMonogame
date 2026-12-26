# Proposal

## Why

Une cutscene en boucle se rejoue à l'identique à chaque tour. Une lumière qui clignote irrégulièrement ou une fumée qui part à des moments variables demande aujourd'hui du code de jeu : aucune action ne choisit une branche au hasard, et `Wait` et `At` ont une durée fixe. Les moteurs modernes donnent ces deux gestes en données, avec une graine pour les rendre reproductibles (`design.md`, Sources).

## What Changes

- **Une action nouvelle, `RandomChoice`** : à chaque passage, elle joue un seul de ses enfants, tiré selon leurs poids.
- **Un champ `weight`** sur chaque enfant direct d'un `RandomChoice` (1 par défaut).
- **Un champ `random_extra_seconds`** sur `Wait` et `At` (0 par défaut) : une durée tirée entre 0 et cette valeur s'ajoute à `seconds` à chaque passage. Pas d'action d'attente aléatoire : `At` reste la seule façon d'écrire un délai, et `Wait` de faire durer une fin (ADR-0542).
- **Une graine par lecture**, donnée par le jeu ou tirée au départ, et lisible pour un rejeu. Elle n'est pas dans le fichier.
- **Éditeur** : l'aperçu garde sa graine quand on déplace la tête de lecture ; la frise montre les tirages de cette graine ; poids et durées se modifient dans l'Inspector.
- Le format reste en version 2. Un fichier sans hasard se lit, se joue et s'enregistre comme avant.

## Capabilities

### New Capabilities

- `cutscene-random-editing` : aperçu, frise et édition d'une cutscene qui contient du hasard.

### Modified Capabilities

- `cutscene-actions` : `RandomChoice`, poids, durée variable, graine et validation.

## Impact

- Runtime (`CasaEngine/Framework/Cutscenes/`) : données, chargeur, validateur, exécution, directeur. API publique additive.
- Édition (`CasaEngine.EditorServices/Cutscenes/`, `CasaEngine.Editor/`) : écriture du fichier, catalogue, propriétés, commandes, projection de la frise, aperçu.
- Exemple : `Projects/SpriteCutsceneSample`. Documents : guides moteur, éditeur et architecture des cutscenes. Un ADR `Proposed`, numéro à attribuer (0544 est libre au 2026-12-26).
- Hors périmètre : nombre de tours tiré au hasard, valeurs aléatoires dans d'autres champs, refus de tirer deux fois de suite la même branche, action `Skip` (elle n'existe pas).

Statut : **en attente de l'accord de l'auteur**. Aucun code avant cet accord.
