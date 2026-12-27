# Spec Delta

## Purpose

Décrire l'édition et l'aperçu des boîtes de dialogue d'une cutscene dans l'éditeur.

## ADDED Requirements

### Requirement: Édition des actions de dialogue

L'éditeur SHALL permettre d'ajouter `ShowDialogue` et `CloseDialogue`, et de modifier tous leurs champs dans l'Inspector, avec annulation et rétablissement. Un `ShowDialogue` qui attend le joueur SHALL être une barre sur la frise ; les autres SHALL être des repères.

Source : `CasaEngine.EditorServices/Cutscenes/`

#### Scenario: Déplacer une boîte

- **WHEN** l'auteur change `X` dans l'Inspector, puis annule
- **THEN** la boîte revient à sa place et le fichier est identique à celui d'avant

### Requirement: Aperçu des boîtes

L'aperçu SHALL dessiner les boîtes dans sa propre vue, avec l'aspect du projet et à sa résolution de référence. La frappe SHALL s'arrêter en pause et suivre la vitesse de l'aperçu. Une boîte de l'aperçu MUST NOT prendre les touches de l'éditeur, ni rester ouverte après l'arrêt ou la fermeture du document.

Source : `CasaEngine.Editor/Runtime/CutscenePreviewSession.cs`, `CasaEngine/Framework/UI/UIRoot.cs`

#### Scenario: Pause

- **WHEN** l'auteur met l'aperçu en pause pendant la frappe
- **THEN** la frappe s'arrête, puis reprend avec la lecture

#### Scenario: Valeur sans jeu

- **WHEN** une ligne montre `[value=clock format=time/]` et que rien ne donne `clock`
- **THEN** l'aperçu montre le nom `clock`

#### Scenario: Arrêt

- **WHEN** l'auteur arrête l'aperçu pendant qu'une boîte est ouverte
- **THEN** la boîte disparaît

### Requirement: Réplique qui attend dans l'aperçu

Quand une boîte attend le joueur, l'aperçu SHALL continuer seul à la fin de la barre de l'action, en lecture comme quand la tête de lecture se déplace. La barre SHALL durer la frappe de la ligne plus une seconde. Après un déplacement, une ligne déjà ouverte SHALL être montrée entière.

#### Scenario: Lecture et déplacement

- **WHEN** l'auteur lit la cutscene jusqu'à un instant, puis place la tête de lecture au même instant
- **THEN** les mêmes boîtes sont ouvertes

#### Scenario: Branches au hasard

- **WHEN** un `RandomChoice` ouvre une boîte différente par branche et que l'auteur déplace la tête de lecture en arrière puis en avant
- **THEN** la même boîte s'ouvre
