# Design

## Context

Les faits sont dans `proposal.md`. En bref : les lumières et l'ambiant sont choisis une fois par vue et envoyés une fois par shader ; rien ne permet à deux modèles d'un même monde d'en recevoir de différents.

## Comment font les moteurs modernes

Pages officielles lues le 2027-01-01.

### Les lumières directes

| Moteur | Réglage | Défaut | Règle |
|---|---|---|---|
| **Unity** (URP) | « Rendering Layers » sur la lumière, « Rendering Layer Mask » sur le `Renderer` | non précisé dans les pages lues | une couche commune suffit ([introduction](https://docs.unity3d.com/6000.0/Documentation/Manual/urp/features/rendering-layers-introduction.html)) |
| **Unreal** | « Lighting Channels », 3 canaux | canal 0 pour les lumières et les acteurs | un canal commun suffit ([Using Lighting Channels](https://dev.epicgames.com/documentation/en-us/unreal-engine/using-lighting-channels-in-unreal-engine)) |
| **Godot** | `Light3D.light_cull_mask` contre `VisualInstance3D.layers` | lumière : toutes ; modèle : couche 1 | « The light will affect objects in the selected layers » ([Light3D](https://docs.godotengine.org/en/stable/classes/class_light3d.html)) |

- Unreal : « By default, Directional Lights, Spot Lights, Point Lights, Rect Lights, and all Actors that can be affected by lights […] have Lighting Channel 0 enabled. »
- Unity sur le coût : « Keep the Rendering Layer count as small as possible. » Et sur le nombre, en HDRP : « A Renderer can support up to 32 rendering layers, but all HDRP effects using Rendering Layers only support the first 16 layers » ([HDRP](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@17.0/manual/Rendering-Layers.html)).

### Les ombres

- **Godot** : « objects disabled via this cull mask will still cast shadows » ; un réglage séparé, `shadow_caster_mask`, choisit qui projette ([Lights and shadows](https://docs.godotengine.org/en/stable/tutorials/3d/lights_and_shadows.html)).
- **Unity** : un modèle hors des couches d'une lumière ne projette pas son ombre, sauf avec « Custom Shadow Layers » ([Rendering Layers](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@14.0/manual/features/rendering-layers.html)).
- **Unreal** : les canaux valent pour « direct lighting, and dynamic lighting and shadowing » ([Light Properties](https://dev.epicgames.com/documentation/unreal-engine/light-properties-in-unreal-engine)).

### L'ambiant

Aucune des pages lues ne filtre l'ambiant par les couches des lumières :

- **Unreal** : « Lighting Channels […] Not available on Sky Lights » (même page), et le Sky Light est la lumière ambiante.
- **Unity** : l'ambiant arrive par les sondes, réglées **par `Renderer`** : `Off`, « The Scene's ambient probe is provided to the shader » ; `CustomProvided`, « The light probe shader uniform values are extracted from the material property block set on the renderer » ([LightProbeUsage](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Rendering.LightProbeUsage.html)). C'est un ambiant propre au modèle.
- **Godot** : l'ambiant vient de l'`Environment`. Un matériau peut le refuser, `disable_ambient_light` : « the object receives no ambient light » ([BaseMaterial3D](https://docs.godotengine.org/en/stable/classes/class_basematerial3d.html)). Une `ReflectionProbe` peut le remplacer dans son volume ([ReflectionProbe](https://docs.godotengine.org/en/stable/classes/class_reflectionprobe.html)).

Conclusion : des couches pour les lumières directes, et un réglage **sur le modèle** pour l'ambiant.

## Goals / Non-Goals

**Goals**

- Des modèles d'un même monde reçoivent des lumières et un ambiant différents, réglés dans l'inspecteur, sans code de jeu.
- Un monde existant donne la même image au bit près, avec les mêmes envois au GPU.
- Aucun changement de shader, aucune allocation par image une fois les masques rencontrés.

**Non-Goals**

- Un éclairage différé ou groupé, plus de 8 lumières par type sur un même modèle.

## Decisions

### 1. Un masque de 16 couches, le même type des deux côtés

`[Flags] enum LightingLayers : uint`, de `Layer1` à `Layer16`, avec `None`, `Default` (= `Layer1`) et `All`. `LightComponent.LightingLayers` et `PrimitiveComponent.LightingLayers` valent `Default`.

- La lumière atteint le modèle quand `(lumière & modèle) != 0`.
- Défaut sur une couche des deux côtés, comme Unreal : isoler un modèle demande de changer ce modèle et sa lumière, sans toucher au soleil. Avec le défaut de Godot, il faudrait aussi restreindre chaque lumière existante.
- `None` sur un modèle : aucune lumière directe, l'ambiant reste.
- 16 couches : assez pour un monde où chaque personnage important a sa lumière, et lisible en deux rangées de cases. Le type garde 32 bits : en ajouter ne changera pas le format.

### 2. Les lumières sont choisies par masque

- La collecte garde les candidates d'une vue dans l'ordre et avec les scores d'aujourd'hui, jusqu'à 64 par type (au-delà, une seule note dans le journal).
- Pour un masque, le contexte retient les 8 premières directionnelles et les 8 meilleures ponctuelles et spots **parmi celles qui l'atteignent**.
- Le résultat est un `LightingContext` ordinaire, posé dans `RenderContext.Lighting` avant le choix de la technique. `ForwardLightBinder` et `LitDiffuseMaterial` le lisent sans rien savoir des couches.
- Les tableaux publics du contexte d'une vue restent ceux du masque par défaut.
- Un résultat est calculé une fois par masque et par vue, puis réutilisé. Les objets sont gardés d'une image à l'autre.

Pourquoi pas dans le shader : tester un masque par lumière et par pixel coûte à tout le monde, change trois shaders, et garde le plafond de 8 par vue.

### 3. La clé du cache d'envoi

`ShaderBindCache` renvoie les constantes quand le shader, le contexte de lumières choisi **ou** l'ambiant propre change. Avec un seul masque et aucun ambiant propre, la clé se réduit au shader : mêmes envois qu'aujourd'hui.

### 4. Ambiant propre au modèle

`PrimitiveComponent` reçoit une couleur d'affichage optionnelle, `AmbientOverride`. Quand elle est là, l'envoi place :

- `AmbientColor` et `EnvironmentAmbientColor` à cette couleur, décodée en pipeline linéaire ;
- `UseFlatAmbientSource` à 1.

Le modèle ne lit donc plus ni l'ambiant du monde, ni son intensité, ni la lumière diffuse de la carte d'environnement. Les reflets, l'occlusion et l'`ambient_color` du matériau agissent comme avant : un matériau `lit-diffuse` dont l'`ambient_color` est noir, son défaut, ne montre pas plus cet ambiant que celui du monde. Noir veut dire « aucun ambiant ».

### 5. L'ombre

- La lumière à ombre de la vue est la première directionnelle candidate qui projette, quelle que soit sa couche.
- Son rang est retraduit dans la liste de chaque masque. Si elle n'atteint pas le modèle, il ne reçoit pas d'ombre.
- **Qui projette ne change pas** (règle de Godot) : un personnage hors de la couche du soleil garde son ombre au sol. `cast_shadows` suffit pour la couper.

### 6. Format

| Clé | Où | Valeur | Absente |
|---|---|---|---|
| `lighting_layers` | lumière, modèle statique, modèle à squelette | noms séparés par des virgules, `"Layer1, Layer3"`, comme `layer_mask` de la navigation | `Default` |
| `ambient_override` | modèle statique, modèle à squelette | couleur | ambiant du monde |

Les clés sont écrites seulement hors défaut : un monde réenregistré sans réglage est identique. Une valeur illisible donne un avertissement et le défaut.

### 7. Éditeur

- Un éditeur de valeur « couches » : la ligne montre un résumé (`Default`, `1, 3`, `None`, `All`) et ouvre 16 cases à cocher. Une modification est une entrée de l'historique.
- Il est enregistré à côté des autres éditeurs de valeur du projet (`EditorInspectorOptions`), pour le seul type `LightingLayers`.
- L'ambiant propre : une case, et la couleur quand elle est cochée.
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

- **Monde sans réglage** : une comparaison de masque et d'ambiant par dessin, les mêmes envois.
- **Avec des masques** : un envoi des constantes de lumière à chaque changement de masque entre deux dessins, soit une centaine d'appels `SetParameter` d'après `ForwardLightBinder.Bind`. Au pire, un par partie de modèle. Un choix de lumières par masque et par vue : au plus 3 × 64 candidates.
- **GPU** : par modèle, au plus autant de lumières qu'aujourd'hui.
- Mémoire : un `LightingContext` par masque rencontré.

Rien n'est encore mesuré : la tâche 1.4 mesure 1, 8 et 16 masques sur 100 modèles. L'ordre des dessins n'est pas changé pour regrouper les masques ; ce sera une suite si la mesure le demande.

## Tests prévus

- **Choix** (sans carte graphique) : masques disjoints, communs, `None`, `All` ; plus de 8 directionnelles réparties sur plusieurs couches, chacune complète ; ordre et scores conservés pour le masque par défaut ; plafond des candidates ; structures créées sans masque ; aucune allocation au deuxième passage.
- **Pixels**, écrits d'abord et rouges : deux modèles côte à côte, deux lumières, deux couches ; en statique et à squelette, Blinn-Phong et PBR, `Legacy` et `LinearHdr`, avec et sans carte d'environnement ; ambiant propre coloré et noir, reflets inchangés.
- **Cache** : deux modèles de même shader et de masques différents, dans les deux ordres ; retour au défaut après un masque.
- **Ombre** : modèle hors de la couche du soleil, sans ombre reçue et avec ombre projetée ; lumière à ombre au-delà du huitième rang ; mode `MultiplyLitColor`.
- **Autres chemins** : couche d'arrière-plan, file translucide, `NearestLayer`, captures, objets hors champ qui projettent.
- **Format** : clés absentes, aller-retour, monde sans réglage réenregistré à l'identique, copie d'un composant, parties d'un modèle statique.
- **Éditeur** : cases, résumé, annuler et rétablir.
- **Non-régression** : image des démos et exemples existants identique, même nombre d'envois.

## Risks / Trade-offs

- **Un oubli de chemin** : un moteur de rendu qui n'envoie pas le masque retomberait sur `Default`. Le modèle resterait éclairé, pas noir ; les tests couvrent chaque chemin.
- **Monde de plus de 8 directionnelles** : la lumière à ombre peut maintenant être au-delà du huitième rang. L'image par défaut ne change pas, mais la carte d'ombre est alors calculée.
- **Une seule lumière à ombre par vue** : un modèle éclairé par sa propre directionnelle n'en reçoit pas d'ombre.

## Open Questions

- **O1. L'ambiant.** Recommandation : un remplacement par modèle (option A).
- **O2. Le nombre de couches.** Recommandation : 16. Unreal en a 3, Unity HDRP en utilise 16, le masque de Godot a 32 bits.
- **O3. L'ombre projetée.** Recommandation : inchangée, `cast_shadows` décide. L'autre choix, celui d'Unity : un modèle ne projette que pour les lumières de ses couches.
