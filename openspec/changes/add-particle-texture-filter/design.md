# Design

## Context

Voir la proposition.

## Goals / Non-Goals

**Goals** : filtrage net au choix par émetteur ; rendu et fichiers identiques par défaut ; état de la carte graphique restauré ; aucune allocation au dessin.

**Non-Goals** : filtrage par texture, mipmaps, répétition.

## Decisions

### 1. Une énumération à deux valeurs

`ParticleTextureFilter` : `Linear` (défaut) et `Point`, soit `SamplerState.LinearClamp` et `SamplerState.PointClamp`, deux objets partagés de MonoGame. Une énumération plutôt qu'un booléen : d'autres filtrages peuvent s'ajouter sans changer le format.

### 2. Le filtrage fait partie de l'état d'un groupe

Le paquet porte le filtrage et `HasSameRenderState` le compare. Le sampler est réglé au début d'un groupe seulement s'il change, et de nouveau après un maillage. L'ordre de tri des particules ne change pas : deux émetteurs de filtrages différents donnent au plus des groupes de plus.

### 3. Maillages et traînées

Un émetteur en mode `Mesh` avec `Point` est refusé par `GetMeshConfigurationError`, comme les autres réglages propres aux quads. Une traînée construit son paquet sans le réglage, donc avec `Linear`.

### 4. Format

Clé `texture_filter` dans le nœud de rendu, écrite seulement si elle diffère de `Linear`. Version 8, testée en premier à l'écriture. À la lecture, la clé dans un fichier de version plus basse est refusée avec son chemin, et une valeur inconnue aussi.

### 5. Limite des planches d'images

En filtrage lissé, une case d'une planche peut déborder sur sa voisine. Avec `Point`, ce débordement disparaît à taille normale. Documenté, sans autre traitement.

## Risks / Trade-offs

- [Scintillement d'une petite particule nette] → normal sans mipmaps ; documenté, le défaut reste `Linear`.
- [Version 8 prise par une autre branche] → vérifier avant l'écriture avec `git for-each-ref`.
