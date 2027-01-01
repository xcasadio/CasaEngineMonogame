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

**Goals:** tenir une image nommée ; reprendre la suite ; le faire depuis une cutscene ; régler un visage une seule fois pour tous les mondes, dans l'éditeur ; ne rien changer aux fichiers et aux images d'aujourd'hui.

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
- `frames` est obligatoire sans `images`, facultatif avec : voir la décision 2 bis.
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
- **Limite de la reprise** : `Play` démarre aussi une suite arrêtée avant d'être couverte (`auto_start` faux, ou `Stop`). Par code, `Restart` retire l'image sans démarrer la suite, mais revient à la première. Une cutscene n'a que `play`. Aucun besoin connu ne justifie une méthode de plus.
- **Modèle rechargé ou changé** : l'image tenue et le temps de la suite restent ; seul le lien aux maillages est refait. Si la texture visée a disparu, voir la décision 4.
- **Liste remplacée** : tous les états repartent, et aucune image n'est tenue.

### 2 bis. Un flipbook sans suite

| Membre | Sans suite, dans les deux modes |
|---|---|
| `FramesSeconds`, attente | 0 |
| `GetTextureFlipbookFrame` | -1 |
| `IsTextureFlipbookPlaying` | faux |
| `Play`, `Restart` | retirent l'image tenue, ne jouent rien |
| `Stop`, `Update` | rien |
| Région sans image tenue | la texture du modèle |

Il **ne tire aucun nombre** : ni à l'ajout, ni dans `Restart`, ni au changement de graine. Ajouter une bouche, avant ou après les yeux, ne change donc pas le clignement d'un modèle à graine fixe. `mode`, attente et `auto_start` sont gardés à l'enregistrement, sans effet.

### 3. Yeux et bouche

Un flipbook vise un nom de texture, donc un matériau. Les yeux et la bouche ont chacun leur matériau, leur flipbook et leur image tenue, comme les pistes d'Unreal par élément de matériau. Deux régions sur un même matériau restent hors de portée (ADR-0450). Les deux matériaux peuvent partager une image, mais pas leur **nom** : c'est lui que vise le flipbook. L'éditeur ne propose pas un nom déjà pris ; la lecture d'un fichier ne change pas.

### 4. Nom introuvable

**Une image :**

| Où | Ce qui se passe |
|---|---|
| Code | `ArgumentException` qui donne le composant, l'entité, la texture, le nom demandé et les noms connus ; l'image montrée ne change pas. `FindImage(name)` de la définition rend -1, pour tester avant |
| Cutscene, à la lecture | l'action fait échouer la pièce avec sa cause, comme `FadeEntity` sans modèle |
| Cutscene, à la validation | l'asset seul ne connaît pas le modèle : seuls les champs vides ou contradictoires sont refusés |
| Éditeur | la liste vient du monde d'aperçu ; une valeur absente est gardée et marquée `(missing)`, comme un os |

**Une texture** que le modèle n'a pas :

| Où vit la liste | Ce qui se passe |
|---|---|
| Dans le monde | erreur, comme aujourd'hui. Par code, `SetTextureFlipbooks` compare les noms au modèle **avant** de changer quoi que ce soit, et garde l'ancienne liste s'il refuse |
| Dans un asset partagé | ce flipbook ne montre rien sur ce modèle, sans message : un visage sans bouche est un cas normal, et un avertissement par modèle cacherait les vraies erreurs. Si le modèle n'a **aucune** des textures de l'asset, un avertissement nomme l'asset et l'entité |

Ajouter une bouche à l'asset n'empêche donc pas d'ouvrir les mondes dont le modèle n'en a pas.

**Une image demandée sur une texture que le modèle n'a pas** : si l'asset déclare le flipbook et l'image, l'appel et l'action réussissent sans rien montrer. Une même cutscene peut ainsi servir à un visage sans bouche. Une texture ou une image que la liste ne déclare pas reste une erreur.

Dans l'éditeur, le nom absent du modèle d'aperçu est gardé, marqué `(missing)`, et les autres champs restent modifiables.

### 5. L'action `SetTextureFlipbook`

```json
{ "type": "SetTextureFlipbook", "entity": "$hero", "texture": "Eyes", "image": "surprised" }
{ "type": "SetTextureFlipbook", "entity": "$hero", "texture": "Eyes", "play": true }
```

