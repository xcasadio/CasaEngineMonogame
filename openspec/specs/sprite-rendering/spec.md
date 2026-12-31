# sprite-rendering Specification

## Purpose

Décrire le composant `StaticSpriteComponent` (champs JSON, valeurs par défaut, ordre de dessin), les modes de fusion `SpriteBlendMode` et les modes de semi-transparence PSX portés par les sprites. Ce document décrit le comportement existant du rendu de sprites de CasaEngine.

## Requirements

### Requirement: Champs JSON du composant StaticSpriteComponent

Le moteur SHALL lire sur le nœud du composant les clés `spriteDataName` (nom d'un `.sprite` du catalogue ; absente, vide ou `"null"` = aucun sprite), `color` (objet `{r, g, b, a}`, entiers de 0 à 255, blanc par défaut), `blend_mode` (`Opaque` par défaut), `draw_order` (entier, 0 par défaut), `translucent` (booléen, false par défaut), `color_scale` (nombre de 0 à 2, 1 par défaut) et `screen_texel_snap` (booléen, false par défaut).

Source : `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs:395`, `docs/engine/static-sprite-component.md`

#### Scenario: Clés absentes

- **WHEN** le nœud ne contient que `spriteDataName`
- **THEN** le sprite est blanc, en mode `Opaque`, d'ordre 0, non translucide, à l'échelle de couleur 1

#### Scenario: Nom de sprite nul

- **WHEN** `spriteDataName` vaut `"null"`
- **THEN** le composant n'a aucun sprite

### Requirement: Champs mal formés refusés

Le moteur SHALL faire échouer le chargement du composant par une `InvalidDataException` nommant le champ et la valeur lorsque `color` manque l'une de ses quatre clés ou sort de 0..255, que `blend_mode` n'est pas un nom exact de l'énumération, que `draw_order` n'est pas un entier JSON, que `translucent` ou `screen_texel_snap` n'est pas un booléen JSON, ou que `color_scale` n'est pas un nombre de 0 à 2 ; aucune valeur par défaut silencieuse ne remplace la valeur erronée.

Source : `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs:395`, `docs/engine/static-sprite-component.md`

#### Scenario: Échelle de couleur hors plage

- **WHEN** `color_scale` vaut 3
- **THEN** le chargement lève une `InvalidDataException` citant `color_scale`

#### Scenario: Mode de fusion inconnu

- **WHEN** `blend_mode` vaut `"additive"` (casse différente de `Additive`)
- **THEN** le chargement échoue au lieu d'utiliser `Opaque`

### Requirement: Résolution du nom de sprite

Le moteur SHALL conserver seulement le nom `spriteDataName` au chargement et le résoudre par le catalogue d'assets à l'initialisation avec le monde ; un nom absent du catalogue lève une `InvalidDataException` nommant le sprite.

Source : `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs:159`, `docs/engine/static-sprite-component.md`

#### Scenario: Sprite hors catalogue

- **WHEN** `spriteDataName` désigne un sprite absent du catalogue
- **THEN** l'initialisation du composant lève une `InvalidDataException` nommant ce sprite

### Requirement: Valeurs de SpriteBlendMode

Le moteur SHALL proposer exactement quatre modes de fusion de sprite : `Opaque` (0, état opaque fixe, défaut), `AlphaBlend` (1, non prémultiplié : SourceAlpha / InverseSourceAlpha), `Additive` (2, `dst' = dst + src` saturé) et `Subtractive` (3, `dst' = dst − src` saturé à zéro, par `ReverseSubtract`).

Source : `CasaEngine/Framework/Rendering/Depth/SpriteBlendMode.cs`

#### Scenario: Mode soustractif

- **WHEN** un sprite est dessiné en mode `Subtractive`
- **THEN** la couleur de destination est diminuée de la couleur source, par canal, sans descendre sous zéro

### Requirement: Un mode de fusion s'applique au sprite entier

Le moteur SHALL appliquer un `blend_mode` autre que `Opaque` à tout le sprite, et SHALL ne pas lier ce champ à la semi-transparence par texel `SpriteData.PsxSemiTransparency`, qui est un chemin séparé ; `Opaque` conserve le chemin de dessin simple avec `Color` comme teinte.

Source : `docs/engine/static-sprite-component.md`, `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs:372`

#### Scenario: Sprite additif

- **WHEN** un sprite a `blend_mode` `Additive`
- **THEN** tous ses pixels sont fusionnés additivement

### Requirement: Ordre de dessin à profondeur égale

Le moteur SHALL, pour deux sprites sans clé de tri, dessiner d'abord celui de Z monde le plus grand, puis à Z égal celui de `draw_order` le plus petit (le dernier dessiné est au-dessus), puis à `draw_order` égal celui de plus petit rang de soumission dans la frame ; un sprite avec un `DepthSortable2DComponent` est comparé par sa clé de tri et son `draw_order` n'a alors aucun effet.

Source : `docs/engine/static-sprite-component.md`, `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs:372`

#### Scenario: Deux sprites au même Z

- **WHEN** deux sprites sans clé de tri ont le même Z et des `draw_order` 0 et 1
- **THEN** celui de `draw_order` 1 est dessiné après et apparaît au-dessus

### Requirement: Sprites translucides

Le moteur SHALL, pour un sprite `translucent` à true sans clé de tri, le dessiner après tous les autres sprites sans clé de tri (parmi les translucides, le plus petit Z d'abord, puis le plus petit `draw_order`, puis la plus ancienne soumission), avec test de profondeur `LessEqual` et sans écriture de profondeur ; l'indicateur n'a aucun effet sur un sprite trié par clé.

Source : `docs/engine/static-sprite-component.md`, `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs:380`

#### Scenario: Sprite translucide devant un autre

- **WHEN** un sprite translucide et un sprite opaque sans clé de tri sont soumis
- **THEN** le translucide est dessiné après l'opaque et n'écrit pas la profondeur

### Requirement: Échelle de couleur

Le moteur SHALL transmettre au shader la couleur `(r·s, g·s, b·s, a)` où `s` est `color_scale` (de 0 à 2 inclus, l'alpha n'étant pas mis à l'échelle), de sorte que `s` supérieur à 1 éclaircisse la texture ; le setter `ColorScale` SHALL lever une `ArgumentOutOfRangeException` hors de 0..2 ou pour NaN.

Source : `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs:93`, `docs/engine/static-sprite-component.md`

#### Scenario: Éclaircissement

- **WHEN** `color` est blanc et `color_scale` vaut 1,5
- **THEN** la texture est dessinée 1,5 fois plus claire, chaque canal étant borné à 1 par la cible de rendu

#### Scenario: Valeur NaN

- **WHEN** le code affecte NaN à `ColorScale`
- **THEN** une `ArgumentOutOfRangeException` est levée

### Requirement: Visibilité et mouvement pilotés

Le moteur SHALL lire sur le nœud d'entité la clé `is_visible` (booléen, true si absente) qui, à false, supprime le `Draw` de l'entité ; le composant SHALL exposer `StartMove(target, speed)`, `StartTint(color, duration)`, `StopMove()`, `StopTint()` et `StopMotionAndTint()`, avancés par `Update` avec le temps reçu, et dont l'état reste sur le composant si la cutscène qui les a lancés s'arrête.

Source : `docs/engine/static-sprite-component.md`, `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs:212`

#### Scenario: Entité masquée au départ

- **WHEN** une entité porte `"is_visible": false`
- **THEN** elle n'est pas dessinée jusqu'à ce qu'une action de cutscène la montre

#### Scenario: Vitesse invalide

- **WHEN** `StartMove` reçoit une vitesse inférieure ou égale à 0
- **THEN** une `ArgumentOutOfRangeException` est levée

### Requirement: Modes de semi-transparence PSX

Le moteur SHALL porter sur `SpriteData.PsxSemiTransparency` l'un des modes `None` (défaut), `Mode0`, `Mode1`, `Mode2`, `Mode3`, écrit dans le `.sprite` par la clé `psx_semi_transparency` par son nom et seulement s'il n'est pas `None` ; une clé absente se lit `None`, et un nom inconnu est journalisé et lu `None`.

Source : `CasaEngine/Framework/Assets/Sprites/SpritePsxSemiTransparency.cs`, `CasaEngine/Framework/Assets/Sprites/SpriteData.cs:32`, `docs/engine/sprite-psx-semi-transparency.md`

#### Scenario: Nom de mode inconnu

- **WHEN** `psx_semi_transparency` vaut `"Mode9"`
- **THEN** le sprite est lu avec le mode `None` et l'anomalie est journalisée

### Requirement: Formules des modes PSX

Le moteur SHALL mélanger les texels semi-transparents (STP, alpha 128) selon le mode : `Mode0` donne `0.5 * back + 0.5 * front`, `Mode1` donne `back + front` saturé, `Mode2` donne `back - front` saturé à zéro, et `Mode3` donne `back + front / 4`, par un mélange additif avec la couleur (64, 64, 64) qui remplace la couleur du composant.

Source : `CasaEngine/Framework/Assets/Sprites/SpritePsxSemiTransparency.cs`, `docs/engine/sprite-psx-semi-transparency.md`

#### Scenario: Mode3

- **WHEN** un texel STP est dessiné avec `Mode3`
- **THEN** le résultat vaut la destination plus le quart de la source

### Requirement: Dessin en deux entrées avec fenêtre d'alpha

Le moteur SHALL, pour une partie animée portant un mode PSX et passant par le chemin trié (entité avec `DepthSortable2DComponent`), la mettre en file en deux entrées de même clé de tri sur deux fenêtres disjointes de l'alpha brut du texel (`AlphaWindow`, fenêtre `(min ; max]`) : texels opaques sur `(0.75 ; 1]` avec l'état opaque, texels STP sur `(0.25 ; 0.75]` avec l'état de fusion du mode ; une partie sans mode reste une seule entrée sur la fenêtre neutre `(-1 ; 2]` ; le dédoublement ne dépend que du mode PSX, jamais de `SpriteBlendMode`.

Source : `docs/engine/sprite-psx-semi-transparency.md`

#### Scenario: Partie avec Mode1

- **WHEN** une partie animée à `Mode1` est dessinée par le chemin trié
- **THEN** deux entrées de même clé sont mises en file, l'une pour les texels opaques, l'autre pour les texels STP

#### Scenario: Entité sans DepthSortable2DComponent

- **WHEN** l'entité n'a pas de `DepthSortable2DComponent`
- **THEN** le chemin par `zOrder` reste opaque et ne dédouble pas l'entrée

### Requirement: Couches d'arrière-plan et quadrilatères libres

Le moteur SHALL accepter un champ `PsxSemiTransparency` (défaut `None`) sur les définitions de couches défilantes et cellulaires, qui, hors `None`, met en file les deux mêmes entrées et ignore le `Blend` de la couche, et SHALL fournir `SpriteRendererComponent.DrawPsxQuad` pour dessiner un quadrilatère PS1 de quatre sommets libres (dans l'ordre haut-gauche, haut-droit, bas-gauche, bas-droit, unités en pixels PS1, y vers le haut) découpé selon la diagonale haut-droit / bas-gauche et dessiné sans élimination de faces.

Source : `docs/engine/sprite-psx-semi-transparency.md`

#### Scenario: Couche avec mode

- **WHEN** une couche défilante porte un mode différent de `None`
- **THEN** chaque quad de couverture est mis en file en deux entrées et le `Blend` de la couche est ignoré

### Requirement: Limites de la semi-transparence PSX

Le moteur SHALL appliquer les formules PSX sur des couleurs 8 bits et non sur l'arithmétique 5 bits du matériel, et `Mode0` SHALL réécrire l'alpha du tampon d'affichage (191 au lieu de 255).

Source : `docs/engine/sprite-psx-semi-transparency.md`

#### Scenario: Capture en PNG

- **WHEN** une capture en processus est enregistrée en PNG après un dessin en `Mode0`
- **THEN** les pixels concernés y apparaissent translucides

### Requirement: Grille de texels sous une attache d'os

La grille de texels d'écran d'un sprite placé sous une attache d'os SHALL être calculée à l'endroit où le sprite est dessiné, os et règle du monde de l'attache compris.

Source : `CasaEngine/Framework/Rendering/ScreenTexelGrid.cs`

#### Scenario: Os déplacé

- **WHEN** un sprite avec le calage sur les texels d'écran est tenu par un os déplacé et tourné, et reste parallèle à l'écran
- **THEN** sa grille est celle de sa matrice monde

#### Scenario: Attache dans le repère du monde

- **WHEN** l'attache prend sa rotation et son échelle dans le repère du monde sous un modèle tourné et réduit
- **THEN** la grille est celle de la matrice monde du sprite

#### Scenario: Sprite sans attache

- **WHEN** aucun parent du sprite n'est une attache d'os
- **THEN** sa grille est la même qu'avant ce changement
