# Plan agent IA — Cycle de vie des composants d'entité — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 21c5bc4c1:docs/tasks/archive/component-lifecycle-tasks.md`.

- **Sujet** : audit du cycle de vie des composants d'entité ([analysis-component-lifecycle.md](../../audits/analysis-component-lifecycle.md), 53 défauts L1 à L55), puis correction en trois tranches approuvées une à une : bugs confirmés sans changement d'API, contrat `OnEnable` / `OnDisable`, jeux et clôture.
- **Période** : 2026-11-22 au 2026-11-30
- **Branche** : `chantier/component-lifecycle` (moteur, depuis `origin/main` `abcb2942b`, avec la fusion de `1dc1d3ca0`) ; jeu : `chantier/rgce-component-lifecycle` (RacingGame, `fc482ac`, `1e1b803`)
- **Fusion** : intégrée à `chantier/lens-flare` (tête vérifiée `66f47ef97`), elle-même fusionnée avec `origin/main` `8aba75973` (`21c5bc4c1`) pour avancer `main` du moteur (plan `ai-agent/tasks/rgce-lens-flare-push-tasks.md` du dépôt du jeu)
- **ADR produites** : [ADR-0248](../../decisions/0248-every-way-an-entity-leaves-a-world-detaches-its-components.md) à [ADR-0260](../../decisions/0260-a-view-keeps-an-active-camera.md) (Proposed ; numérotées 0157 à 0169, puis 0173 à 0185, jusqu'au 2026-12-02)
- **Documents** : [entity-component-lifecycle.md](../../engine/entity-component-lifecycle.md) ; notes hors dépôt sur le cycle de vie dans un projet consommateur et `conclusion-pour-T3.md`

## Résultat

Toutes les tâches sont ✅ (A0 à A10, B1 à B9, C0 à C6). Chaque sortie d'un monde détache les composants et la ré-entrée les rattache ; le moteur entre un composant une seule fois ; un échec d'entrée laisse le monde comme avant ; l'éditeur entre une entité avant de rendre ses drapeaux ; le moteur vide le monde courant à la fermeture du jeu ; `OnEnable` / `OnDisable` sont appariés sur tous les chemins, avec l'état activé et visible hérité des parents ; un composant inactif n'est ni mis à jour ni dessiné ; les composants du moteur s'inscrivent par `OnEnable` / `OnDisable` ; début et fin de jeu appariés ; monde d'édition en sommeil pendant le Play. Tests de 8708 à 9290 réussis, 0 échec ; cycle des démos PASS, RPGDemo et éditeur (85 contrôles, deux cycles de Play) sans exception ; RacingGame : export des trois pistes identique, `--smoke-frontend` réussi. Vérifications indépendantes CONFIRMED pour les trois tranches.

## Décisions

- D1 à D8 (auteur, 2026-11-22 et 2026-11-23) : bugs d'abord puis contrat ; corriger partout ; inscription par les rappels du composant ; ré-entrée sûre dans les composants ; « désactivé » désinscrit de tout système, « invisible » ne touche que le rendu ; monde courant vidé à la sortie, monde d'édition en sommeil ; projet consommateur signalé ; défauts graves et moyens corrigés, faibles reportés avec leur raison. ADR-0248 à ADR-0260.

## Restes à faire et points ouverts

- À l'auteur : accepter ou corriger les ADR 0248 à 0260 ; trancher O4 à O7.
- Risques : changements de comportement visibles dans les projets de l'éditeur (page du contrat §10) ; un projet consommateur, quand sa copie du moteur avancera (note hors dépôt).

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O4 | Remarques des vérificateurs de la tranche 1, reportées (P3 et P4, aucune ne contredit l'énoncé) : `Entity.World` jamais remis à `null`, donc une racine ou un enfant de scène posé sur une entité sortie d'un monde y entre aussitôt (L24, aucun appelant) ; `Initialize` avant `AttachDetachedComponents` sur les trois chemins d'entrée (sans effet observé) ; le retour arrière retire une entité déjà listée en cas de double ajout (usage invalide) ; un déplacement de l'éditeur dont la ré-entrée échoue laisse l'entité hors du monde, la commande n'étant pas atomique ; un enfant déjà sous un autre parent perd son `Parent` si son entrée échoue (usage invalide, L35) ; les tests des commandes de la vue rejouent le code du panneau au lieu de l'appeler ; l'état d'animation d'un maillage skinné repart de zéro après une sortie et une ré-entrée ; un `Clear` qui lève ne détache pas les composants qui suivent le fautif. À reprendre avec le contrat (tranche 2) ou à part. | A9, B2 |
| O5 | Depuis B5 G4, l'index de pilotage n'inscrit plus que `SteeringObstacleComponent` et `SteeringWallComponent` ; une autre classe de jeu qui implémenterait `ISteeringObstacleProvider` ou `ISteeringWallProvider` ne serait plus vue (aucune dans les dépôts relus). Ajouter un point d'inscription public demanderait une API nouvelle : à l'auteur. | B5 |
| O6 | Remarques de la vérification de la tranche 2, reportées (P3 et P4, aucune ne contredit l'énoncé ; code non touché après le verdict CONFIRMED) : (1) un composant peut être mis à jour dans la même image après son `OnDisable` si un composant précédent de la même entité la détruit ou la désactive pendant son `Update` (`Entity.Update` ne teste l'activité qu'au début ; correction : tester par composant) ; (2) un `OnEnable` qui lève pendant une bascule laisse l'activation partielle et les caches des enfants périmés jusqu'à la bascule suivante (correction : `finally` autour de la passe d'activation, comme pour la visibilité) ; (3) une surcharge de jeu d'`OnEnabledValueChange` qui lève saute le rafraîchissement (aucune n'existe) ; (4) un enfant ajouté par le `InitializeWithWorld` d'un proxy reçoit `OnEnable` sans entrée (aucun appelant) ; (5) une caméra désactivée hors de la mise à jour du monde est rebranchée une image plus tard ; (6) le changement des fournisseurs de pilotage (O5) n'a pas de test direct ; (7) l'éditeur ne vide pas un monde vers lequel un script a basculé pendant le Play (L17, D6). | B9 |
| O7 | La page `docs/engine/entity-component-lifecycle.md` (§10, « A game that calls `InitializeWithWorld` by hand… ») cite les morceaux générés de RacingGame comme exemple ; depuis C2 le jeu ne le fait plus pour eux, mais le fait toujours pour la voiture (`LegacyCarVisualComponent`) et le feu de départ (`RaceStartLight`). Correction d'une phrase, laissée hors de la branche du moteur pour que la suite de C1 ne touche que `ai-agent/` (énoncé 3 de la tranche) ; à faire avec la prochaine modification de la page. Même chose pour le chemin de ce plan, cité par les ADR 0248 à 0260 et la page, qui pointe maintenant `ai-agent/tasks/archive/` (C5). | C2, C5 |

Note (2026-12-03) sur O7 : depuis la fusion d'`origin/main` `8aba75973`, ce plan est `docs/tasks/archive/component-lifecycle-tasks.md` (et non plus `ai-agent/tasks/archive/`) ; la page le cite à ce chemin, les ADR-0248 à ADR-0260 encore à l'ancien (`ai-agent/tasks/component-lifecycle-tasks.md`). La phrase de la page sur RacingGame reste à corriger.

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
- Le portage d'un projet consommateur (dépôt et moteur à part) : signalé seulement (D7).
- Tout changement de format de fichier ; la culture des entités enfants (L28 restant, question d'élagage, ADR-0152).
- La tâche T3 du plan `render-fidelity-tasks.md` et les fichiers d'ombre et de shaders.
