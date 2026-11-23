# Plan agent IA — Cycle de vie des composants d'entité

Plan d'exécution du chantier décrit dans [analysis-component-lifecycle.md](../audits/analysis-component-lifecycle.md) (audit du 2026-11-23, 53 défauts L1 à L55 : 12 graves, 20 moyens, 21 faibles).
Les décisions D1 → D8 ci-dessous ont été arbitrées avec l'auteur le 2026-11-22 et le 2026-11-23 : **ce plan les applique, il ne les rediscute pas**.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

> **Quand écrire un plan** : dès que le travail demande plus d'un commit. En dessous, exécution directe avec le rapport de fin de tâche d'`AGENTS.md`.
> **Avant d'écrire le plan** : poser toutes les questions en une seule fois ; ne rien inventer, ne rien supposer.
> **Après approbation** : exécution autonome, tâche par tâche ; arrêt uniquement sur ⚠️ Blocked.

## Objectif

Un moteur où un composant peut s'inscrire auprès d'un système (rendu, audio, physique) dans ses propres rappels et en être retiré de façon fiable, sur tous les chemins, éditeur compris. Trois tranches, **approuvées une à une** :

1. **Tranche 1 — bugs confirmés, sans changement d'API** : chaque sortie d'un monde détache, la ré-entrée est sûre, la physique et les sprites rendent ce qu'ils tiennent, l'éditeur n'active plus avant l'entrée, un échec d'entrée ne laisse rien derrière lui, le monde courant est vidé à la sortie du jeu. **Seule cette tranche est soumise à l'approbation maintenant.**
2. **Tranche 2 — le contrat** : `OnEnable` / `OnDisable` appariés par le moteur sur tous les chemins ; état activé et visible hérité des entités parentes, avec notification ; un composant inactif n'est ni mis à jour ni dessiné ; appariement de `OnBeginPlay` et `OnEndPlay`. Son détail est écrit ici à grands traits ; il sera complété, relu et soumis après la clôture de la tranche 1.
3. **Tranche 3 — jeux et clôture** : jeux corrigés ou signalés, page de doc, note pour Alundra, note `conclusion-pour-T3.md`, rapport de fin. Même règle d'approbation.

## État vérifié du dépôt (2026-11-23)

- Branche `chantier/component-lifecycle` du moteur, créée depuis `origin/main` `abcb2942b`, dans le clone du sous-module du worktree `D:/development/repo/RacingGame/.claude/worktrees/modest-elbakyan-6eaef4`. Un commit : `266b43159` (le rapport d'audit). Arbre propre, aucune modification préexistante de l'auteur.
- Les lignes citées dans ce plan sont celles de `abcb2942b`, relues dans l'audit et par trois vérificateurs frais.
- Entrées d'un composant : `Attach` (setter de `RootComponent` `Entity.cs:70-90`, `AddComponent` `:311-331`, `AddChildComponent` `SceneComponent.cs:442-447`), `Initialize` (seule garde du cycle, `ObjectBase.cs:44-51`), `InitializeWithWorld` (sans garde, `Entity.cs:252-269`), `OnEnabledValueChange` (`Entity.cs:119-127`, `271-287`), `Detach` (`EntityComponent.cs:72-76`).
- Chemins qui détachent : `World.DetachComponentsOfDiscardedEntity` (`World.cs:280-304`, ADR-0037), appelé par `ClearEntities` (`:313`) et par le retrait d'une racine détruite dans `World.Update` (`:688`). Chemins qui ne détachent pas : `RemoveEntityImmediate` (`:1186-1211`, interne, éditeur seulement), le gestionnaire `ChildRemoved` du monde (`:1253-1257`), `Destroy` sur une entité enfant, un monde abandonné.
- `CasaEngine.EditorServices` et `CasaEngine.Tests` voient les membres `internal` du moteur (`CasaEngine/InternalsVisibleTo.*.cs`) ; `CasaEngine.Editor` ne les voit pas.
- Montages de tests sans GPU : `new World()` et `EditorWorldEditingService.AddEntityReference` (`CasaEngine.Tests/Application/WorldEntityTeardownTests.cs:35-50`) ; jeu et `GameManager` non initialisés construits par réflexion (`WorldChildEntityInWorldListTests.cs:188-210`) ; `WorldVideoHarness` sans périphérique ; `SpatialRig` audio sur le backend de repli. Les tests physiques existants (`CasaEngine.Tests/Physics/`) montrent comment monter un monde avec sa physique.
- Jeux qui dépendent du comportement actuel (audit §7) : RacingGame rappelle exprès `InitializeWithWorld` sur un composant vivant pour reconstruire un modèle (`RacingGame.Gameplay/Components/LegacyCarVisualComponent.cs:68-72`, `RacingGame.Gameplay/GameFramework/RaceStartLight.cs:102-105`) et initialise à la main un enfant qu'il vient d'ajouter (`RaceTrackGeneratorComponent.cs:201-202`) ; RPGDemo ne détruit que des racines ; les démos vident leur monde à la main avant `SetWorldToLoad(World)` ; Alundra compile contre sa propre copie du moteur (sous-module, branche `chantier/theme3`).
- RPGDemo initialise aussi à la main une entité qu'il vient de mettre en file (`Projects/CasaEngine.RPGDemo/Controllers/EnemyState/EnemyDyingState.cs:15-17`) : elle entre deux fois quand la file se vide (effet bénin aujourd'hui, audit §7) ; c'est le jeu qui le cause, traité en C2.
- L'éditeur est un `Game` MonoGame (`CasaEngine.Editor/GameEditor.cs:68`) qui héberge un `CasaEngineGame` (`CasaEngine.Editor/Runtime/HostedEditorGameAdapter.cs:7`) et ne le libère pas à sa fermeture (`GameEditor.cs:535-589`) : une sortie posée dans `CasaEngineGame` ne s'exécute pas quand l'éditeur ferme.
- Une entité clonée construit ses composants de scène enfants par `AddChildComponent` pendant que leur `Owner` est encore l'entité d'origine (`EntityComponent.cs:31-34`, constructeur de copie de `SceneComponent` `:343-351`) ; l'éditeur clone des entités vivantes (`CasaEngine.Editor/Controls/EntitiesPanel.cs:792`, `CasaEngine.Editor/Remote/EditorRemoteEditCommands.cs:201`).
- Premier numéro d'ADR libre : 0157.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Bugs d'abord, contrat ensuite ; un plan par tranches approuvées une à une ; d'abord les bugs confirmés sans changer l'API, avec un test par chemin (auteur, 2026-11-22). |
| D2 | Corriger partout : le comportement correct s'applique à tous les jeux (Alundra, RPGDemo, RacingGame) ; ceux qui dépendaient de l'ancien sont corrigés ou signalés ; une ADR et un test par changement (auteur, 2026-11-22). |
| D3 | Règle d'inscription : les rappels du composant, fiabilisés (modèle `OnEnable` / `OnDisable` d'Unity, enregistrement d'Unreal), et non un parcours du monde ni les évènements du monde (auteur, 2026-11-22). |
| D4 | La « garde sur la réinitialisation » est dans les composants : chaque composant rend sa ré-entrée par `InitializeWithWorld` sûre (il rend ce qu'il tient avant de reprendre), et le moteur cesse de l'appeler deux fois lui-même. Un jeu peut toujours le rappeler pour reconstruire (RacingGame). L'appariement strict vient avec le contrat, tenu par un état interne du moteur (auteur, 2026-11-23, Q1 a). |
| D5 | « Désactivé » : un composant dont l'entité ou une entité parente est désactivée n'est plus mis à jour ni dessiné et il est désinscrit de tout système (corps physiques, voix, mouvement, rendu) ; réactivé, il se réinscrit. Le moteur appelle `OnEnable` / `OnDisable` sur tous les composants, de scène ou non. « Invisible » ne touche que le rendu (dessin, lumières, inscription à un rendu), comme Godot, avec une notification aux composants (auteur, 2026-11-23, Q2 a). |
| D6 | Le moteur vide le monde courant à la sortie du jeu ; `SetWorldToLoad(World)` et `RestoreWorld` gardent la règle « l'appelant possède le monde », écrite dans une ADR ; le contrat met le monde d'édition en sommeil pendant le Play (ses composants reçoivent `OnDisable` au départ, `OnEnable` au retour) (auteur, 2026-11-23, Q3 a). |
| D7 | Alundra est signalé, pas corrigé : une note liste ce qui changera pour lui quand son moteur avancera. Le contrat garde une fin du monde qui part même sans début de jeu, pour que la libération de son `WorldProxy` reste correcte (auteur, 2026-11-23, Q4 a). |
| D8 | Étendue : défauts graves et moyens corrigés, un test chacun ; un défaut faible est corrigé seulement quand le même changement le couvre, les autres sont reportés avec leur raison (auteur, 2026-11-23, Q5 a). |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/component-lifecycle`** du moteur (déjà créée depuis `origin/main`). Ne jamais committer sur `main`. Les corrections du jeu RacingGame (tranche 3) vont sur une branche dédiée du dépôt du jeu, créée depuis la tête du worktree, jamais sur `master` ni `remaster`.
- **Une seule tâche à la fois.** Avant de commencer une tâche, remplacer son icône `⏳` par `🚧`. À la fin, lancer la validation indiquée, remplacer l'icône par `✅`, `🧪` ou `⚠️`, ajouter une courte note de validation sous la tâche, puis **créer un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais au format `type(area): summary`. Le message suggéré est donné dans chaque tâche.
- **Ne jamais pousser.** Le merge sur `main` reste une décision humaine.
- **Ne rien inventer** : toute API, tout fichier, toute règle utilisée existe dans le dépôt, vient d'une réponse de l'auteur, ou d'une doc officielle citée (URL). Sinon : passer la tâche en ⚠️ Blocked, écrire la question dans « Points ouverts », et **s'arrêter**.
- **Build obligatoire** avant de passer une tâche en ✅ dès que du code est touché : `dotnet build CasaEngine.MonoGame.sln` **et** `dotnet build CasaEngine.Editor.MonoGame.sln` (le chantier touche le runtime et l'éditeur) ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` (jamais `--no-build`). Si le build est impossible, la tâche reste 🧪 avec la raison écrite.
- **Verrou de lancement** : `dotnet test`, un jeu, l'éditeur, une démo se lancent seulement sous `D:/development/rgce-run.lock` (création exclusive, relire sa ligne, attendre s'il existe, ne supprimer que sa propre ligne, y compris sur erreur ; aides `artifacts/render-fidelity/scripts/lock.sh` et `lock_patient.sh` du checkout principal du jeu). Jamais pendant un build.
- **Un test par chemin** : chaque chemin d'entrée ou de sortie touché a un test qui dit ce que reçoit un composant (compteurs d'appels sur un composant de test), sur le modèle de `WorldEntityTeardownTests`.
- **Une ADR par décision**, statut `Proposed`, avec le skill `adr`, au premier numéro libre, et l'index `docs/decisions/README.md`.
- Si le code est écrit mais qu'une vérification visuelle ou manuelle manque, utiliser `🧪 Needs testing` et noter précisément ce qui manque.
- **Ne jamais laisser une tâche en 🚧** à la fin d'une session.
- **Ne jamais indexer** les modifications préexistantes de l'auteur : `git add` fichier par fichier, jamais `git add -A` ni `git add .`. Aucune commande git dans `MGUI/` ni `NvgSharp/`.
- **Langue** : ce plan en français ; code, messages de commit, docs de `docs/` et ADR en anglais.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds (`World.Update`, `Entity.Update`, `Draw`) ; le runtime ne dépend pas de l'éditeur ; aucun format de fichier ne change dans ce chantier.
- **Vérification indépendante** : chaque tranche se clôt par un `verifier` frais contre l'énoncé de la tranche (tâche de clôture). Un `REFUTED` met la tranche en pause.
- **Arrêts communs** : un test existant échoue pour une raison que la tâche n'explique pas ; un changement demande une rupture d'API publique (signature, nom, type) dans la tranche 1 ; un jeu de `Projects/` ou RacingGame change de comportement sans que la tâche le prévoie.

