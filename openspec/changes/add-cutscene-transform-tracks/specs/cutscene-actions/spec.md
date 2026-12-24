# Spec Delta

## ADDED Requirements

### Requirement: Action PlayTransformTrack

Le moteur SHALL fournir PlayTransformTrack, qui fait suivre à l'entité `entity` la piste `track` (nom ou identifiant d'un asset `.transformtrack`). Avec `wait` à `"end"` (défaut), l'action SHALL durer autant que la piste ; avec `"none"`, elle SHALL rendre la main dans la même mise à jour pendant que la piste continue.

Source : `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs`, `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs`

#### Scenario: Piste introuvable

- **WHEN** `track` ne désigne aucun asset de ce type
- **THEN** la lecture échoue avec un message qui nomme l'action et la piste

### Requirement: Pose écrite par une piste de transformation

Seuls les canaux présents dans la piste SHALL être écrits. Sans `relative_to`, les valeurs SHALL être la pose locale du composant racine. La première pose SHALL être écrite au démarrage, et la dernière clé SHALL être atteinte exactement.

Source : `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs`

#### Scenario: Piste sans échelle

- **WHEN** la piste n'a pas de canal `scale`
- **THEN** l'échelle de l'entité ne change pas

#### Scenario: Entité pilotée par la physique

- **WHEN** l'entité a un corps physique dynamique ou un CharacterControllerComponent
- **THEN** la lecture échoue avec un message qui en donne la raison, et l'entité ne bouge pas

### Requirement: Piste relative à une entité

Avec `relative_to`, la position et la rotation de la piste SHALL être composées avec la position et la rotation de cette entité, lues à chaque mise à jour ; l'échelle de la référence SHALL être ignorée. `$role` SHALL être accepté dans `entity` et `relative_to`.

Source : `CasaEngine/Framework/Cutscenes/CutsceneRoles.cs`, `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs`

#### Scenario: Référence tournée

- **WHEN** la référence est en (10,0,0), tournée d'un quart de tour autour de l'axe Y, et que la clé vaut (0,0,1)
- **THEN** l'entité est à une unité de (10,0,0), dans la direction de l'axe Z tourné de la référence

#### Scenario: Piste sans rotation

- **WHEN** la piste relative n'a pas de canal `rotation`
- **THEN** la rotation de l'entité ne change pas

#### Scenario: Entité relative à elle-même

- **WHEN** `entity` et `relative_to` portent la même référence
- **THEN** la validation produit une erreur

#### Scenario: Référence qui bouge

- **WHEN** la référence se déplace pendant la piste
- **THEN** l'entité la suit

### Requirement: Fin et arrêt d'une piste de transformation

L'arrêt, l'échec ou le remplacement de la cinématique SHALL arrêter ses pistes et laisser chaque entité à sa dernière pose. Si l'entité ou la référence quitte le monde, la piste SHALL s'arrêter : une action qui attend SHALL échouer en nommant l'entité, une piste non attendue SHALL le signaler une seule fois.

Source : `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs`

#### Scenario: Seconde piste sur la même entité

- **WHEN** une piste démarre sur une entité qui en suit déjà une
- **THEN** elle remplace la première, dont l'action se termine sans erreur

#### Scenario: Arrêt en cours de piste

- **WHEN** la cinématique est arrêtée au milieu d'une piste
- **THEN** l'entité garde sa pose et aucune mise à jour suivante ne la change

### Requirement: Pistes de transformation indépendantes de la cadence

La pose SHALL dépendre seulement du temps écoulé depuis le départ de la piste sur l'horloge de lecture. À un même instant, elle SHALL être la même à 30, 60 et 144 mises à jour par seconde, et sur une horloge avancée par le jeu. Une piste en cours SHALL n'allouer aucune mémoire par mise à jour.

Source : `CasaEngine/Framework/Cutscenes/CutsceneDirector.cs`

#### Scenario: Trois cadences

- **WHEN** la même piste est jouée à 30, 60 et 144 mises à jour par seconde
- **THEN** les poses relevées aux mêmes instants sont égales, et la pose finale est celle de la dernière clé

## REMOVED Requirements

### Requirement: Aucune action n'anime l'échelle ni la rotation d'un sprite

**Reason**: PlayTransformTrack anime la position, la rotation et l'échelle de toute entité, sprite compris.

**Migration**: aucune ; les fichiers existants se lisent à l'identique.
