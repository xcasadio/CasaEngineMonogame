# Design

## Context

Les faits sont dans `proposal.md`. En bref : les lumières et l'ambiant sont choisis une fois par vue et envoyés une fois par shader ; rien ne permet à deux modèles d'un même monde d'en recevoir de différents.

## Comment font les moteurs modernes

Pages officielles lues le 2027-01-01.

### Les lumières directes

| Moteur | Réglage | Défaut | Règle |
|---|---|---|---|
| **Unity** (URP) | « Rendering Layers » sur la lumière, « Rendering Layer Mask » sur le `Renderer` | non précisé dans les pages lues | une couche commune suffit ([introduction](https://docs.unity.com/en-us/engine/6000.0/manual/lighting-overview/lighting/rendering-layers/introduction)) |
| **Unreal** | « Lighting Channels », 3 canaux | canal 0 pour les lumières et les acteurs | un canal commun suffit ([Using Lighting Channels](https://dev.epicgames.com/documentation/en-us/unreal-engine/using-lighting-channels-in-unreal-engine)) |
| **Godot** | `Light3D.light_cull_mask` contre `VisualInstance3D.layers` | lumière : toutes ; modèle : couche 1 | « The light will affect objects in the selected layers » ([Light3D](https://docs.godotengine.org/en/stable/classes/class_light3d.html)) |

- Unreal : « By default, Directional Lights, Spot Lights, Point Lights, Rect Lights, and all Actors that can be affected by lights […] have Lighting Channel 0 enabled. »
- **Le plafond de lumières** : Unity (URP, rendu Forward) compte « Realtime lights per object », 9 ([comparaison](https://docs.unity.com/en-us/engine/6000.0/manual/render-pipelines/universal-render-pipeline/introduction/urp-concepts/rendering-paths/comparison)). Godot, en rendu Mobile, a « a limitation of 8 OmniLights + 8 SpotLights per mesh resource », mais pour les directionnelles « up to 8 DirectionalLights can be visible at a time », tous rendus confondus ([Lights and shadows](https://docs.godotengine.org/en/stable/tutorials/3d/lights_and_shadows.html)).
- Unity sur le coût : « Keep the Rendering Layer count as small as possible. » Et sur le nombre, en HDRP : « A Renderer can support up to 32 rendering layers, but all HDRP effects using Rendering Layers only support the first 16 layers » ([HDRP](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@17.0/manual/Rendering-Layers.html)).

### Les ombres

- **Godot** : « objects disabled via this cull mask will still cast shadows » ; un réglage séparé, `shadow_caster_mask`, choisit qui projette ([Lights and shadows](https://docs.godotengine.org/en/stable/tutorials/3d/lights_and_shadows.html)).
- **Unity** : un modèle hors des couches d'une lumière ne projette pas son ombre, sauf avec « Custom Shadow Layers » ([Rendering Layers](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@14.0/manual/features/rendering-layers.html)).
- **Unreal** : les canaux valent pour « direct lighting, and dynamic lighting and shadowing » ([Light Properties](https://dev.epicgames.com/documentation/unreal-engine/light-properties-in-unreal-engine)).

### L'ambiant

Aucune des pages lues ne filtre l'ambiant par les couches des lumières :

- **Unreal** : « Lighting Channels […] Not available on Sky Lights » (même page), et le Sky Light est la lumière ambiante.
- **Unity** : l'ambiant arrive par les sondes, réglées **par `Renderer`** : `Off`, « The Scene's ambient probe is provided to the shader » ; `CustomProvided`, « The light probe shader uniform values are extracted from the material property block set on the renderer » ([LightProbeUsage](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/rendering/lightprobeusage)). C'est un ambiant propre au modèle.
- **Godot** : l'ambiant vient de l'`Environment`. Un matériau peut le refuser, `disable_ambient_light` : « the object receives no ambient light » ([BaseMaterial3D](https://docs.godotengine.org/en/stable/classes/class_basematerial3d.html)). Une `ReflectionProbe` peut avoir le sien : « Apply custom ambient lighting inside the ReflectionProbe's box » ([ReflectionProbe](https://docs.godotengine.org/en/stable/classes/class_reflectionprobe.html)).

Conclusion : des couches pour les lumières directes, et un réglage **sur le modèle** pour l'ambiant.

## Goals / Non-Goals

**Goals**

- Des modèles d'un même monde reçoivent des lumières et un ambiant différents, réglés dans l'inspecteur, sans code de jeu.
- Un monde existant donne la même image au bit près, avec les mêmes envois au GPU, sauf la carte d'ombre du cas décrit en décision 5.
- Aucun changement de shader, aucune allocation par image une fois les masques rencontrés.

**Non-Goals**

- Un éclairage différé ou groupé, plus de 8 lumières par type sur un même modèle.

## Decisions

### 1. Un masque de 16 couches, le même type des deux côtés

`[Flags] enum LightingLayers : uint`, de `Layer1` à `Layer16`, avec `None`, `Default` (= `Layer1`) et `All`. `LightComponent.LightingLayers` et `PrimitiveComponent.LightingLayers` valent `Default`.

- La lumière atteint le modèle quand `(lumière & modèle) != 0`.
- Défaut sur une couche des deux côtés, comme Unreal : isoler un modèle demande de changer ce modèle et sa lumière, sans toucher au soleil. Avec le défaut de Godot (une lumière éclaire toutes les couches), il faudrait aussi restreindre chaque lumière existante.
- Conséquence à connaître : un modèle passé sur la seule couche 2 perd aussi le soleil. Pour le garder, il reste également sur la couche 1 (question O4).
- `None` sur un modèle : aucune lumière directe, l'ambiant reste.
- 16 couches : assez pour un monde où chaque personnage important a sa lumière, et lisible en deux rangées de cases. Le type garde 32 bits : en ajouter ne changera pas le format.

### 2. Les lumières sont choisies par masque

- La collecte garde les candidates d'une vue dans l'ordre et avec les scores d'aujourd'hui, jusqu'à 64 par type (au-delà, une seule note dans le journal).
- Pour un masque, le contexte retient les 8 premières directionnelles et les 8 meilleures ponctuelles et spots **parmi celles qui l'atteignent**.
- Ce sont 8 lumières par type **par masque et par vue**, et non par modèle. Les ponctuelles et les spots restent classés selon la distance à la caméra (`ComputeLocalLightScore`). Un choix par modèle, comme celui d'Unity, donnerait un envoi par modèle : il n'est pas demandé ici.
- Le résultat est un `LightingContext` ordinaire, posé dans `RenderContext.Lighting` avant le choix de la technique. `ForwardLightBinder` et `LitDiffuseMaterial` le lisent sans rien savoir des couches.
- Les tableaux publics du contexte d'une vue restent ceux du masque par défaut.
- Un résultat est calculé une fois par masque et par vue. Les objets viennent d'une réserve, rendue en entier au début de chaque collecte : sa taille est le plus grand nombre de masques différents vus dans une même vue, pas le nombre de masques rencontrés depuis le lancement. Un jeu qui anime ses masques n'en accumule pas.

`LightingContext` est public, et ses tableaux aussi :

- `CopyFrom` copie les candidates avec le reste, et `ClearLights` les vide.
- Le masque par défaut lit les tableaux publics, comme aujourd'hui. Un code qui les modifie à la main garde donc son effet.
- Un autre masque choisit parmi les candidates ajoutées par `Add…`. S'il n'y en a aucune, parce que les tableaux ont été remplis à la main, ce sont les lumières de ces tableaux qui servent de candidates.

Pourquoi pas dans le shader : tester un masque par lumière et par pixel coûte à tout le monde, change trois shaders, et garde le plafond de 8 par vue.

### 3. Ce qui est renvoyé, et quand

| Ce qui change entre deux dessins | Envoi |
|---|---|
| le shader | tout, comme aujourd'hui : lumières, ombre, environnement |
| les lumières choisies, à shader égal | `ForwardLightBinder` seul, pas `EnvironmentShaderBinder` |
| l'ambiant propre | trois constantes, au dessin, comme `ReceiveShadows` (décision 4) |

La clé de `ShaderBindCache` est donc le shader et le contexte de lumières choisi. L'ambiant n'en fait pas partie : dix personnages sous les mêmes lumières avec dix ambiants coûtent trois constantes chacun, et non dix envois complets. Avec un seul masque et aucun ambiant propre, les envois sont ceux d'aujourd'hui.

### 4. Ambiant propre au modèle

`PrimitiveComponent` reçoit une couleur d'affichage optionnelle, `AmbientOverride`. Quand elle est là, l'envoi place :

- `AmbientColor` et `EnvironmentAmbientColor` à cette couleur, décodée en pipeline linéaire ;
- `UseFlatAmbientSource` à 1.

Ces trois constantes sont posées après `BindGlobals`, et **remises à celles du monde** pour le modèle suivant sans ambiant propre. Le cache retient ce qui est en place ; un envoi de shader ou de lumières, qui réécrit `AmbientColor`, remet cette mémoire à zéro. Un monde sans ambiant propre n'envoie rien de plus.

Le modèle ne lit donc plus ni l'ambiant du monde, ni son intensité, ni la lumière diffuse de la carte d'environnement. Les reflets, l'occlusion et l'`ambient_color` du matériau agissent comme avant : un matériau `lit-diffuse` dont l'`ambient_color` est noir, son défaut, ne montre pas plus cet ambiant que celui du monde. Un matériau non éclairé ne le montre jamais. Le matériau par défaut d'un modèle à squelette, lui, le montre (`AmbientColor` à 1). Noir veut dire « aucun ambiant ».

### 5. L'ombre

- La lumière à ombre de la vue est la première directionnelle candidate qui projette, quelle que soit sa couche.
- **Coût nouveau** dans un monde de plus de 8 directionnelles : si la première à projeter est au-delà du huitième rang, elle est ignorée aujourd'hui. Sa carte d'ombre sera calculée, même si aucun modèle visible ne la reçoit. L'image des modèles par défaut ne change pas.
- `ShadowPass.TryCreateShadowLight` reste la seule fonction de choix, pour la passe d'ombre et pour `World.SubmitOffScreenShadowCasters`.
- Son rang est retraduit dans la liste de chaque masque. Si elle n'atteint pas le modèle, il ne reçoit pas d'ombre.
- **Qui projette ne change pas** (règle de Godot) : un personnage hors de la couche du soleil garde son ombre au sol. `cast_shadows` suffit pour la couper.

### 6. Format

| Clé | Où | Valeur | Absente |
|---|---|---|---|
| `lighting_layers` | lumière, modèle statique, modèle à squelette | noms séparés par des virgules, `"Layer1, Layer3"`, comme `layer_mask` de la navigation | `Default` |
| `ambient_override` | modèle statique, modèle à squelette | couleur | ambiant du monde |

Les clés sont écrites seulement hors défaut : un monde réenregistré sans réglage est identique. Une valeur illisible donne un avertissement et le défaut.

### 7. Éditeur

- **Une propriété de composant naît complète** : dans la même tâche, sa lecture, sa copie, son écriture dans le fichier et sa ligne d'inspecteur. Avant cette tâche, les couches et l'ambiant n'existent que dans le rendu, et l'auteur ne peut rien régler qui se perde.
- Un éditeur de valeur « couches » : la ligne montre un résumé (`Default`, `1, 3`, `None`, `All`) et ouvre 16 cases à cocher. Une modification est une entrée de l'historique.
- Il est enregistré à côté des autres éditeurs de valeur du projet (`EditorInspectorOptions`), pour le seul type `LightingLayers`.
- L'ambiant propre : une case, et la couleur quand elle est cochée, avec son propre éditeur de valeur.
- L'inspecteur d'une partie de modèle statique n'a pas ces lignes : elle suit le composant parent.
- Les aperçus de l'éditeur ne changent pas : leurs lumières et leurs modèles sont sur la couche 1. Ils ne copient pas le masque d'un modèle du monde, qui y garde donc l'éclairage de l'aperçu.
- `LightComponentEditor` a une liste fermée de propriétés : `LightingLayers` y est ajoutée.

### 8. Le piège des valeurs par défaut

`DirectionalLight`, `PointLight`, `SpotLight` et `RenderItem` sont des structures publiques, qu'un jeu ou un plugin peut créer. Un champ neuf y vaudrait 0, donc « aucune couche », et ces lumières s'éteindraient. Le champ est donc gardé inversé par rapport au défaut : une structure créée sans rien dire est sur `Default`. Un test le fixe. Les surcharges publiques d'`AddMesh` gardent leur signature et prennent `Default`.

## Options étudiées

| Option | Pour | Contre |
|---|---|---|
| **A. Couches et ambiant sur le modèle (retenue)** | même modèle que Unity, deux réglages simples, aucun shader | un envoi de constantes par changement de masque |
| B. Lumière de type « Ambient » soumise aux couches | un seul mécanisme | aucun des trois moteurs ne le fait ; il faut éteindre l'ambiant du monde ; que faire de deux ambiantes sur une couche ? |
| C. Couches seulement, ambiant commun | encore plus simple | ne répond pas au besoin |
| D. Volumes d'ambiant dans le monde | proche des sondes de Godot | deux modèles voisins ne peuvent pas différer |
| E. Réutiliser les groupes de rendu | déjà là | un seul groupe par entité, et il sert à teinter et à cacher |

## Coût

- **Monde sans réglage** : une comparaison de masque et d'ambiant par dessin, les mêmes envois. Seule exception : la carte d'ombre d'un monde de plus de 8 directionnelles (décision 5).
- **Avec des ambiants propres** : trois constantes par changement.
- **Avec des masques** : un envoi des constantes de lumière à chaque changement de masque entre deux dessins, soit une centaine d'appels `SetParameter` d'après `ForwardLightBinder.Bind`. Au pire, un par partie de modèle. Un choix de lumières par masque et par vue : au plus 3 × 64 candidates.
- **GPU** : par dessin, au plus autant de lumières qu'aujourd'hui.
- **Mémoire** : un `LightingContext` par masque différent dans une même vue.

Rien n'est encore mesuré : la tâche 1.4 mesure 1, 8 et 16 masques sur 100 modèles, opaques puis translucides, masques alternés. L'ordre des dessins n'est pas changé pour regrouper les masques. Si la mesure le demande, le masque pourra entrer dans la clé de tri des opaques statiques ; les translucides, triés par profondeur, ne peuvent pas être regroupés.

## Tests prévus

**Écrits d'abord, rouges sans le code :**

- **Choix** (sans carte graphique) : masques disjoints, communs, `None`, `All` ; plus de 8 directionnelles réparties sur plusieurs couches, chacune complète ; ordre et scores conservés pour le masque par défaut ; plafond des candidates ; structures créées sans masque ; `CopyFrom` avec ses candidates ; tableaux remplis à la main, lus par le masque par défaut et par un autre ; masques différents à chaque image, sans que la réserve grandisse ; aucune allocation au deuxième passage.
- **Pixels** : deux modèles côte à côte, deux lumières, deux couches ; en statique et à squelette, Blinn-Phong et PBR, `Legacy` et `LinearHdr`, avec et sans carte d'environnement ; ambiant propre coloré et noir, reflets inchangés.
- **Envois**, comptés : deux modèles de même shader et de masques différents, dans les deux ordres, sans renvoi de l'environnement ; dix ambiants sur les mêmes lumières, un seul envoi de lumières ; retour au défaut après un masque, et après un ambiant propre, y compris quand le shader ou les lumières changent entre les deux.
- **Deux vues** du même monde, aux caméras éloignées : chacune a ses lumières par masque.
- **Ombre** : modèle hors de la couche du soleil, sans ombre reçue et avec ombre projetée ; lumière à ombre au-delà du huitième rang ; mode `MultiplyLitColor`.
- **Autres chemins** : couche d'arrière-plan, file translucide, `NearestLayer`, captures, objets hors champ qui projettent.
- **Format** : aller-retour, copie d'un composant, parties d'un modèle statique, valeur illisible.
- **Éditeur** : cases, résumé, annuler et rétablir ; une valeur réglée dans l'inspecteur, enregistrée puis rouverte, est conservée.

**Garde-fous, verts avec ou sans le code :**

- **Clés absentes** et monde sans réglage réenregistré à l'identique.
- **Non-régression** : démos et scènes de test, à pose et horloge fixes, capturées sur le commit de départ et sur le nouveau, sur la même machine, puis comparées par empreinte des pixels ; même nombre d'envois.

## Risks / Trade-offs

- **Un oubli de chemin** : un moteur de rendu qui n'envoie pas le masque retomberait sur `Default`. Le modèle resterait éclairé, pas noir ; les tests couvrent chaque chemin.
- **Monde de plus de 8 directionnelles** : la lumière à ombre peut maintenant être au-delà du huitième rang. L'image par défaut ne change pas, mais la carte d'ombre est alors calculée (décision 5).
- **Une seule lumière à ombre par vue** : un modèle éclairé par sa propre directionnelle n'en reçoit pas d'ombre.

## Décisions de l'auteur (2027-01-01)

Les quatre recommandations sont acceptées.

- **O1. L'ambiant.** Recommandation : un remplacement par modèle (option A).
- **O2. Le nombre de couches.** Recommandation : 16. Unreal en a 3, Unity HDRP en utilise 16, et Godot numérote les couches d'un `VisualInstance3D` de 1 à 20 ([VisualInstance3D](https://docs.godotengine.org/en/stable/classes/class_visualinstance3d.html)).
- **O3. L'ombre projetée.** Recommandation : inchangée, `cast_shadows` décide. L'autre choix, celui d'Unity : un modèle ne projette que pour les lumières de ses couches.
- **O4. La couche par défaut d'une lumière.** Recommandation : la couche 1, comme Unreal. Un modèle passé sur la seule couche 2 perd alors aussi le soleil, sauf s'il reste sur la 1. L'autre choix, celui de Godot : une lumière éclaire toutes les couches, et il faut restreindre le soleil pour isoler un modèle. Les mondes existants sont identiques dans les deux cas.
