# Tasks

**Premier** changement du chantier : il introduit la version 12 de `.vfx`. Aucun code avant l'approbation du plan. Un commit par tâche, qui contient la mise à jour de ce fichier.

Builds : runtime = `dotnet build CasaEngine.MonoGame.sln` ; éditeur = `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests ciblés : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~Effects"`, avec le filtre propre à la tâche quand elle touche un autre dossier. Sur une machine où un nouveau `.exe` reste suspendu, ajouter `-- RunConfiguration.DotNetHostPath=<dotnet.exe>`. Tests graphiques en série. La suite entière est lancée une seule fois, à la fin du chantier, avec l'accord du coordinateur.

## 1. Runtime

- [x] ✅ 1.1 Ajouter la version 12, `render_layer` et `background_priority` : données, lecture, écriture, validation. Validation : aller-retour, refus de chaque erreur de la spec avec son chemin, octets inchangés pour chaque `.vfx` de `Projects/`. Build runtime et tests ciblés.
- [x] ✅ 1.2 Poser la couche et la priorité sur le composant de l'élément, à la construction. Validation : tests sur les éléments soumis (couche, priorité, mélange, opacité du pas dessiné) ; un effet sans ces clés soumet les mêmes éléments qu'avant. Build runtime et tests ciblés.

## 2. Éditeur

- [x] ✅ 2.1 Ajouter les deux lignes à l'inspecteur, la priorité montrée seulement en `background`, et les remettre à zéro dans la même entrée d'annulation au retour à `default`. Validation : tests d'édition, annulation et rétablissement, sauvegarde ; aperçu. Build éditeur et tests ciblés.

## 3. Sample et documentation

- [ ] 🧪 3.1 Ajouter `BackgroundSky.vfx` au sample : ciel et tunnel, avec fondu, derrière un personnage. Validation : chargement par un test de données, capture par le contrôle à distance. La recette de l'auteur laisse la tâche en 🧪. **Fait :** Fichiers écrits par `Tools/generate-effect-element-samples.py`. Données relues à l'identique (47 tests), aperçu prêt et chaque élément montré (1 tests graphiques) le 2026-12-24, captures par la démo elle-même. Reste la recette de l'auteur
- [x] ✅ 3.2 Mettre à jour `docs/engine/visual-effects.md`, les notes des démos et `docs/documentation-coverage.md`. Validation : contrôles de `Tools/check-docs.sh` sans violation, `openspec validate --strict`. **Fait :** Contrôles de documentation sans violation de ce chantier, `openspec validate --strict` réussi le 2026-12-24

## Workflow follow-up

- Recette de l'auteur, puis passage de l'ADR-0415 à `Accepted`.
- `openspec archive add-effect-mesh-background-layer` après la fusion.
