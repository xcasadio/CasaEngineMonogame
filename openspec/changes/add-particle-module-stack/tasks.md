# Tasks

Branche : `feat/particle-module-stack`, depuis `32b6742fe`. Avant la tâche 1.1, la mettre à jour avec `main` une fois `add-particle-ribbons-and-stretch` et `add-smoothed-trails` livrés.

Plan approuvé par l'auteur (2027-01-01). Branche mise à jour avec `feat/finish-trails` (`de77732c8`, qui contient `main`) avant la tâche 1.1.

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked. Une tâche, un commit, qui contient la mise à jour de ce fichier. Après chaque tâche de code : builds des deux solutions et tests ciblés `CasaEngine.Tests.Particles.` et `CasaEngine.Tests.Effects.`.

## 1. Runtime et format

- [x] ✅ 1.1 Capturer les références avant tout changement : empreintes de chaque `.particle` de `Projects/` et de cas couvrant chaque réglage (morts mêlées, rubans qui survivent, sous-émetteurs, sol, forces, maillages), en `Update` et en `Step`, particules, ordre, hasard, limites et paquets. Ajouter un jeu de fichiers écrits pour le test : pour chaque version lue, de 1 à la dernière, chaque champ absent puis différent de son défaut. Une liste des clés du lecteur fait échouer le test si un champ n'est pas couvert. Mesure en Release de six effets (simple, courbes, quatre forces, sol, rubans, 10 000 particules), médiane de plusieurs séries, moins d'une minute.
  - Dépend de : accord de l'auteur, rubans et lissage livrés.
  - Fichiers : `CasaEngine.Tests/Particles/`.
  - Validation : deux captures de suite identiques ; chiffres notés ici.
  - Commit : `test(particles): capture the playback before the module stack`
  - Références : `ParticleStackReferences.txt` (35 fichiers de `Projects/`, 11 profils à toutes les versions, dessin des maillages en 3 et 10). Deux captures de suite identiques. Les documents sont du JSON seul : ils ne changent pas avec le modèle C#. Nouvelle capture : `CASA_PARTICLE_CAPTURE=<dossier>` (le test échoue exprès).
  - Sept champs n'ont aucun effet sur les empreintes quand on les retire : leur valeur égale le défaut (`enabled`, `looping`, `trail.draw_particle`, couverts par leur valeur inverse) ou le calcul ne les lit pas (`name`, clés d'alpha et temps des clés de `initial.start_color`).
  - Mesure en Release avant changement (2027-01-01, machine sans autre `testhost`), médiane de 15 séries, µs par pas, 0 octet alloué sur 300 pas : simple 39,28 ; courbes 49,08 ; quatre forces 97,32 ; sol 63,47 (bimodal, minimum 44,86) ; rubans 43,37 ; 10 000 particules 416,91. Lancer : `CASA_PARTICLE_MEASURE=<fichier>`, filtre `ParticleStackPerformanceTests`, `-c Release`.
- [x] ✅ 1.2 Remplacer `FixedParticleEmitterRuntimeModules` par les passes compilées (D3), encore construites depuis les propriétés fixes.
  - Dépend de : 1.1.
  - Fichiers : `CasaEngine/Framework/Particles/Runtime/`.
  - Validation : références identiques, aucune allocation, mesure comparée à 1.1 ; arrêt en ⚠️ au-delà du seuil.
  - Commit : `refactor(particles): run an emitter as compiled passes`
  - Résultat (2027-01-01) : `ParticleEmitterProgram`. Références identiques ; 2352 tests `Particles` et `Effects`. Les passes de taille, couleur, opacité et flipbook dorment tant que leur réglage n'a rien changé, puis restent éveillées : un réglage modifié pendant le jeu est suivi (test `ParticleLiveDefinitionTests`, rouge puis vert). Les passes de forces, de mouvement, d'orientation et de maillage sont décidées à la construction, comme avant. Coût du correctif : à 2,5 % près des chiffres ci-dessous.
  - Mesure en Release contre 1.1, trois alternances avant/après, sans compilation étagée (`DOTNET_TieredCompilation=0` : avec elle la première mesure est bimodale), médiane en µs par pas, 0 octet alloué : simple 48,23 → 19,46 ; courbes 59,39 → 47,82 ; quatre forces 104,53 → 67,48 ; sol 56,26 → 27,55 ; rubans 57,48 → 43,71 ; 10 000 particules 529,46 → 231,55. Aucun seuil franchi.
