# Tasks

**Troisième** changement du chantier. Mêmes règles, builds et tests ciblés que `add-effect-mesh-background-layer`. Aucun code avant l'approbation du plan.

## 1. Import

- [x] ✅ 1.1 Lire les cibles et les animations de poids dans `GltfRiggedModelReader`, derrière `ReadMorphTargets`. Validation : tests avec des glTF fabriqués par le test (accesseurs creux, cible vide, plusieurs primitives, deux nœuds du même maillage, plus de huit cibles, `STEP`, `CUBICSPLINE`, noms de cibles) ; option fausse, lecture identique. Build runtime. Tests ciblés des tâches 1.1 à 1.3 : `~CasaEngine.Tests.Graphics`, `~CasaEngine.Tests.EditorServices.Import` et les classes qui citent `GltfRiggedModelReader` ; les tests graphiques en série. **Fait :** Validé : `~GltfMorphReader` 9/9, `~CasaEngine.Tests.Graphics` 57/57, tests d'import 49/49, tests du lecteur glTF 115/115.
- [x] ✅ 1.2 Ajouter les données au `.staticModel` : lecture, écriture, refus. Validation : aller-retour, octets inchangés sans cible, chaque refus de la spec, taille et temps du cas de référence notés ici, chargement complet du modèle par l'`AssetContentManager` compris. Builds runtime et éditeur. **Fait :** Validé : `~StaticModel` 200/200. Cas de référence (480 sommets, 100 formes denses, position et couleur, valeurs au hasard) : 2,4 Mio (211 Kio sans les formes) ; chargement complet par l'`AssetContentManager`, sans carte graphique, en Release : 42 ms, 84 ms au premier appel (7 et 38 ms sans les formes).
- [x] ✅ 1.3 Convertir et classer à l'import. Validation : un glTF à poids seuls donne un `.staticModel` ; un modèle à squelette et un modèle à nœuds animés donnent les mêmes fichiers qu'avant ; avertissements. Build éditeur et tests d'import. **Fait :** Validé : `~CasaEngine.Tests.Graphics` 57/57, tests d'import 133/133, tests du lecteur glTF, des données de démonstration et des points d'attache 160/160. Deux nœuds du même nom dans un fichier sont refusés à l'import, comme avant ce changement.

## 2. Mélange

- [x] ✅ 2.1 Écrire l'évaluation du clip et le mélange, en fonctions pures. Validation : scénarios de la spec, boucle, vitesse, départ, tenue, clés creuses, clé `STEP`, limites par clip ; aucune allocation. Build runtime. **Fait :** Validé : `~StaticMorphBlend` et `~StaticModelMorph` 40/40, aucune allocation sur 200 évaluations.

## 3. Effet

- [x] ✅ 3.1 Ajouter `morph` au `.vfx` : données, lecture, écriture, validation. Validation : aller-retour, refus, octets inchangés. Build runtime. **Fait :** Validé : `~CasaEngine.Tests.Effects` 537/537. Le refus d'un clip absent du modèle vient avec la tâche 3.2, au départ de l'effet.
- [x] ✅ 3.2 Jouer le clip au pas : instance de maillage, envoi, libération. Validation : scénarios de la spec, deux éléments, deux vues, passe de profondeur sur un `RenderItem` opaque, fin et arrêt sans fuite de tampon ; temps de mélange et d'envoi du cas de référence mesurés et notés ici. Si l'ensemble dépasse 0,5 ms par image : ⚠️ et question. Build runtime. **Fait :** Validé : `~CasaEngine.Tests.Effects` 548/548, `~StaticModel`, `~SceneDepthPrepass` et `~StaticMorph` 290/290, cas graphiques compris ; builds runtime et éditeur sans erreur. Mesure du cas de référence en Release, mélange et envoi, 3 000 images dont chaque tampon est dessiné : 50 µs de médiane pour un élément (97 µs au 99e centile), 186 µs pour vingt (329 µs), donc sous l'arrêt de 0,5 ms ; image la plus lente : 0,75 ms, sur une machine partagée. Première lecture, boîte du clip comprise : 5,6 ms, compilation à la volée incluse ; une autre instance : 0,1 ms.
- [x] ✅ 3.3 Interpoler le temps du clip sur l'horloge de rendu et poser la boîte du clip. Validation : boucle, clé `STEP` sur un pas et entre deux pas, `speed: 2`, naissance, pause, retour arrière ; éclatement qui sort de la boîte de base. Build runtime. **Fait :** Validé : `~CasaEngine.Tests.Effects` 557/557, `~StaticModelEffect` 63/63, cas graphiques compris ; builds runtime et éditeur sans erreur. Le retour arrière est celui de l'aperçu, qui rejoue l'effet depuis son début ; il est validé avec la tâche 4.1. Limite, comme pour les autres valeurs d'un élément (ADR-0378) : pendant le dernier intervalle, la forme du dernier pas est tenue.

## 4. Éditeur

- [x] ✅ 4.1 Lister les clips dans le document du modèle et ajouter le groupe « Morph » à l'inspecteur d'effet, avec aperçu et cadrage. Validation : tests d'édition, annulation, sauvegarde, clip manquant, changement de modèle. Build éditeur. **Fait :** Inspector and model document 100/100, EditorServices.Effects 92/92, builds of the tests and of the editor exit 0. The clip is chosen in a list whose first entry is (none); a clip the model lacks is marked (missing).

## 5. Sample et documentation

- [ ] 🧪 5.1 Ajouter `MorphShapes.vfx` : une forme qui change et tient, une grille qui ondule, un cristal qui éclate avec une couleur animée. Les glTF sont produits par un script du dépôt. Validation : test de données, captures ; 🧪 jusqu'à la recette. **Fait :** Fichiers écrits par `Tools/generate-effect-element-samples.py`. Données relues à l'identique (50 tests), aperçu prêt et chaque élément montré (3 tests graphiques) le 2026-12-24, captures par la démo elle-même. Reste la recette de l'auteur
- [x] ✅ 5.2 Mettre à jour la documentation et le suivi. Y compris le chargement d'avance d'un modèle et la limite des FBX. Validation : contrôles de `Tools/check-docs.sh`, `openspec validate --strict`. **Fait :** Contrôles de documentation sans violation de ce chantier, `openspec validate --strict` réussi le 2026-12-24

## Workflow follow-up

- Recette de l'auteur, puis passage de l'ADR-0410 à `Accepted`.
- Suite possible, sur demande : cibles des modèles à squelette lues du même glTF.
- `openspec archive add-effect-mesh-morph` après la fusion.
