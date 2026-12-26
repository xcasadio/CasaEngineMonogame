# Spec Delta

## Purpose

Décrire comment le moteur remonte la hiérarchie d'une entité enfant placée par une attache d'os de son entité parente.

## ADDED Requirements

### Requirement: Horloge de rendu trouvée par l'attache

La recherche de l'horloge de rendu d'un ancrage d'effet, et la comparaison des horloges d'une entité suivie par une piste de caméra, SHALL remonter par ce qui place réellement chaque composant : son composant parent, sinon l'attache que son entité nomme, sinon la racine de l'entité parente.

Source : `CasaEngine/Framework/Effects/VisualEffectRuntime.cs`, `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs`

#### Scenario: Horloge sur l'attache

- **WHEN** un effet est ancré à une entité placée par une attache qui porte une horloge de rendu, et que la racine de l'entité parente n'en porte pas
- **THEN** l'effet est dessiné sur l'horloge de l'attache

#### Scenario: Horloge différente

- **WHEN** l'attache qui place une entité suivie porte une autre horloge que la caméra
- **THEN** la position dessinée de l'entité n'est pas lisible sur l'horloge de la caméra

### Requirement: Articulation dessinée refusée à travers une attache

`BindDrawnJointXZ` SHALL refuser une source quand l'entité du modèle est placée par une attache d'os de cette source. Une liaison déjà faite SHALL être dessinée par la matrice monde ordinaire tant que l'attache place l'entité.

Source : `CasaEngine/Framework/Scene/Entities/Components/SkinnedMeshComponent.cs`

#### Scenario: Entité tenue par la source

- **WHEN** un modèle racine d'une entité placée par une attache de la source demande la liaison
- **THEN** l'appel lève une `ArgumentException`

#### Scenario: Liaison antérieure

- **WHEN** la liaison existait avant que l'attache place l'entité
- **THEN** le modèle est soumis avec sa matrice monde ordinaire
