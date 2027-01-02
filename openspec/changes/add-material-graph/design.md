# Design

## Context

Décisions : [ADR-0658](../../../docs/decisions/0658-a-project-file-can-define-a-material-type.md) (réglages) et [ADR-0659](../../../docs/decisions/0659-a-material-graph-fills-an-engine-template.md) (graphe). Les faits cités sont dans `proposal.md`.

## Goals / Non-Goals

**Goals** : une surface sans C# ; une variante sans compilation ; un `.fx` lisible ; rien de changé pour les matériaux existants ; aucune allocation par image.

**Non-Goals** : un langage de nœuds général, un second modèle éclairé, un second système pour les particules.

## Decisions

### D1. L'étape 0 et son critère d'arrêt

On écrit le gabarit et on le remplit à la main avec l'équivalent d'`UnlitTexture`, puis avec une surface lourde : le bouclier plus deux bruits, environ 30 nœuds.

| Mesure | Comment | Passe | Arrêt |
| --- | --- | --- | --- |
| Temps de compilation de la surface lourde | `ProjectEffectCache.Compile`, 10 fois après une passe de chauffe, machine au repos, médiane et maximum | médiane ≤ 5 s et maximum ≤ 10 s | au-delà |
| Instructions de pixel, surface équivalente | lignes de calcul du GLSL compilé, même compteur des deux côtés | ≤ `Unlit_Textured` + 10 % | au-delà, ou compteur qui varie d'une compilation à l'autre |
| Instructions de pixel, surface lourde | idem | ≤ 384, soit 75 % des 512 garanties par `ps_3_0` | au-delà |
| Image | dessin d'un même modèle par les deux shaders, lecture des pixels | 0 pixel différent | 1 pixel |

L'image est comparée dans chaque cas que le gabarit prend en charge : texture, sans texture, teinte et alpha, test alpha, brouillard, pipeline HDR, déformation de profondeur, UV déplacés et repliés, occlusion de caméra. Le groupe teinté a sa propre règle (D5) et n'est comparé qu'avec une teinte blanche.

Un arrêt met 0.2 en ⚠️, écrit les chiffres dans les points ouverts et pose la question. Aucune autre tâche ne part, étape 1 comprise, même si elle resterait utile : c'est à l'auteur de le dire.

Une médiane de 1,5 s au plus autorise l'Apply automatique (D9). Entre les deux, seul le bouton existe.

### D2. Le fichier `.matdef`

```json
{
  "version": 1,
  "name": "Energy shield",
  "shader_asset_id": "…",
  "surface": "Transparent",
  "two_sided": false,
  "parameters": [
    { "key": "color", "name": "Shield color", "type": "Color", "shader_parameter": "P_color", "default": { "r": 64, "g": 160, "b": 255, "a": 255 } },
    { "key": "power", "name": "Edge width", "type": "Float", "shader_parameter": "P_power", "default": 3, "min": 0.5, "max": 8 },
    { "key": "pattern", "name": "Pattern", "type": "Texture", "shader_parameter": "P_pattern", "empty_texture": "White" }
  ]
}
```

- Types admis : `Float`, `Boolean`, `Color`, `Vector2`, `Vector3`, `Vector4`, `Texture`. Les valeurs s'écrivent comme dans un `.material`.
- `key` ne change jamais, `name` est libre : renommer un réglage ne perd aucune valeur.
- `surface` et `two_sided` sont facultatifs. Présents, ils fixent la file, le mélange, la profondeur et les faces de **tous** les matériaux de ce type : le changer dans le graphe suffit. Absents, le `.material` décide, comme aujourd'hui.
- Une version plus récente, une clé en double, un type inconnu ou un nom réservé au moteur (`World`, `FogColor`…) sont refusés, avec le fichier et le champ.
- Zéro réglage est permis. `MaterialDefinition` l'interdit aujourd'hui : la règle reste pour les types intégrés.

### D3. Le `.material` ne change pas de format

`definition_id` vaut un nom court pour un type intégré, ou l'identifiant d'asset d'un `.matdef`. Le registre charge le `.matdef` à la première demande par le catalogue, le garde, et l'oublie quand le fichier ou le projet change. Les types de projet n'entrent pas dans l'index par classe C# : la règle « une classe, un type » reste vraie pour le code.