## Légende des statuts

- ⏳ Todo : pas encore commencé.
- 🚧 In progress : en cours de modification locale.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : code validé, build/tests OK, commit effectué.
- ⚠️ Blocked : bloqué par une erreur non résolue ou une décision manquante.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` sous le verrou : 0 échec, compte au moins égal au compte de référence de A0 plus les tests ajoutés.
- Fin de tranche 1 : pour chaque chemin de sortie (retrait d'une racine détruite, `ClearEntities`, `Clear`, `RemoveEntityImmediate`, `RemoveChild` dans un monde, `Destroy` d'une entité enfant, sortie du jeu) et pour chaque ré-entrée de l'éditeur (annulation d'une suppression, déplacement), un test dit ce que reçoit un composant de chacune des quatre sortes (racine, enfant de la racine, composant de l'entité, composant d'une entité enfant).
- Smoke : RPGDemo et une démo lancées et quittées sous le verrou, sans exception à la sortie (A8) ; l'éditeur : supprimer, annuler, déplacer une entité à `CollisionComponent` et à `StaticSpriteComponent` sans exception (A9).

---

## Tranche 1 — Bugs confirmés, sans changement d'API

> Relectures (2026-11-23, `plan-verifier` frais). Enveloppe : REVISE (raisons de report manquantes pour sept défauts faibles, `FIX`), puis READY. Tranche 1, premier tour sous deux angles : REVISE, cinq blocages, tous `FIX` (clonage qui faisait entrer les enfants de scène, commandes de la vue hors de la restitution des drapeaux, entité désactivée qui regagnait ses corps, sortie de l'éditeur, composants détachés notifiés sans propriétaire). Second tour : READY et REVISE, trois blocages, tous `FIX` (restitution des drapeaux dans un chemin commun testable sans GPU, rétablissement d'un ajout ou d'une duplication, tests de L16). Relecture de clôture : **READY** ; ses trois remarques sont intégrées (coroutines propres d'un enfant retiré, A1 ; mise à jour du monde après une annulation, A7 ; portée de l'énoncé (1)).

Énoncé de la tranche (ce que le `verifier` de A9 éprouve) : sans aucune signature publique modifiée, (1) toute sortie d'une entité d'un monde parmi celles que liste « Validation globale » (un monde abandonné reste à son appelant, D6) détache une fois chaque composant de son arbre, et une ré-entrée du même objet le rattache et le réinitialise avec le monde ; (2) le moteur n'appelle plus `InitializeWithWorld` deux fois sur un même composant pour une même entrée, et les composants de physique, de sprite, de modèle, d'écouteur, de maillage skinné et de ragdoll supportent une ré-entrée et un `Detach` sans rien laisser derrière eux ; (3) l'éditeur n'active plus une entité avant son entrée et ne force plus sa visibilité ; (4) un échec d'entrée laisse le monde tel qu'avant ; (5) le monde courant d'un jeu est vidé à sa fermeture (l'éditeur : tranche 2, B7) ; (6) chaque comportement changé a son ADR et son test.

Défauts couverts (D8) : graves L1, L2, L4, L5, L7, L8, L22, L30, L37, L39, L42 ; moyens L3, L6, L12, L16, L17, L19, L20, L23, L26, L31, L32, L41, L43, L50 ; faibles couverts par le même changement L13, L14, L33, L40. Le grave L10 et les moyens L9, L11, L21, L38, L45, L48 appartiennent au contrat (tranche 2).

### ✅ A0 — Référence

- Objectif : compte de tests et état de build de référence, avant tout changement.
- Sources : la branche à `266b43159`.
- Étapes :
  1. `dotnet build` des deux solutions ; noter erreurs et avertissements.
  2. `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` sous le verrou ; noter le compte (réussis, ignorés faute de GPU, échecs) et les échecs connus (le test audio isolé du point O7 du plan `render-fidelity-tasks.md` se relance une fois et se signale).
- Validation : comptes écrits sous la tâche.
- Note de validation (2026-11-23, à `8d2a3c87f`) : `dotnet build CasaEngine.MonoGame.sln` 0 erreur, 276 avertissements ; `dotnet build CasaEngine.Editor.MonoGame.sln` 0 erreur, 349 avertissements ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` sous le verrou : **8708 réussis, 0 échec, 0 ignoré** (1 min 13 s), aucun échec connu à relancer. Compte de référence de la tranche : 8708.
- Commit : `docs(ai-agent): record the component life cycle baseline`

