# Tasks

> **Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

Plan écrit le 2027-01-01, branche `feat/skinned-lighting-plan`. Rien ne démarre sans l'accord de l'auteur. Un commit par tâche, qui contient la mise à jour de ce fichier.

Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests graphiques en série.

## 1. Couches, runtime

- [ ] ⏳ 1.1 (petite) Ajouter `LightingLayers` au type, aux trois structures de lumière et aux composants, avec lecture, copie et défaut. Aucune image ne change. Validation : tests des défauts, des structures créées sans masque, de la lecture et de la copie.
- [ ] ⏳ 1.2 (moyenne) Garder les candidates dans `LightingContext` et choisir les lumières d'un masque. Validation : tests du choix sans carte graphique ; masque par défaut identique à aujourd'hui, y compris au-delà de 8 lumières ; aucune allocation au deuxième passage.
- [ ] ⏳ 1.3 (moyenne) Porter le masque jusqu'au dessin, statique et à squelette, étendre la clé de `ShaderBindCache` et retraduire le rang de la lumière à ombre. Validation : tests de pixels, de cache, d'ombre et des autres chemins de `design.md`, écrits d'abord et rouges ; images existantes identiques ; les deux builds.
- [ ] ⏳ 1.4 (petite) Mesurer 1, 8 et 16 masques sur 100 modèles, et un monde sans réglage avant et après. Validation : temps CPU et nombre d'envois notés ici.

## 2. Ambiant propre, runtime

- [ ] ⏳ 2.1 (moyenne) Ajouter `AmbientOverride` à `PrimitiveComponent`, le porter jusqu'à l'envoi et l'ajouter à la clé du cache. Validation : tests de pixels avec et sans carte d'environnement, dans les deux pipelines ; reflets inchangés ; images existantes identiques.

## 3. Éditeur

- [ ] ⏳ 3.1 (petite) Écrire `lighting_layers` et `ambient_override` dans `EditorEntityJsonSerializer`, hors défaut seulement. Validation : aller-retour ; monde sans réglage réenregistré à l'identique.
- [ ] ⏳ 3.2 (moyenne) Ajouter l'éditeur de couches et les lignes de la lumière et des modèles. Validation : tests de l'inspecteur, annuler et rétablir ; captures. Reste 🧪 jusqu'à la recette de l'auteur.

## 4. Démo

- [ ] ⏳ 4.1 (petite) Ajouter une démo : trois modèles identiques côte à côte, chacun sur sa couche avec ses lumières et son ambiant, un sol commun et un soleil à ombre. Validation : démo lancée et capturée. Reste 🧪 jusqu'à la recette de l'auteur.

## 5. Documentation

- [ ] ⏳ 5.1 (petite) Mettre à jour les pages citées dans « Documentation Impact » et le suivi. Validation : `python -I Tools/check_docs.py --strict`, `openspec validate add-lighting-layers --strict`.

## 6. Intégration

- [ ] ⏳ 6.1 Relecture indépendante, les deux builds, puis la suite complète par `Tools/test-resources/run-test-groups.sh`. Validation : résultats notés ici.

## Points ouverts

- **O1** (ambiant), **O2** (nombre de couches) et **O3** (ombre projetée) de `design.md` attendent la réponse de l'auteur. Ce plan applique les recommandations.
