# Design

## Context

- `World.CreateGameplayProxy` et `Entity.InitializePrivate` créent le script, puis lui donnent l'état chargé. Cet état reste en mémoire (`GameplayProxyState`), et la copie d'une entité le garde.
- La copie de jeu et le rechargement du code passent par le même sérialiseur que l'enregistrement (`EditorWorldPlaySnapshot.Capture`).
- L'inspecteur change la classe d'un script, jamais son état. Seul le code du script peut le changer dans l'éditeur.

## Goals / Non-Goals

**Goals**

- Un script qui lit sans écrire ne perd rien.
- L'état d'une classe ou d'une entité ne passe jamais à une autre par erreur.

**Non-Goals**

- Toute autre clé des fichiers.
- Réassocier des éléments de liste.

## Decisions

### 1. L'état écrit est la sortie de `Save`, complétée par l'état chargé

Chaque clé de l'état chargé absente de la sortie de `Save` est ajoutée à la fin, objets imbriqués compris. La sortie du script l'emporte toujours.

**La piste d'une sortie de `Save` prise juste après `Load` n'est pas retenue.** Elle demanderait un point d'appel de l'éditeur après chaque création de script, et un appel de `Save` de plus à l'ouverture. Elle ne changerait le résultat que pour une clé que le script écrivait à l'ouverture et n'écrit plus. Sans elle, cette clé garde la valeur du fichier au lieu de disparaître. Aucun code de jeu de plus n'est exécuté.

**Compléter seulement le premier niveau n'est pas retenu.** Ce serait plus simple, mais une clé imbriquée non écrite serait perdue.

Limites, écrites dans le guide et l'ADR :

| Cas | Résultat |
|---|---|
| Le script retire une entrée d'un dictionnaire | Elle revient avec la valeur du fichier. Rien ne la distingue d'une clé non écrite. |
| Le script n'écrit une clé facultative que dans certains cas | Elle revient avec la valeur du fichier. Le script l'écrit toujours, avec sa valeur par défaut au besoin. |
| Une clé d'un élément de liste n'est pas écrite | Elle n'est pas gardée ; le journal la nomme si aucun élément écrit ne l'a (décision 2). |
| Une clé change de nom | Les deux noms restent dans le fichier. Le script lit le nouveau d'abord ; l'ancienne clé se retire du fichier à la main. |

Les trois premiers cas demandent que le code du script change son état pendant que le monde est ouvert dans l'éditeur, ou qu'il ne sache pas tout écrire. Aucun projet d'exemple n'a de script avec un état : le retour d'une entrée n'y gêne personne.

### 2. Ce que dit le journal

- Une clé gardée : un avertissement qui nomme la classe du script et la clé.
- Une clé d'un élément de liste, absente de tous les éléments que le script écrit : un avertissement qui dit qu'elle n'est pas gardée. Une clé perdue dans une partie seulement des éléments n'est pas signalée. Une liste que le script vide est son choix : rien n'est dit.

Chaque avertissement sort une seule fois par session pour une même classe et une même clé.

### 3. L'état appartient à une classe

`Entity` et `World` retiennent, avec l'état chargé, le nom de la classe lu dans le même fichier.

- Le script créé reçoit l'état seulement si sa classe est celle-là.
- L'enregistrement écrit la sortie de `Save` et l'état chargé seulement s'ils viennent de la classe choisie.
- Annuler le changement de classe rend l'état, qui n'a pas quitté la mémoire. Un rechargement du code entre les deux le perd ; l'éditeur vide alors aussi l'historique.
- Une classe introuvable garde tout son état, comme aujourd'hui.

Une classe renommée dans le code puis choisie de nouveau dans l'inspecteur perd donc son état. Pour le garder, on renomme aussi `script_class_name` dans le fichier.

### 4. Le script reçoit une copie de l'état

Une entité et ses copies partagent l'état chargé. Un script qui modifie le nœud reçu dans `Load` changerait donc la valeur enregistrée, pour lui et pour les copies. Il reçoit une copie, faite à la création du script ; l'état chargé n'est jamais modifié.

### 5. Une erreur dans `Save` nomme le script

`TryPersistWorld` n'intercepte que trois types d'exception. Une autre exception levée par le `Save` d'un script traverse donc l'enregistrement. Le sérialiseur la convertit en `InvalidOperationException`, avec la classe du script, l'entité ou le monde, et l'erreur d'origine.

## Risks / Trade-offs

- [Les anciennes clés d'un script restent dans le fichier] → le journal les nomme ; elles se retirent à la main.
- [Un jeu qui change la classe d'une entité chargée comptait sur l'ancien état] → changement de comportement écrit dans le guide et l'ADR ; un projet d'exemple remplace la classe d'une entité (`ThrowableWeapon`), mais elle n'a pas d'état enregistré.
- [Une copie du JSON à la création de chaque script qui a un état] → au chargement seulement, jamais par image.

## Migration Plan

Aucune donnée à migrer. Les clés de script déjà perdues ne reviennent pas : elles se remettent à la main ou en régénérant le fichier. Le commit de la tâche 1 s'annule seul.

## Open Questions

Aucune.
