# Tasks

Branche : `feat/particle-effect-parameters`, partie de `feat/particle-module-stack` après la clôture d'`add-particle-module-stack`.

**Plan approuvé par l'auteur** (transmis par le coordinateur, 2027-01-02). Arrêt pour relecture à la fin de la phase 1, puis de la phase 2.

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked. Une tâche, un commit, qui contient la mise à jour de ce fichier. Après chaque tâche de code : builds des deux solutions et tests ciblés du domaine touché.

## 1. Runtime et formats

- [x] ✅ 1.1 Déclarer les paramètres et les liens, les lire, les valider et les écrire dans `.particle`.
  - Dépend de : accord de l'auteur, `add-particle-module-stack` 2.2.
  - Fichiers : `CasaEngine/Framework/Particles/Authoring/`, `Serialization/`, `ParticleEffectAssetJsonWriter.cs`.
  - Validation : aller-retour, chaque refus avec son chemin, octets inchangés sans paramètre.
  - Commit : `feat(particles): declare the parameters of an effect`
  - Résultat (2027-01-02) : `ParticleParameter`, `ParticleEffectAsset.Parameters`, `EmitterModule.Bindings` ; version 12 du `.particle`, écrite seulement avec un paramètre ou un lien, sinon 11. Acceptent un lien : les nombres, plages, vecteurs, couleurs, courbes et dégradés, sauf le décalage vers la caméra ; les entiers, interrupteurs, listes de choix, assets, salves et lissage de ruban n'en acceptent pas (`EmitterModuleSetting.Accepts`). Un `vector` multiplie un vecteur à trois composantes, une `color` une couleur ou un dégradé. Builds des deux solutions sans erreur, tests des particules et des panneaux réussis.
- [x] ✅ 1.2 Lire les valeurs au début de chaque pas, et offrir `SetParameter`, `ResetParameter` et `TryGetParameter` sur le composant ; garder les valeurs d'une entité.
  - Dépend de : 1.1.
  - Fichiers : `Runtime/`, `ParticleSystemComponent.cs`, `EditorEntityJsonSerializer.cs`.
  - Validation : scénarios de lecture, d'entité et du jeu, en `Update` et en `Step` ; aucune allocation ; références et mesure comparées à celles de la pile ; copie, rechargement et `Restart`.
  - Commit : `feat(particles): read the effect parameters while playing`
  - Résultat (2027-01-02) : `SetParameter`, `ResetParameter`, `TryGetParameter` et `ParameterOverrides` sur le composant, clé `parameters` de l'entité. Une instance garde sa copie des seuls modules liés, relue de l'asset à chaque pas ; un effet sans lien passe par les mêmes modules qu'avant. La force et sa courbe sont multipliées à la lecture, pour agir sur les particules déjà nées. Une valeur multipliée est ramenée aux bornes du réglage. Les grilles (`x_grid`, `yaw_degrees`, `jitter_x`…) n'acceptent plus de lien : les changer en jeu allouerait. `SetParameter` rend `false` tant qu'aucun effet n'est chargé. Empreintes de référence inchangées ; aucune allocation avec des valeurs changées à chaque pas. Mesure en Release, une série, µs/pas (fin de phase 2 de la pile entre parenthèses) : simple 17,8 (17,8 à 18,4), courbes 49,9 (50,2 à 50,9), quatre forces 67,0 (66,5 à 67,1), sol 26,1 (25,3 à 25,6), rubans 44,1 (43,3), 10 000 particules 217 (209 à 212) ; aucun seuil franchi. Builds des deux solutions sans erreur, 1286 tests réussis, 1 ignoré.
