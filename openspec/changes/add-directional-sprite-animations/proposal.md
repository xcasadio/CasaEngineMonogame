# Proposal

## Règle moteur moderne

Toute décision suit cette règle : le jeu et les features s'implémentent comme dans un moteur de jeu moderne (Unity, Unreal, Godot). On ne recrée pas le fonctionnement de la PSX ; on n'ajoute au moteur aucune exception de feature qui ne soit pas « moderne » ; on ne contourne pas les features du moteur dans la DLL gameplay (décision de l'auteur du 2026-12-22).

## Why

Un personnage dessiné en 2D a souvent plusieurs vues : de face, de profil, de dos. Le jeu doit montrer la bonne vue selon la place de la caméra, sans relancer l'animation. Les extensions 2D d'Unreal et d'Unity offrent ce genre de jeu d'animations par direction. CasaEngine n'a rien d'équivalent.

L'origine du besoin est le dépôt dbz-legends-decomp, changement prévu `add-fighter-sprite-conversion` (non créé), décrit dans `docs/CASAENGINE_BATTLE_STUDY.md` §6 et §7. Le besoin est formulé ici de façon générique.

### Faits vérifiés (commit `5ad7c518a`)

- `AnimatedSpriteComponent` joue une seule animation à la fois, choisie par objet, par numéro ou par nom (`CasaEngine/Framework/Scene/Entities/Components/AnimatedSpriteComponent.cs:120`). Changer d'animation la remet au début.
- Les jeux d'exemple choisissent la direction dans leur code, par le nom : `Projects/CasaEngine.RPGDemo/Controllers/Character.cs:194`, `Projects/CasaEngine.RPGDemo/Scripts/ScriptPlayer.cs:56`.
- L'échantillonneur sait se placer à un temps donné sans déclencher d'événement (`CasaEngine/Framework/Assets/Animations/Animation2dCompositionSampler.cs:49`).
- Le monde se dessine une fois par vue et expose la caméra en cours (`CasaEngine/Framework/Scene/World/World.cs:1520`).
- Aucun changement ouvert ni aucune spec ne couvre ce besoin.

## What Changes

- **Un nouvel asset, `.directionalAnim2d`** : un nom et une liste de directions. Chaque direction donne un angle, une animation `.anim2d` et un miroir facultatif.
- **`AnimatedSpriteComponent` joue ces jeux d'animations** comme une animation ordinaire, par leur nom.
- **Le moteur choisit la direction la plus proche**, pour chaque vue, d'après l'angle horizontal entre l'avant de l'entité et la caméra.
- **Une seule ligne de temps** : changer de direction ne relance rien, ne change pas le temps et ne répète aucun événement.
- **La logique du jeu ne dépend pas de la caméra** : événements, fins et collisions viennent toujours de la première direction de la liste.
- **Éditeur** : créer, modifier et prévisualiser un jeu de directions.
- **Un sample, de la documentation et un ADR.**

### Hors périmètre

- Le choix selon la hauteur de la caméra (vues de dessus ou de dessous).
- Le mélange de deux images entre deux directions.
- Le choix de la direction par la vitesse ou par les commandes du joueur.
- Les sprites statiques et l'interface.
- La conversion des jeux d'exemple existants.

## Capabilities

### New Capabilities

- `directional-sprite-animations` : format, choix de la direction, lecture et édition des animations 2D par direction.

### Modified Capabilities

Aucune. Les exigences de `animation2d` restent vraies pour chaque `.anim2d`.

## Impact

- **Runtime** : une classe d'asset et son chargement (`Constants.cs`, `AssetLoaderRegistry.cs`), `AnimatedSpriteComponent`, surcharges de dessin en miroir.
- **Éditeur** : `EditorAssetJsonSerializer`, `EditorEntityJsonSerializer`, `AssetPreviewClassifier`, routes de documents de `GameEditor`, un document d'édition.
- **Tests** : `CasaEngine.Tests/Animation/` et tests des services d'édition.
- **Sample** : `Projects/OrientedSpriteSample`.
- **Docs** : une page dans `docs/engine/`, une dans `docs/editor/`, un ADR.
- **Dépend de** `add-billboard-animated-sprites` : la vue choisie n'a de sens à l'écran que si le sprite fait face à la caméra, et les deux changements modifient le même code de dessin.
- Aucune nouvelle dépendance.

## Questions pour l'auteur

**Décision de l'auteur du 2026-12-23 : plan approuvé, avec toutes les options recommandées ci-dessous.** Elles sont appliquées dans le design.

1. **Un nouvel asset, ou une liste dans le composant ?** Recommandation : un nouvel asset. Il se partage entre plusieurs entités et s'édite une seule fois.
2. **L'angle se mesure-t-il depuis la position de la caméra, ou depuis la direction de son regard ?** Recommandation : la position. Un personnage au bord de l'écran montre alors le côté que l'on verrait vraiment. L'autre choix donne la même vue partout à l'écran ; c'est celui du jeu à l'origine de la demande. L'écart ne se voit que loin du centre.
3. **Faut-il une marge pour éviter les changements rapides à la limite entre deux directions ?** Recommandation : non pour cette version. Sans marge, la vue dépend seulement de la pose, donc plusieurs caméras marchent sans mémoire. À revoir si le sample montre un clignotement.
4. **Quel niveau d'éditeur ?** Recommandation : une liste de directions et un aperçu avec un curseur d'angle. Pas de vue 3D dédiée.