### ✅ A1 — Chaque sortie d'un monde détache ; la ré-entrée rattache (L1, L2, L3, L26, L30)

- Objectif : `RemoveEntityImmediate`, le retrait d'une entité enfant d'une entité du monde et la destruction d'une entité enfant détachent tout l'arbre, une fois ; le même objet remis dans un monde (annulation de l'éditeur, déplacement) retrouve ses composants attachés puis initialisés avec le monde.
- Fichiers : `CasaEngine/Framework/Scene/World/World.cs`, `CasaEngine/Framework/Scene/Entities/Entity.cs`, `CasaEngine.EditorServices/EditorWorldEditingService.cs` (`DetachEntity`) ; tests `CasaEngine.Tests/Application/WorldEntityTeardownTests.cs` (ou un fichier voisin) ; ADR.
- Étapes :
  0. Règle préalable, sans laquelle l'éditeur lèverait : `Entity.OnEnabledValueChange` ne prévient que les composants attachés à cette entité (`Owner == this`) ; un composant détaché ne reçoit plus de notification d'activation (aujourd'hui `AnimatedSpriteComponent` et `StaticSpriteComponent` lisent `Owner.IsEnabled` sans garde, `AnimatedSpriteComponent.cs:943-955`, `StaticSpriteComponent.cs:334-342`). Dans `EditorWorldEditingService.DetachEntity`, l'entité enfant est détruite (`Destroy`) avant d'être retirée de son parent, pour que ses composants reçoivent la désactivation pendant qu'ils sont encore attachés.
  1. `RemoveEntityImmediate` appelle `DetachComponentsOfDiscardedEntity` après `Destroy`, comme `ClearEntities` (`World.cs:308-314`).
  2. Le gestionnaire `ChildRemoved` du monde (`World.cs:1253-1257`) désinscrit l'enfant du bus de messages (`MessageBus.UnregisterEntity`, récursif), arrête les coroutines que l'entité retirée possède elle-même (`Entity.StopAllOwnedCoroutines`, `Entity.cs:471-495` ; celles des composants s'arrêtent par `Detach`) et détache son arbre.
  3. Une entité enfant détruite est retirée de son parent et détachée à la mise à jour suivante du monde, comme une racine. Pas de parcours de tout l'arbre à chaque image : l'entité enfant détruite est notée dans une liste du monde au moment du `Destroy` (par un membre interne), liste conservée et vidée avec `Clear()`, sans LINQ ni allocation par image. Une entité de cette liste qui n'est plus sous son parent au moment du traitement (retirée entre-temps, par exemple par `DetachEntity`) ou qui n'est plus marquée détruite (ré-entrée par une annulation) est ignorée, de même qu'une entité dont un ancêtre a quitté le monde entre-temps (l'arbre rendu par une annulation n'est pas amputé) : jamais détachée deux fois.
  4. Ré-entrée : un membre interne de `Entity` rattache (`Attach`) tout composant de l'arbre qui n'a plus de propriétaire (racine, cascade de scène comprise, liste, entités enfants) ; `InternalAddEntities`, `AddEntityReferenceImmediate` et le gestionnaire `ChildAdded` du monde l'appellent avant `InitializeWithWorld`.
  5. Le gestionnaire `ChildAdded` inscrit l'entité ajoutée sur le bus de messages (L16 côté bus ; l'index spatial n'indexe pas les enfants, ADR-0152, inchangé).
- Changements de comportement : une suppression dans l'éditeur libère maintenant les ressources des composants (carte de tuiles, voix d'un émetteur de son, écouteur audio) ; l'annulation les reprend. Un enfant retiré d'un parent du monde est détaché. Une entité enfant détruite disparaît à la mise à jour suivante. Un composant détaché ne reçoit plus de notification d'activation. Une entité enfant ajoutée à une entité du monde a un point sur le bus de messages (l'épée de RPGDemo, `MeleeWeapon.cs:17`, en gagne un ; le bus est point à point, `WorldMessageBus.cs:77`, sans effet tant que rien ne lui écrit). Jeux touchés : aucun jeu ne retire ni ne détruit d'enfant (audit §7) ; RPGDemo (l'épée, ci-dessus) ; l'éditeur (supprimer, annuler, déplacer), y compris sur le contenu de RPGDemo (entités dont la racine est un `AnimatedSpriteComponent`).
- Tests (un par chemin, composant de test qui compte `Attach`, `InitializeWithWorld`, `Detach`, posé aux quatre places) : `RemoveEntityImmediate` détache une fois ; retrait d'un enfant d'une entité du monde détache une fois et l'enfant ne reçoit plus de message ; `Destroy` d'un enfant puis `World.Update` : retiré du parent, détaché une fois, plus mis à jour ; suppression puis annulation par `EditorWorldEditingService` : `Detach` puis `Attach` et `InitializeWithWorld` une fois chacun ; déplacement d'une racine sous une autre et retour ; un `SoundEmitterComponent` en boucle s'arrête à la suppression (L30, montage audio existant) ; un `AudioListenerComponent` d'un enfant retiré n'est plus inscrit (L26) ; bus de messages (L16) : un enfant ajouté par `AddChild` à une entité du monde reçoit un message envoyé par `MessageBus`, et une racine déplacée sous une autre entité puis ramenée en reçoit un à chaque étape ; avec de vrais `AnimatedSpriteComponent` et `StaticSpriteComponent` (pas seulement le composant de test), par `EditorWorldEditingService` : suppression et annulation d'une racine, suppression et annulation d'un enfant suivies d'un `World.Update` (l'enfant est sous son parent et n'est pas détaché une seconde fois), déplacement d'une racine sous une autre entité et retour, déplacement d'un enfant ; à chaque fois aucune exception, `Owner` rendu, un `Detach`, un `Attach` et un `InitializeWithWorld`.
- ADR : « Every way an entity leaves a world detaches its components; re-entry attaches them again » (étend ADR-0037 sans la remplacer).
- Validation : builds, tests.
- Note de validation (2026-11-23) : exécuté par un `executor`, diff relu par la session principale. Membre interne `Entity.AttachDetachedComponents` appelé avant `InitializeWithWorld` sur les trois chemins d'entrée ; liste `World._destroyedChildEntities` alimentée par `Entity.Destroy` d'un enfant observé, traitée après la boucle de retrait de `World.Update` ; garde `Owner == this` dans `Entity.OnEnabledValueChange` ; `DetachEntity` détruit l'enfant avant de le retirer ; `RemoveEntityImmediate` notifie puis détache, dans l'ordre du retrait de `Update`. 25 tests ajoutés (`CasaEngine.Tests/Application/EntityLeavesWorldDetachTests.cs`), dont 8 avec de vrais `AnimatedSpriteComponent` et `StaticSpriteComponent` et 4 audio ; sans la garde, 8 d'entre eux échouent (contre-épreuve de l'exécutant). Builds : 0 erreur dans les deux solutions. Tests sous le verrou : **8733 réussis, 0 échec** (8708 + 25). ADR-0157 `Proposed`. Reste connu jusqu'à A3 : la liste de collisions d'un sprite statique grossit encore à la ré-entrée (L8), sans corps en double dans la simulation.
- Commit : `fix(scene): detach the components on every way an entity leaves a world`

