# Design

## Context

Voir `proposal.md`. L'hôte suit ADR-0390 : la découverte des tests ne crée ni ne sonde jamais le périphérique.

## Goals / Non-Goals

**Goals :** rendre visible la cause d'un test graphique ignoré ; détecter un hôte qui ne lit plus sa file de messages.

**Non-Goals :** changer la conception de l'hôte ; tester l'abonnement « raw input ».

## Decisions

### D1. Le nom est composé à l'exécution

Quand le périphérique manque, les deux cas de test graphiques passent à `XunitTestCaseRunner` le nom `<nom affiché> - <cause>` et la raison. Rien n'est lu dans un constructeur d'attribut ni dans un initialiseur statique ; le nom de découverte reste celui d'aujourd'hui.

- Écarté : `DisplayName` posé par le constructeur de l'attribut, comme sur la branche d'origine. Il faudrait sonder le périphérique à la découverte.
- Un test ignoré par un `Skip` écrit à la main garde son nom et sa raison.

### D2. Cause séparée quand Windows n'a plus d'objets de fenêtre

`MissingDevice` relève, au moment de l'échec, les objets USER du processus et de la session (`GetGuiResources`). La cause devient `Windows is out of window objects` à partir de 90 % d'une des deux limites : 10 000 par processus (quota par défaut de Windows), environ 52 428 par session (valeur mesurée sur Windows 11, non documentée par Windows). Hors de Windows, les compteurs valent 0.

### D3. Le test de garde poste ses propres messages

Le test laisse l'hôte au repos, poste 100 messages d'un identifiant enregistré, inconnu des procédures de fenêtre, à la fenêtre SDL de l'hôte, puis :

1. envoie un message `WM_NULL` par `SendMessageTimeout`. Windows ne le délivre que si le thread destinataire lit sa file : une réponse prouve que l'hôte au repos la lit ;
2. vérifie que les messages postés quittent la file. Une passe de la pompe de SDL peut s'arrêter avant la fin quand des messages arrivent pendant qu'elle tourne : le test relit donc la file jusqu'à ce qu'elle soit vide, dans un délai borné.

### D4. `MGUI.Tests` garde sa propre copie

Les fichiers sont copiés dans `MGUI.Tests`, comme l'hôte lui-même depuis ADR-0390, et non liés d'un projet à l'autre : MGUI est un dépôt séparé.

## Risks / Trade-offs

- Le délai de 10 s n'est atteint que par un hôte qui ne lit plus sa file ; sur un hôte sain le test se termine en une fraction de seconde.
- Un outil qui compare les noms affichés de deux exécutions verra un autre nom pour un test ignoré.
