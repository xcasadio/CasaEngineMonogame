# Tasks

Mêmes règles, builds et tests ciblés que `add-subtractive-particle-blend`. **Troisième** changement du chantier : il utilise `FloatCurve.Average`, livrée par `add-particle-forces`. Plan approuvé par le coordinateur le 2026-12-24.

## 1. Runtime

- [x] ✅ 1.1 Ajouter les réglages, leur validation et leur format en version 8. Relever la convention des angles d'un `mesh` de `.vfx` et l'écrire dans le design. Validation : aller-retour, valeurs par défaut non écrites, refus de chaque erreur de la spec avec son chemin, octets inchangés pour chaque `.particle` de `Projects/`.
- [x] ✅ 1.2 Faire tourner les particules en maillage : naissance, courbe, amortissement, dessin. Validation : scénarios de la spec en `Update` et en `Step`, en `Local` et en `World` ; identité sans réglage ; limites d'un modèle long au bord du champ ; vie hors de la grille des pas ; pause, retour arrière et dessin à l'heure de l'horloge ; aucune allocation par pas. Build runtime.
- [x] ✅ 1.3 Amortir la rotation au contact et l'arrêter au repos. Validation : seuil de repos automatique et explicite (ADR-0374), contact différé, deux rebonds, limite de contacts ; les tests de collision existants restent verts.

- [x] ✅ 1.4 Ajouter `mesh_alignment` : `velocity` et `camera_plane`. Reprendre la fonction face à la caméra du chantier des éléments d'effet si elle est déjà fusionnée. Validation : scénarios de la spec, deux vues de caméras différentes sur le même émetteur, particule arrêtée, déplacement vertical, orbite et radiale dès la naissance, limites, dessin à l'heure de l'horloge ; `emitter` reste identique au bit près. Build runtime.

## 2. Éditeur

- [x] ✅ 2.1 Ajouter les lignes de l'inspecteur et l'effacement au changement de mode. Validation : tests de modification, d'annulation, de sauvegarde et de changement de mode. Build éditeur, capture de fenêtre par handle.

## 3. Démo et documentation

- [x] ✅ 3.1 Ajouter des débris qui culbutent et rebondissent, des projectiles orientés et des halos face à la caméra à `ParticleModulesDemo`, avec leur `.particle`. Validation : démo lancée et capturée. Reste 🧪 jusqu'à la recette de l'auteur. Lancée et capturée le 2026-12-24 (état 4) ; attend la recette de l'auteur. Trois petits modèles écrits pour le dépôt : `Debris`, `Dart`, `Halo`. **Recette acceptée par l'auteur le 2027-01-01.**
- [x] ✅ 3.2 Mettre à jour les documents de « Documentation Impact ». Validation : contrôles de `Tools/check-docs.sh` et `openspec validate add-mesh-particle-rotation --strict`.

## Workflow follow-up

- Recette de l'auteur, puis ADR-0408 en `Accepted` par l'auteur ou le coordinateur.
- `openspec archive add-mesh-particle-rotation` après la fusion, après `add-particle-forces`.