- `image` ou `play: true`, l'un des deux et pas les deux : un oubli ne relance pas la suite en silence.
- L'action est instantanée, permise sur une horloge pilotée par le jeu, et comptée comme telle dans un `Repeat` sans fin.
- Le modèle est celui que `PlayClip` choisit : la racine, sinon le premier. Une action vise un flipbook ; deux actions dans un `Parallel` changent les yeux et la bouche.
- **Fin, arrêt et saut** : l'image reste après la pièce, comme un clip, une visibilité d'entité ou un fondu. `ExitOnInput` et `Stop` n'exécutent pas la suite des actions : une image tenue avant le saut le reste, et le jeu la retire par `Play` à l'événement `Ended` (O2).
- **Deux cutscenes** sur le même flipbook : la dernière action gagne, et la fin d'une pièce ne rend rien à l'autre.
- **Pause** : avec une échelle de temps de 0, la suite et les cutscenes du monde s'arrêtent. L'image tenue reste.

### 6. Dessin au pas de la cutscene

Sur une horloge de rendu, les poses, les teintes et les visibilités sont dessinées avec leur pas, un pas en retard (ADR-0378, ADR-0463). Une image lue dans l'état logique changerait avant le geste qu'elle accompagne : 67 ms à 15 pas par seconde.

L'image **tenue** est donc gardée aux deux derniers pas. La suite reste à la cadence d'aujourd'hui : un clignement ne change pas d'un pixel.

- **Où elle vit.** `SkinnedMaterialValues` est de taille fixe : il faut à côté, dans `SkinnedMeshRenderPose`, deux tableaux d'un indice par flipbook. Ils sont copiés partout où `_previousValues` l'est : création, pas, `Reset`, coupe d'un placement. Ils sont refaits quand la liste est remplacée.
- **Où elle est choisie.** Le composant choisit l'image du pas quand il se soumet, et la range chez lui. Le moteur de rendu lit la région plus tard et la trouve là, pour la couleur comme pour l'ombre.
- **Sans horloge sur l'entité**, mais avec un directeur qui en a une, un état à part s'attache, voisin de `SkinnedFadeRenderState`. Un fondu et une image peuvent ainsi vivre sur le même modèle. Un geste qui attache l'entité ensuite reprend les deux, et la coupe d'un placement aussi.
- **Après le dernier pas**, l'état logique est dessiné, comme pour un fondu.

### 7. Une définition partagée

Un asset `.textureFlipbooks` contient la clé `texture_flipbooks`, au même format que dans un monde. Un composant le cite par `texture_flipbooks_asset_id`.

- **L'un ou l'autre** : une référence et une liste ensemble sont refusées au chargement. Une liste écrite dans un monde reste valable, et n'est jamais convertie d'office. Une liste remplacée par code sur un composant qui cite un asset vaut pour cette partie : seule la référence est enregistrée.
- **La graine reste au composant** : elle est propre à un personnage, pas à un visage. Sans graine, chacun cligne à son rythme.
- L'asset est tenu et rendu comme les autres (ADR-0037). Un asset introuvable donne une erreur qui nomme l'entité et l'identifiant.
- Il est chargé quand le composant entre dans le monde. Avant, `TextureFlipbooks` est vide : un script qui cherche son flipbook plus tôt ne le trouve pas.
- Une copie du composant reprend la référence, et non une seconde liste.
- C'est la forme d'Unity (`Sprite Library Asset`, cité par un composant) et de Godot (`SpriteFrames`, une ressource).

Pourquoi pas ailleurs :

| Endroit | Limite |
|---|---|
| chaque entité de chaque monde | une case déplacée se corrige dans tous les mondes |
| le `.model`, comme les événements de clips (ADR-0445) | un même visage sur plusieurs `.model` se répète dans chacun |
| le `.entity` | partage déjà tout, mais une entité placée n'enregistre dans le monde que son nom, son activation et sa transformation : impossible d'y donner un rôle propre à un monde |

### 7 bis. Édition

**Le document de l'asset** s'ouvre depuis le navigateur de contenu ou depuis l'inspecteur d'un modèle.

- Il montre, par flipbook : la texture, la région, la suite (rectangle et secondes), le mode, l'attente, le démarrage et les images nommées. On ajoute, retire et déplace.
- **Modèle d'aperçu** : il donne les noms de texture et les vignettes. C'est celui de l'entité d'où l'on vient, ou un modèle choisi. C'est un état de l'onglet, non enregistré, comme le remplaçant d'un `.vfx` (ADR-0377), et il est présenté comme tel. Sans lui, les noms se saisissent et les vignettes sont absentes.
- **Vignettes** : une par image, découpée dans la texture du modèle d'aperçu. Un rectangle hors de la texture est signalé.
- **Flipbook neuf**, valide d'emblée : le premier nom de texture libre, toute la texture pour région, une image identique d'une seconde. Sans modèle d'aperçu, le nom est à saisir avant l'ajout et la région fait 16 × 16. Quand tous les noms sont pris, l'ajout est refusé avec sa cause.
- **Attente** : écrire un minimum au-dessus du maximum monte le maximum avec lui, et l'inverse descend le minimum. L'ordre de saisie ne gêne donc pas.
- **Dernière image** : retirer la dernière image d'un flipbook, suite et images nommées comprises, est refusé avec sa cause.
- Une valeur que le moteur refuse n'est pas appliquée, et sa cause est affichée. Chaque changement est une entrée d'historique, qui remet la liste précédente.

