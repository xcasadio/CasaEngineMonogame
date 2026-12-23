# Tasks

Une tâche = un commit qui met aussi ce fichier à jour. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done, ⚠️ Blocked. Branche : `xcasadio/fog-color-intensity`. Plan approuvé par l'auteur le 2026-12-23.

Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests ciblés pendant les tâches ; suite complète une seule fois, à la tâche 4.1.

## 1. Moteur

- [x] ✅ 1.1 Ajouter `FogSettings.ColorIntensity` et sa résolution (design, décisions 1, 2 et 5) : clé `color_intensity`, `IsDefault`, `Load`, `Save`, `CopyFrom`, `ResetToDefaults`, `ResolvedEnvironmentSettings` et `EffectiveFogColor`. Validation :
  - `FogSettingsTests` couvre le défaut, les valeurs invalides, l'aller-retour, la clé absente à 1, un bloc `fog` existant identique à l'octet près et le remplacement par vue ;
  - un test vérifie `EffectiveFogColor` dans les deux pipelines ;
  - un contrôle négatif montre que ces tests échouent sans la multiplication ;
  - build de `CasaEngine.MonoGame.sln` et tests ciblés verts.
  - Fait (2026-12-23) : `FogSettingsTests` 35 sur 35 ; sans la multiplication, le test de `EffectiveFogColor` échoue.
    Les tests GPU de liaison de `FogShaderCoverageTests` passent (lancés avec ceux de la tâche 1.2).
- [x] ✅ 1.2 Ajouter `disable_fog` aux trois définitions et à `MaterialBase`, la constante `FogDisabled` aux quatre shaders, et son écriture dans les trois `Bind` (design, décisions 3 et 4). Validation :
  - `FogShaderCoverageTests`, `LitPbrMaterialDefinitionTests` et `MaterialDefinitionEditorRegistryTests` sont étendus à la nouvelle constante et à la nouvelle propriété ;
  - aller-retour du matériau, et matériau existant identique à l'octet près ;
  - test GPU : image avec brouillard identique avant et après pour les valeurs par défaut ; objet exempté identique au monde sans brouillard, en `lit-diffuse`, `lit-pbr`, `unlit-texture` et sur un modèle animé ; l'objet suivant garde son brouillard ;
  - test GPU d'une intensité de 2 dans les deux pipelines ;
  - contrôle négatif : sans l'écriture du 0, le test de l'objet suivant échoue ;
  - builds des deux solutions et tests ciblés verts.
  - Fait (2026-12-23) : 35 tests GPU sur 35 (`FogMaterialGpuTests` et `FogShaderBindingGpuTests`) et 114 tests ciblés sans
    GPU sur 114 ; les deux solutions : 0 erreur. L'image d'une intensité de 1 suit la formule de l'ADR-0321 dans les
    trois définitions, en `Legacy` et en `LinearHdr`. Les modèles animés sont testés en Blinn-Phong et en PBR, avec les
    deux techniques de déformation.
  - Contrôle négatif : si le matériau n'écrit que le 1, 21 tests sur 27 échouent, dont tous ceux de l'objet suivant.

## 2. Éditeur et démo

- [x] ✅ 2.1 Ajouter « Color Intensity » à la section Fog du monde et vérifier la case « Disable Fog » dans l'inspecteur de matériau (design, décision 6). Validation : tests de l'inspecteur (valeur, annuler, rétablir) ; essai dans l'éditeur noté ici ; build de `CasaEngine.Editor.MonoGame.sln`. La tâche reste 🧪 tant que l'auteur ne l'a pas vue.
  - Fait (2026-12-23) : ligne « Color Intensity » du monde (minimum 0, sans maximum), avec valeur, annuler et rétablir
    testés ; « Disable Fog » est une case à cocher de la section « Advanced » de l'inspecteur de matériau, vérifiée par test.
    `CasaEngine.Editor.MonoGame.sln` : 0 erreur. L'éditeur n'a pas été ouvert à la main pendant la tâche.
  - Accord de l'auteur (2026-12-23) : « brouillard OK », après avoir ouvert l'arène 4 de DBZ Legends dans l'éditeur, Play
    compris. La phrase proposée couvrait l'éditeur, la démo Fog et les arènes.
- [x] ✅ 2.2 Montrer les deux réglages dans `FogDemo` : l'intensité devient un champ réglable, et une colonne d'objets a un matériau sans brouillard. Validation : démo lancée dans les deux pipelines si elle le permet, captures regardées, valeurs affichées justes. La tâche reste 🧪 tant que l'auteur ne l'a pas vue.
  - Fait (2026-12-23) : démo lancée en `Legacy` et en `LinearHdr`, captures regardées. La huitième colonne garde sa couleur
    (230, 90, 80 en `Legacy`, la teinte exacte du matériau) ; la même sphère avec brouillard est à 208, 115, 115.
    L'intensité s'affiche à 1,00. Changer sa valeur au clavier n'a pas été essayé pendant la tâche.
  - Accord de l'auteur (2026-12-23) : « brouillard OK », dans le même message que pour la tâche 2.1.

## 3. Documentation

- [x] ✅ 3.1 Mettre à jour les documents de la section « Documentation Impact » de `proposal.md`, leurs index et les lignes S11 et S12 de `docs/documentation-coverage.md`. Écrire l'ADR (skill `adr`, statut `Proposed`) avec le premier numéro libre au moment de l'écriture, toutes branches comprises. Validation : `bash Tools/check-docs.sh --strict` sans violation nouvelle.
  - Fait (2026-12-23) : documents, index et suivi à jour ; ADR-0403, numéro provisoire fixé à l'intégration (0402 est le
    plus grand numéro de toutes les branches). `docs/engine/pbr-rendering.md` reçoit aussi la propriété. Liens et ancres
    des fichiers modifiés vérifiés par un script ciblé. `check-docs.sh --strict` : 0 violation.

## 4. Fin

- [x] ✅ 4.1 Lancer les deux builds, la suite complète une fois par groupes (`Tools/test-resources/run-test-groups.sh`) et `openspec validate --all`. Refaire les mesures du design avec le vrai code. Faire vérifier le changement par l'agent `verifier`. Validation : sorties, écarts de couleur et verdict notés ici.
  - Fait (2026-12-23) :
    - les deux solutions : 0 erreur ; suite complète, 37 groupes sous le chien de garde : 15102 réussis, 0 échec, 0 ignoré.
      Le script sort à 1 parce que le groupe `Diagnostics` ne contient aucun test. `openspec validate --all` : 11 réussis ;
    - mesures refaites avec le vrai code sur les arènes 1, 4 et 8 de DBZ Legends : 5 à 7 niveaux d'écart au jeu sur 255
      pour le sol, comme le prototype, contre 7 à 36 avant. Les montagnes et le ciel ne changent pas ;
    - relecture indépendante : CONFIRMED. L'agent `verifier` n'était pas disponible dans la session, un agent général en
      lecture seule a tenu ce rôle, sans relancer les tests. Ses remarques de documentation sont corrigées
      (`059db5947`), dont la règle pour un matériau écrit par un jeu : il doit écrire `FogDisabled` lui-même.

## Workflow follow-up

- Fait (2026-12-23) : recette de l'auteur (« brouillard OK »), ADR-0403 passé à `Accepted`. Son numéro reste provisoire
  jusqu'à l'intégration.
- Supprimer la branche `xcasadio/fog-prototype` après la tâche 4.1, avec l'accord de l'auteur.
- Dans dbz-legends-decomp : avancer le sous-module, puis utiliser les deux réglages dans le convertisseur.
