# Design

## Context

Une vue est dessinée ainsi : les lumières sont collectées et le `RenderFrame` est construit, avec `Lighting` et `Shadows` ; `World.Draw(in frame)` interroge l'index avec le frustum et appelle `Entity.Draw`, qui soumet tout (maillages, sprites, particules, script) ; puis les renderers sont vidés. `ShadowPass` s'exécute au début du vidage statique, et `PostShadowPassCallback` y ajoute les maillages skinnés. La direction de la lumière est donc connue au moment de `World.Draw`.

`World.Draw` a trois appelants : `DefaultViewPipeline`, `LayeredViewPipeline` et `OverlayViewPipeline` (éditeur, avec ou sans entités cachées). Un correctif dans `World.Draw` les couvre tous.

## Goals / Non-Goals

**Goals**

- Un caster hors champ projette son ombre dans la vue, statique ou skinné.
- Il n'entre dans aucune autre passe : ni couleur, ni profondeur de scène, ni file transparente.
- Aucune allocation par image une fois les listes à leur taille, et aucun coût quand les ombres sont inactives.
- Les préréglages de particules se voient ; une touffe d'herbe frappée est celle qui disparaît.

**Non-Goals**

- Changer la carte d'ombre, sa projection ou ses réglages.
- Changer la lecture de `StartColor`.

## Decisions

### 1. Le volume de la carte d'ombre

Quand `frame.Shadows` est actif et qu'une lumière directionnelle projette des ombres, `World.Draw` fait une deuxième requête avec le volume exact de la carte. La matrice vient de `ShadowPass.CreateDirectionalShadowLight`, avec les mêmes entrées, et la recherche de la lumière est partagée : la requête et la passe ne peuvent pas diverger. Orthographique ou perspective, le volume est un `BoundingFrustum`, réutilisé d'une image à l'autre par sa propriété `Matrix`.

Avec le depth warp actif, un caster est dessiné ailleurs que là où il est rangé. Le volume de la lumière est alors élargi comme celui de la caméra, par `DepthWarp.GetCullingBounds`.

Écarté : agrandir le frustum de la caméra. Les objets ajoutés entreraient dans les passes de couleur.

### 2. Un parcours qui ne soumet que les casters

Les entités de la deuxième requête absentes de la première sont parcourues par une méthode interne `Entity.SubmitShadowCasters`, qui suit les mêmes règles que `Entity.Draw` (active, visible, entités cachées seulement si la vue les demande) et visite les mêmes composants. Elle appelle une méthode interne virtuelle de `SceneComponent`, vide par défaut et récursive sur les enfants. Seuls `StaticModelSubMeshComponent` et `SkinnedMeshComponent` soumettent quelque chose. Les composants dont `Draw` ne dessine pas les enfants (sprites, vidéo, tile map, `SkinnedMeshComponent`, `StaticModelComponent` non dessiné par son effet) redéfinissent aussi la méthode, pour visiter exactement les mêmes composants. Sprites, particules, vidéo, interface et `GameplayProxy.Draw` restent dehors sans avoir à les filtrer.

L'exclusion des entités déjà vues passe par un `HashSet<Entity>` conservé et vidé à chaque image.

Écarté : un drapeau « ombres seulement » lu par les renderers pendant un `Entity.Draw` normal. Chaque renderer présent et futur devrait le respecter, et les scripts seraient dessinés deux fois.

### 3. Des listes séparées jusqu'à la passe

- `StaticMeshRendererComponent` garde une liste de casters à part, transformée en `RenderItem` dans une seconde liste, non triée. `ShadowPass` la reçoit par le `RenderContext` et dessine les deux listes avec les mêmes conditions. Les autres passes ne la voient pas.
- `SkinnedMeshRendererComponent` garde aussi sa liste, dessinée par `DrawShadowCasters`. Elle survit jusqu'au vidage statique quand le skinné est vidé avant lui, comme `_retainedShadowCasters` aujourd'hui.
- Un caster hors champ ne prend pas de numéro de soumission : l'ordre de dessin des objets visibles ne change pas.
- Les listes sont vidées à la fin de chaque vue, et par `ClearSubmissions` en cas d'exception.
- Un maillage de la couche d'arrière-plan n'entre pas dans la liste, comme aujourd'hui.

