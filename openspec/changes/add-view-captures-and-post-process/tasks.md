# Tasks

Mêmes règles, builds et préalables que `add-visual-effect-scene-captures`, qui passe avant. Plan approuvé avec réserves par le relecteur le 2026-12-25, réserves écrites ici ; accord du coordinateur pour toute l'étape. Tests ciblés : `CasaEngine.Tests.Effects.`, `CasaEngine.Tests.Rendering.Captures.`, `CasaEngine.Tests.Rendering.ScreenFeedback.`.

## 1. Runtime

- [ ] ⏳ 1.1 Rendre la vue relisible quand une capture ou un `post_process` l'attend. Validation : tests du planificateur, chemin inchangé sans demande, écran partagé, vue à résolution virtuelle. Build runtime.
- [ ] ⏳ 1.2 Ajouter la source `view`. Validation GPU : interface absente, `Legacy` et `LinearHdr`, occlusion ambiante dans l'image, pipeline à deux résolutions, maillage absent de sa propre image, vue non relisible, redimensionnement, contenu perdu.
- [ ] ⏳ 1.3 Ajouter `post_process` au modèle, au validateur et au format. Validation : aller-retour, défauts non écrits, chaque erreur avec son chemin, version trop ancienne refusée, départ refusé avec un message jusqu'à 1.5.
- [ ] ⏳ 1.4 Dessiner la couche et ses entrées standard. Validation GPU : interface intacte, opacité avec un shader d'alpha nul, deux éléments, les quatre sortes de cible, état restauré, avec la passe de l'ADR-0288 et l'image figée ; aucune allocation de plus que sans effet ; aucune cible restante après un redimensionnement.
- [ ] ⏳ 1.4a Ajouter `ScreenDistortion.fx` et `preset: distortion`. Validation GPU : force nulle identique à l'arrondi près, décalage mesuré selon la formule de D12 à deux formats de vue, défilement d'une période identique, sens d'un défilement positif, bord prolongé, bandes noires d'une vue à résolution virtuelle inchangées, `effect` et `preset` ensemble ou absents refusés, paramètre inconnu refusé. Build runtime et shaders.
- [ ] ⏳ 1.5 Brancher les pistes, le pas dessiné et la fin. Validation : deux cadences, pause, arrêt, remplacement, `PlayEffect` sur les deux horloges ; sous une caméra 2D, voile `BelowUI` net dès la première image et jusqu'à la dernière.

## 2. Éditeur, démo et documentation

- [ ] ⏳ 2.1 Ajouter la source `view` et l'élément à l'inspecteur et à la timeline. Validation : tests d'ajout, réglage, annulation et enregistrement ; paramètres lus du shader. Build éditeur.
- [ ] ⏳ 2.2 Montrer les deux dans l'aperçu. Validation : tests de l'aperçu, capture de fenêtre par handle.
- [ ] ⏳ 2.3 Ajouter à `EffectAssetDemo` la vue ondulée moins d'une seconde sous une interface (`preset: distortion`) et la vue figée sur des maillages, jouées par une cutscene qui montre la règle d'instant de D11. Validation : démo lancée et capturée. Reste 🧪 jusqu'à la recette de l'auteur.
- [ ] ⏳ 2.4 Mettre à jour les documents de « Documentation Impact ». Validation : contrôles de `Tools/check-docs.sh`, `openspec validate add-view-captures-and-post-process --strict`.

## 3. Intégration du chantier

- [ ] ⏳ 3.1 Faire tourner une seule fois, pour les deux changements et avec l'accord du coordinateur : les deux builds, la suite complète par `Tools/test-resources/run-test-groups.sh`, `openspec validate --all --strict`. Validation : résultats notés ici, sans autre processus de test en parallèle. Sur la base `b59012862`, sept éléments étrangers au chantier échouent déjà en mode strict (trois changements, quatre specs) : aucun échec de plus n'est admis.

## Workflow follow-up

- Recette de l'auteur, puis ADR-0413 en `Accepted` par l'auteur ou le coordinateur.
- `openspec archive` des deux changements après la fusion, dans leur ordre.