Pour un type de projet seulement, une clé inconnue ou une valeur du mauvais type est ignorée avec un avertissement, et la valeur par défaut s'applique. Elle disparaît au prochain enregistrement du matériau. Une valeur du bon type mais hors des bornes est ramenée à la borne la plus proche, avec un avertissement, y compris en valeur par objet (décision de l'auteur, 2027-01-02). Les types intégrés restent stricts.

Le shader vient du `.matdef` ; un `shader_asset_id` non vide dans le `.material` l'emporte, comme aujourd'hui. L'héritage d'un parent marche entre matériaux du même type.

Un moteur plus ancien ne lit pas un `.material` d'un type de projet : il le signale comme un type inconnu.

### D4. Un gabarit, plusieurs hôtes

Le gabarit sépare deux morceaux :

- **La surface** : `SurfaceOutput EvaluateSurface(SurfaceInput input)`, seule partie écrite par le graphe. `SurfaceInput` contient `Uv`, `VertexColor`, `PositionWS`, `NormalWS`, `ViewDirectionWS`, `Time`. `SurfaceOutput` contient `Color`, `Emissive`, `Opacity`, `OpacityMask`.
- **L'hôte** : sommets, brouillard, couleurs, techniques. Il remplit `SurfaceInput`. Le seul hôte livré est `static_mesh`.

Pour les particules, un futur changement ajoutera un hôte `particle` au **même** gabarit : mêmes nœuds, même `.materialgraph`, même `.matdef`. Le module `draw` d'`add-particle-module-stack` recevra alors une référence de matériau. La pile dit comment une particule vit, le graphe dit à quoi elle ressemble. Aucun nœud ne doit donc lire une donnée propre à l'hôte en dehors de `SurfaceInput` : un test le garde.

Le gabarit et les fichiers communs (`Macros.fxh`, `Fog.fxh`…) sont des ressources embarquées dans `CasaEngine.EditorServices`, liées aux fichiers de `CasaEngine/Content/Shaders` : une seule source.

### D5. Ce que fait le gabarit Unlit

- Les calculs du graphe se font en couleurs d'affichage, comme `UnlitTexture.fx`. Le gabarit décode à la fin (`ColorPipeline.fxh`). Une émission au-dessus de 1 suit la loi d'ADR-0397 : la teinte est décodée, l'intensité reste un facteur.
- Sortie : `Color + Emissive`, puis brouillard. En Additive, le brouillard mène vers le noir.
- Masked découpe sous 0,5 sur `OpacityMask × Alpha`, comme `UnlitTexture.fx`, qui multiplie par `Alpha` avant de couper. Baisser `Alpha` sur un matériau Masked ne le rend donc pas transparent : il se troue, et disparaît quand le produit passe sous 0,5. Transparent utilise `NonPremultiplied`. Transparent et Additive lisent la profondeur sans l'écrire.
- **Groupe teinté** (ADR-0436) : le moteur teinte le facteur de couleur, pas la texture. Un graphe n'a pas de facteur séparé. Règle : `Color × lerp(1, teinte, quantité)`. Elle est identique à `UnlitTexture` quand la teinte du matériau est blanche, et différente sinon. Limite documentée.
- Techniques : le nom canonique du mode (`Opaque`, `AlphaTest` ou `Transparent`), plus la variante `_VertexColor` si le nœud Vertex Color sert. Donc **un ou deux programmes par graphe**.
- `Time` est `World.ScaledTime` converti en `float`. Dans l'éditeur hors Play, il est figé dans le monde, comme le défilement des UV. L'aperçu de matériau ne fait pas avancer son monde aujourd'hui (`PreviewWorldDriver.cs:17`, mode `Manual`) : il le fera pour ces matériaux (tâche 1.4). Après dix heures de jeu, sa précision est d'environ 4 ms.

### D6. Une classe pour tous les types de projet

`ParameterMaterial` dérive de `MaterialBase`. Elle garde ses valeurs dans des tableaux typés et envoie **toutes** ses valeurs à chaque dessin, car le shader est partagé entre matériaux. Une texture vide est remplacée par une image blanche ou noire d'un pixel.

