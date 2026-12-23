# Proposal

## Why

Un écran piloté par les données (`.uiscreen`) déclare ses animations dans `ui_animations`, au format de document d'animation de MGUI. Un outil (un convertisseur de projet, un générateur d'écrans) ne peut pas écrire ce document avec le code du moteur : `UIAnimationSerializer.Serialize` n'écrit l'`element` d'un nœud que depuis l'élément vivant qui le porte (`node.Owner`), et un élément vivant demande une fenêtre, un bureau MGUI et un runtime graphique. Le besoin vient du convertisseur de l'écran titre de dbz-legends-decomp, bloqué sur ce point (sa tâche 4.3) ; il est formulé ici de façon générique.

## What Changes

- MGUI : une surcharge publique de `UIAnimationSerializer.Serialize` qui prend l'arbre d'animation et les noms des éléments visés par ses nœuds, sans aucun élément vivant. Elle fait les mêmes contrôles que la surcharge existante (nœud actif, type de nœud, chemin de propriété, type de valeur, easing) et refuse un nom vide, un nœud qui porte déjà un élément vivant, un nom donné hors de l'arbre, et toute feuille que la lecture refuserait.
- La surcharge existante ne change pas de comportement.
- Documentation : MGUI (`animation-architecture.md`, un ADR) et CasaEngine (`docs/engine/data-driven-screens.md` : écrire une entrée de `ui_animations` depuis un outil).
- Le pointeur du sous-module MGUI de CasaEngine monte sur le commit qui contient la surcharge.

## Capabilities

### New Capabilities

Aucune.

### Modified Capabilities

- `ui-screen-animations` : une exigence ajoutée, l'écriture du document d'une animation nommée par un outil, hors d'un écran ouvert.

## Impact

- `MGUI/MGUI.Core/UI/Animation/KeyFrames/UIAnimationSerializer.cs` (sous-module MGUI, branche `develop`) et ses tests `MGUI.Tests/Animation/AnimationSerializerTests.cs`.
- API publique ajoutée dans MGUI ; aucune API retirée ni changée.
- Aucun changement du runtime de CasaEngine ni du format `.uiscreen`.