- [x] ✅ 1.3 Créer la liste `Modules` et la description des types ; y passer les modules de mise à jour ; retirer `Simulation` et `Collision`, avec leurs appels (moteur, éditeur, démos, tests). L'écriture garde le format actuel.
  - Dépend de : 1.2.
  - Fichiers : `Authoring/`, `Serialization/`, `Runtime/`, `ParticleEffectAssetJsonWriter.cs`, appelants.
  - Validation : références et octets identiques ; tests de l'ordre par groupe, des doubles et des modules coupés.
  - Commit : `feat(particles): hold the update settings in a module stack`
  - Q6 tranché (option A) : les forces sont tirées dans l'ordre de la pile, tous types mêlés ; la conversion et l'écriture gardent leur ordre relatif d'un groupe à l'autre (l'éditeur aussi, en 2.1). Un rang par tirage et non par type : `flipbook` et `mesh_rotation` tirent à deux rangs (D2).
  - Seuil de 5 % : pour 1.3 et les suivantes, la base est la mesure de 1.2 ci-dessus.
  - Résultat (2027-01-01) : `EmitterModule`, `EmitterModuleType`, les modules de mise à jour et `MeshRotationModule` (ses deux réglages de `simulation` ; les autres arrivent en 1.4) ; `SimulationSpace` sur l'émetteur. Références de jeu et octets écrits identiques (`ParticleStackReferences.txt`, octets capturés sur l'ancienne écriture avant la tâche) ; 2479 tests ciblés puis 8 tests de pile (`ParticleModuleStackTests`). Deux solutions sans erreur. Éditeur non lancé : les lignes de l'Inspector sont couvertes par ses tests.
  - La description d'un type couvre clé, libellé, groupe et nombre. La description de ses réglages (D6) arrivera avec son premier lecteur, en 1.6.
  - Jusqu'au format N : `GravityModule` garde en interne le couple gravité et facteur ; `ParticleUpdateSettings` (`EditorServices`) présente la pile à l'Inspector comme avant ; l'écriture refuse un module coupé ou répété hors forces.
  - La présence des modules est lue à la construction : un réglage changé pendant le jeu n'est suivi que si son module est déjà là.
  - Mesure en Release contre 1.2, trois alternances, médiane en µs par pas, 0 octet alloué : simple 20,18 → 18,14 ; courbes 48,82 → 50,57 (+3,6 %) ; quatre forces 69,46 → 66,98 ; sol 28,41 → 25,95 ; rubans 44,84 → 43,55 ; 10 000 particules 237,64 → 213,91. Une première version par particule coûtait +23 % sur les courbes : les passes bouclent maintenant sur les modules autour des particules.
- [x] ✅ 1.4 Même travail pour l'émission et la naissance : retirer `Emission`, `Shape`, `Initial` et `Flip`.
  - Dépend de : 1.3.
  - Fichiers : les mêmes, `ParticleShapeSampler.cs`, `ParticleMeshMotion.cs`.
  - Validation : références et octets identiques ; déplacer un module ne change aucun tirage.
  - Commit : `feat(particles): hold the emission and birth settings in the module stack`
  - Résultat (2027-01-02) : `RateModule`, `BurstsModule`, `ParticleModule`, `ShapeModule`, `AddVelocityModule`, `FlipModule`, et les réglages de maillage de la naissance dans `MeshRotationModule`. Références de jeu et octets écrits identiques ; 2925 tests ciblés et 1 ignoré, puis 12 tests de pile et 228 des autres classes touchées. Deux solutions sans erreur. Éditeur non lancé.
  - La conversion n'ajoute un module que pour une valeur différente de ce que l'écriture met en son absence.
  - Conséquence de D5 en C# : un émetteur neuf n'émet plus 10 particules par seconde. Les démos, le bouton « Add Emitter » et les tests qui comptaient dessus portent maintenant un module `rate`. Les préréglages Smoke Puff et Spark Burst gardent leurs 10 par seconde à côté de leur rafale, comme avant.
  - `ParticleUpdateSettings` devient `ParticleEmitterSettings`.
  - Mesure en Release contre 1.2, trois alternances, médiane en µs par pas, 0 octet alloué : simple 20,32 → 18,35 ; courbes 49,32 → 51,05 (+3,5 %) ; quatre forces 69,03 → 72,20 (+4,6 %, minimum −1,8 %) ; sol 27,92 → 28,01 ; rubans 44,27 → 44,05 ; 10 000 particules 238,13 → 218,42.
