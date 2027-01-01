# Design

## Context

Les faits lus dans le code sont dans `proposal.md`. Le besoin : montrer une image choisie d'une région de texture, la tenir, puis reprendre la suite ; depuis le jeu, une cutscene et l'éditeur.

### Comment font les moteurs modernes

Pages officielles lues le 2027-01-01.

| Moteur | Choisir une image | L'animer dans une cinématique | À la fin |
|---|---|---|---|
| **Unity** | Un [Sprite Library Asset](https://docs.unity3d.com/Packages/com.unity.2d.animation@10.1/manual/SL-Asset.html) « groups the Sprites it contains into Categories, and you can give these Sprites unique names called Labels ». Le [Sprite Resolver](https://docs.unity3d.com/Packages/com.unity.2d.animation@10.1/manual/SL-Resolver.html) a deux propriétés, `Category` et `Label`, et un sélecteur qui « displays thumbnails of the Sprites ». En 3D, le nœud [Flipbook](https://docs.unity3d.com/Packages/com.unity.shadergraph@17.0/manual/Flipbook-Node.html) prend l'indice de la case dans `Tile` | « create animation clips by swapping the Sprites at runtime » ([Sprite Swap](https://docs.unity3d.com/Packages/com.unity.2d.animation@10.1/manual/SpriteSwapIntro.html)) ; un [événement d'animation](https://docs.unity3d.com/Manual/script-AnimationWindowEvent.html) appelle une fonction | Une piste d'activation propose `Active`, `Inactive`, `Revert` et `Leave As Is` ([Post-playback state](https://docs.unity3d.com/Packages/com.unity.timeline@1.8/manual/insp-trk-act.html)) |
| **Unreal** | La fonction de matériau [Flipbook](https://dev.epicgames.com/documentation/en-us/unreal-engine/misc-material-functions-in-unreal-engine) : avec une entrée fixe, « the result will give the nearest frame of the flipbook » ; sans entrée, le temps. La valeur vient d'une [instance dynamique](https://dev.epicgames.com/documentation/en-us/unreal-engine/instanced-materials-in-unreal-engine), modifiable pendant le jeu. En 2D, `SetFlipbook` change de suite ([Flipbook Components](https://dev.epicgames.com/documentation/en-us/unreal-engine/flipbook-components-in-unreal-engine)) | [Material Parameter Track](https://dev.epicgames.com/documentation/en-us/unreal-engine/animate-materials-in-unreal-engine-cinematic), une par élément de matériau : « To animate parameters on more than one material, add Material Parameter Tracks for all necessary elements » | [When Finished](https://dev.epicgames.com/documentation/en-us/unreal-engine/what-happens-when-my-cinematic-ends-in-unreal-engine), par piste : `Restore State` par défaut, ou `Keep State` |
| **Godot** | [SpriteFrames](https://docs.godotengine.org/en/stable/classes/class_spriteframes.html), « Sprite frame library » d'animations nommées ; [AnimatedSprite3D](https://docs.godotengine.org/en/stable/classes/class_animatedsprite3d.html) a `play(name)`, `pause()` et `frame`. Sur un maillage, `uv1_offset` ([BaseMaterial3D](https://docs.godotengine.org/en/stable/classes/class_basematerial3d.html)) | « You can animate any property » ([AnimationPlayer](https://docs.godotengine.org/en/stable/tutorials/animation/introduction.html)) | non cherché dans la documentation |

Ce qu'on en retient : des images **nommées**, un état **par instance**, une cible **par matériau**, des vignettes dans l'inspecteur, et une cinématique qui pose la valeur.

## Goals / Non-Goals

**Goals:** tenir une image nommée ; reprendre la suite ; le faire depuis une cutscene ; tout régler et enregistrer dans l'inspecteur ; ne rien changer aux fichiers et aux images d'aujourd'hui.

**Non-Goals:** ceux de « Hors périmètre » dans `proposal.md`.

## Decisions

### 1. Des images nommées dans le flipbook

```json
"texture_flipbooks": [
  {
    "texture": "Eyes",
    "source": [0, 0, 16, 16],
    "frames": [
      { "rect": [16, 0], "seconds": 0.08 },
      { "rect": [0, 0], "seconds": 0.08 }
    ],
    "hold_min_seconds": 1.0,
    "hold_max_seconds": 3.0,
    "images": [
      { "name": "closed", "rect": [32, 0] },
      { "name": "surprised", "rect": [48, 0] }
    ]
  },
  {
    "texture": "Mouth",
    "source": [0, 16, 16, 16],
    "images": [
      { "name": "open", "rect": [16, 16] },
      { "name": "empty", "rect": [32, 16] }
    ]
  }
]
```

- `rect` suit la règle des `frames` : `[x, y]`, ou quatre nombres de la taille de `source`.
- Un nom est non vide, unique dans son flipbook et comparé exactement, casse comprise. Deux flipbooks peuvent avoir le même nom d'image.
- Une image nommée n'entre pas dans la suite. Le même rectangle peut servir aux deux.
- `frames` est obligatoire sans `images`, facultatif avec. Un flipbook sans suite montre la texture du modèle tant qu'aucune image n'est tenue. Il n'avance pas et **ne tire aucun nombre** : ajouter une bouche ne change pas le clignement des yeux d'un modèle à graine fixe.
- **Image vide** : pas de valeur spéciale. C'est une image nommée qui désigne une zone de la texture sans dessin : de la peau, ou des texels transparents si le matériau est découpé ou mélangé (le masque suit l'image, ADR-0462). Sur un matériau `OPAQUE`, un texel transparent n'est pas découpé.

### 2. Tenir et reprendre

`ShowTextureFlipbookImage(int index, string imageName)` pose une image **par-dessus** la suite. `GetTextureFlipbookImage(int index)` rend le nom de l'image tenue, ou `null`.

| Appel, image tenue | Effet |
|---|---|
| `Show` d'une autre image | la remplace ; la même image : rien |
| `Play` | retire l'image ; la suite reprend où elle était, avec l'attente déjà tirée |
| `Restart` | retire l'image ; première image de la suite, temps 0, nouvelle attente ; joue si la suite jouait |
| `Stop` | l'image reste ; la suite ne jouera pas après un `Restart` |
| `Update` | la suite n'avance pas et ne tire rien |

- `IsTextureFlipbookPlaying` est faux tant qu'une image est tenue. `GetTextureFlipbookFrame` rend toujours l'indice dans la suite.
- Les contrats actuels ne changent pas : `Restart` « ne change pas s'il joue », et `Play` relance une suite `Once` finie.
- **Plusieurs personnages** : chacun garde son générateur et son attente. Avec `Play`, ceux qu'on libère ensemble ne clignent pas ensemble. `Restart` les ferait repartir de la même première image : ce n'est pas la reprise conseillée.
- Une copie du composant reprend les définitions, pas l'image tenue, comme pour `Play` et `Stop` aujourd'hui.

### 3. Yeux et bouche

Un flipbook vise un nom de texture, donc un matériau. Les yeux et la bouche ont chacun leur matériau, leur flipbook et leur image tenue, comme les pistes d'Unreal par élément de matériau. Deux régions sur un même matériau restent hors de portée (ADR-0450). L'inspecteur ne propose pas un matériau déjà pris ; la lecture d'un fichier ne change pas.

### 4. Nom introuvable

| Où | Ce qui se passe |
|---|---|
| Code | `ArgumentException` qui donne le composant, l'entité, la texture, le nom demandé et les noms connus ; l'image montrée ne change pas. `FindImage(name)` de la définition rend -1, pour tester avant |
| Cutscene, à la lecture | l'action fait échouer la pièce avec sa cause, comme `FadeEntity` sans modèle |
| Cutscene, à la validation | l'asset seul ne connaît pas le modèle : seuls les champs vides ou contradictoires sont refusés |
| Éditeur | la liste vient du monde d'aperçu ; une valeur absente est gardée et marquée `(missing)`, comme un os |

### 5. L'action `SetTextureFlipbook`

```json
{ "type": "SetTextureFlipbook", "entity": "$hero", "texture": "Eyes", "image": "surprised" }
{ "type": "SetTextureFlipbook", "entity": "$hero", "texture": "Eyes", "play": true }
```

- `image` ou `play: true`, l'un des deux et pas les deux : un oubli ne relance pas la suite en silence.
- L'action est instantanée, permise sur une horloge pilotée par le jeu, et comptée comme telle dans un `Repeat` sans fin.
- Le modèle est celui que `PlayClip` choisit : la racine, sinon le premier. Une action vise un flipbook ; deux actions dans un `Parallel` changent les yeux et la bouche.
- **Fin, arrêt et saut** : l'image reste après la pièce, comme un clip, une visibilité d'entité ou un fondu. `ExitOnInput` et `Stop` n'exécutent pas la suite des actions : une image tenue avant le saut le reste, et le jeu la retire par `Play` à l'événement `Ended` (O2).
- **Pause** : avec une échelle de temps de 0, la suite et les cutscenes du monde s'arrêtent. L'image tenue reste.

### 6. Dessin au pas de la cutscene

Sur une horloge de rendu, les poses, les teintes et les visibilités sont dessinées avec leur pas, un pas en retard (ADR-0378, ADR-0463). Une image lue dans l'état logique changerait avant le geste qu'elle accompagne : 67 ms à 15 pas par seconde.

L'image **tenue** est donc gardée aux deux derniers pas avec les valeurs de matériau, et choisie au même endroit, quand le composant se soumet au rendu. Un modèle sans horloge, animé par un directeur qui en a une, attache l'image seule, comme `FadeEntity`. La suite reste à la cadence d'aujourd'hui : un clignement ne change pas d'un pixel.

### 7. Inspecteur

Un `SkinnedMeshComponentEditor`, dérivé de `TransformComponentEditor`, ajoute une section « Texture flipbooks » et garde les sections actuelles.

- Par flipbook : la texture (liste des matériaux du modèle), la région, la suite (rectangle et secondes), le mode, l'attente, le démarrage, les images nommées (nom et rectangle). On ajoute, retire et déplace. La graine est réglée une fois pour le composant.
- **Aperçu** : une vignette par image, découpée dans la texture du modèle. Un rectangle hors de la texture est signalé.
- Une valeur refusée par le moteur n'est pas appliquée, et sa cause est affichée. Chaque changement est une entrée d'historique, qui remet la liste précédente : les définitions sont immuables.
- **Un réglage n'apparaît qu'avec son enregistrement** : tous ces champs sont déjà écrits dans le fichier, sauf `images`, dont la lecture, la copie et l'écriture sont livrées ensemble (tâche 1.1), avant la section.
- L'image tenue est un état, pas un réglage : elle n'est ni montrée comme champ, ni enregistrée.

### 8. Aperçu de cutscene

Rien de propre à écrire : l'aperçu rejoue depuis le début, l'action s'exécute à son instant, et revenir en arrière rend l'image d'avant. Le clignement n'est le même à chaque passage que si le composant a une graine, comme aujourd'hui.

## Croisement avec `feat/skinned-lighting-plan`

Cette branche ne contient que des plans. Le code prévu se croise ainsi :

| Fichier | Éclairage | Ce changement | Risque |
|---|---|---|---|
| `SkinnedMeshComponent.cs` | propriétés neuves, copie, soumission au rendu | méthodes des flipbooks, soumission au rendu | conflit de texte possible dans la soumission, aucun de sens |
| `EditorEntityJsonSerializer.cs` | clés neuves | rien : l'écriture passe par le fichier des flipbooks | aucun |
| Inspecteur du modèle | propriétés montrées par la section générique | éditeur dédié, qui garde cette section | le second arrivé vérifie que ses champs restent visibles |
| `SkinnedMeshRendererComponent.cs`, `skinEffect.fx` | modifiés | rien | aucun ; un garde-fou « flipbook » y est déjà prévu |
| `docs/decisions/README.md`, `skinned-mesh-animation.md` | une ligne, une section | une ligne, une autre section | conflit de texte simple |

Aucun ordre n'est imposé.

## Options étudiées

| Option | Pour | Contre |
|---|---|---|
| **A. Images nommées dans le flipbook (retenue)** | petit ajout ; le nom vit dans les données ; proche du `Label` d'Unity | une image, pas une suite, par nom |
| B. Plusieurs suites nommées par région, comme `SpriteFrames` | une bouche qui parle serait une suite de plus | change le format et l'état de tous les flipbooks ; aucun besoin connu |
| C. Tenir une image de `frames` par son indice | aucun format | l'image doit être dans la suite, donc défiler ; un indice change quand la suite change |
| D. Remplacer le flipbook par code | possible aujourd'hui | ni dans les données, ni dans l'éditeur, ni dans une cutscene |
| E. Une piste générale qui anime toute propriété, comme Godot | couvre tout | un autre chantier, bien plus grand |

A n'empêche pas B plus tard : une image nommée pourra recevoir des durées.

## Coût

- Mémoire : un nom et un point par image déclarée, un indice par flipbook, deux de plus sur une horloge de rendu.
- Dessin : les mêmes constantes de shader. Aucune passe, aucun appel de plus, aucune allocation par image.
- `Show` cherche le nom dans une liste courte, à l'appel seulement.

Rien de cela n'est mesuré ; la tâche 1.2 vérifie l'absence d'allocation.

## Tests prévus

**Écrits d'abord, rouges sans le code :**

- **Données** : `images` lues, copiées et écrites ; `frames` absent avec et sans `images` ; nom vide, nom en double, rectangle d'une autre taille : le message cite le composant, la texture et la clé.
- **État** : chaque ligne du tableau de la décision 2 ; nom inconnu ; yeux et bouche indépendants ; deux composants, dont un seul tient une image ; échelle de temps à 0.
- **Hasard** : à graine égale, un flipbook sans suite ne change pas les attentes des autres ; une image tenue ne tire rien.
- **Pixels**, sur un vrai périphérique : l'image tenue dans la couleur, l'ombre et la profondeur ; image vide en `OPAQUE`, `MASK` et `BLEND`.
- **Action** : lecture, écriture, validation, rôle, échec, `Repeat` sans fin, horloge pilotée par le jeu, arrêt, `ExitOnInput` ; retour en arrière de l'aperçu.
- **Pas de rendu** : l'image change avec la pose du même pas, avec et sans horloge sur l'entité.
- **Inspecteur** : chaque champ modifié, enregistré, relu, annulé et rétabli ; valeur refusée ; modèle absent ; vignettes.

**Garde-fous, verts avec ou sans le code :**

- Un fichier sans `images` est enregistré à l'octet près.
- Les tests actuels des flipbooks, de leur masque et de leur démo.
- Les autres champs de l'inspecteur d'un modèle à squelette restent visibles.
- **Non-régression** : les mêmes scènes, à pose et horloge fixes, capturées sur le commit de départ et sur le nouveau, sur la même machine, puis comparées par empreinte des pixels.

## Risks / Trade-offs

- `Frames` peut être vide : un code qui lit `Frames[0]` doit le vérifier. Seul un flipbook qui déclare des images est concerné.
- Un jeu qui saute une cutscene doit retirer lui-même l'image tenue (O2).
- Un visage dont les yeux et la bouche partagent un matériau demande de séparer ce matériau dans le modèle.
- Le rectangle d'une image est écrit dans le monde, pour chaque entité qui utilise le modèle, comme ceux de la suite aujourd'hui.

## Open Questions

- **O1. Forme des données.** Images nommées (A) ou suites nommées (B) ? Recommandation : A.
- **O2. Fin d'une cutscene.** L'image reste, ou la suite reprend quand la pièce finit ou est sautée ? Recommandation : elle reste, comme les autres actions sur une entité. Unreal restaure par défaut, avec un choix par piste ; si ce choix est voulu, il vaut mieux l'ajouter à toutes ces actions à la fois, dans un autre changement.
- **O3. Citer un `.sprite`.** Recommandation : non. La texture d'un modèle vit souvent dans son `.glb`, alors qu'un `.sprite` cite une autre image : rien ne garantit la même taille ni le même contenu. Les vignettes montrent déjà une erreur de rectangle.
- **O4. Dessin au pas (décision 6).** Recommandation : oui. Sans lui, le visage change jusqu'à un pas avant le geste, seulement sur une horloge de rendu. Le moteur accepte déjà cette limite pour l'image d'un sprite visible (ADR-0463).