### ✅ A2 — Physique : ré-entrée sûre, `Detach` complet, activation sans doublon (L5, L6, L7, L37)

- Objectif : un `PhysicsBaseComponent` (et `CollisionComponent`) n'a jamais plus d'un jeu de corps ni plus d'une paire de gestionnaires ; son `Detach` passe par la base ; l'activation ne notifie qu'un changement réel.
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/PhysicsBaseComponent.cs`, `CasaEngine/Framework/Scene/Entities/Entity.cs` (setter `IsEnabled`) ; tests sous `CasaEngine.Tests/Physics/` ; ADR.
- Étapes :
  1. `CreatePhysicsObject` détruit les corps existants avant d'en créer (ou ne crée rien s'ils existent : au choix de l'exécutant, test à l'appui), sous toutes les politiques d'exécution. À l'entrée (`InitializeWithWorld`), les corps ne sont créés que si l'entité est activée : une entité désactivée qui entre ou ré-entre n'a aucun corps (sans cela, avec l'étape 4, une entité désactivée déplacée dans l'éditeur garderait ses corps, puisque la remise de son drapeau à `false` ne change plus rien).
  2. Les gestionnaires de transformation sont retirés avant d'être ajoutés et retirés dans `Detach` ; le finaliseur ne fait plus de nettoyage (invariant 14).
  3. `Detach` appelle `base.Detach()` après `DestroyPhysicsObject()` (propriétaire remis à `null`, enfants de scène détachés, coroutines arrêtées).
  4. Le setter `Entity.IsEnabled` ne notifie que si la valeur change (L37).
- Changements de comportement : plus de corps en double après une seconde entrée, une réaffectation de `IsEnabled` ou un déplacement dans l'éditeur ; `Owner` vaut `null` après le `Detach` d'un composant physique ; réaffecter la même valeur à `IsEnabled` ne prévient plus les composants. Jeux touchés : RPGDemo réaffecte la même valeur à l'épée (`ScriptPlayer.cs:63` après `ScriptPlayerWeapon.cs:15`), sans effet visible puisque les corps du sprite animé suivent `IsEnabled` à chaque image (`AnimatedSpriteComponent.cs:728`) ; l'exécutant cherche les autres réaffectations dans `Projects/`, `CasaEngine.Demos` et RacingGame ; Alundra lit `Owner` sans garde à deux endroits (signalé en tranche 3).
- Tests : deux `InitializeWithWorld` sous la politique `Runtime` puis sous une politique d'éditeur : un jeu de corps ; entrée d'une entité désactivée : aucun corps ; `IsEnabled = true` deux fois : un jeu de corps ; deux entrées puis un déplacement de la transformation : une application ; `Detach` : `Owner == null`, corps retirés, enfant de scène détaché ; `IsEnabled` réaffecté à la même valeur : aucune notification.
- ADR : « Entity.IsEnabled notifies only a change » et « A component's re-entry into a world is safe, and the engine enters a component once » (cette seconde ADR sert aussi A3, A4, A5 ; écrite ici, complétée par elles).
- Validation : builds, tests.
- Note de validation (2026-11-23) : exécuté par un `executor`, diff relu par la session principale. `InitializeWithWorld` rend d'abord les corps et les gestionnaires de l'entrée précédente (dans le monde qui les tient), ne s'abonne qu'une fois sous les politiques de l'éditeur, et ne crée de corps que si l'entité est activée ; `CreatePhysicsObject` ne crée rien si des corps existent (garde la vitesse d'un corps dynamique sur une notification sans changement) ; `Detach` retire les gestionnaires, détruit les corps, oublie le monde physique, puis appelle la base ; finaliseur retiré ; setter `Entity.IsEnabled` sans notification si la valeur ne change pas. Recherche des réaffectations de même valeur : `ReActivate`, `Destroy`, `MoveEntity` de l'éditeur, RPGDemo (`ScriptPlayer.cs:63`, `ScriptPlayerWeapon.cs:15`, `MeleeWeapon.cs:23`, `:33`) : seule disparaît la reconstruction redondante, sans effet visible ; aucune dans les démos ni RacingGame. 16 tests ajoutés (`CasaEngine.Tests/Physics/PhysicsComponentReentryTests.cs`, monde physique réel sans GPU) ; sans le correctif, 13 échouent. Builds : 0 erreur. Tests sous le verrou : **8749 réussis, 0 échec**. ADR-0158 et ADR-0159 `Proposed` (la seconde complétée par A3, A4, A5).
- Commit : `fix(physics): keep one set of bodies and handlers per physics component`

### ✅ A3 — Sprites : collisions rendues au `Detach`, ré-entrée sûre, pas d'exception avant l'entrée (L8, L39, L42)

- Objectif : un `StaticSpriteComponent` ne laisse aucun corps dans la simulation après son `Detach`, n'en ajoute jamais en double, et ne lève rien quand l'activation arrive avant `InitializeWithWorld`.
- Fichiers : `CasaEngine/Framework/Scene/Entities/Components/StaticSpriteComponent.cs` (et `SpriteCollisionHelper.cs` si la libération du corps l'exige) ; tests sous `CasaEngine.Tests/Scene/` ou `Physics/`.
- Étapes :
  1. `RemoveCollisions` retire, libère (`Dispose`, qui rend la référence de forme du cache) et vide la liste ; `Detach` l'appelle avant de rendre ses poignées.
  2. `AddCollisions` ne fait rien sans données de sprite ni contexte physique, et ne double pas des corps déjà présents ; à l'entrée (`InitializeWithWorld`, chargement des données du sprite) les collisions ne sont ajoutées que si l'entité est activée.
  3. `OnEnabledValueChange` supporte un propriétaire absent.
- Changements de comportement : retirer un sprite d'une entité active ne laisse plus de corps fantôme (qui faisait lever la répartition des contacts, L39) ; déposer dans l'éditeur une entité dont la racine est un sprite à collisions ne lève plus. Jeux touchés : aucun ne retire de sprite à l'exécution (audit §7).
- Tests : `Detach` d'un sprite à formes de collision : simulation vide de ses corps, liste vide ; suppression puis annulation (deux `ReActivate`) : autant de corps qu'avant ; activation avant `InitializeWithWorld` : pas d'exception ; entrée d'une entité désactivée : aucun corps ; retrait sans désactivation puis un pas de simulation avec un corps qui chevauche : pas d'exception.
- ADR : complète « A component's re-entry into a world is safe… » (A2).
- Validation : builds, tests.
- Note de validation (2026-11-23) : exécuté par un `executor`, diff relu par la session principale. `RemoveCollisions` retire, libère (référence de forme rendue au cache) et vide la liste ; `AddCollisions` ne fait rien sans données, sans monde physique, si des corps existent ou si l'entité est désactivée (règle unique pour l'entrée, les chargements et la réactivation) ; l'entrée rend d'abord les collisions de l'entrée précédente ; `Detach` rend les collisions, les poignées, puis oublie le monde physique ; `OnEnabledValueChange` supporte l'absence de propriétaire ; un chargement de sprite introuvable rend aussi les collisions. 13 tests ajoutés (`CasaEngine.Tests/Physics/StaticSpriteCollisionLifecycleTests.cs`, sprite construit comme en production, monde physique réel, compteur de références du cache de formes lu par réflexion) ; sans le correctif, 10 échouent. Builds : 0 erreur. Tests sous le verrou : **8762 réussis, 0 échec**. ADR-0159 complétée. Défaut nouveau relevé en dehors de la tâche, non corrigé : point ouvert O3.
- Commit : `fix(sprites): release the collision bodies of a static sprite on detach`

### ✅ A4 — Autres composants : ce que le `Detach` laisse (L31, L32, L41, L33)

- Objectif : maillage skinné, pont de ragdoll, modèle statique et écouteur audio rendent tout ce qu'ils ont pris au `Detach` et supportent une ré-entrée.
- Fichiers : `SkinnedMeshComponent.cs`, `CharacterControllerRagdollBridgeComponent.cs`, `StaticModelComponent.cs`, `AudioListenerComponent.cs` (sous `CasaEngine/Framework/Scene/Entities/Components/`) ; tests voisins des tests existants de chaque composant.
- Étapes :
  1. `SkinnedMeshComponent.Detach` libère l'exécution d'animation (tampons de morphes, abonnements) par le chemin existant `ReleaseAnimationRuntime`.
  2. `CharacterControllerRagdollBridgeComponent` gagne un `Detach` qui quitte l'état ragdoll et rend au contrôleur son mode de contrôle, sans dépendre du propriétaire après coup.
  3. `StaticModelComponent.Detach` oublie le modèle qu'il tient d'une poignée d'asset, pour qu'une ré-entrée le reprenne ; un modèle posé par le code (sans identifiant d'asset) est gardé.
  4. `AudioListenerComponent.InitializeWithWorld` se retire de l'ancien service avant d'en prendre un autre (L33, couvert par la même règle de ré-entrée).
- Changements de comportement : aucun visible dans un jeu (audit §7 : RacingGame détache deux fois les enfants de son générateur de piste, sans effet, `RaceTrackGeneratorComponent.cs:94-100`).
- Tests : un par composant (après `Detach`, la ressource est rendue ; ré-entrée : la ressource est reprise une fois).
- ADR : complète « A component's re-entry into a world is safe… » (A2).
- Validation : builds, tests.
- Note de validation (2026-11-23) : exécuté par un `executor`, diff relu par la session principale. `SkinnedMeshComponent.Detach` rend aussi l'exécution d'animation (désabonnements, `Dispose`) par `ReleaseAnimationRuntime` ; `CharacterControllerRagdollBridgeComponent` gagne un `Detach` qui sort de l'état ragdoll et rend son mode au contrôleur tant que le propriétaire est connu (sans contrôleur : état remis à zéro, sans exception), la sortie publique et celle du `Detach` partagent un chemin privé ; `StaticModelComponent.Detach` oublie le modèle seulement s'il vient de sa poignée (un modèle posé par le code est gardé), l'entrée répétée garde sa poignée unique ; `AudioListenerComponent.InitializeWithWorld` se retire de l'ancien service avant d'en prendre un autre. Chemins de RacingGame relus et inchangés : `LegacyCarVisualComponent.cs:68-72` (modèle posé par le code), `RaceStartLight.cs:102-105` (nouvel identifiant d'asset), `RaceTrackGeneratorComponent.cs:94-100` (double `Detach` des enfants générés, le second ne trouve plus rien). 20 tests ajoutés (`CasaEngine.Tests/Animation/SkinnedMeshComponentDetachTests.cs`, et dans `CharacterControllerRagdollBridgeTests`, `StaticModelComponentAssetHandleTests`, `AudioListenerComponentTests`) ; sans les correctifs, 13 échouent. Non observable sans GPU : les tampons de morphes (créés au premier envoi au périphérique) ; leur libération passe par le même `Dispose`, vérifié. Builds : 0 erreur. Tests sous le verrou : **8782 réussis, 0 échec**. ADR-0159 complétée.
- Commit : `fix(scene): release what skinned meshes, ragdolls, static models and listeners hold on detach`

### ✅ A5 — Entrée : une seule initialisation, racine et enfant de scène initialisés (L4, L12, L13, L14, L40)

- Objectif : le moteur et l'éditeur n'appellent `InitializeWithWorld` qu'une fois par entrée ; une racine posée, ou un composant de scène ajouté en enfant, sur une entité déjà initialisée reçoit `Initialize` puis, si l'entité est dans un monde, `InitializeWithWorld`.
- Fichiers : `Entity.cs` (setter `RootComponent`), `SceneComponent.cs` (`AddChildComponent`, `InitializePrivate`), `StaticModelComponent.cs` (`BuildHierarchy`, qui initialise à la main ses sous-composants) ; éditeur `CasaEngine.Editor/Runtime/EditorWorldOperations.cs` (`Attach`, `:462-482`) et `CasaEngine.EditorServices/Particles/EditorParticleSystemComponentService.cs` (`:46-52`) ; tests.
- Étapes :
  1. Le setter `RootComponent` ne fait rien si on lui donne la racine en place (L13) ; sinon, après `Attach`, il initialise la nouvelle racine si l'entité est initialisée et, seulement dans ce cas, l'initialise avec le monde si l'entité en a un (même règle qu'`AddComponent`, `Entity.cs:319-326` : une copie, qui porte `World` sans être initialisée, `Entity.cs:189`, n'entre pas).
  2. `AddChildComponent` fait de même, d'après l'état de l'entité propriétaire ; l'exécutant vérifie l'ordre quand l'ajout se produit pendant la cascade d'`InitializeWithWorld` du parent (cas de `StaticModelComponent.BuildHierarchy`) et retire l'initialisation manuelle devenue double. **La construction par copie n'entre jamais** : le constructeur de copie de `SceneComponent` ajoute ses enfants clonés par un chemin interne sans initialisation (ou le clone n'hérite plus de l'`Owner` de l'original ; au choix de l'exécutant, interne, sans changement d'API), sinon les enfants d'un double fait dans l'éditeur entreraient dans le monde de l'original pendant le clonage.
  3. `SceneComponent.InitializePrivate` initialise ses enfants par `Initialize()` (la garde est posée, L14).
  4. L'éditeur cesse d'appeler `Initialize` et `InitializeWithWorld` quand le moteur l'a déjà fait (placements liste, racine, enfant ; service des particules) : plus de double entrée (L4, L40).
- Changements de comportement : un composant ajouté à l'exécution en racine ou en enfant de scène fonctionne sans initialisation manuelle ; une initialisation manuelle qui reste (RacingGame `RaceTrackGeneratorComponent.cs:201-202`) devient une seconde entrée, sans effet visible pour un `StaticModelComponent` (ré-entrée sûre) ; elle est retirée en tranche 3. Jeux touchés : RacingGame (ci-dessus) ; éditeur (ajout de composant, annulation).
- Tests : racine posée sur une entité du monde : `Initialize` et `InitializeWithWorld` une fois ; même racine réaffectée : rien ; enfant de scène ajouté sur une entité du monde : une fois chacun ; enfant ajouté hors monde puis entrée : une fois ; ajout d'un composant par l'éditeur (trois placements) et annulation puis rétablissement : une entrée par ajout ; `StaticModelComponent` : sous-composants entrés une fois ; clone d'une entité du monde dont la racine porte un enfant de scène compteur : 0 `Initialize` et 0 `InitializeWithWorld` sur l'enfant cloné avant l'entrée du double, puis exactement 1 de chaque après `EditorWorldEditingService.AttachEntity`.
- ADR : complète « A component's re-entry into a world is safe, and the engine enters a component once » (A2).
- Validation : builds, tests.
- Note de validation (2026-11-23) : exécuté par un `executor`, diff relu par la session principale. Une seule règle d'entrée, membre interne `Entity.EnterAttachedComponent` (rien si l'entité n'est pas initialisée ; sinon `Initialize`, puis `InitializeWithWorld` si l'entité a un monde), utilisée par `AddComponent`, le setter `RootComponent` (qui ignore la racine déjà en place, L13) et `AddChildComponent` ; le constructeur de copie de `SceneComponent` ajoute ses enfants clonés par un chemin interne sans entrée (`AddChildComponentWithoutEntry`) ; `SceneComponent.InitializePrivate` initialise ses enfants par `Initialize()` (garde posée, L14) ; `StaticModelComponent.BuildHierarchy` ajoute sans entrée puis entre une fois avec le monde de l'appel ; l'éditeur (`EditorWorldOperations.Attach`, `EditorParticleSystemComponentService.AttachComponent`) n'initialise plus lui-même (L4, L40) ; les autres chemins de l'éditeur et du pilotage passent par `EditorWorldOperations.AddComponent` ; `StaticModelComponentEditor.cs:65` garde sa ré-entrée voulue après un changement d'asset. Jeux : RacingGame `RaceTrackGeneratorComponent.cs:201-202` entre désormais deux fois chaque enfant généré (sans effet visible depuis A4, sous-maillages construits deux fois ; retiré en C1) ; aucun autre changement dans RacingGame, RPGDemo, les démos ni `Projects/`. 19 tests ajoutés (`CasaEngine.Tests/Application/ComponentEntryOnceTests.cs`, `CasaEngine.Tests/Editor/EditorComponentEntryTests.cs`) ; sans le correctif moteur, 12 échouent, et une seconde contre-épreuve (copie repassée par `AddChildComponent`) fait échouer les 2 tests du clone. Builds : 0 erreur. Tests sous le verrou : **8801 réussis, 0 échec**. ADR-0159 complétée. Cas laissé, déjà présent avant la tâche et sans appelant : un enfant de scène ajouté à un composant détaché d'une entité initialisée reçoit à la ré-entrée `InitializeWithWorld` sans `Initialize`.
- Commit : `fix(scene): enter a component once, root and child components included`

### ✅ A6 — Échec d'entrée sans reste (L19, L20, L43)

- Objectif : quand une entité échoue à entrer (type de script introuvable, exception dans `Initialize` ou `InitializeWithWorld`, dans un gestionnaire d'ajout), le monde est tel qu'avant pour elle, et les entités qui la suivent dans la file restent en file.
- Fichiers : `World.cs` (`InternalAddEntities` `:908-951`, `AddEntityReferenceImmediate` `:1172-1184`) ; `docs/engine/video.md` (la phrase qui dit que les composants doivent rendre eux-mêmes ce qu'ils ont pris, si elle change) ; tests.
- Étapes :
  1. Retour arrière commun : retirer de la liste, de l'index, du bus, des abonnements, lâcher l'inscription de liste, détacher l'arbre, retirer la référence d'entité ajoutée ; l'exception remonte comme aujourd'hui.
  2. Dans `InternalAddEntities`, les entités non traitées restent dans `_baseObjectsToAdd`.
  3. `AddEntityReferenceImmediate` applique le même retour arrière.
- Changements de comportement : un composant qui a levé pendant son entrée reçoit `Detach` (il ne le recevait jamais) ; un monde au fichier fautif ne perd plus les entités suivantes. Jeux touchés : aucun en fonctionnement normal.
- Tests : script introuvable au milieu d'une file de trois : la fautive dans aucune liste, les suivantes encore en file ; exception dans `InitializeWithWorld` : `Detach` reçu, pas de point du bus ; même chose par `AddEntityReferenceImmediate` : monde inchangé.
- ADR : « A failed entry leaves the world as it was ».
- Validation : builds, tests.
- Note de validation (2026-11-23) : exécuté par un `executor`, diff relu par la session principale. Retour arrière commun `World.RollBackFailedEntry` (privé), sûr après n'importe quelle étape : bus, abonnements, index spatial, liste, inscription de liste, coroutines, puis détachement de tout l'arbre (un `Detach` qui lève est journalisé pour que les autres composants soient détachés et que la première exception remonte) ; si la notification `EntityAdded` avait commencé (un gestionnaire a levé), `EntityRemoved` est levé avant le détachement — défaut introduit par la première version, relevé à la relecture (P2 : `CharacterMotionSystem` et l'index de pilotage gardaient l'entité), corrigé, et les quatre abonnés de `EntityRemoved` du moteur et de l'éditeur relus et trouvés tolérants à une entité dont ils n'ont pas vu l'ajout. `InternalAddEntities` : un type de script introuvable remonte comme avant, l'entité fautive est remise en arrière, celles qui la suivent restent en file devant ce qui a été mis en file entre-temps (L19) ; toute autre exception reste journalisée sans arrêter la file, et l'entité est remise en arrière (changement voulu : une entité dont un gestionnaire d'ajout lève n'est plus gardée listée). `AddEntityReferenceImmediate` : même retour arrière, référence retirée, exception propagée (L43). Les composants qui ont levé pendant leur entrée reçoivent `Detach` (L20 ; `docs/engine/video.md` mis à jour) ; les douze composants du moteur à `Detach` propre supportent un `Detach` sans entrée (testé sur de vraies instances). 16 tests ajoutés (`CasaEngine.Tests/Application/FailedEntryRollbackTests.cs`) ; sans le correctif, 10 des 12 premiers échouent, et sans la levée d'`EntityRemoved` les 2 tests de comptage échouent. Builds : 0 erreur. Tests sous le verrou : **8817 réussis, 0 échec**. ADR-0160 `Proposed`.
- Commit : `fix(scene): roll back an entity that fails to enter a world`

### ✅ A7 — Éditeur : activer après l'entrée, garder la visibilité (L22, L23)

- Objectif : l'éditeur ne prévient plus les composants d'une activation avant leur entrée, et une entité garde sa visibilité et son activation à l'ajout, à l'annulation d'une suppression, à la duplication et au déplacement.
- Fichiers : `CasaEngine.EditorServices/EditorWorldEditingService.cs` (`:15-77`), `CasaEngine.Editor/Runtime/EditorWorldOperations.cs` (ajout, duplication, suppression, déplacement), `CasaEngine.Editor/Controls/WorldViewportPanel.cs` (suppression dans la vue et son annulation `:1273-1312`, dépôt d'un asset et son annulation `:1050-1069`, qui appellent directement `AttachEntity` et `DetachEntity`) ; `Entity.cs` si un membre interne est nécessaire pour lever `ToBeRemoved` sans toucher aux drapeaux ; tests `CasaEngine.Tests/Editor/EditorWorldOperationsTests.cs`.
- Étapes :
  1. La garde et la restitution des drapeaux activé et visible vivent dans **un seul chemin commun, testable sans GPU**, dans `CasaEngine.EditorServices/EditorWorldEditingService.cs` (par exemple : la sortie rend les drapeaux qu'avait l'entité avant son `Destroy`, l'entrée prend les drapeaux à rendre et les pose après la ré-entrée ; forme au choix de l'exécutant). Toutes les commandes qui font sortir ou rentrer une entité passent par lui : celles d'`EditorWorldOperations` (ajout, duplication, suppression, déplacement) et celles de la vue (`WorldViewportPanel.DeleteEntities` et le dépôt d'un asset), dans les deux sens de l'historique : l'annulation d'une suppression rend les drapeaux d'avant la suppression ; l'annulation d'un ajout, d'une duplication ou d'un dépôt garde les drapeaux d'avant elle, et leur rétablissement les rend après la ré-entrée. La toute première entrée d'un ajout neuf garde les drapeaux de l'entité ou de l'asset. Un drapeau activé rendu à `false` atteint les composants comme une désactivation : avec A2 et A3 l'entrée d'une entité désactivée ne crée ni corps ni collisions, et la tâche vérifie qu'aucun autre composant de la tranche ne prend à l'entrée ce qu'il ne rend qu'à la désactivation.
  2. Plus d'appel à `ReActivate` avant l'entrée ; `ReActivate` lui-même ne change pas (API publique).
- Changements de comportement : une entité cachée reste cachée, et une entité désactivée reste désactivée sans corps physiques, après annulation d'une suppression (dans la liste ou dans la vue), duplication, déplacement, dépôt d'un asset enregistré caché ; les composants reçoivent `InitializeWithWorld` avant toute notification d'activation. Jeux touchés : aucun (éditeur seulement).
- Tests (sur le chemin commun réellement appelé par la vue et par `EditorWorldOperations`, sans GPU) : entité visible et activée supprimée puis annulée, par le chemin qu'appelle `WorldViewportPanel.DeleteEntities` : visible et activée ; `AddEntity` puis annulation puis rétablissement : activée et visible ; suppression d'une racine puis annulation puis `World.Update` : l'entité est toujours listée (`ToBeRemoved` levé à la ré-entrée) ; `DuplicateEntity` d'une entité cachée puis annulation puis rétablissement : cachée ; entité cachée supprimée puis annulée : cachée ; asset déposé avec `is_visible: false` : caché, et encore caché après annulation puis rétablissement ; entité désactivée à `CollisionComponent` et entité désactivée à `StaticSpriteComponent` à collisions, déplacées par `TryReparentEntity` et ramenées, puis supprimées et annulées : `IsEnabled` faux et aucun corps dans la simulation ; entité désactivée supprimée puis annulée : désactivée, et aucun composant n'a reçu d'activation avant `InitializeWithWorld` (composant de test qui note l'ordre) ; duplication d'une entité cachée : cachée ; asset déposé avec `is_visible: false` : caché.
- ADR : « The editor enters an entity before restoring its flags ».
- Validation : builds, tests.
- Note de validation (2026-11-23) : exécuté par un `executor`, diff relu par la session principale. Chemin commun dans `CasaEngine.EditorServices` : `EditorWorldEditingService.LeaveWorld` (sortie, rend les drapeaux d'avant la destruction) et `EnterWorld` (lève la marque de destruction par le membre interne `Entity.ClearToBeRemoved`, fait entrer avec les drapeaux du moment, puis pose les drapeaux donnés ; sans drapeaux, l'entité garde les siens) ; `EntityActivationFlags` et `EntityWorldPlacement` (un objet par entité pour les deux sens de l'historique) — ajouts publics seulement, aucune signature existante changée ; `AddEntity` et `AttachEntity` gardent leur contrat (activée et visible), posés désormais après l'entrée ; `ReActivate` inchangé et plus appelé par l'éditeur. Appelants passés au chemin commun : `EditorWorldOperations` (ajout, duplication, suppression, déplacement ; la restauration manuelle de `MoveEntity` disparaît) et `WorldViewportPanel` (dépôt d'un asset, `DeleteEntities`). Aucun composant de la tranche ne prend à l'entrée ce qu'il ne rend qu'à la désactivation (physique et sprite statique depuis A2 et A3, sprite animé, écouteur et particules lus). 33 tests ajoutés (`CasaEngine.Tests/Editor/EditorEntityFlagsRestoreTests.cs`, commandes de la vue rejouées par les mêmes appels faute de GPU, physique réelle pour `CollisionComponent` et `StaticSpriteComponent`, ordre des rappels enregistré) ; sans le correctif, 25 échouent ; sans `ClearToBeRemoved` seul, 14. Builds : 0 erreur. Tests sous le verrou : **8850 réussis, 0 échec**. ADR-0161 `Proposed`. Relevé pour la tranche 2 : un `EntityComponent` de la liste qui n'est pas de scène ne reçoit toujours aucune notification d'activation (L9).
- Commit : `fix(editor): enter an entity before restoring its enabled and visible flags`

### ⏳ A8 — Monde vidé à la sortie du jeu ; index de pilotage vidé avec le monde (L17, L50)

- Objectif : le monde courant est vidé (`Clear`) quand un jeu se ferme (pas l'éditeur, voir étape 1) ; la règle « l'appelant possède le monde » de `SetWorldToLoad(World)` et `RestoreWorld` est écrite ; l'index spatial de pilotage lâche ses abonnements quand le monde est vidé.
- Fichiers : `CasaEngine/Framework/Application/CasaEngineGame.cs` (`Dispose` `:844-852`, ou la sortie que l'exécutant juge la bonne, avant la libération du pipeline de rendu et de l'interface), `GameManager.cs` (doc XML des deux surcharges) ; `CasaEngine/Framework/AI/Navigation/UniformGridSteeringSpatialIndex.cs` (`:298-305`) ; tests.
- Étapes :
  1. À la fermeture d'un jeu, `Clear` du monde courant, une seule fois, avant que les services qu'il utilise ne soient libérés. L'éditeur ne ferme pas par ce chemin (il ne libère pas le jeu qu'il héberge, `GameEditor.cs:535-589`) : le vidage de ses mondes à sa fermeture est reporté à B7, avec la mise en sommeil du monde d'édition, et le comportement de l'éditeur à sa fermeture ne change pas dans cette tranche.
  2. Doc XML de `SetWorldToLoad(World)` et `RestoreWorld` : l'appelant garde la propriété de l'ancien monde.
  3. `UniformGridSteeringSpatialIndex` se désabonne en parcourant son propre ensemble inscrit, comme `CharacterMotionSystem.Clear`.
- Changements de comportement : à la fermeture, `OnEndPlay` des proxys et les `Detach` des composants s'exécutent (scripts de RPGDemo, d'Alundra, de RacingGame). Jeux touchés : tous à leur sortie ; l'exécutant lit les `OnEndPlay` et `Detach` des jeux de `Projects/` et de RacingGame pour une dépendance à un service déjà libéré.
- Tests : la fermeture d'un jeu de test vide son monde une fois (composant de test détaché une fois), éprouvée par un point interne appelé par la fermeture si un `CasaEngineGame` construit sans initialisation ne supporte pas `Dispose` ; l'index de pilotage n'a plus d'abonnement après `Clear` (un composant d'obstacle ajouté ensuite à une ancienne entité n'y est pas inscrit).
- Smoke : RPGDemo et une démo de `CasaEngine.Demos` lancées puis quittées sous le verrou, sans exception à la sortie (journal relu). Si le lancement est impossible depuis ce worktree (contenu généré absent), la tâche reste 🧪 avec la raison.
- ADR : « The engine clears the current world when the game closes; a world passed by reference stays its caller's ».
- Validation : builds, tests, smoke.
- Commit : `fix(application): clear the current world when the game closes`

### ⏳ A9 — Clôture de la tranche 1

- Objectif : preuve d'ensemble de la tranche.
- Étapes :
  1. Builds des deux solutions ; `dotnet test` sous le verrou ; compte comparé à A0.
  2. Smoke de l'éditeur sous le verrou, piloté par `casa-editor` si possible : supprimer, annuler, déplacer une entité à `CollisionComponent`, une à `StaticSpriteComponent` à collisions et une entité enfant dont la racine est un `AnimatedSpriteComponent`, en simulation ; journal sans exception, drapeaux activé et visible rendus ; si l'éditeur peut être piloté dans la vue elle-même, une suppression, une annulation et un dépôt d'asset y sont refaits (sinon, le chemin commun de A7 est la preuve).
  3. `verifier` frais contre l'énoncé de la tranche, avec le diff `266b43159..HEAD` et les tests ajoutés.
  4. Mise à jour de la note d'état du dossier du chantier ; points ouverts reportés.
- Validation : verdict `CONFIRMED` ; sinon la tranche est en pause et la question remonte à l'auteur.
- Commit : `docs(ai-agent): close the first life cycle slice`

---

## Tranche 2 — Le contrat (esquisse ; détail, relecture et approbation après A9)

Énoncé visé : tout composant reçoit `OnEnable` quand il devient actif (attaché, entité initialisée et dans un monde, entité et tous ses parents activés) et `OnDisable` dès qu'une de ces conditions tombe, par n'importe quel chemin, une fois et dans cet ordre ; l'ordre de sortie va de l'enfant au parent ; un composant inactif n'est ni mis à jour ni dessiné ; l'état visible est hérité avec une notification ; `OnEndPlay` n'arrive qu'après `OnBeginPlay`, et une entité ajoutée en cours de jeu reçoit `OnBeginPlay`.

- **B1** — ADR du contrat et forme de l'API (ajouts seulement) : rappels `OnEnable` / `OnDisable` sur `EntityComponent` (noms fixés à cette étape), état actif lisible, `Entity.IsEnabledInHierarchy` et `IsVisibleInHierarchy`, notification de visibilité ; règle d'ordre ; la règle d'inscription d'un composant auprès d'un système (D3). Page `docs/engine/entity-component-lifecycle.md`.
- **B2** — Transitions tenues par le moteur sur tous les chemins (entrée après `InitializeWithWorld`, sortie avant `Detach`, activation héritée des parents, `Clear`, monde abandonné) ; L9, L10, L27 ; un test par chemin de la matrice de l'audit (§3).
- **B3** — Un composant inactif n'est ni mis à jour ni dessiné ; le système de mouvement des personnages et l'index de pilotage ignorent les entités inactives (L38). Jeux touchés : l'épée de RPGDemo désactivée (`ScriptPlayer.cs:62-63`) cesse d'être mise à jour.
- **B4** — Visibilité héritée et notifiée (L11) ; lumières et dessin passent par l'état hérité.
- **B5** — Composants inscrits par `OnEnable` / `OnDisable` : écouteur audio, physique, sprite statique, collisions du sprite animé, émetteur de son (voix arrêtée, relancée si `PlayOnStart`), particules, vidéo ; caméra liée à une vue (L48) ; chacun avec son changement de comportement et son test.
- **B6** — Appariement de `OnBeginPlay` et `OnEndPlay` (L21), proxys des entités enfants compris ; une fin du monde qui part même sans début de jeu, pour le proxy du monde (D7).
- **B7** — Monde d'édition en sommeil pendant le Play (L45, D6) ; mondes de l'éditeur vidés à sa fermeture (reporté de A8 : l'éditeur ne libère pas le jeu qu'il héberge).
- **B8** — Clôture : `verifier` frais contre l'énoncé.

## Tranche 3 — Jeux et clôture (esquisse ; approbation après B8)

- **C1** — RacingGame : retirer l'initialisation manuelle devenue double (`RaceTrackGeneratorComponent.cs:201-202`), relire `LegacyCarVisualComponent` et `RaceStartLight` contre le contrat, avancer le sous-module du moteur sur une branche dédiée du jeu ; parité du jeu sous le verrou.
- **C2** — RPGDemo : les correspondances d'entrée de `ScriptSign` prises au début du jeu et rendues à la fin (`ScriptSign.cs:15-53`, `InputMappingManager.RemoveInputMapping`) ; l'initialisation manuelle d'`EnemyDyingState.cs:15-17` retirée ; autres scripts relus contre le contrat.
- **C3** — Note pour Alundra (D7) : ce qui change pour lui quand son moteur avancera (`WorldProxy.OnEndPlay`, deux lectures de `Owner` sans garde, membres privés lus par ses tests).
- **C4** — Note `conclusion-pour-T3.md` dans le dossier de notes du chantier : garanties sur lesquelles la tâche T3 (lens flare) peut s'appuyer, et ce que son détail doit changer.
- **C5** — Rapport de fin, plan archivé, index mis à jour.

---

## Points ouverts

À trancher pendant l'exécution, ou à remonter en ⚠️ Blocked si la réponse manque.

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Mode d'exécution de la tranche 1 : AUTO (l'agent enchaîne A0 à A9 sans s'arrêter, sauf arrêt commun) ou ASK (il s'arrête après chaque tâche). À donner avec l'approbation. | A0 |
| O2 | Le smoke de A8 et A9 suppose que RPGDemo, une démo et l'éditeur se lancent depuis ce worktree ; sinon 🧪 avec la raison. | A8, A9 |
| O3 | **Défaut nouveau (relevé par A3, non corrigé, hors du périmètre approuvé).** `StaticSpriteComponent.Collisions` (`StaticSpriteComponent.cs:55`) est déclarée `{ get; }` sans initialiseur, donc `null`, alors que `PhysicsBaseComponent`, `AnimatedSpriteComponent` et `TileMapComponent` l’initialisent ; `PhysicsType` non plus n’est jamais posé. Tout contact réel avec un corps de collision d’N sprite statique fait lever `BepuPhysicsEngine.SendEvents` sur `collision.ColliderA.Collisions.Add` (vu par l’exécutant de A3 dans un test sans GPU). La cause de L39 était donc double. Correction probable d’Ne ligne (`= new()`), qui change le comportement : les contacts d’N sprite statique atteindraient alors les proxys (`OnHit`) au lieu de lever. À trancher par l’uteur : tâche ajoutée à la tranche 1, ou tranche 2. | A3, A9 |

## Hors périmètre

- Défauts faibles non couverts par un changement de ce plan, reportés (D8), chacun avec sa raison :
  - L15 (enfant ajouté hors monde à une entité déjà initialisée) : aucun appelant hors tests.
  - L18 (`World.Load` sur un monde peuplé) : aucun appelant.
  - L24 (`Entity.World` jamais remis à `null`) : une démo le lit après `Clear` (`CutsceneMoveToDemo.cs:128`) ; le remettre à `null` est un risque sans gain tant que la ré-entrée de A1 passe par `InitializeWithWorld`, qui le repose.
  - L25 et L35 (appartenance non vérifiée par `RemoveComponent`, `RemoveChildComponent`, `AddChild`) : usage invalide, aucun appelant.
  - L27 (ordre de sortie parent d'abord) : traité par le contrat (B2), où l'ordre a un sens observable (`OnDisable`).
  - L34 (vidage du monde pendant `World.Update`) : hypothèse, aucun appelant trouvé.
  - L36 (un clone garde le `Parent` de l'original) : aucun appelant n'ajoute en racine le clone d'une entité enfant ; la duplication de l'éditeur rattache le double au parent qu'on lui donne (`CasaEngine.Editor/Runtime/EditorWorldOperations.cs:66-84`), et `AddChild` repose `Parent`.
  - L44 et L46 (pilotage et conducteurs de déplacement après `Detach`) : aucun jeu ne déplace ces composants d'une entité à une autre ni ne supprime une entité en plein déplacement par le code.
  - L47 (petites fuites) : l'aperçu de sprite ne vit que dans l'éditeur ; la vidéo qui cache son entité et la cible gardée par la caméra 2D sont des comportements de composant à reprendre avec leur inscription en tranche 2 (B5) ; l'abonnement aux échantillonneurs du sprite animé est sans effet tant que rien d'autre ne les tient.
  - L49 (pion d'un contrôleur jamais retiré) : RacingGame lit la liste privée des contrôleurs par réflexion (`RuntimeRaceWorldBinder.cs:18-20`, `:49`) ; la changer demande de toucher au jeu pour un défaut sans effet observé.
  - L51 (entités initialisées avec un monde sans y être listées : caméra par défaut du monde, caméra du carrousel de RacingGame) : les composants concernés sont des caméras, qui ne prennent rien à rendre (`CameraComponent` n'a pas de `Detach` et `InitializeWithWorld` n'acquiert rien).
  - L52 (`World.LoadContent` deux fois) : le seul appelant, SandBox (`SandBoxGame.cs:111` puis `GameManager.cs:146`), n'a ni physique ni proxy, donc aucun effet ; une garde est à ajouter le jour où un jeu en dépend.
  - L53 (chargement par nom en attente puis `SetWorldToLoad(World)`) : atteignabilité non établie (hypothèse).
  - L54 (coroutines non relancées après annulation ou déplacement dans l'éditeur) : aucun composant du moteur, de `Projects/` ni de RacingGame ne lance de coroutine par lui-même (recherche de `StartCoroutine(` le 2026-11-23) ; le contrat donne l'endroit où les relancer (`OnEnable`, B2).
  - L55 (sélection périmée du panneau des entités) : interface de l'éditeur, sans effet sur les composants.
- Le portage d'Alundra (dépôt et moteur à part) : signalé seulement (D7).
- Tout changement de format de fichier ; la culture des entités enfants (L28 restant, question d'élagage, ADR-0152).
- La tâche T3 du plan `render-fidelity-tasks.md` et les fichiers d'ombre et de shaders.
