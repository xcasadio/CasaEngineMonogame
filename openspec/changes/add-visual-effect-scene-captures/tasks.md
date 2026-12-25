# Tasks

Branche `feat/effect-captures`, qui intègre `chantier/effect-captures` sur `main` (2026-12-25). Un commit par tâche, ce fichier compris. Builds : `CasaEngine.MonoGame.sln` pour le runtime, `CasaEngine.Editor.MonoGame.sln` pour l'éditeur. Tests ciblés : `CasaEngine.Tests.Effects.` et `CasaEngine.Tests.Rendering.Captures.` ; tests GPU en série. « Aucune allocation » se vérifie par différence, avec et sans capture : `RenderPipeline.Render` alloue déjà à chaque image.

Feu vert du coordinateur (2026-12-24) pour les tâches 1.1 à 1.6, sauf ce qui demande l'ADR-0412 ou les fichiers `.vfx`. La partie 1 ne touche ni les fichiers `.vfx` ni ceux des chantiers voisins, sauf quelques lignes des moteurs de rendu. Les parties 2 et 3 attendent la fusion des chantiers cités dans `proposal.md`, « Coordination », et son message.

## 1. Passe de capture

- [x] ✅ 1.1 Isoler les soumissions des quatre moteurs de rendu : mises de côté puis reprises. Validation : une soumission du jeu n'est ni dessinée dans la passe isolée ni perdue, dans son ordre, pour chaque moteur, couche d'arrière-plan et quads explicites compris, même après une exception ; aucune allocation après la première isolation. Build runtime.
- [x] ✅ 1.2 Rendre des entités dans une cible par une caméra orthographique. Validation GPU : cadrage et orientation, entité cachée, parent caché, descendant caché, entité inactive ou citée deux fois, exclusions de D5, alpha de 1 avec un sol opaque dont la texture a un alpha de 0,5 et un décalque transparent posé dessus, `Legacy` et `LinearHdr`, état du périphérique et `CurrentRenderFrame` restaurés. Build runtime.
- [x] ✅ 1.3 Servir les demandes dans `RenderPipeline.Render` et gérer la vie des cibles. Validation : service après les textures du monde et avant les vues, une seule prise, mode de la vue active, annulation avant la prise, monde non dessiné, cent prises, éviction après quatre rendus sans fausser les compteurs du pipeline, contenu perdu une puis deux fois, aucune allocation après la prise. Build runtime.
- [x] ✅ 1.3a Correctifs de la vérification : une prise en échec est abandonnée avec une seule erreur ; les lignes de débogage d'une entité capturée ne passent pas dans les vues. Build runtime.
- [x] ✅ 1.4 Prendre une image par la caméra de la vue, dont l'œil vient du `RenderFrame`. Validation GPU : un panneau posé sur le cadre redonne les pixels de l'entité, en perspective et en orthographique, cadre décentré, entité profonde, brouillard et déformation de profondeur actifs, `Legacy` et `LinearHdr` ; centre hors des plans : pas d'image, un avertissement ; caméra dont l'œil dessiné n'est pas `Position` ; caméra déclarée identique au bit près. Build runtime.
- [x] ✅ 1.5 Mesurer la couverture d'un fond transparent, avec `CaptureCoverage.fx`. Validation GPU : matériau opaque d'alpha 0,5 (couverture 1), mélange à 50 %, décalque posé sur un opaque, découpe, valeurs linéaires au-dessus de 1, additif et soustractif hors silhouette (table de D12), profondeur vidée entre les deux rendus, cibles de travail rendues, même après une exception ; image opaque identique au bit près. Build runtime et shaders.
- [x] ✅ 1.6 Servir une demande au rendu demandé par son auteur, et une image de vue par une vue redessinée à ce rendu, avec une seule décision de cadence par vue. Validation : cadence d'une vue ralentie identique avec et sans capture, demande pas encore dessinée, vue ralentie, vue à la demande, deux vues dont une active, reprise après perte avec la même caméra ; aucune allocation après la prise. Build runtime.
- [x] ✅ 1.7 Accorder la passe au rendu de `main` : ombres hors champ (ADR-0429) et quads explicites (ADR-0409) mis de côté pendant une prise, œil secoué (ADR-0417) pour l'image, œil sans secousse pour le classement des lumières, comme dans la vue. Validation : isolation des ombres hors champ des deux moteurs de maillages, image prise pendant une secousse. Build runtime.