### 4. Limite connue

L'index range une entité par la boîte de sa racine, et ses entités enfants sont dessinées avec elle. Un enfant loin de la boîte de son parent peut manquer aux deux requêtes. Ce comportement existe déjà pour la caméra ; il est documenté, pas changé.

### 5. Préréglages de particules

Pour l'émetteur par défaut, Fire Loop, Smoke Puff et les deux émetteurs de la démo, le dégradé passe dans `Simulation.ColorOverLifetime`, et `StartColor` devient `ColorGradient.White`. La création des préréglages sort de `GameEditor` vers une classe interne `ParticleEmitterPresets` de l'éditeur, pour être testée.

`AlphaOverLifetime`, présent sur l'émetteur par défaut, multiplie en plus l'alpha du dégradé : l'extinction serait comptée deux fois. Quand le dégradé porte déjà l'extinction, le préréglage n'ajoute pas `FadeOut`. Le rendu final est validé à l'œil par l'auteur.

Dans l'inspecteur, la ligne « Start Gradient » perd les boutons Fire, Smoke et Magic (décision de l'auteur du 2026-12-23). Elle garde White, Spark, Ember et Reset, dont l'alpha est non nul à t = 0. « Color Lifetime », construite par le même code, garde tous ses boutons.

Le chemin texte suit la même règle (décision de l'auteur du 2026-12-23). `particle.set_property` et `--set-particle-property` passent tous deux par l'inspecteur (`ParticleAssetInspectorPanel.cs:1848-1852`) : le refus s'y écrit une seule fois. Il vaut pour la clé `startgradient` et ses synonymes `startcolorgradient` et `startcolorpreset`, et pour `fire`, `smoke`, `magic` et `magicblue`. Le message nomme la valeur, dit qu'elle est transparente à la naissance et renvoie à `colorlifetime`. Rien n'est modifié ni ajouté à l'historique.

### 6. Un corps par cellule cassable

Dans `RebuildCollisionChunkForType`, une cellule `IsBreakable` sans volume propre crée son corps d'une cellule au lieu de rejoindre la grille à fusionner. La surcharge existante `CreateCollisionObject(layerIndex, Rectangle, collisionType)` est appelée avec un rectangle d'une cellule : son gestionnaire connaît alors la bonne cellule. Les cellules non cassables fusionnent comme avant.

Un coup qui touche plusieurs corps coupe plusieurs cellules, ce que l'auteur accepte.

### 7. ADR

Un ADR pour les décisions 1 à 3 (« Shadow casters are queried with the light volume and kept out of the colour passes »), statut `Proposed`, numéro pris à l'écriture. Les décisions 5 et 6 corrigent des contenus et un comportement local, sans changer l'architecture ni un format : pas d'ADR.

## Risks / Trade-offs

- [Coût des casters en plus] → seulement avec les ombres ; mesurer les draw calls et le temps CPU avant et après sur `StaticShadowValidationDemo` et `EnvironmentShowcaseDemo`, et noter les chiffres.
- [Aspect changé des scènes à ombres] → voulu ; comparer les démos à ombres avant et après, et mettre à jour une image de référence seulement si l'écart est une ombre qui manquait.
- [Pose d'un skinné hors champ] → même code de soumission que `Draw`, partagé ; test dédié avec et sans interpolation de rendu.
- [Allocation de `BoundingFrustum.Matrix`] → non vérifiée dans MonoGame ; le test sans allocation le tranche, et une requête par boîte est la solution de repli.
- [Beaucoup de corps sur une grande carte cassable] → 58 dans RPGDemo ; coût noté dans la doc des tile maps.
- [Trois sujets dans un changement] → groupes indépendants, livrables séparément.

## Migration Plan

Aucune donnée à migrer. Chaque groupe s'annule seul. Un effet de particules déjà créé avec un préréglage se corrige à la main : `StartColor` en blanc, dégradé dans « Color Lifetime ».

## Open Questions

Aucune. P1 (boutons de « Start Gradient ») et P2 (mêmes valeurs par le texte) ont été tranchées par l'auteur le 2026-12-23 : décision 5.
