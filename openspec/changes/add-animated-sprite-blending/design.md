# Design

## Context

Voir la proposition. Le sprite statique fixe déjà la sémantique ; ce changement l'étend sans en créer une autre.

## Goals / Non-Goals

**Goals** : mêmes réglages, même tri, même format, même éditeur que le sprite statique ; aucun changement avec les valeurs par défaut ; aucune allocation au dessin.

**Non-Goals** : mélange par partie, nouveau tri, nouveaux modes.

## Decisions

### 1. Appliquer le mélange aux entrées déjà envoyées

Le composant note `QueuedCount` avant de dessiner, envoie ses parties comme aujourd'hui, puis une méthode interne du renderer écrit `BlendMode` et `Translucent` dans ces entrées. C'est le mécanisme de `DepthOffset`. Avec les valeurs par défaut, la méthode n'est pas appelée.

Alternative écartée : ajouter deux paramètres aux huit méthodes de dessin, publiques pour la plupart. Plus de code et une API publique plus large, pour le même résultat.

### 2. Même tri que le sprite statique

`Translucent` n'est écrit que sur les entrées sans clé de tri ; `BlendMode` l'est sur toutes. L'ordre des parties d'un même sprite doit rester celui du dessin opaque. En orienté, les parties partagent leur Z de tri et suivent leur ordre de dessin. En `Planar`, chaque partie a son propre Z : les opaques vont du plus grand au plus petit et les translucides à l'inverse, ce qui doit laisser la même partie devant. C'est déduit du comparateur ; un test sur carte graphique le vérifie.

### 3. Semi-transparence par texel

Avec un `BlendMode` autre qu'`Opaque`, les parties sont envoyées sans leur mode par texel (question 1). Sinon, une partie donnerait deux entrées, dont une avec un mélange différent.

### 4. Format

Clés `blend_mode` et `translucent`, facultatives, au même niveau que sur le sprite statique. Les deux fonctions de lecture sont partagées ; le message d'erreur nomme le composant concerné. Aucune migration.

### 5. Profondeur et décalage

`DepthOffset` et `Translucent` se combinent : l'entrée teste la profondeur avec son décalage et ne l'écrit pas.

## Risks / Trade-offs

- [Deux parties additives qui se recouvrent s'ajoutent] → normal pour des images mélangées une par une ; documenté.
- [Deux sprites translucides qui se croisent] → tri par sprite, limite déjà documentée pour le sprite statique.
- [Conflit avec `add-sprite-scale-rotation-tween`] → ne modifie `StaticSpriteComponent` que pour partager la lecture.