## 2. Effets (après les fusions)

- [ ] ⏳ 2.1 Ajouter `captures` (avec `camera.type` et `transparent`), `texture_capture`, `surface` et l'ancre `capture` au modèle, au validateur et au format, version 14. Validation : aller-retour, défauts non écrits, chaque erreur avec son chemin, version trop ancienne refusée, octets inchangés pour chaque `.vfx` de `Projects/`. Build runtime.
- [ ] ⏳ 2.2 Brancher les captures sur la lecture d'un effet. Validation : horloge du jeu et temps du monde, prise au rendu où le pas de `start_seconds` est dessiné, `start_seconds`, pause, monde endormi, arrêt avant la prise, fin interpolée, entité et ombre enfant cachées au pas où l'image paraît (aucun rendu ne montre les deux, ni aucune), deux prises successives de la même entité, rôle absent, cent lectures.
- [ ] ⏳ 2.3 Montrer l'image sur un `mesh`, avec `TextureOverrideIsLinear` et `TextureOverrideIsPremultiplied`. Validation GPU : les quatre cas de D6, avec une valeur au-dessus de 1 et une teinte, sur une image opaque puis transparente ; bords et lueur de la spec, division dans les seuls cas croisés ; texture ordinaire identique au bit près. Build des shaders.
- [ ] ⏳ 2.4 Ajouter la surface opaque. Validation GPU : les deux scénarios de la spec, passe de profondeur avec un maillage déformé, découpe de la profondeur égale à celle de la couleur avec `flipbook` et `uv_offset`, déformation de profondeur active (même profondeur dans les deux passes, même place que le décor), refus de D7, chemin transparent identique au bit près.
- [x] ✅ 2.5 Exclure la teinte de groupe d'une image à caméra déclarée, la garder avec la caméra de la vue. Validation GPU : même image avec et sans teinte pour la première, couleur de la vue pour la seconde, teinte intacte dans les vues, même après une exception. Build runtime.
- [ ] ⏳ 2.6 Ajouter l'ancre `capture` d'un `mesh` : cadre figé au rendu, dessin hors de l'index. Validation GPU : les scénarios « Caméra de la vue et panneaux » de la spec, glissement sur une horloge interpolée, coupe sans trou ni recouvrement, refus de D13 ; aucune allocation par image.
- [ ] ⏳ 2.7 Prendre l'image pendant une secousse de caméra. La prise elle-même est faite (1.7). Validation GPU : le panneau couvre l'entité, œil et orientation secoués.

## 3. Éditeur, démo et documentation (après les fusions)

- [ ] ⏳ 3.1 Ajouter la section « Captures » et les clés du `mesh` (`texture_capture`, `surface`, ancre `capture`) à l'inspecteur. Validation : tests d'ajout, réglage, renommage, suppression, annulation et enregistrement. Build éditeur.
- [ ] ⏳ 3.2 Ajouter le sol témoin et la vignette à l'aperçu. Validation : tests de l'aperçu, capture de fenêtre par handle.
- [ ] ⏳ 3.3 Ajouter à `EffectAssetDemo` un sol soulevé, le même effet sur deux sols, et une entité coupée en deux panneaux. Validation : démo lancée et capturée. Reste 🧪 jusqu'à la recette de l'auteur.
- [ ] ⏳ 3.4 Mettre à jour les documents de « Documentation Impact ». Validation : contrôles de `Tools/check-docs.sh`, `openspec validate add-visual-effect-scene-captures --strict`.

## Workflow follow-up

- Recette de l'auteur, puis ADR-0413 en `Accepted` par l'auteur ou le coordinateur.
- `openspec archive` après la fusion, avant celui de `add-view-captures-and-post-process`.
