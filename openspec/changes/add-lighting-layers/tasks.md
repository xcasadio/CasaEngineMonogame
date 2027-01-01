# Tasks

> **Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

Plan écrit le 2027-01-01, branche `feat/skinned-lighting-plan`. Un commit par tâche, qui contient la mise à jour de ce fichier.

L'auteur a accepté ce plan et toutes les recommandations le 2027-01-01 ; l'ADR reste `Proposed` jusqu'à sa recette. Exécution sur la branche `feat/skinned-lighting`, avec `origin/main` `d7474c7ac` fusionné : les fichiers cités n'ont pas changé depuis le plan. Il commence après les tâches 1 à 3 d'`add-skinned-unlit-material`.

Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests graphiques en série.

## 1. Couches

- [x] ✅ 1.1 (moyenne) Ajouter le type `LightingLayers` et son champ aux trois structures de lumière, garder les candidates dans `LightingContext` et choisir les lumières d'un masque. Aucune propriété de composant, aucune image ne change. Validation : tests du choix sans carte graphique, écrits d'abord ; structures créées sans masque ; `CopyFrom` ; tableaux remplis à la main ; réserve bornée ; masque par défaut identique à aujourd'hui, y compris au-delà de 8 lumières ; aucune allocation au deuxième passage.
  Résultat : 14 tests du choix sans carte graphique, 12 rouges quand un masque rend le contexte de la vue, tous verts avec le code ; 23 tests de lumière voisins verts ; les deux builds sans erreur.
- [ ] 🧪 1.2 (moyenne) Porter le masque des moteurs de rendu jusqu'au dessin, statique et à squelette, ne renvoyer que les lumières quand il change, et retraduire le rang de la lumière à ombre. Validation : tests de pixels, d'envois, d'ombre, de deux vues et des autres chemins de `design.md`, écrits d'abord et rouges ; images existantes identiques par empreinte ; les deux builds.
  Résultat : 19 tests graphiques (pixels, envois, ombre, deux vues, chemins, allocations), dont 17 rouges quand le masque n'est pas porté, tous verts avec le code ; groupes `Rendering` et `Animation` verts ; les deux builds sans erreur. Reste la comparaison des démos par empreinte, qui attend une fenêtre de capture.
- [ ] 🧪 1.3 (moyenne) Ajouter `LightingLayers` à `LightComponent` et `PrimitiveComponent`, **en une seule fois** : lecture, copie, écriture de `lighting_layers` hors défaut, éditeur de couches et lignes de l'inspecteur. Validation : aller-retour depuis l'inspecteur ; monde sans réglage réenregistré à l'identique ; annuler et rétablir ; parties d'un modèle statique ; captures ; les deux builds. Reste 🧪 jusqu'à la recette de l'auteur.
  Résultat : 20 tests de réglage (cases, annuler et rétablir, aller-retour, copie, partie ajoutée à la main, valeur illisible), un test d'un monde à ses pixels et un de l'envoi d'un modèle à squelette ; groupes `Editor`, `EditorServices`, `Scene`, `Rendering` et `Architecture` : 10 850 verts ; les deux builds sans erreur. Une partie de modèle statique ajoutée à la main enregistre ses couches. Attend la recette de l'auteur.
- [ ] ⏳ 1.4 (petite) Mesurer 1, 8 et 16 masques sur 100 modèles, opaques puis translucides, masques alternés, et un monde sans réglage avant et après. Validation : temps CPU et nombre d'envois notés ici.

## 2. Ambiant propre

- [ ] ⏳ 2.1 (moyenne) Porter un ambiant optionnel des moteurs de rendu jusqu'au dessin : trois constantes posées après `BindGlobals`, puis remises à celles du monde. Aucune propriété de composant. Validation : tests de pixels avec et sans carte d'environnement, dans les deux pipelines ; envois comptés, lumières non renvoyées ; retour à l'ambiant du monde au modèle suivant ; reflets inchangés ; images existantes identiques par empreinte.
- [ ] ⏳ 2.2 (petite) Ajouter `AmbientOverride` à `PrimitiveComponent`, **en une seule fois** : lecture, copie, écriture de `ambient_override`, éditeur et ligne de l'inspecteur. Validation : aller-retour depuis l'inspecteur ; monde sans réglage réenregistré à l'identique ; annuler et rétablir ; captures ; les deux builds. Reste 🧪 jusqu'à la recette de l'auteur.

## 3. Démo

- [ ] ⏳ 3.1 (petite) Ajouter une démo : trois modèles identiques côte à côte, chacun sur sa couche avec ses lumières et son ambiant, un sol commun et un soleil à ombre. Validation : démo lancée et capturée. Reste 🧪 jusqu'à la recette de l'auteur.

## 4. Documentation

- [ ] ⏳ 4.1 (petite) Mettre à jour les pages citées dans « Documentation Impact » et le suivi. Validation : `python -I Tools/check_docs.py --strict`, `openspec validate add-lighting-layers --strict`.

## 5. Intégration

- [ ] ⏳ 5.1 Relecture indépendante, les deux builds, puis la suite complète par `Tools/test-resources/run-test-groups.sh`. Validation : résultats notés ici.

## Points ouverts

Aucun. **O1** (ambiant), **O2** (nombre de couches), **O3** (ombre projetée) et **O4** (couche par défaut d'une lumière) de `design.md` sont tranchées selon les recommandations, que ce plan applique.
