# Proposal

**Statut : plan approuvé par l'auteur le 2026-12-23, avec les trois options recommandées.**

## Règle moteur moderne

Toute décision suit cette règle : le jeu et les features s'implémentent comme dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX ; on n'ajoute au moteur aucune exception de feature qui ne soit pas « moderne » ; on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

## Why

Un sprite face à la caméra est souvent posé au sol par son origine. Une partie de l'image peut descendre sous cette origine : semelles, ombre dessinée, traînée, effet. Cette partie passe sous le plan du sol, et le test de profondeur la coupe. Le jeu ne peut pas corriger cela proprement : monter le sprite déplace l'image, et désactiver le test de profondeur le montre à travers les murs.

Le besoin est générique : tout jeu 3D qui pose des images au sol le rencontre.

### Faits vérifiés (commit `855a49aae`)

- Dans les modes `FaceCamera` et `FaceCameraUpright`, le plan du sprite est calculé au dessin, pour chaque vue (`CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:610`, `StaticSpriteComponent.cs:450`, ADR-0411).
- `SpriteDepthStep` sait déjà rapprocher un plan de la caméra sans changer son image : réduction centrée sur la caméra en perspective, translation en orthographique (`CasaEngine/Framework/Rendering/SpriteDepthStep.cs:48`). Il sert à séparer les parties d'un sprite animé, avec un pas très petit.
- Les sprites testent et écrivent la profondeur ; un sprite `translucent` la teste sans l'écrire (`docs/engine/static-sprite-component.md`, « Translucent sprites »).
- Les matériaux ont un réglage voisin, `depth_bias` (ADR-0329, `docs/engine/material-depth-bias.md`). Il ne s'applique pas aux sprites, et son unité dépend de la machine. La comparaison est dans le design.
- Aucun réglage de profondeur n'existe sur `AnimatedSpriteComponent` ni sur `StaticSpriteComponent`.

### Ce que font les autres moteurs (documentations officielles lues le 2026-12-23)

- **Unreal**, entrée de matériau [Pixel Depth Offset](https://dev.epicgames.com/documentation/en-us/unreal-engine/material-inputs-in-unreal-engine) : règle la profondeur du pixel dans le matériau, par exemple pour fondre un objet dans le sol. La page ne donne ni l'unité ni le sens du signe.
- **Unity**, commande [Offset](https://docs.unity3d.com/Manual/SL-Offset.html) : décalage en unités du tampon de profondeur, dont la taille varie selon la machine ; négatif = plus proche. C'est l'équivalent de notre `depth_bias`.
- **Godot**, [SpriteBase3D](https://docs.godotengine.org/en/stable/classes/class_spritebase3d.html) : aucun décalage de profondeur sur cette page. Elle offre `no_depth_test`, qui montre le sprite à travers tout, et `render_priority`, qui ne règle que l'ordre des objets transparents.

Le réglage proposé est donc de la famille du Pixel Depth Offset, avec une unité explicite.

## What Changes

- **Un réglage `DepthOffset`** (clé `depth_offset`) sur `AnimatedSpriteComponent` et `StaticSpriteComponent` : une distance en unités du monde, 0 par défaut.
- **Effet** : le sprite est rapproché de la caméra de cette distance, pour le test de profondeur seulement. Son image à l'écran, sa pose, ses collisions et son ordre de tri ne changent pas.
- **Sécurité** : le sprite ne passe jamais devant le plan proche de la caméra à cause du réglage.
- **Éditeur** : le réglage est dans l'inspecteur, avec annulation.
- **Sample, documentation et ADR.**

### Hors périmètre

- Un calcul automatique de la distance d'après le sol.
- Un décalage par pixel ou par partie d'animation.
- `VideoSpriteComponent`, les cartes de tuiles, les particules et les maillages.
- Un changement de `depth_bias` des matériaux.
- L'éloignement du sprite (valeur négative) : écarté par la réponse à la question 2.

## Capabilities

### New Capabilities

- `sprite-depth-offset` : décalage de profondeur d'un sprite statique ou animé.

### Modified Capabilities

Aucune. Avec la valeur 0, tous les chemins de dessin restent ceux d'aujourd'hui.

## Impact

- **Runtime** : `AnimatedSpriteComponent`, `StaticSpriteComponent`, `SpriteDepthStep` ou un voisin, `SpriteRendererComponent` (surcharges internes).
- **Éditeur** : `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs`. L'inspecteur générique montre déjà les propriétés `float`.
- **Dépendance** : `add-billboard-animated-sprites` doit être fusionné avant.
- **Coordination** : `add-directional-sprite-animations` et `add-sprite-scale-rotation-tween` modifient les mêmes composants. À exécuter l'un après l'autre.
- Aucune nouvelle dépendance externe, aucun shader modifié.

## Documentation Impact

- **Engine** : `docs/engine/oriented-sprites.md` (nouvelle section, et la limite « a sprite that goes through the ground is cut »), `docs/engine/static-sprite-component.md` (table des clés), `docs/engine/animation2d.md` (clés du composant), `docs/engine/material-depth-bias.md` (renvoi).
- **Editor** : aucun document ; le réglage apparaît dans l'inspecteur générique.
- **Architecture** : `docs/architecture/sprites.md`, une phrase dans la partie sur le dessin.
- **Tutorials** : aucun.
- **ADR** : un ADR, numéro libre au moment de l'écriture, statut `Proposed`.
- **Screenshots** : aucun.
- **Examples** : `Projects/OrientedSpriteSample`.
- **Documentation validation** : contrôle ciblé des liens et des ancres ; ligne S15 de `docs/documentation-coverage.md`.

## Questions pour l'auteur

**Décision de l'auteur du 2026-12-23 : plan approuvé, avec les trois recommandations ci-dessous.** Le réglage agit dans tous les modes sauf `Planar`, une valeur négative est refusée, et le décalage est réduit en silence pour rester derrière le plan proche.

1. **Dans quels modes d'orientation le réglage agit-il ?** Recommandation : `World`, `FaceCamera` et `FaceCameraUpright`. En `Planar`, il est sans effet, et la documentation le dit : ce mode est fait pour la 2D, où l'ordre se règle par le Z et l'ordre de dessin, et son code reste intact.
2. **Accepte-t-on une valeur négative, qui éloigne le sprite ?** Recommandation : non pour l'instant. Aucun besoin connu ; l'ajouter plus tard ne casse aucun fichier.
3. **Que faire si le décalage dépasse la place disponible devant la caméra ?** Recommandation : le réduire en silence, juste assez pour rester derrière le plan proche. Le sprite reste entier, et rien n'est écrit dans le journal à chaque image.
