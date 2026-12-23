# Proposal

## Why

Le brouillard du monde mélange chaque surface vers une couleur dont les composantes sont bornées à 1 (`FogSettings.cs`, `NormalizeColorComponent`). Il ne peut donc pas éclaircir une surface déjà claire. De plus, il touche toutes les surfaces de ses shaders : aucun réglage n'en exempte un décor lointain peint d'avance. La seule parade est l'atténuation par la hauteur, réglée pour une seule position de caméra.

Le besoin vient du dépôt dbz-legends-decomp (changement `add-battle-arena-conversion`, tâche 4.2, question 1) : un sol qui s'éclaircit au loin jusqu'au double de sa couleur, devant un décor qui garde la sienne. L'auteur a répondu le 2026-12-23 : « OK testes le rendu si c'est une feature moderne ». Le besoin est formulé ici de façon générique.

C'est courant dans un moteur moderne. Godot a `Environment.fog_light_energy` (nombre, 1.0 par défaut ; plus haut donne un brouillard plus clair) et `BaseMaterial3D.disable_fog` (booléen, faux par défaut).

Un prototype jetable a donné ce résultat sur les arènes 1, 4 et 8 (détail dans `design.md`, « Essai de rendu ») :

- la couleur moyenne du sol passe de 36 niveaux d'écart au plus à 7, sur 255 ;
- avec les valeurs par défaut, l'image de l'arène 4 est identique au pixel près ;
- l'intensité suffit pour la caméra fixe d'ouverture ; la case devient nécessaire dès que la caméra change de hauteur ;
- le motif du sol reste moins contrasté que dans le jeu. Ces deux réglages n'y suffisent pas.

## What Changes

- **Intensité de couleur du brouillard** : `FogSettings.ColorIntensity`, clé `color_intensity`, 1 par défaut. Elle multiplie la couleur du brouillard. Au-dessus de 1, le brouillard éclaircit ; entre 0 et 1, il assombrit.
- **Case « sans brouillard » par matériau** : `MaterialBase.DisableFog`, propriété `disable_fog`, fausse par défaut. Cochée, le matériau ignore le brouillard du monde.
- **Matériaux qui ont la case** : `lit-diffuse`, `lit-pbr` et `unlit-texture`, soit les trois définitions du moteur. Elle vaut aussi pour un modèle animé dessiné avec un de ces matériaux.
- **Éditeur** : le champ « Color Intensity » dans la section Fog du monde, et la case « Disable Fog » dans l'inspecteur de matériau.
- **Exemple** : la démo Fog montre les deux réglages.

Avec les valeurs par défaut, l'image ne change pas et les fichiers `.world` et `.material` s'écrivent à l'octet près comme avant.

Hors périmètre :

- les surfaces que le brouillard ne touche pas aujourd'hui : ciel, particules, sprites, tuiles, effets de modèle statique (`docs/engine/fog.md`, « Coverage ») ;
- une surcharge de la case par instance ou par emplacement de matériau ;
- le brouillard volumétrique, ou plusieurs brouillards par monde ;
- le convertisseur DBZ : il utilisera ces réglages dans son propre dépôt.

## Capabilities

### New Capabilities

- `world-fog` : l'intensité de la couleur du brouillard du monde et l'exemption par matériau.

### Modified Capabilities

Aucune. Aucune spec existante ne décrit le brouillard (`openspec/specs/`) ; son comportement actuel est dans l'ADR-0321 et `docs/engine/fog.md`.

## Impact

- **Runtime** : `Rendering/Environment/` (`FogSettings`, `EnvironmentResolver`, `ResolvedEnvironmentSettings`), `Rendering/Shaders/ShaderParameterNames`, `Materials/` (`MaterialBase`, les trois matériaux, `BuiltInMaterialDefinitions`, `MaterialCompiler`). `EnvironmentShaderBinder` est réutilisé sans changement.
- **Shaders** : `Fog.fxh`, `LitForward.fx`, `LitPbr.fx`, `skinEffect.fx`, `UnlitTexture.fx`.
- **Éditeur** : `EntityDetailsPanel.AddWorldFogCategory`. L'inspecteur de matériau affiche la case depuis la définition.
- **Démo** : `CasaEngine.Demos/Demos/FogDemo.cs`.
- Aucune nouvelle dépendance, aucun changement incompatible.

## Documentation Impact

- **Engine** : `docs/engine/fog.md` (deux réglages, formule, couverture), `docs/engine/materials-and-shaders.md` (propriété commune), `docs/engine/effect-file-inventory.md` (constante de `Fog.fxh`), index `docs/engine/README.md`.
- **Editor** : `docs/editor/materials-and-shaders-editor.md` (case « Disable Fog ») ; la section Fog du monde est décrite dans `docs/engine/fog.md`.
- **Architecture** : aucun changement ; le chemin réglages, résolution, shader reste celui de l'ADR-0321.
- **Tutorials** : aucun ; aucun tutoriel ne parle du brouillard.
- **ADR** : un nouvel ADR qui complète l'ADR-0321. Son numéro est pris au moment de l'écrire, car d'autres branches ajoutent aussi des ADR.
- **Screenshots** : aucune dans le dépôt.
- **Examples** : démo Fog.
- **Documentation validation** : `bash Tools/check-docs.sh --strict`, suivi `docs/documentation-coverage.md` (lignes S11 et S12).

## Questions pour l'auteur

Réponses de l'auteur du 2026-12-23 (« OK brouillard ») : le plan est approuvé, avec les deux recommandations.

1. **Faut-il un maximum à l'intensité ?** Recommandé : non, seulement un minimum de 0, comme l'intensité de la lumière ambiante. L'essai a utilisé 8, et une valeur trop haute se voit tout de suite à l'écran. **Décidé : pas de maximum, minimum 0.**
2. **La case doit-elle pouvoir changer par instance d'un même matériau ?** Recommandé : non, par matériau seulement, comme dans Godot. Pour un cas à part, on duplique le matériau. **Décidé : par matériau seulement.**