- [x] ✅ 1.3 Transmettre les paramètres d'un `.vfx` à son élément `particles`.
  - Dépend de : 1.2.
  - Fichiers : `VisualEffectElements.cs`, `VisualEffectValidator.cs`, `VisualEffectRuntime.cs`, `VisualEffectAssetJsonSerializer.cs`, `VisualEffectAssetJsonWriter.cs`.
  - Validation : scénario « Puissance transmise », refus, octets inchangés pour chaque `.vfx` de `Projects/`.
  - Commit : `feat(effects): give parameters to the particles of a visual effect`
  - Résultat (2027-01-02) : clé `parameters` de l'élément `particles`, version 18 du `.vfx` écrite seulement si elle est utilisée. Chaque entrée a une seule forme : `value` (nombre, `{x,y,z}` ou `{r,g,b,a}` de 0 à 1), `parameter` (un nombre) ou `parameters` (trois ou quatre noms, un nom vide garde la composante). Une composante de couleur va de 0 à 1, comme les couleurs d'un `.vfx`. Un paramètre absent ou d'une autre forme empêche l'effet de démarrer. Aucun `.vfx` de `Projects/` ne change de version. 1346 tests des effets réussis après la mise à jour des deux tests qui nommaient la version 17 ; builds des deux solutions sans erreur.
- [x] ✅ 1.4 Ajouter l'action de cutscene `SetParticleParameter`.
  - Dépend de : 1.2.
  - Fichiers : `CasaEngine/Framework/Cutscenes/`, catalogue d'actions de l'éditeur.
  - Validation : plusieurs cadences, saut, entité sans composant ou avec deux, catalogue.
  - Commit : `feat(cutscenes): change a particle parameter over time`
  - Résultat (2027-01-02) : action `SetParticleParameter` (`entity`, `parameter`, `value`, `duration` en secondes, `wait` vrai par défaut), catalogue, inspecteur, résumé, timeline et validation compris. Elle règle un paramètre de type nombre ; l'entité a exactement un composant de particules, sinon la lecture échoue avec un message. Le moteur n'a pas de « passer la cutscene » : un jeu passe une cutscene en arrêtant sa lecture. Toute fin de lecture (terminée, arrêtée, échouée, remplacée) donne donc aussitôt la valeur finale aux changements en cours, même non attendus. Une action ultérieure sur le même paramètre reprend la main. 4300 tests de cutscene réussis ; builds des deux solutions sans erreur.

- [x] ✅ 1.5 Corriger les défauts 1 à 3 de la relecture de la phase 1.
  - Validation : un test rouge avant, vert après, pour chacun.
  - Commit : `fix(particles): keep bound values from stopping a rotation, breaking a ribbon or hiding a bad entity value`
  - Résultat (2027-01-02) : une rotation de modèle liée existe quelle que soit la valeur de départ ; un axe de ruban ramené à zéro donne un ruban sans largeur, fini ; une valeur d'entité mal formée nomme le composant et le paramètre. Les trois tests étaient rouges avant. Tests des particules réussis.
- [x] ✅ 1.6 Tester la fin d'une lecture de cutscene sur échec et sur remplacement (défaut 7).
  - Commit : `test(cutscenes): cover a failed and a replaced play for a particle change`
  - Résultat (2027-01-02) : les deux cas sont testés et conformes ; 24 tests de l'action réussis.

## 2. Éditeur

