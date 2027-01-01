# Tasks

Chaque tâche est un commit qui inclut la mise à jour de ce fichier. Icônes : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche `chantier/particle-forces-and-ribbons`. **Premier** des six changements du chantier. Ordre : mélange soustractif, forces, rotation des maillages, rubans et étirement, traînées lissées, faisceau. Plan approuvé par le coordinateur le 2026-12-24.

Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests ciblés : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~CasaEngine.Tests.Particles."`. Les tests GPU passent en série. La suite complète ne tourne qu'une fois, à la fin du chantier (`add-visual-effect-beam`, dernière tâche).

## 1. Runtime

- [x] ✅ 1.1 Ajouter `Subtractive` à `ParticleBlendMode`, l'accepter en mode `Mesh`, écrire et lire la version 8. Validation : tests d'aller-retour, de refus sous la version 8 avec le chemin, d'octets inchangés pour chaque `.particle` de `Projects/`, et de refus de `Multiply` en mode `Mesh`. Build runtime.
- [x] ✅ 1.2 Dessiner les panneaux et les maillages en soustractif (design, décisions 1 à 3). Validation : tests GPU sur les deux pipelines de couleur (valeur attendue, alpha 0, panneau égal au maillage, intensité 2,0) ; les tests GPU des autres mélanges restent verts ; aucune allocation par dessin. Un écart avec la spec passe la tâche en ⚠️.

## 2. Éditeur

- [x] ✅ 2.1 Ajouter le choix du fond à l'aperçu et le fond clair de la miniature. Validation : tests du choix (asset non modifié, aucune entrée d'annulation, valeur par défaut inchangée), ligne **Blend** éditable et annulable avec `Subtractive`, `particle.set_property` accepte `Subtractive`. Build éditeur, capture de fenêtre par handle.

## 3. Démo et documentation

- [x] ✅ 3.1 Créer la démo `ParticleModulesDemo` (enregistrée dans `DemosGame.cs`) et le fichier `Projects/SampleProject/Particles/DarkSmoke_Subtractive.particle`, avec un panneau et un maillage soustractifs devant un fond clair. Validation : la démo est lancée et capturée, l'asset se charge sans erreur. Reste 🧪 jusqu'à la recette de l'auteur. Lancée et capturée ; attend la recette de l'auteur. **Recette acceptée par l'auteur le 2027-01-01.**
- [x] ✅ 3.2 Mettre à jour les documents de « Documentation Impact » et l'ADR-0438 si une mesure l'a précisé. Validation : contrôles de `Tools/check-docs.sh` et `openspec validate add-subtractive-particle-blend --strict`.

## Workflow follow-up

- Recette de l'auteur, puis ADR-0438 en `Accepted` par l'auteur ou le coordinateur.
- `openspec archive add-subtractive-particle-blend` après la fusion.