- [x] ✅ 1.5 Même travail pour le dessin : retirer `Renderer` et `Trail`.
  - Dépend de : 1.4.
  - Fichiers : les mêmes, `Rendering/`, `ParticleSystemComponent.cs`, `VisualEffectRuntime.cs`.
  - Validation : références, paquets et octets identiques ; tests graphiques de particules, en série.
  - Commit : `feat(particles): hold the drawing settings in the module stack`
  - Résultat (2027-01-02) : `DrawModule` (fixe), `FlipbookModule`, `RibbonModule` (ancien `ParticleTrailModule`). Références de jeu, paquets et octets écrits identiques ; 3136 tests ciblés (graphiques compris) et 1 ignoré, puis 15 tests de pile. Deux solutions sans erreur. Éditeur non lancé.
  - La conversion ajoute un module `flipbook` dès que le réglage lu diffère de celui qu'un émetteur sans module écrit, courbe comprise.
  - Mesure en Release contre 1.2, trois alternances, médiane en µs par pas, 0 octet alloué : simple 20,16 → 18,09 ; courbes 49,08 → 50,86 (+3,6 %) ; quatre forces 68,99 → 67,67 ; sol 28,03 → 26,58 ; rubans 44,25 → 43,71 ; 10 000 particules 238,20 → 215,88.
