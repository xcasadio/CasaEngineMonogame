# Proposal

> **Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

## Why

Dans un monde, toutes les lumières éclairent tous les modèles, et l'ambiant est le même pour tous. Un jeu ne peut pas donner à un personnage sa propre lumière de face sans éclairer aussi le décor, ni garder un objet dans la pénombre à côté d'un autre en plein jour. Un jeu dont chaque modèle a ses propres lumières et son propre ambiant ne peut pas être rendu : le monde n'a qu'un jeu de lumières, plafonné à huit directionnelles.

Unity, Unreal et Godot règlent la partie « lumières » de la même façon : des couches sur la lumière et sur le modèle. L'ambiant y suit une autre voie (citations dans `design.md`).

### Faits vérifiés (sur `origin/main` `4c36d975b`)

**Les lumières**

- `LightingContext` garde au plus 8 lumières de chaque type **par vue**. Les directionnelles sont les 8 premières dans l'ordre du monde, les autres sont abandonnées sans message (`LightingContext.cs:71-83`). Les ponctuelles et les spots sont les 8 meilleurs scores (`:86-117`).
- `WorldLightCollector.Collect` remplit ce contexte une fois par vue, et une fois par capture (`RenderPipeline.cs:593`, `SceneCapturePass.cs`).
- `ShaderBindCache.BindGlobals` envoie les lumières et l'environnement au shader **quand le shader change**, jamais par modèle.
- Ni les lumières ni les modèles n'ont de masque ou de couche d'éclairage.
- `LitDiffuseMaterial.CanUseOneLightTechnique` (`:97-104`) choisit une technique plus rapide d'après le nombre de lumières de `context.Lighting`.

**L'ambiant**

- Une seule couleur par vue, celle de l'environnement du monde (`ResolvedEnvironmentSettings.EffectiveAmbientColor`).
- `LitForward.fx`, `LitPbr.fx` et `skinEffect.fx` lisent soit cette couleur plate, soit la carte d'environnement. La constante `UseFlatAmbientSource` force la couleur plate, sans toucher aux reflets (`LitForward.fx:245`, `LitPbr.fx:408-456`, `skinEffect.fx:240` et `:721`).
- `ambient_color` d'un matériau est un facteur, posé sur un asset partagé. Les matériaux de composant d'un modèle à squelette ne sont pas enregistrés dans le monde.

**L'ombre**

- Une vue a une seule lumière à ombre : la première directionnelle qui en projette (`ShadowPass.FindShadowCastingDirectionalLightIndex`). Son rang dans la liste est envoyé au shader.

**Les composants et l'éditeur**

- `PrimitiveComponent`, base des modèles statiques et à squelette, porte déjà `cast_shadows` et `receive_shadows`. Les parties d'un modèle statique prennent les valeurs du composant parent.
- L'inspecteur montre de lui-même toute propriété publique d'un type connu, énumérations comprises, sur un modèle statique (`StaticModelComponentEditor`) et à squelette (`TransformComponentEditor`). L'enregistrement, lui, est écrit à la main clé par clé (`EditorEntityJsonSerializer`) : une propriété ajoutée sans sa clé se règle, puis se perd.
- Une énumération y est une liste à choix unique, et une couleur optionnelle un texte en lecture seule : les deux réglages demandent leur éditeur de valeur.
- `NavigationLayerMask` est une énumération `[Flags]` enregistrée par ses noms : un précédent pour le format.

**Voisins**

- `RenderGroupComponent` (ADR-0436, ADR-0463) nomme un groupe pour teinter ou cacher. Une entité n'a qu'un groupe, et ses lumières en font partie : ce n'est pas un masque de lumière.
- **Aucun changement ouvert ne couvre ce besoin.** `fix-audit-leftovers` corrige l'espace de couleur de la carte d'environnement, `fix-shadow-casters-and-content` les objets qui projettent hors champ.

## What Changes