**L'inspecteur du modèle** (`SkinnedMeshComponentEditor`, dérivé de `TransformComponentEditor`) garde ses sections et montre l'asset cité, un bouton pour l'ouvrir et la graine. Une liste écrite dans le monde y est résumée, avec un bouton qui en fait un asset.

- **Choisir un asset sur un modèle qui a sa liste** retire cette liste dans la même entrée d'historique, et l'annuler la remet. L'inspecteur le dit à côté du choix. En faire un asset suit la même règle ; l'annuler laisse le fichier créé.
- L'écriture ne produit jamais la référence et la liste ensemble : un monde enregistré se rouvre toujours.
- Si le modèle a été réimporté entre-temps sans une texture de la liste, l'annulation est refusée avec sa cause.

**Après l'enregistrement de l'asset**, deux mises à jour, dans cet ordre :

1. **Le cache.** Le gestionnaire d'assets garde une instance par identifiant, et enregistrer le fichier ne la change pas. Elle est remplacée par `AssetContentManager.Replace`, prévu pour cela, avec une copie que le document ne modifie plus. Un monde ouvert ensuite, l'aperçu d'une cutscene et Play reçoivent donc la nouvelle liste.
2. **Les modèles.** Ceux des mondes ouverts reprennent l'asset et rendent l'ancienne instance.

Ces modèles prennent la nouvelle liste par le même remplacement que `SetTextureFlipbooks`, qui **refait le lien aussitôt**, sans attendre `Update`. Un nom absent du modèle n'y est pas refusé (décision 4). Pendant Play, ils la prennent au prochain chargement, comme un modèle réimporté (ADR-0515).

**Un réglage n'apparaît qu'avec son enregistrement** : la lecture, la copie et l'écriture d'`images` (1.1) et de la référence (3.1) sont livrées avant les champs qui les montrent. L'image tenue est un état : ni champ, ni donnée.

### 8. Aperçu de cutscene

Rien de propre à écrire : l'aperçu rejoue depuis le début, l'action s'exécute à son instant, et revenir en arrière rend l'image d'avant. Le clignement n'est le même à chaque passage que si le composant a une graine, comme aujourd'hui.

## Croisement avec `feat/skinned-lighting-plan`

Cette branche ne contient que des plans. Le code prévu se croise ainsi :

| Fichier | Éclairage | Ce changement | Risque |
|---|---|---|---|
| `SkinnedMeshComponent.cs` | propriétés neuves, copie, soumission au rendu | méthodes des flipbooks, soumission au rendu | conflit de texte possible dans la soumission, aucun de sens |
| `EditorEntityJsonSerializer.cs` | clés neuves | rien : l'écriture passe par le fichier des flipbooks | aucun |
| Inspecteur du modèle | propriétés montrées par la section générique | petit éditeur dédié, qui garde cette section | le second arrivé vérifie que ses champs restent visibles |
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

- Mémoire : un nom et un point par image déclarée, un indice par flipbook, trois de plus sur une horloge de rendu. Avec l'asset, les définitions ne sont en mémoire qu'une fois.
- Dessin : les mêmes constantes de shader. Aucune passe, aucun appel de plus, aucune allocation par image.
- `Show` cherche le nom dans une liste courte, à l'appel seulement.

Rien de cela n'est mesuré ; la tâche 1.2 vérifie l'absence d'allocation.

## Tests prévus

**Écrits d'abord, rouges sans le code :**

