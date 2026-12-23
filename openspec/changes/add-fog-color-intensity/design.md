# Design

## Context

Voir `proposal.md` pour le besoin. État relevé dans le code (`658c11f71`) :

- `FogSettings` porte les réglages du monde, avec `IsDefault`, `Load`, `Save`, `CopyFrom` et `ResetToDefaults`. `WorldEnvironmentSettings` écrit le bloc `fog` seulement s'il n'est pas par défaut.
- `EnvironmentResolver.Resolve` copie les champs dans `ResolvedEnvironmentSettings`, par vue. `EffectiveFogColor` décode la couleur quand `LinearColorActive` est vrai.
- `EffectiveAmbientColor` donne le modèle d'une intensité : `Decode(AmbientColor) * AmbientIntensity`.
- `EnvironmentShaderBinder.BindFog` écrit quatre constantes. `ShaderBindCache.BindGlobals` ne l'appelle que quand le shader change, donc pas à chaque objet.
- Quatre shaders incluent `Fog.fxh` : `LitForward.fx`, `LitPbr.fx`, `skinEffect.fx` et `UnlitTexture.fx`. Chacun déclare lui-même les constantes ; un test l'exige (`FogShaderCoverageTests`).
- `MaterialBase.Bind` est appelé à chaque objet, aussi pour les modèles animés (`SkinnedMeshRendererComponent`, `material.Bind` ou `BindPbrMaterial`).
- Les trois définitions de matériau partagent déjà des propriétés communes (`CreateUvTransformProperties`), et `MaterialAssetJsonSerializer` n'écrit que les valeurs portées par le matériau.

## Goals / Non-Goals

**Goals:**

- Deux réglages simples, connus des moteurs modernes, sans effet par défaut.
- Réutiliser le chemin actuel : `FogSettings`, résolution par vue, `EnvironmentShaderBinder`.
- Aucune allocation par image.

**Non-Goals:**

- Changer la formule de distance, l'atténuation par la hauteur ou la liste des surfaces touchées.
- Copier le calcul d'une console : le résultat attendu est un brouillard qui éclaircit.

## Decisions

### 1. L'intensité est un nombre séparé, la couleur reste bornée

`FogSettings.ColorIntensity` (défaut 1) s'ajoute à `Color`. Le sélecteur de couleur de l'éditeur et les fichiers existants gardent leur sens.

- *Écarté : accepter une couleur au-dessus de 1.* Le sélecteur ne sait pas la montrer, et le décodage en lumière linéaire d'une valeur au-dessus de 1 donnerait un résultat difficile à prévoir.

### 2. L'intensité s'applique dans `EffectiveFogColor`

La formule est celle de la lumière ambiante : `Decode(FogColor) * FogColorIntensity` en `LinearHdr`, sinon `FogColor * FogColorIntensity`. `BindFog` et la constante `FogColor` ne changent pas. Aucun shader n'a besoin de connaître l'intensité.

En `LinearHdr`, une valeur au-dessus de 1 passe dans la cible HDR, donc dans le bloom et le mappage des tons. C'est le comportement voulu. Sinon, la cible de 8 bits borne l'image à 1.

La même intensité ne donne donc pas la même image dans les deux pipelines, comme pour la lumière ambiante. La doc le dira.

### 3. La case du matériau est une constante écrite à chaque objet

`Fog.fxh` lit une nouvelle constante `FogDisabled`, déclarée par chaque shader. `ApplyFog` rend la couleur intacte si `FogMode` est à 0 ou si `FogDisabled` est à 1. Les trois matériaux l'écrivent dans `Bind`, 0 compris, pour qu'un objet ne laisse pas sa valeur au suivant.

- *Écarté : écrire `FogMode` à 0 pour ce matériau.* `BindGlobals` ne réécrit pas les constantes quand le shader ne change pas ; l'objet suivant perdrait son brouillard.
- *Écarté : une variante de technique sans brouillard.* Elle doublerait le nombre de techniques pour éviter un seul test.

### 4. `disable_fog` est une propriété commune des trois définitions

Elle suit le modèle des propriétés `uv_*` : une méthode commune `CreateFogProperties`, type booléen, groupe `Rendering`, défaut faux, sans l'indicateur de surcharge. `MaterialCompiler.ApplyCommonSettings` la pose sur `MaterialBase.DisableFog`. Une définition enregistrée par un jeu sans cette propriété garde faux.

`StaticEffectMaterial` hérite du champ, mais ses techniques n'appliquent pas le brouillard : il n'a pas d'effet. Le commentaire du champ le dira.

### 5. Sérialisation additive

`color_intensity` est écrit seulement s'il diffère de 1, à la différence des autres clés du bloc. Un monde déjà enregistré avec un brouillard reste ainsi identique à l'octet près. `IsDefault`, `Load`, `CopyFrom` et `ResetToDefaults` prennent le nouveau champ.

### 6. Éditeur

- Monde : une ligne « Color Intensity » sous « Color », avec `NonNegative(0.05)`, comme l'intensité ambiante.
- Matériau : rien à écrire. Le groupe `Rendering` place la case dans la section « Advanced » (`MaterialDefinitionEditorRegistry.GetCategory`).