Le filtrage de chaque texture est écrit dans le `.fx` (`sampler_state`). Après un tel dessin, `RenderStateCache` oublie le filtrage qu'il croyait en place, sinon le matériau suivant garderait celui du graphe.

Les valeurs propres à un objet (`MaterialInstanceData`) passent pour tous les réglages sauf les textures, par une correspondance générale. Aucun des réglages ne change le mode de surface.

### D7. Le fichier `.materialgraph`

```json
{
  "version": 1,
  "shader_asset_id": "…", "definition_asset_id": "…",
  "surface": "Masked", "two_sided": false,
  "nodes": [ { "id": "…", "type": "step", "position": [320, 80], "inputs": { "edge": 0.5 } } ],
  "links": [ { "from": "…", "output": "value", "to": "…", "input": "value" } ],
  "comments": []
}
```

- Un type de nœud et un port s'écrivent par un nom stable (`step`, `edge`), jamais par leur titre ni leur rang. Ce n'est pas le JSON de MGUI.
- Un nœud de réglage porte `key`, `name`, `default`, `min`, `max`.
- Ordre d'écriture fixe, nombres en culture invariante : deux enregistrements donnent les mêmes octets.
- Un type de nœud inconnu ou une version plus récente : le fichier s'ouvre en lecture seule avec le message, et rien n'est réécrit.
- Les deux fichiers produits sont cités par identifiant : renommer ou déplacer un des trois ne casse rien.

**Les 20 types** : `uv`, `time`, `vertex_color`, `world_position`, `fresnel` ; `number`, `color`, `texture` ; `panner`, `noise` ; `add`, `subtract`, `multiply`, `lerp`, `invert`, `saturate`, `step`, `smoothstep` ; `split`, `combine`. Le nœud final `surface` est toujours là, une fois, et n'est pas compté.

Un nombre branché sur un vecteur ou une couleur est recopié sur ses composantes, alpha compris. Tout autre changement de taille est refusé : il faut `split`.

### D8. Traduire et écrire

Le générateur suit l'ordre des dépendances, puis l'ordre des identifiants à égalité. Un nœud qui n'atteint pas `surface` n'est pas écrit, et l'éditeur le grise. Chaque nœud donne une ligne nommée, précédée d'un commentaire avec son titre. Il retient quelles lignes viennent de quel nœud.

Le `.fx` recopie le gabarit et ses fichiers communs. Il se suffit : le cache d'ADR-0297 reste juste, et un moteur mis à jour ne le casse pas. Son en-tête porte la version du gabarit, l'empreinte du graphe (sans positions ni commentaires) et celle du reste du fichier.

**Save** compile d'abord, hors du fil du jeu :

| Cas | Graphe | `.fx` et `.matdef` |
| --- | --- | --- |
| Valide | écrit | écrits si leur contenu change |
| Erreur dans le graphe ou la compilation | écrit, le travail n'est pas perdu | les derniers valides restent ; avertissement |
| `.fx` ou `.matdef` modifié à la main | écrit | gardés ; l'éditeur demande avant d'écraser |

Git ne reçoit donc jamais un `.fx` généré qui ne compile pas, et déplacer une boîte ne change pas le `.fx`.

Un gabarit plus récent ne réécrit rien à l'ouverture d'un projet : les anciens `.fx` marchent toujours. Un message donne le nombre de graphes concernés, et **Tools > Regenerate material graphs** les réécrit.

### D9. Aperçu et erreurs

- Un réglage changé se voit à l'image suivante, sans compilation.
- **Apply** compile le graphe en cours dans `.cache/material-graphs/` et ne touche qu'à l'aperçu. Save seul atteint le monde et les fichiers du projet. Apply automatique après une pause : seulement si l'étape 0 le permet, et désactivable.
- Sphère, cube et plan deviennent sélectionnables. Ils existent dans `MaterialPreviewViewport` sans commande.
- Une erreur de graphe se voit sans compiler. Une erreur de compilation est rapportée à la ligne, puis au nœud. Une erreur hors de la zone du graphe est dite « défaut du gabarit ». L'aperçu garde le dernier shader valide.

### D10. Limites

| Mesure | Avertit | Bloque |
| --- | --- | --- |
| Textures (nœuds `texture` distincts) | au-delà de 6 | au-delà de 16 |
| Instructions de pixel ajoutées par le graphe | au-delà de 128 | non |
| Réglages | au-delà de 16 | non |