- [x] ✅ 1.6 Écrire et lire la version N (D4), supprimer l'ancienne écriture, convertir les anciens fichiers au chargement. Mettre à jour les scripts de `Tools/` et les tests d'octets concernés.
  - Dépend de : 1.5.
  - Fichiers : `ParticleEffectAssetJsonSerializer.cs`, `ParticleEffectAssetJsonWriter.cs`, `ParticleEffectAsset.cs`.
  - Validation : scénarios « Format de la pile » ; scénarios « Enregistrer un ancien fichier sans changer l'image » sur tout le jeu de fichiers de 1.1, versions 2 et 3 comprises : lu, écrit, relu, mêmes empreintes ; aucun fichier de `Projects/` modifié.
  - Commit : `feat(particles): write the module stack in the particle format`
  - La description des réglages (D6) est dans `EmitterModuleSettings` ; le lecteur et l'écriture la suivent tous deux, un réglage inconnu est refusé avec son chemin.
  - L'écriture ne produit que la version 11. `MigrateToCurrent`, membre public, est supprimé : rupture d'API à signaler.
  - La gravité d'un ancien fichier devient l'accélération produit de la gravité par son facteur ; un produit nul est gardé, le signe du zéro change sinon la lecture de deux échantillons.
  - Les tests de byte à byte contre l'ancienne écriture sont supprimés ; les anciennes versions sont produites pour les tests par `FixedGroupParticleDocument`, copie figée de l'ancienne écriture. Les empreintes de lecture sont inchangées.
  - Les scripts de `Tools/` gardent leur version ancienne, convertie au chargement : les faire écrire en version 11 changerait les fichiers de `Projects/` à la prochaine exécution. Seuls leurs commentaires changent.
  - Validation : 3161 tests ciblés réussis, 1 ignoré ; les deux solutions compilent sans erreur ; `check_docs --strict` et `openspec validate --strict` sans écart. Éditeur non lancé ; performance non remesurée (seuls le chargement et l'écriture changent).

### Défauts de la relecture de la phase 1

Relecture : `revue-particle-module-stack-phase1-2027-01-02.md`. Le défaut 4 (l'éditeur ne montre que le premier module de chaque type) est traité par la tâche 2.1.

- [x] ✅ D1 Lire courbes, dégradés et objets imbriqués de la version 11 sans rien laisser tomber ; une courbe sans clé d'un ancien fichier est convertie en une courbe constante à 0, qui se lit de même.
- [x] ✅ D2 Refuser une clé inconnue de la racine ou d'un émetteur en version 11.
- [x] ✅ D3 Donner les chemins d'erreur de la version 11 avec le rang du module.
- [x] ✅ D5 Livrer la table des membres C# (D8) dans la documentation (`particle-system-features.md`, « Moving C# code from the fixed groups »).
- [x] ✅ D6 Mettre à jour les documents restés sur l'ancien modèle, dont la commande `jq` du tutoriel, essayée sur un document écrit par la version 11 ; les deux documents `particle-system-v1-v2-migration*.md` sont supprimés, comme le plan le prévoit.
- [x] ✅ D7 Donner le message, et non une référence nulle, quand un module fixe a été retiré par du code.

### Défauts de la relecture de la phase 2

Relecture : `revue-particle-module-stack-phase2-2027-01-02.md`.

- [x] ✅ R1 Ne jamais retirer la dernière clé d'une courbe (bouton grisé) et remettre l'état d'avant quand l'historique ne peut pas prendre un changement. Les autres listes (clés de couleur et d'alpha, bursts, émetteurs) peuvent être vidées et l'effet s'enregistre encore ; voir Q8.
- [x] ✅ R2 Tutoriel, guide de l'éditeur et couverture : modules à la place des anciens groupes, clé `rate`.
- [x] ✅ R3 Les tests d'annulation comparent les valeurs, l'identité des modules et la sélection.
- [x] ✅ R4 `particle.set_property` rend `warning` quand il coupe un module dont autre chose dépend.
- [x] ✅ R5 Branche morte d'`AddBurst`, double `<summary>` et lien mort d'ADR-0656 retirés ; message d'erreur avec la bonne adresse (Q7).

## 2. Éditeur

- [x] ✅ 2.1 Montrer la pile dans l'Inspector et System Overview, avec toutes les actions et une ligne par réglage ; timeline avec plusieurs modules `bursts` ; préréglages.
  - Dépend de : 1.6.
  - Fichiers : `ParticleAssetInspectorPanel.cs`, `SystemOverviewCanvas.cs`, `ParticleTimelinePanel.cs`, `ParticleTimelineProjection.cs`, `ParticleEmitterPresets.cs`.
  - Validation : tests de chaque action, de son annulation, de l'enregistrement et de la sélection ; un fichier de version 2 et un de version 3 ouverts puis enregistrés par le panneau gardent leurs empreintes, et ouverts seulement gardent leurs octets ; éditeur lancé et capturé sur une copie de projet.
  - Résultat (2027-01-02) : pile montrée et modifiée dans System Overview et l'Inspector, une piste par module `bursts`, avertissement en ligne d'état ; écarts notés dans `design.md`. Tests ciblés : 92 sur les panneaux et 3243 sur les particules, effets et inspecteurs avant les dernières retouches d'aspect. Éditeur lancé sur une copie de `SampleProject` et piloté par rejeu d'entrées. Les préréglages n'ont pas changé.
  - Commit : `feat(editor): edit the module stack of a particle emitter`
- [x] ✅ 2.2 Mettre les commandes à distance sur la pile et retirer les clés courtes, options de démarrage comprises.
  - Dépend de : 2.1.
  - Fichiers : `EditorRemoteParticleCommands.cs`, `GameEditor.cs`, `Tools/automation-smokes.sh`.
  - Validation : tests des commandes, bornes, annulation, adresse inconnue.
  - Commit : `feat(remote): address the modules of a particle emitter`
  - Résultat (2027-01-02) : `particle.get` rend la pile ; `add_module`, `remove_module`, `move_module` ; adresses `asset.*`, `emitterN.*`, `emitterN.modules[M].*`. Toute adresse exige son préfixe : la forme sans `emitterN.` disparaît avec les clés courtes. Une courbe ou un dégradé prend aussi un nom de préréglage. 4222 tests ciblés, puis les classes corrigées ; commandes jouées sur l'éditeur.
  - Mesure de fin de phase 2 (2027-01-02, Release, machine libre, deux séries, µs/pas, base de 1.2 entre parenthèses) : simple 17,8 à 18,4 (20,16), courbes 50,2 à 50,9 (49,08, +2 à +4 %), quatre forces 66,5 à 67,1 (68,99), sol 25,3 à 25,6 (28,03), rubans 43,3 (44,25), 10 000 particules 209 à 212 (238,20) ; aucune allocation. Sous le seuil de 5 %.

## 3. Démo, documents, essai

- [x] ✅ 3.1 Ajouter à `ParticleModulesDemo` un état qui montre le même effet avec un module doublé, un module coupé et deux ordres d'`orbit` et `radial`, et son `.particle`.
  - Dépend de : 2.1.
  - Fichiers : `ParticleModulesDemo.cs`, `Projects/SampleProject/Particles/`.
  - Validation : démo lancée et capturée.
  - Commit : `feat(demos): show a particle module stack`
  - Résultat (2027-01-02) : état 9 de `ParticleModulesDemo` et `Spiral_ModuleStack.particle` (les quatre variantes, les deux dernières coupées), avec sa référence de lecture. Démo lancée et capturée. L'écart entre les deux ordres reste petit (quelques pixels) : c'est l'effet réel d'un pas à 60 Hz. 1156 tests des particules réussis, 1 ignoré.
- [x] ✅ 3.2 Mettre à jour les documents de « Documentation Impact » et y livrer la table des anciens et nouveaux membres C# (D8), dans `docs/engine/particle-system-features.md`.
  - Dépend de : 2.2, 3.1.
  - Fichiers : ceux de la proposition.
  - Validation : chaque ancien membre public a une ligne et chaque nouveau nom existe dans le code ; `python -I Tools/check_docs.py --strict`, `openspec validate add-particle-module-stack --strict`.
  - Commit : `docs(particles): describe the module stack`
  - Résultat (2027-01-02) : les documents avaient suivi les phases 1 et 2 ; restaient les notes de conception (réduites à ce qui n’existe pas), le guide du moteur (pile et démo), la table des membres (`ClearMeshRotation` ajouté) et les captures : document `Sparks` et préréglage du tutoriel refaits, capture de la pile ajoutée. `check_docs --strict` et `openspec validate --strict` sans écart.
- [x] ✅ 3.3 Jouer l'essai : ouvrir un ancien effet de version 2 et un de version 3, les enregistrer et comparer leur image ; ajouter, couper, déplacer, annuler, enregistrer, relire, voir en jeu. Comparer les images d'anciens effets avant et après. Relecture indépendante et suite complète par groupes sous le chien de garde.
  - Dépend de : 3.2.
  - Validation : captures et compte rendu pour l'auteur.
  - Commit : `docs(openspec): record the trial of the particle module stack`
  - Résultat (2027-01-02) : essai joué, compte rendu et images dans `E:/temp-ai/CasaEngineMonogame/particle-stack-essai-2027-01-02/`. Dans les démos, `main` et la branche : un effet de version 2, le même modifié et un effet de version 3 (`1-anciens-avant-apres.png`) ; les deux effets non modifiés donnent la même image, la modification seule change l'image. La preuve sur l'ensemble des anciens fichiers vient de `ParticleStackReferenceTests` : les empreintes de lecture des fichiers de `Projects/`, prises avant le changement de modèle (`63d5312b2`), sont inchangées ; celles des documents écrits pour chaque version le sont aussi, sauf `sub_emitters` et `trail`, reprises après la fusion de `main` (`ead9c3d4e`). Un fichier de version 2 et un de version 3 enregistrés en version 11 donnent la même image ; ajout, déplacement, coupure, annulation, enregistrement et réouverture conformes. Relecture indépendante faite (`E:/temp-ai/CasaEngineMonogame/revue-particle-module-stack-phase3-2027-01-02.md`). L'auteur a accepté les captures et les écarts à la maquette.
  **Suite complète.** Lot jour 7 (`integration/day-lot-7`, `d161c091a`, MGUI `13ba663b`), 2027-01-02 : suite complète par groupes sous le chien de garde, MGUI 6002 tests réussis (24 groupes), moteur 25928 réussis et 1 mesure non lancée (43 groupes), aucun échec ; les deux solutions 0 erreur, `openspec validate --all` 130/130, `check_docs.py --strict` 0.
  - Suites de la relecture (2027-01-02) : retirer un émetteur retire les règles de sous-émetteur qui le visent, et une modification pendant un Play est refusée au lieu de rester en mémoire hors de l'historique (reproduite par un test, puis corrigée). Aucune commande à distance ne retire un émetteur ; les commandes de module passent par la même voie et rendent l'erreur pendant un Play.

  **Suite complète.** Lot jour 8 (`integration/day-lot-8`, `714da9676`, MGUI `140f9ae5`), 2027-01-02 : suite complète par groupes sous le chien de garde, MGUI 6089 tests réussis (24 groupes), moteur 26065 réussis et 1 mesure non lancée (43 groupes), aucun échec. Les tâches encore ouvertes le restent.

## Points ouverts

Aucun.

- Q1 à Q5 : réglées à l'approbation du plan, conseils suivis (rupture de l'API, écriture en version 11, liste de types fermée, pas de nouveau module ici, seuil de 5 % tenu).
- Q6 : ordre des tirages des forces, option A (2027-01-01, D2).
- Q7 : le préfixe `emitterN.` des réglages d'émetteur est gardé (auteur, 2027-01-02).
- Q8 : retirer un émetteur retire aussi les règles de sous-émetteur qui le visent, dans la même entrée d'annulation, avec un avertissement en ligne d'état (auteur, 2027-01-02).

## Workflow follow-up

- ADR-0656 et ADR-0657 : `Accepted`.
- `add-particle-effect-parameters` commence après la tâche 2.2.
