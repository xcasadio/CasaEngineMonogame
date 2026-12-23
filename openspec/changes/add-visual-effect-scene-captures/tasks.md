# Tasks

Branche `chantier/effect-captures`. Aucun code avant le feu vert du coordinateur, ni avant la fusion des chantiers cités dans `proposal.md`, « Coordination ». Un commit par tâche, ce fichier compris. Builds : `CasaEngine.MonoGame.sln` pour le runtime, `CasaEngine.Editor.MonoGame.sln` pour l'éditeur. Tests ciblés : `CasaEngine.Tests.Effects.` et `CasaEngine.Tests.Rendering.Captures.` ; tests GPU en série.

## 1. Runtime

- [ ] ⏳ 1.1 Ajouter `captures`, `texture_capture` et `surface` au modèle, au validateur et au format. Validation : aller-retour, défauts non écrits, chaque erreur avec son chemin, version trop ancienne refusée, octets inchangés pour chaque `.vfx` de `Projects/`. Build runtime.
- [ ] ⏳ 1.2 Rendre un groupe d'entités dans une cible, soumissions du jeu isolées. Lever les deux hypothèses de `proposal.md`. Validation GPU : cadrage orthographique et perspective, entité cachée, enfant caché, alpha du fond, exclusions de D5, état du périphérique restauré.
- [ ] ⏳ 1.3 Servir les demandes au début de `RenderPipeline.Render` et gérer la durée de vie. Validation : horloge du jeu et temps du monde, `start_seconds`, pause, monde endormi, arrêt avant la prise, fin interpolée, cent lectures, aucune allocation après la prise.
- [ ] ⏳ 1.4 Montrer l'image sur un `mesh`. Validation GPU : couleur conservée en `Legacy` et `LinearHdr`, bords, texture ordinaire identique au bit près. Build des shaders.
- [ ] ⏳ 1.5 Ajouter la surface opaque. Validation GPU : les deux scénarios de la spec, passe de profondeur avec un maillage déformé, chemin transparent identique au bit près.
- [ ] ⏳ 1.6 Accepter `group` par `RenderGroupComponent`. Validation : groupe porté par plusieurs entités, groupe absent, teinte de groupe absente de l'image.

## 2. Éditeur, démo et documentation

- [ ] ⏳ 2.1 Ajouter la section « Captures » et les deux clés du `mesh` à l'inspecteur. Validation : tests d'ajout, réglage, renommage, suppression, annulation et enregistrement. Build éditeur.
- [ ] ⏳ 2.2 Ajouter le sol témoin et la vignette à l'aperçu. Validation : tests de l'aperçu, capture de fenêtre par handle.
- [ ] ⏳ 2.3 Ajouter à `EffectAssetDemo` un sol soulevé, le même effet sur deux sols. Validation : démo lancée et capturée. Reste 🧪 jusqu'à la recette de l'auteur.
- [ ] ⏳ 2.4 Mettre à jour les documents de « Documentation Impact ». Validation : contrôles de `Tools/check-docs.sh`, `openspec validate add-visual-effect-scene-captures --strict`.

## Workflow follow-up

- Recette de l'auteur, puis ADR-0413 en `Accepted` par l'auteur ou le coordinateur.
- `openspec archive` après la fusion, avant celui de `add-view-captures-and-post-process`.