- **Données** : `images` lues, copiées et écrites ; `frames` absent avec `images` ; nom vide, nom en double, rectangle d'une autre taille : le message cite le composant, la texture et la clé.
- **État** : chaque ligne des tableaux des décisions 2 et 2 bis, dans les deux modes ; `Play` sur une suite arrêtée avant d'être couverte ; nom inconnu ; modèle rechargé, avec la texture visée et sans elle ; yeux et bouche indépendants ; deux composants, dont un seul tient une image ; échelle de temps à 0.
- **Hasard** : à graine égale, un flipbook sans suite, placé avant ou après les yeux, ne change pas leurs attentes, ni à l'ajout, ni après `Restart`, ni au changement de graine ; une image tenue ne tire rien.
- **Remplacement** : `SetTextureFlipbooks` montre la nouvelle liste **sans `Update`** ; un nom de texture inconnu est refusé et l'ancienne liste reste.
- **Pixels**, sur un vrai périphérique : l'image tenue dans la couleur, l'ombre et la profondeur ; image vide en `OPAQUE`, `MASK` et `BLEND`.
- **Action** : lecture, écriture, validation, rôle, échec, `Repeat` sans fin, horloge pilotée par le jeu, arrêt, `ExitOnInput`, deux cutscenes sur le même flipbook ; retour en arrière de l'aperçu.
- **Pas de rendu** : l'image change avec la pose du même pas, avec et sans horloge sur l'entité ; fondu et image au même pas ; geste qui attache l'entité ensuite ; placement coupé ; dernier pas sans suivant ; image tenue puis reprise ; ombre du même pas.
- **Asset** : référence lue, copiée, écrite ; référence et liste ensemble refusées ; asset introuvable ; une texture absente du modèle : monde ouvert, aucun avertissement ; aucune texture commune : un avertissement ; image demandée sur une texture absente du modèle, puis sur une texture et une image non déclarées ; deux mondes qui citent le même asset.
- **Éditeur** : chaque champ modifié, enregistré, relu, annulé et rétabli ; valeur refusée ; attente saisie dans les deux ordres ; flipbook neuf, et aucun nom libre ; dernière image ; sans modèle d'aperçu ; vignettes ; monde ouvert à jour après l'enregistrement ; **second monde ouvert après l'enregistrement**, qui montre la nouvelle liste ; modification non enregistrée, qui n'atteint aucun monde ; asset choisi sur un modèle qui a sa liste : enregistré, rechargé, annulé ; liste d'un monde changée en asset.

**Garde-fous, verts avec ou sans le code :**

- Un fichier sans `images` ni référence est enregistré à l'octet près.
- `frames` absent sans `images` : déjà refusé aujourd'hui.
- Les tests actuels des flipbooks, de leur masque et de leur démo.
- Les autres champs de l'inspecteur d'un modèle à squelette restent visibles.
- **Non-régression** : les mêmes scènes, à pose et horloge fixes, capturées sur le commit de départ et sur le nouveau, sur la même machine, puis comparées par empreinte des pixels.

## Risks / Trade-offs

- `Frames` peut être vide : un code qui lit `Frames[0]` doit le vérifier. Seul un flipbook qui déclare des images est concerné.
- Un jeu qui saute une cutscene doit retirer lui-même l'image tenue (O2).
- Un visage dont les yeux et la bouche partagent un matériau demande de séparer ce matériau dans le modèle.
- Un asset partagé change tous les modèles qui le citent : c'est le but. Un visage à part demande son propre asset.
- Renommer une image, ou un matériau dans le modèle, casse les cutscenes et les flipbooks qui citent ce nom : rien ne les suit. C'est déjà vrai des clips et des os.
- Un type d'asset de plus : chargeur, écriture, document. C'est le prix de la correction en un seul endroit.

## Open Questions

- **O1. Forme des données.** Images nommées (A) ou suites nommées (B) ? Recommandation : A.
- **O2. Fin d'une cutscene.** L'image reste, ou la suite reprend quand la pièce finit ou est sautée ? Recommandation : elle reste, comme les autres actions sur une entité. Unreal restaure par défaut, avec un choix par piste ; si ce choix est voulu, il vaut mieux l'ajouter à toutes ces actions à la fois, dans un autre changement.
- **O3. Citer un `.sprite`.** Recommandation : non. La texture d'un modèle vit souvent dans son `.glb`, alors qu'un `.sprite` cite une autre image : rien ne garantit la même taille ni le même contenu. Les vignettes montrent déjà une erreur de rectangle.
- **O4. Dessin au pas (décision 6).** Recommandation : oui. Sans lui, le visage change jusqu'à un pas avant le geste, seulement sur une horloge de rendu. Le moteur accepte déjà cette limite pour l'image d'un sprite visible (ADR-0463).
- **O5. Où vivent les flipbooks.** Dans chaque monde, ou dans un asset partagé (décision 7) ? Recommandation : l'asset partagé, dès ce changement. Dans un jeu de plusieurs centaines de mondes où un personnage revient, déplacer une case à la main voudrait sinon dire la corriger dans chaque monde. Le choix est à faire avant de produire ces mondes : une fois retouchés à la main, ils ne peuvent plus être produits de nouveau sans perte. Les tâches 1.1 à 2.2 n'en dépendent pas.
