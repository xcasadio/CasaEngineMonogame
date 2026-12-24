# Tasks

Branche `chantier/effect-captures`. Un commit par tâche, ce fichier compris. Builds : `CasaEngine.MonoGame.sln` pour le runtime, `CasaEngine.Editor.MonoGame.sln` pour l'éditeur. Tests ciblés : `CasaEngine.Tests.Effects.` et `CasaEngine.Tests.Rendering.Captures.` ; tests GPU en série. « Aucune allocation » se vérifie par différence, avec et sans capture : `RenderPipeline.Render` alloue déjà à chaque image.

Feu vert du coordinateur (2026-12-24) pour la partie 1 seulement : elle ne touche ni les fichiers `.vfx` ni ceux des chantiers voisins, sauf quelques lignes des moteurs de rendu. Les parties 2 et 3 attendent la fusion des chantiers cités dans `proposal.md`, « Coordination », et son message.

## 1. Passe de capture

- [x] ✅ 1.1 Isoler les soumissions des quatre moteurs de rendu : mises de côté puis reprises. Validation : une soumission du jeu n'est ni dessinée dans la passe isolée ni perdue, dans son ordre, pour chaque moteur, couche d'arrière-plan et quads explicites compris, même après une exception ; aucune allocation après la première isolation. Build runtime.
- [x] ✅ 1.2 Rendre des entités dans une cible par une caméra orthographique. Validation GPU : cadrage et orientation, entité cachée, parent caché, descendant caché, entité inactive ou citée deux fois, exclusions de D5, alpha de 1 avec un sol opaque dont la texture a un alpha de 0,5 et un décalque transparent posé dessus, `Legacy` et `LinearHdr`, état du périphérique et `CurrentRenderFrame` restaurés. Build runtime.
- [x] ✅ 1.3 Servir les demandes dans `RenderPipeline.Render` et gérer la vie des cibles. Validation : service après les textures du monde et avant les vues, une seule prise, mode de la vue active, annulation avant la prise, monde non dessiné, cent prises, éviction après quatre rendus sans fausser les compteurs du pipeline, contenu perdu une puis deux fois, aucune allocation après la prise. Build runtime.

## 2. Effets (après les fusions)

- [ ] ⏳ 2.1 Ajouter `captures`, `texture_capture` et `surface` au modèle, au validateur et au format, version 14. Validation : aller-retour, défauts non écrits, chaque erreur avec son chemin, version trop ancienne refusée, octets inchangés pour chaque `.vfx` de `Projects/`. Build runtime.
- [ ] ⏳ 2.2 Brancher les captures sur la lecture d'un effet. Validation : horloge du jeu et temps du monde, `start_seconds`, pause, monde endormi, arrêt avant la prise, fin interpolée, rôle absent, cent lectures.
- [ ] ⏳ 2.3 Montrer l'image sur un `mesh`, avec `TextureOverrideIsLinear`. Validation GPU : les quatre cas de D6, avec une valeur au-dessus de 1 et une teinte ; texture ordinaire identique au bit près. Build des shaders.
- [ ] ⏳ 2.4 Ajouter la surface opaque. Validation GPU : les deux scénarios de la spec, passe de profondeur avec un maillage déformé, découpe de la profondeur égale à celle de la couleur avec `flipbook` et `uv_offset`, déformation de profondeur active (même profondeur dans les deux passes, même place que le décor), refus de D7, chemin transparent identique au bit près.
- [ ] ⏳ 2.5 Exclure la teinte de groupe de l'image. Validation GPU : même image avec et sans teinte, teinte intacte dans les vues.

## 3. Éditeur, démo et documentation (après les fusions)

- [ ] ⏳ 3.1 Ajouter la section « Captures » et les deux clés du `mesh` à l'inspecteur. Validation : tests d'ajout, réglage, renommage, suppression, annulation et enregistrement. Build éditeur.
- [ ] ⏳ 3.2 Ajouter le sol témoin et la vignette à l'aperçu. Validation : tests de l'aperçu, capture de fenêtre par handle.
- [ ] ⏳ 3.3 Ajouter à `EffectAssetDemo` un sol soulevé, le même effet sur deux sols. Validation : démo lancée et capturée. Reste 🧪 jusqu'à la recette de l'auteur.
- [ ] ⏳ 3.4 Mettre à jour les documents de « Documentation Impact ». Validation : contrôles de `Tools/check-docs.sh`, `openspec validate add-visual-effect-scene-captures --strict`.

## Workflow follow-up

- Recette de l'auteur, puis ADR-0413 en `Accepted` par l'auteur ou le coordinateur.
- `openspec archive` après la fusion, avant celui de `add-view-captures-and-post-process`.
