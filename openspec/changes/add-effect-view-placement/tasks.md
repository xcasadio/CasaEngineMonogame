# Tasks

**Quatrième** changement du chantier. Mêmes règles, builds et tests ciblés que `add-effect-mesh-background-layer`. Aucun code avant l'approbation du plan.

## 1. Orientation

- [x] ✅ 1.1 Écrire `CameraFacing`, fonctions pures : trois orientations, taille de la vue. Si le chantier des particules est déjà fusionné, reprendre sa fonction. Livrée avant les autres tâches du chantier : les particules en dépendent. Validation : comparaison avec les axes d'un panneau de particule, cas dégénérés, monde Z en haut, perspective et orthographique. Build runtime. **Fait :** `CameraFacing.PlaneOrientation(view)`, `PositionOrientation`, `YawOrientation` et `ViewSize` ; 19 tests verts.
- [x] ✅ 1.2 Ajouter `facing` au `.vfx` et la correction par vue du maillage, avec ses limites. Validation : aller-retour, refus, octets inchangés ; deux vues ; matrices identiques au bit près sans `facing` ; refus au lancement avec une ancre reçue de l'action ; aucune allocation. Build runtime. **Fait :** ViewPlacement corrects the matrix of each view; the logic pose does not change and the matrix is that of the entity without facing. Effects 670/670 (facing 20 among them), StaticModelEffect 63/63, builds of the tests, runtime and editor exit 0.

## 2. Ancre `camera`

- [x] ✅ 2.1 Ajouter la source d'ancre au format et à la validation. Validation : aller-retour, chaque refus de la spec avec son chemin, `trail` construit en code compris. Build runtime. **Fait :** Effects 697/697 (camera anchor format 27 among them), builds of the tests, runtime and editor exit 0. A particles element also refuses velocity_frame with this source: one needs World emitters, the other Local ones.
- [x] ✅ 2.2 Placer un `mesh` dans le repère de chaque vue et le dessiner toujours. L'ajout, le déplacement et le retrait dans l'index spatial sautent ces entités. Validation : scénarios de la spec, unités, horloge de rendu, un seul dessin par vue, retrait à la fin de l'effet, décalage d'origine. Build runtime. **Fait :** Effects 708/708 and Scene/EntityShift 991/991 on 2026-12-24
- [x] ✅ 2.3 Faire de même pour un `particles`. Validation : deux vues dans la même image, instance logique inchangée après le dessin, émetteur `Local`, refus de la spec, particules sans ancre `camera` inchangées. Build runtime. **Fait :** Effects 714/714, Particle 602/602 on 2026-12-24

## 3. Éditeur

- [x] ✅ 3.1 Ajouter les lignes à l'inspecteur et l'aperçu. Validation : passage d'une source d'ancre à l'autre en une entrée d'annulation, sauvegarde, cadrage, raisons affichées. Build éditeur. **Fait :** inspector 69/69, EditorServices.Effects and preview 105/105 on 2026-12-24

## 4. Sample et documentation

- [ ] 🧪 4.1 Ajouter `CameraFrame.vfx` : halos, disque en lacet, voile plein cadre, étincelles devant la caméra. Validation : captures d'une vue et d'un écran partagé ; 🧪 jusqu'à la recette. **Fait :** Fichiers écrits par `Tools/generate-effect-element-samples.py`. Données relues à l'identique (50 tests), aperçu prêt et chaque élément montré (4 tests graphiques) le 2026-12-24, captures par la démo elle-même. Reste la recette de l'auteur
- [x] ✅ 4.2 Mettre à jour la documentation et le suivi. Validation : contrôles de `Tools/check-docs.sh`, `openspec validate --strict`. **Fait :** Contrôles de documentation sans violation de ce chantier, `openspec validate --strict` réussi le 2026-12-24

## Workflow follow-up

- Recette de l'auteur, puis passage de l'ADR-0412 à `Accepted`.
- `openspec archive add-effect-view-placement` après la fusion.