« Bloque » veut dire : ni Apply ni génération ; le graphe s'enregistre. Si le compilateur refuse, c'est une erreur ordinaire. Le nombre affiché est celui du GLSL compilé, moins celui du gabarit vide. Il n'est pas une durée.

### D11. Annulation

`GraphDocument` est le seul modèle pendant l'édition. MGUI reçoit une pile de commandes remplaçable ; l'éditeur y branche `EditorHistoryStack`. Ctrl+Z, le menu et `history.undo` agissent donc sur la même pile. Un geste est une entrée. Remplacer un fil branché est une seule entrée. Ajouts à MGUI, génériques :

1. règle de compatibilité des types fournie par l'hôte ;
2. pile de commandes fournie par l'hôte ;
3. remplacement du fil d'une entrée simple, sur option ;
4. commande annulable pour changer une propriété de nœud.

### D12. Essai de `MGGraphView`

Avant de s'appuyer dessus (tâche 0.3) : relecture du code et essai dans un panneau de l'éditeur, avec 30 puis 60 nœuds. Mesures : 0 octet alloué par image au repos, au plus 2 ms de processeur par image pour le panneau à 30 nœuds et 4 ms à 60 (relevé par l'auteur le 2027-01-02), zoom, tirage de fil, palette et raccourcis sans prendre ceux de l'éditeur. Un défaut localisé devient une tâche avant 3.2. Un défaut de conception bloque l'étape 3, pas les étapes 1 et 2.

### D13. Ombres jusqu'à l'étape 4

Un matériau de type projet projette l'ombre pleine de son modèle, et s'inscrit plein dans la profondeur du SSAO, même troué. C'est annoncé à trois endroits : un avertissement sur le nœud `surface` quand `Opacity Mask` est branché, la documentation, et l'exemple. Le contournement est `cast_shadows` à `false` dans le `.material`. La création d'un matériau Transparent ou Additive l'écrit déjà à `false`.

### D14. Publication

`.matdef` est livré. `.materialgraph` est une source : ni livré, ni gardé dans le catalogue publié. Le `.fx` est compilé comme aujourd'hui. Les deux extensions sont déclarées comme textes dans l'index des dépendances : supprimer un `.matdef` utilisé prévient donc.

### D15. Commande à distance

- `material.create` accepte l'identifiant ou le fichier d'un `.matdef` comme `definition`. `material.get` et `material.set_property` marchent sans changement. `material.set_render_states` refuse la file, le mélange et la profondeur quand le `.matdef` a un `surface`, les faces quand il a un `two_sided`, et dit où les changer.
- Nouvelles commandes : `material_graph.create`, `.get`, `.add_node`, `.remove_node`, `.connect`, `.disconnect`, `.set_value`, `.apply`, `.save`. `.get` rend aussi erreurs et coût. Chaque modification est une entrée d'annulation.

## Risks / Trade-offs

- **Deux fichiers générés à suivre dans git** → contenu stable, écrit seulement s'il change ; un conflit se règle en reprenant le graphe puis en régénérant.
- **Le gabarit et `UnlitTexture.fx` divergent** → le test d'image de l'étape 0 reste dans la suite.
- **Un réglage fuit d'un matériau à l'autre** → test de deux matériaux dessinés l'un après l'autre dans les deux ordres.
- **Un shader du projet règle son filtrage** : défaut possible dès aujourd'hui avec un `.fx` écrit à la main ; corrigé en 1.2.
- **Un `.vfx` qui joue un modèle** remplace son matériau par le sien (`StaticEffectMaterial`) : le graphe n'y est pas vu. Limite documentée.
- **Commit MGUI** : il reste local tant que l'auteur ne pousse pas le sous-module, comme pour les chantiers précédents.

## Migration Plan

Rien à migrer. Retirer un graphe laisse son `.fx` et son `.matdef`, qui marchent seuls. Abandonner après l'étape 1 ou 2 ne laisse aucun code mort : le gabarit de l'étape 0 est alors retiré avec son test, par un commit, si l'auteur le demande.

## Open Questions

Aucune. Les réponses de l'auteur sont dans `tasks.md`, « Décisions de l'auteur ».
