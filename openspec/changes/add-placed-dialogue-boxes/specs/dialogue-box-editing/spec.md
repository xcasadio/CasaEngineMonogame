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

L'aperçu SHALL dessiner les boîtes avec l'aspect du projet, à sa résolution de référence. En lecture, il SHALL attendre un bouton `Continue` quand une boîte attend le joueur. Quand la tête de lecture se déplace, il SHALL passer cette attente à la fin de la barre et montrer la ligne entière. Il MUST NOT laisser de boîte ouverte après l'arrêt ou la fermeture du document.

Source : `CasaEngine.Editor/Runtime/CutscenePreviewSession.cs`

#### Scenario: Après deux répliques

- **WHEN** l'auteur place la tête de lecture après deux répliques qui attendent le joueur
- **THEN** l'aperçu montre la scène à cet instant

#### Scenario: Valeur sans jeu

- **WHEN** une ligne montre `[value=clock format=time/]` et que rien ne donne `clock`
- **THEN** l'aperçu montre le nom `clock`

#### Scenario: Arrêt

- **WHEN** l'auteur arrête l'aperçu pendant qu'une boîte est ouverte
- **THEN** la boîte disparaît