- **Couches d'éclairage.** Une lumière et un modèle ont chacun un masque de 16 couches. Une lumière éclaire un modèle quand ils ont au moins une couche en commun. Par défaut, tous sont sur la couche 1 : un monde existant ne change pas.
- **Huit lumières par masque et par vue.** Le plafond de 8 par type s'applique aux lumières qui atteignent un masque, plus à la vue entière. Ce n'est pas un plafond par modèle : deux modèles éloignés au même masque partagent les mêmes 8 lumières, classées selon la distance à la caméra, comme aujourd'hui.
- **Ambiant propre à un modèle.** Un modèle peut remplacer l'ambiant du monde par sa couleur. Par défaut, il garde celui du monde.
- **Inspecteur.** Le masque se règle par cases à cocher, sur la lumière et sur le modèle ; l'ambiant propre par une case et une couleur.
- **Format** : deux clés additives, écrites seulement quand elles diffèrent du défaut.
- Aucun shader ne change.

### Hors périmètre

- Des couches pour les ombres projetées (question O3), et plus d'une lumière à ombre par vue.
- Des noms de couches par projet.
- Choisir les lumières ponctuelles et les spots selon la distance à chaque modèle.
- Filtrer les reflets, les sondes et le ciel par couche.
- Les sprites, particules, faisceaux et modèles d'effet : ils ne lisent pas les lumières.
- Animer un masque ou un ambiant par une cutscene.
- Le matériau non éclairé d'un modèle à squelette : changement `add-skinned-unlit-material`. Les deux sont indépendants.

## Capabilities

### New Capabilities

- `lighting-layers` : quelles lumières et quel ambiant reçoit un modèle.

### Modified Capabilities

Aucune.

## Impact

- **Runtime** : `LightComponent`, `PrimitiveComponent`, `DirectionalLight`, `PointLight`, `SpotLight`, `LightingContext`, `ShaderBindCache`, `ForwardLightBinder`, `ShadowPass`, `RenderItem`, `RenderPass`, `StaticMeshRendererComponent`, `SkinnedMeshRendererComponent`, `StaticModelSubMeshComponent`, `SkinnedMeshComponent`.
- **Éditeur** : `EditorEntityJsonSerializer`, `LightComponentEditor`, la section des modèles, un éditeur de valeur neuf dans `CasaEngine.Editor/Inspector`. Aucun changement de MGUI prévu.
- **Format** : clés `lighting_layers` (lumière et modèle) et `ambient_override` (modèle). Un ancien moteur les ignore.
- **API publique** : additions seulement. `LightingContext` garde ses tableaux de 8 et leurs compteurs.
- **Autre changement ouvert** : `fix-shadow-casters-and-content`, dont le code est déjà sur `main`, cherche les objets hors champ avec la même lumière à ombre (`World.SubmitOffScreenShadowCasters`). Elle appelle déjà `ShadowPass.TryCreateShadowLight`, comme la passe d'ombre : cette fonction unique est gardée.

## Documentation Impact

- **Engine** : `docs/engine/light-component.md` (couches), `docs/engine/render-pipeline.md` (plafond de 8, limites), `docs/engine/shadow-settings.md` (lumière à ombre et couches), `docs/engine/models.md` et `docs/engine/skinned-mesh-animation.md` (couches et ambiant propre), `docs/engine/environment-and-sky.md` (ambiant du monde et remplacement), `docs/engine/materials-and-shaders.md` (matériaux où l'ambiant propre ne se voit pas).
- **Editor** : `docs/editor/editor-inspector.md` (cases d'un masque), `docs/editor/world-and-entities-editor.md`.
- **Architecture** : `docs/architecture/render-pipeline.md` (choix des lumières par masque).
- **Tutorials** : aucun changement.
- **ADR** : ADR-0608, `Proposed`, écrite avec ce plan.
- **Screenshots** : une capture de l'inspecteur et une de la démo.
- **Examples** : une démo neuve (tâche 3.1), décrite dans `docs/engine/demos-and-samples.md`.
- **Documentation validation** : `docs/documentation-coverage.md` et `python -I Tools/check_docs.py --strict`.