- [x] ✅ 2.1 Éditer les paramètres et les liens d'un `.particle`, avec les valeurs d'essai de l'aperçu, et les commandes à distance correspondantes.
  - Dépend de : 1.2.
  - Fichiers : `ParticleAssetInspectorPanel.cs`, `ParticlePreviewViewport.cs`, `EditorRemoteParticleCommands.cs`.
  - Validation : tests d'ajout, renommage, retrait refusé, lien, annulation, enregistrement et commandes.
  - Commit : `feat(editor): edit the parameters of a particle effect`
  - Résultat (2027-01-02) : catégorie « parameters » du panneau, lien par réglage dans les modules, valeurs d'essai de l'aperçu hors historique, commandes `particle.add_parameter` et `particle.remove_parameter` (liste des commandes du guide de pilotage mise à jour). Tests éditeur et particules : 2009 réussis, 1 ignoré (`ParticleStackReferenceTests` non relancée, le runtime n'est pas touché). Captures faites avec la tâche 2.2.
- [x] ✅ 2.2 Montrer les paramètres sur une entité et sur l'élément `particles` d'un `.vfx`, avec retour au défaut.
  - Dépend de : 1.3, 2.1.
  - Fichiers : Inspector d'entité, `EditorInspectorOptions.cs`, `VisualEffectAssetInspectorPanel.cs`.
  - Validation : tests d'édition, d'annulation et d'enregistrement ; éditeur lancé et capturé sur une copie de projet.
  - Commit : `feat(editor): set particle parameters on entities and effects`
  - Résultat (2027-01-02) : section « Parameters » du composant de particules (retour au défaut = aucune valeur gardée par l'entité ; écrire la valeur par défaut revient au même), source par paramètre sur l'élément `particles` (défaut, constante, paramètre de l'effet visuel), commande `particle.set_entity_parameter`. Corrigé au passage : à distance, `null` était lu comme un argument absent, donc délier un réglage par `particle.set_property` échouait (test rouge puis vert). Tests éditeur : 922 réussis ; les deux solutions compilent. Éditeur essayé sur une copie de SampleProject, captures `particules-parametres-2` à `5`.

- [x] ✅ 2.3 Avertir, dans la validation de la cutscene, d'un `SetParticleParameter` non attendu dont la durée dépasse la fin de la séquence.
  - Dépend de : 1.4.
  - Validation : tests de l'avertissement et de son absence ; la cutscene reste jouable.
  - Commit : `feat(cutscenes): warn about a particle change that outlasts its sequence`
  - Résultat (2027-01-02) : avertissement dans la liste de validation de la cutscene (`CutsceneReadOnlyDocumentBuilder`), « fin de séquence » lue comme la fin de la lecture, puisque c'est là que la valeur saute. Aucun avertissement quand cette fin ne se connaît pas avant de jouer (boucle sans fin, tirage au hasard, action de durée inconnue pas terminée au début du changement), quand la cutscene a déjà une erreur, ni pour une action dans une boucle autre qu'en comptant son dernier tour. Tests cutscenes et particules : 5716 réussis, 1 ignoré ; non essayé à l'écran.

## 3. Démo, documents, essai

- [x] ✅ 3.0 Corriger les six défauts mineurs de la relecture de la phase 2.
  - Validation : tests rouges avant, verts après, quand le défaut est testable.
  - Commit : `fix(particles): fix the defects of the effect parameter review`
  - Résultat (2027-01-02) : A, une limite `min` ou `max` se retire à distance avec `null` ; B, plus d'avertissement de cutscene quand une action suivante reprend le paramètre, ni quand une action de durée inconnue tourne à côté ; C, la valeur d'essai de l'aperçu suit l'annulation d'un renommage ou d'un changement de type ; D, la liste « Multiply by parameter » revient au lien réel après un choix refusé ; E, une valeur d'entité que l'effet n'utilise pas se retire (bouton dans l'Inspector, `null` à distance), une entrée d'historique ; F, résumés XML remis en place, `ParticleParameterValue.DefaultOf` rendu public au lieu d'être répété, message à distance propre quand aucun effet n'est chargé. Les tests de A à E étaient rouges avant. 5722 tests particules et cutscenes verts, 1 ignoré (sans `ParticleStackReferenceTests`). Le bouton de retrait de E n'est pas testé : il faut une fenêtre ; l'opération l'est par la commande à distance.
- [x] ✅ 3.1 Ajouter à `ParticleModulesDemo` un état où deux entités jouent le même effet avec des valeurs différentes, l'une changée en cours de jeu, et son `.particle`.
  - Dépend de : 2.1.
  - Validation : démo lancée et capturée.
  - Commit : `feat(demos): show particle effect parameters`
  - Résultat (2027-01-02) : état 10 de la démo, `Content/Particles/parameter_fountain.particle` (paramètres `density` et `tint`) joué par deux entités, l'une avec ses valeurs, l'autre dont le jeu fait varier la densité. Démo lancée et capturée.
- [x] ✅ 3.2 Mettre à jour les documents de « Documentation Impact ».
  - Dépend de : 1.4, 2.2, 3.1.
  - Validation : `python -I Tools/check_docs.py --strict`, `openspec validate add-particle-effect-parameters --strict`.
  - Commit : `docs(particles): describe the effect parameters`
  - Résultat (2027-01-02) : guides moteur (particles, particle-system-features, visual-effects, cutscenes et référence des actions), guides éditeur (particules, cutscenes, contrôle à distance), architecture, tutoriel (partie C), couverture, ADR-0657, deux captures dans `docs/images/editor/`. Les trois phrases fausses relevées par la relecture de la phase 1 sont corrigées, ainsi que le nombre d'actions de cutscene (46). Les deux choix confirmés par l'auteur, le défaut qui suit ensuite le défaut de l'effet et le renommage signalé à la lecture seule pour une cutscene sont écrits. Au passage, défaut corrigé à part (`b261046c0`) : l'Inspector affichait la version 12 pour un effet enregistré en 11. `check_docs.py --strict` : 0 violation ; `openspec validate --strict` : valide. La relecture indépendante des documents n'est pas faite par ce worker.
- [ ] 🧪 3.3 Jouer l'essai : déclarer un paramètre, le lier, régler deux entités, le changer depuis un `.vfx` et une cutscene, annuler, enregistrer, relire. Relecture indépendante et suite complète par groupes sous le chien de garde.
  - Dépend de : 3.2.
  - Validation : captures et compte rendu pour l'auteur.
  - Commit : `docs(openspec): record the trial of the particle effect parameters`
  - Résultat (2027-01-02) : essai joué sur une copie, captures `particules-parametres-essai-*.png` ; déclaration, lien, deux entités, `.vfx` (constante), avertissement de cutscene et résultat en jeu vérifiés. Restent la suite complète par groupes et la relecture indépendante de la phase 3, non faites par ce worker (tests ciblés seulement, règles du lot), et le choix d'une couleur au sélecteur dans un `.vfx`, que les gestes injectés n'ont pas validé.

  **Suite complète.** Lot jour 8 (`integration/day-lot-8`, `714da9676`, MGUI `140f9ae5`), 2027-01-02 : suite complète par groupes sous le chien de garde, MGUI 6089 tests réussis (24 groupes), moteur 26065 réussis et 1 mesure non lancée (43 groupes), aucun échec. Les tâches encore ouvertes le restent.

## Points ouverts

- **Q1. Trois types suffisent-ils ?** Conseil : oui. Une texture en paramètre touche au regroupement des dessins ; à faire si un jeu le demande.
- **Q2. L'action de cutscene dès maintenant ?** Conseil : oui, un commit. Sans elle, une cutscene ne règle que les particules d'un `.vfx`.
- **Q3. Une piste de `.vfx` qui anime un paramètre ?** Conseil : plus tard ; les courbes du `.particle` couvrent déjà la vie d'une particule.

Réponses de l'auteur aux questions de la relecture de la phase 1 (2027-01-02), closes :

- Un changement non attendu encore en cours à la fin normale saute à sa valeur finale ; l'éditeur avertit quand sa durée dépasse la fin de la séquence (tâche 2.3).
- Une action pas encore commencée n'est pas appliquée à l'arrêt.
- Vecteur et couleur depuis une cutscene : plus tard.

Choix confirmés par l'auteur après la phase 2 (2027-01-02), clos :

- Écrire la valeur par défaut d'un paramètre sur une entité retire sa valeur propre : l'entité suit ensuite le défaut de l'effet.
- L'avertissement de cutscene se tait quand la fin ne se connaît pas.

## Workflow follow-up

- Une fois accepté par l'auteur, ADR-0657 passe en `Accepted`.
