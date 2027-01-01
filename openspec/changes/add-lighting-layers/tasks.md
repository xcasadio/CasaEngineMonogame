# Tasks

> **Règle moderne.** Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas « moderne » ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay.

Plan écrit le 2027-01-01, branche `feat/skinned-lighting-plan`. Un commit par tâche, qui contient la mise à jour de ce fichier.

L'auteur a accepté ce plan et toutes les recommandations le 2027-01-01 ; l'ADR est `Accepted`, lot accepté sur images le même jour. Exécution sur la branche `feat/skinned-lighting`, avec `origin/main` `d7474c7ac` fusionné : les fichiers cités n'ont pas changé depuis le plan. Il commence après les tâches 1 à 3 d'`add-skinned-unlit-material`.

Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`. Tests graphiques en série.

## 1. Couches

- [x] ✅ 1.1 (moyenne) Ajouter le type `LightingLayers` et son champ aux trois structures de lumière, garder les candidates dans `LightingContext` et choisir les lumières d'un masque. Aucune propriété de composant, aucune image ne change. Validation : tests du choix sans carte graphique, écrits d'abord ; structures créées sans masque ; `CopyFrom` ; tableaux remplis à la main ; réserve bornée ; masque par défaut identique à aujourd'hui, y compris au-delà de 8 lumières ; aucune allocation au deuxième passage.
  Résultat : 14 tests du choix sans carte graphique, 12 rouges quand un masque rend le contexte de la vue, tous verts avec le code ; 23 tests de lumière voisins verts ; les deux builds sans erreur.
- [x] ✅ 1.2 (moyenne) Porter le masque des moteurs de rendu jusqu'au dessin, statique et à squelette, ne renvoyer que les lumières quand il change, et retraduire le rang de la lumière à ombre. Validation : tests de pixels, d'envois, d'ombre, de deux vues et des autres chemins de `design.md`, écrits d'abord et rouges ; images existantes identiques par empreinte ; les deux builds.
  Résultat : 19 tests graphiques (pixels, envois, ombre, deux vues, chemins, allocations), dont 17 rouges quand le masque n'est pas porté, tous verts avec le code ; groupes `Rendering` et `Animation` verts ; les deux builds sans erreur. Les 12 démos de comparaison (teinte et mélange, modèle à squelette en trois modes, matériaux, PBR, ombre, couleurs de sommet, couleur) ont la même empreinte SHA-256 qu'avant.
- [ ] 🧪 1.3 (moyenne) Ajouter `LightingLayers` à `LightComponent` et `PrimitiveComponent`, **en une seule fois** : lecture, copie, écriture de `lighting_layers` hors défaut, éditeur de couches et lignes de l'inspecteur. Validation : aller-retour depuis l'inspecteur ; monde sans réglage réenregistré à l'identique ; annuler et rétablir ; parties d'un modèle statique ; captures ; les deux builds. Reste 🧪 jusqu'à la recette de l'auteur.
  Résultat : 20 tests de réglage (cases, annuler et rétablir, aller-retour, copie, partie ajoutée à la main, valeur illisible), un test d'un monde à ses pixels et un de l'envoi d'un modèle à squelette ; groupes `Editor`, `EditorServices`, `Scene`, `Rendering` et `Architecture` : 10 850 verts ; les deux builds sans erreur. Une partie de modèle statique ajoutée à la main enregistre ses couches. Cases corrigées après la première capture de l'inspecteur, où les colonnes de droite étaient coupées : elles suivent maintenant la largeur de la ligne. Attend la recette de l'auteur.
  Accepté sur images par l'auteur le 2027-01-01 ; restent à essayer devant le PC les boutons de l'éditeur.
- [x] ✅ 1.4 (petite) Mesurer 1, 8 et 16 masques sur 100 modèles, opaques puis translucides, masques alternés, et un monde sans réglage avant et après. Validation : temps CPU et nombre d'envois notés ici.
  Résultat : temps CPU médian du dessin de 100 modèles, 32 directionnelles et 32 ponctuelles, 300 images de chaque en alternance, pour 1 (aucun réglage), 1, 8 puis 16 masques alternés : statiques opaques 0,491, 0,494, 1,058 et 1,054 ms ; statiques translucides 0,227, 0,227, 0,496 et 0,504 ms ; à squelette opaques 0,458, 0,467, 0,760 et 0,763 ms ; à squelette translucides 0,477, 0,480, 0,768 et 0,771 ms. Les lumières partent une fois pour un seul masque et environ cent fois pour des masques alternés, l'effet une seule fois : un changement de masque coûte 3 à 6 µs, sans tri de plus par couche. Monde sans réglage avant et après, trois passages alternés sur une machine plus chargée, médianes : 0,844 et 0,795 ms, 0,744 et 0,731 ms, 0,724 et 0,759 ms, 0,747 et 0,809 ms ; l'écart reste dans celui des passages d'une même version (0,71 à 0,86 ms avant, 0,35 à 0,86 ms après), et l'effet part une fois dans les deux.

## 2. Ambiant propre

- [x] ✅ 2.1 (moyenne) Porter un ambiant optionnel des moteurs de rendu jusqu'au dessin : trois constantes posées après `BindGlobals`, puis remises à celles du monde. Aucune propriété de composant. Validation : tests de pixels avec et sans carte d'environnement, dans les deux pipelines ; envois comptés, lumières non renvoyées ; retour à l'ambiant du monde au modèle suivant ; reflets inchangés ; images existantes identiques par empreinte.
  Résultat : 11 tests graphiques (pixels face à un monde du même ambiant plat, avec et sans carte d'environnement, dans les deux pipelines ; couches et ambiant changés ensemble ; envois comptés), tous rouges quand l'ambiant n'est pas posé, et un rouge quand l'état mêlé par un renvoi de lumières est oublié ; tous verts avec le code. Dix ambiants envoient dix fois trois constantes, l'effet et les lumières une seule fois. Groupe `Rendering` : 2 963 verts ; les deux builds sans erreur. Les 12 démos de comparaison (teinte et mélange, modèle à squelette en trois modes, matériaux, PBR, ombre, couleurs de sommet, couleur) ont la même empreinte SHA-256 qu'avant.
- [ ] 🧪 2.2 (petite) Ajouter `AmbientOverride` à `PrimitiveComponent`, **en une seule fois** : lecture, copie, écriture de `ambient_override`, éditeur et ligne de l'inspecteur. Validation : aller-retour depuis l'inspecteur ; monde sans réglage réenregistré à l'identique ; annuler et rétablir ; captures ; les deux builds. Reste 🧪 jusqu'à la recette de l'auteur.
  Résultat : tests de réglage pour un modèle statique et un modèle à squelette (poser, effacer, annuler, rétablir, aller-retour, rien d'écrit sans réglage, valeur illisible), avec ceux des couches : 82 verts ; groupes `Editor`, `EditorServices`, `Scene`, `Remote` et `Architecture` : 7 910 verts ; les deux builds sans erreur. Inspecteur capturé, monde enregistré et relu avec ses deux réglages. Attend la recette de l'auteur.
  Accepté sur images par l'auteur le 2027-01-01 ; restent à essayer devant le PC les boutons de l'éditeur.

## 3. Démo

- [x] ✅ 3.1 (petite) Ajouter une démo : trois modèles identiques côte à côte, chacun sur sa couche avec ses lumières et son ambiant, un sol commun et un soleil à ombre. Validation : démo lancée et capturée. Reste 🧪 jusqu'à la recette de l'auteur.
  Résultat : démo `Lighting layers` lancée et capturée par le moteur : un personnage chaud, un éclairé par une lampe verte sans ambiant, un bleu ; le sol ne reçoit que le soleil et porte leurs trois ombres. Attend la recette de l'auteur.
  Accepté sur images par l'auteur le 2027-01-01.

## 4. Documentation

- [x] ✅ 4.1 (petite) Mettre à jour les pages citées dans « Documentation Impact » et le suivi. Validation : `python -I Tools/check_docs.py --strict`, `openspec validate add-lighting-layers --strict`.
  Résultat : pages et suivi à jour, avec l'image de la démo et une capture de l'inspecteur ; `check_docs.py --strict` : aucune violation ; `openspec validate add-lighting-layers --strict` : valide.

## 5. Intégration

- [ ] 🧪 5.1 Relecture indépendante, les deux builds, puis la suite complète par `Tools/test-resources/run-test-groups.sh`. Validation : résultats notés ici.
  Résultat : relecture indépendante faite, aucun défaut important. Corrigé : la couleur d'un modèle proposée à un autre, les deux réglages d'un composant de jeu non enregistrés. Gardé : une lumière sur `None` qui projette peut prendre la carte d'ombre du soleil (choix du plan, documenté) ; les cases restent ouvertes d'un objet à l'autre. Les deux builds sans erreur ; enregistrement, inspecteur et couches : 2 992 verts, puis 537 verts pour l'inspecteur après la correction des cases. La suite complète n'est pas lancée ici : elle est planifiée pour tous les lots réunis.

## Points ouverts

Aucun. **O1** (ambiant), **O2** (nombre de couches), **O3** (ombre projetée) et **O4** (couche par défaut d'une lumière) de `design.md` sont tranchées selon les recommandations, que ce plan applique.