### 7. Un ADR

Il enregistre les deux réglages, leurs clés, leurs défauts et la formule par pipeline, et complète l'ADR-0321. Statut `Proposed` jusqu'à la recette de l'auteur. Numéro pris à l'écriture.

## Essai de rendu

Un prototype jetable a servi à mesurer le résultat avant l'accord de l'auteur : branche locale `xcasadio/fog-prototype`, commit `6955847d3`, à ne jamais fusionner. Il n'a ni test, ni documentation.

Mesures du 2026-12-23, launcher contre PCSX-Redux, images de 320×240, pipeline sans `LinearHdr`. Chaque valeur est la moyenne d'une bande de lignes sur trois angles de caméra (642, 1638, 3000). « Écart » est le plus grand écart des trois couleurs, sur 255. Couleur du brouillard : couleur moyenne de la texture du sol. « Après » : intensité 8, fin 57344, sans atténuation par la hauteur, décor exempté.

| Arène, lignes | Jeu | Avant | Écart | Après | Écart |
|---|---|---|---|---|---|
| 1, sol 178-182 | 191, 204, 125 | 188, 193, 130 | 11 | 196, 210, 130 | 6 |
| 1, sol 228-235 | 181, 188, 116 | 177, 181, 120 | 7 | 184, 194, 120 | 6 |
| 4, sol 178-182 | 253, 234, 142 | 221, 205, 146 | 33 | 255, 240, 146 | 6 |
| 4, sol 228-235 | 250, 217, 130 | 215, 196, 135 | 36 | 253, 222, 135 | 5 |
| 8, sol 178-182 | 91, 235, 72 | 97, 206, 78 | 29 | 97, 241, 78 | 6 |
| 8, sol 228-235 | 84, 217, 67 | 88, 196, 71 | 21 | 87, 222, 71 | 5 |
| 1, 4 et 8, montagnes 140-158 | | | 10, 8 et 12 | inchangé | 10, 8 et 12 |

Sur toutes les bandes de sol mesurées, l'écart va de 7 à 36 avant et de 5 à 7 après.

**Valeurs par défaut.** Le prototype sans réglage donne la même image que le launcher d'avant, arène 4, aux trois angles : 0 pixel différent.

**L'intensité est nécessaire, et suffit pour la couleur moyenne à la caméra d'ouverture.** Avec l'atténuation par la hauteur actuelle et sans la case, le résultat est le même qu'avec la case.

**La case est utile, mais pas dans cette vue.**

- Sans la case ni l'atténuation par la hauteur, le ciel de l'arène 4 passe de 200, 199, 255 à 255, 255, 232, et les montagnes sont noyées.
- Caméra montée de 952 à 1552 unités : avec l'atténuation réglée pour l'ouverture, le sol est plus sombre de 5 à 30 niveaux, selon la couleur et la ligne, que sans elle. La case permet de retirer cette atténuation.

**Limite : le contraste du motif.** Le brouillard mélange vers une seule couleur, donc il efface le motif du sol. L'écart-type des couleurs, lignes 228-235, le mesure :

| Arène | Jeu | Avant | Intensité 2 | Intensité 8 |
|---|---|---|---|---|
| 1 | 17,1 | 8,7 | 8,7 | 12,1 |
| 4 | 10,0 | 4,7 | 4,0 | 5,6 |
| 8 | 14,0 | 5,9 | 5,9 | 8,2 |

Une intensité forte avec une fin lointaine donne la même couleur moyenne et garde mieux le motif, car la part de brouillard est plus petite. Le jeu reste plus contrasté. Dans l'arène 1, une vue sans aucun brouillard ne monte qu'à 12,5, contre 17,2 dans le jeu au même angle : une partie de l'écart ne vient donc pas du brouillard. Sa cause n'est pas cherchée ici.

**Non mesuré** : le pipeline `LinearHdr`, `lit-diffuse`, `lit-pbr` et les modèles animés. La tâche 1.2 les couvre.

## Risks / Trade-offs

- **Une constante de plus dans quatre shaders** → les tests de couverture vérifient sa déclaration, et des tests GPU comparent les images avant et après.
- **Un shader de jeu qui inclut `Fog.fxh` ne compile plus s'il ne déclare pas `FogDisabled`** → le signaler dans l'ADR et la doc. C'est déjà la règle du fichier pour les autres constantes.
- **Une surface transparente en brouillard très intense devient très claire** → comportement attendu ; la couleur du brouillard reste multipliée par l'opacité en PBR.
- **Un matériau exempté peut trancher sur l'horizon** → c'est le but de la case ; la doc conseille d'accorder sa couleur au brouillard.

## Migration Plan

Rien à migrer. Pour revenir en arrière, il suffit d'annuler les commits. Un moteur plus ancien ignore `color_intensity`, mais refuse un matériau qui contient `disable_fog` (`MaterialAssetJsonSerializer.Load` lève une erreur sur une propriété inconnue).

## Open Questions

Aucune. Les deux questions de `proposal.md` ont leur réponse.
