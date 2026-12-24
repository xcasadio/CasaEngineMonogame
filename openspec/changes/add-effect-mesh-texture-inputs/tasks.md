# Tasks

**Deuxième** changement du chantier. Mêmes règles, builds et tests ciblés que `add-effect-mesh-background-layer`. Aucun code avant l'approbation du plan.

## 1. Décalage animé

- [x] ✅ 1.1 Ajouter le genre de piste `Vector2` et la piste `uv_offset` : données, lecture, écriture, validation, version 12. Validation : aller-retour, refus de la spec avec leur chemin, octets inchangés pour chaque `.vfx` de `Projects/`. Build runtime et tests ciblés. **Fait :** Validé : build des tests, `~CasaEngine.Tests.Effects.` 515/515.
- [x] ✅ 1.2 Appliquer le décalage au dessin et l'interpoler sur une horloge de rendu. Validation : scénarios de la spec, naissance, pause, piste `step`, plusieurs vues dans la même image ; flipbook inchangé ; aucune allocation. Build runtime et tests ciblés. **Fait :** Validé : build des tests, `~CasaEngine.Tests.Effects.` 523/523.

## 2. Texture d'exécution

- [x] ✅ 2.1 Ajouter `StaticModelEffectDraw.TextureOverride`. Validation : tous les emplacements, emplacement sans texture, changement pendant la vie, retour à nul, texture libérée, fin de l'effet sans libération ; aucune allocation par dessin. Build runtime et tests ciblés. **Fait :** Validé : `~StaticModelEffect` 58/58 (dessin réel compris).

## 3. Éditeur

- [x] ✅ 3.1 Montrer la piste dans l'inspecteur et la timeline. Validation : ajout, déplacement et suppression de clés, annulation, sauvegarde, aperçu. Build éditeur et tests ciblés. **Fait :** Validé : `~Editor.Inspector.VisualEffect` 64/64, `~EditorServices.Effects` 91/91.

## 4. Sample et documentation

- [ ] 🧪 4.1 Ajouter `TextureFlow.vfx` : un flux qui défile, constant puis accéléré. Validation : captures par le contrôle à distance ; 🧪 jusqu'à la recette. **Fait :** Fichiers écrits par `Tools/generate-effect-element-samples.py`. Données relues à l'identique (47 tests), aperçu prêt et chaque élément montré (2 tests graphiques) le 2026-12-24, captures par la démo elle-même. Reste la recette de l'auteur
- [x] ✅ 4.2 Mettre à jour la documentation et le suivi. Validation : contrôles de `Tools/check-docs.sh`, `openspec validate --strict`. **Fait :** Contrôles de documentation sans violation de ce chantier, `openspec validate --strict` réussi le 2026-12-24

## Workflow follow-up

- Recette de l'auteur, puis passage de l'ADR-0414 à `Accepted`.
- `openspec archive add-effect-mesh-texture-inputs` après la fusion.
