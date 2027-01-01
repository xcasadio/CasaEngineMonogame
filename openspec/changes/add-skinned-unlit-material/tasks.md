# Tasks

> **Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

Plan écrit le 2027-01-01, branche `feat/skinned-lighting-plan`. Un commit par tâche, qui contient la mise à jour de ce fichier.

L'auteur a accepté ce plan et toutes les recommandations le 2027-01-01 ; l'ADR est `Accepted`, lot accepté sur images le même jour. Exécution sur la branche `feat/skinned-lighting`, avec `origin/main` `d7474c7ac` fusionné : les fichiers cités n'ont pas changé depuis le plan.

Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests graphiques en série.

## 1. Runtime

- [x] ✅ 1.1 (petite) Accepter `KHR_materials_unlit` dans `GltfRiggedMaterialReader`, garder `RiggedModelMaterial.Unlit`, et avertir à l'import statique pour chaque matériau marqué. Aucune image ne change. Validation : tests du lecteur (marque absente, optionnelle, obligatoire, modèle à deux matériaux) et de l'avertissement statique, écrits d'abord ; tests d'import existants verts.
  Résultat : 7 tests écrits d'abord (6 rouges, le garde-fou vert), puis 191 tests de lecture et d'import verts ; les deux builds sans erreur.
- [x] ✅ 1.2 (moyenne) Ajouter les deux techniques non éclairées à `skinEffect.fx`, leurs identifiants et leurs alias, et les choisir par partie dans `DrawRiggedMesh` et dans le dessin direct de `RiggedModel`. Validation : tests de pixels de `design.md`, écrits d'abord et rouges, teintes (facteur non blanc), dissolution et brouillard compris ; modèle sans marque identique au bit près, par empreinte entre le commit de départ et le nouveau ; les deux builds.
  Résultat : 8 tests de pixels écrits d'abord (7 rouges, le contrôle vert), puis verts, avec lumière ponctuelle, spot, carte d'environnement, émission et dessin direct en mélange ajoutés après relecture ; les deux builds sans erreur. Les 12 démos de comparaison (teinte et mélange, modèle à squelette en trois modes, matériaux, PBR, ombre, couleurs de sommet, couleur) ont la même empreinte SHA-256 qu'avant.
- [x] ✅ 1.3 (petite) Ajouter les garde-fous des voisins, verts dès l'écriture : flipbook, mélanges, découpe, tramage, `NearestLayer`, ombre projetée, priorité du matériau de composant, vues de débogage, aperçu glTF. Mesurer le temps de dessin éclairé et non éclairé sur la même scène. Validation : ces tests, groupes `Rendering` et `Animation`, mesure notée ici, aucune allocation par image.
  Résultat : 8 tests de garde-fou verts (13 réglages par mode de peau, avec et sans file de la vue) ; groupes `Rendering` et `Animation` : 3 856 verts, 1 ignoré déjà connu ; aucune allocation de plus qu'un modèle éclairé. Temps médian par image, sur 200 images de chaque en alternance, cible 1024 × 1024, 3 directionnelles et 4 ponctuelles : 100 petits modèles, 0,53 ms de CPU éclairés et 0,52 ms non éclairés ; 100 couches plein écran, 60,4 ms au total éclairées et 3,5 ms non éclairées.

## 2. Démo

- [x] ✅ 2.1 (petite) Ajouter une démo : le même modèle animé, éclairé et non éclairé, côte à côte sous une lumière qui tourne et une ombre portée. Validation : démo lancée et capturée. Reste 🧪 jusqu'à la recette de l'auteur.
  Résultat : démo `Lit and unlit characters` lancée et capturée par le moteur à quatre angles de la lumière : le personnage éclairé est ombré et traversé par l'ombre du pilier, l'autre garde ses couleurs et projette son ombre ; test de ses données vert. Attend la recette de l'auteur.
  Accepté sur images par l'auteur le 2027-01-01.

## 3. Documentation

- [x] ✅ 3.1 (petite) Mettre à jour les pages citées dans « Documentation Impact » et le suivi. Validation : `python -I Tools/check_docs.py --strict`, `openspec validate add-skinned-unlit-material --strict`.
  Résultat : pages et suivi à jour, avec l'image de la démo ; `check_docs.py --strict` : aucune violation ; `openspec validate add-skinned-unlit-material --strict` : valide.

## 4. Intégration

- [ ] 🧪 4.1 Relecture indépendante, les deux builds, puis la suite complète par `Tools/test-resources/run-test-groups.sh`. Validation : résultats notés ici.
  Résultat : relecture indépendante faite, aucun défaut important, remarques mineures corrigées (documents, commentaires, tests ajoutés) ; les deux builds sans erreur. La suite complète n'est pas lancée ici : elle est planifiée pour tous les lots réunis. Limite connue, la même que pour le PBR : un effet rechargé qui n'aurait pas les techniques sans lumière ne se replie pas sur les techniques éclairées.

## Points ouverts

Aucun. **O1** et **O2** de `design.md` sont tranchées selon la recommandation : dessin des modèles statiques et réglage d'éditeur hors périmètre, avertissement à l'import statique compris.
