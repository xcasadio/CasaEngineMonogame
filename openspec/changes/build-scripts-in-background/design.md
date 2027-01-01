## Context

Voir `proposal.md`. `EditorScriptReloadCoordinator` lit les réglages du projet dans un état global : il ne doit pas le faire depuis un autre fil.

## Goals / Non-Goals

**Goals:** aucune attente de `dotnet` sur le fil de l'interface ; Play lance toujours le code présent sur le disque.

**Non-Goals:** plusieurs compilations en même temps ; un système général de tâches de fond.

## Decisions

Un seul ADR (numéro à attribuer) porte D1 à D5.

- **D1. Trois étapes.** Préparer sur le fil de l'interface (projet, dossiers, liste des sources) ; compiler en arrière-plan avec ces seules valeurs ; revenir sur le fil de l'interface pour installer et charger. Une petite classe `BackgroundScriptBuild`, sur le modèle de `BackgroundPublication`, est lue à chaque image.
- **D2. Play en attente.** La demande garde ses options. À la fin : si une source a changé pendant la compilation, on compile encore, une seule fois (un fichier daté dans le futur retiendrait Play sans fin ; ensuite Play démarre avec ce qui vient d'être construit, avec un avertissement) ; sinon les scripts sont chargés, puis le monde est copié tel qu'il est à ce moment. En échec, Play ne démarre pas et l'ancien code reste. Un second Play, ou Stop, retire la demande ; la compilation va à son terme.
- **D3. Chargement hors d'un geste.** Le résultat attend la fin d'un glissement ou d'une saisie en cours (sauf le champ Arguments de Play, qui garde le clavier après F5). Comme aujourd'hui, charger les scripts vide l'historique du monde. Pour les plugins, les documents non enregistrés sont vérifiés avant la compilation et de nouveau avant le chargement.
- **D4. Abandonner sans tuer.** Changer de projet ignore le résultat ; `dotnet` finit dans son dossier daté. Fermer l'éditeur annule : il arrête le seul processus `dotnet` qu'il a lancé, jamais son arbre, qui peut contenir un serveur de compilation partagé. Une nouvelle compilation du même projet attend la fin de celle-là, car elles partagent `obj/`. La limite de 180 s reste tant que l'éditeur vit. Les compilations d'un même csproj passent l'une après l'autre, y compris après une réouverture de l'éditeur : le `dotnet` en cours est nommé dans `obj/`. Une compilation de plugins attend d'abord les `dotnet` laissés sur tous ses modules, car un module d'éditeur compile aussi le module runtime qu'il référence. Limite connue : un éditeur tué (et non fermé) ne surveille plus rien, et un processus que `dotnet` avait lui-même lancé (serveur de compilation, cible `Exec`) continue. L'assembly construit est daté du début de la compilation, sinon MSBuild tient pour déjà compilée une source enregistrée pendant qu'elle tournait.
- **D5. Commande distante.** `play.start` répond par `RemoteCall.Defer`, avec une limite de 200 s, au-delà de celle de la compilation ; le client sans `--timeout` attend 120 s, ce que le guide doit dire.
- **D6. Derniers messages.** Après la sortie de `dotnet`, on attend la fin des deux flux, 5 s au plus, puis on continue avec ce qui est reçu et un avertissement.

Écarté : bloquer l'éditeur derrière une fenêtre de progression. Il ne serait plus figé, mais l'auteur attendrait autant.

## Risks / Trade-offs

- [Le monde change pendant la compilation] → voulu : il est copié à la fin.
- [L'historique se vide plus tard que le clic] → écrit dans le guide, et le journal le dit.
- [Les essais automatiques supposent un démarrage immédiat] → `--play-smoke` est vérifié dans la tâche 2.1.
- [Quitter pendant une compilation laisse un dossier] → la compilation suivante supprime déjà les anciens dossiers.
