# Design

## Context

- `World.CreateGameplayProxy` et `Entity.InitializePrivate` créent le script, puis lui donnent l'état chargé. Cet état reste en mémoire (`GameplayProxyState`), et la copie d'une entité le garde.
- La copie de jeu et le rechargement du code passent par le même sérialiseur que l'enregistrement (`EditorWorldPlaySnapshot.Capture`).
- L'inspecteur change la classe d'un script, jamais son état. Seul le code du script peut le changer dans l'éditeur.
- `EditorAssetWriterService.Write` est le point d'écriture des documents d'assets. Le catalogue et le fichier de projet appellent `SafeFileWrite` eux-mêmes.

## Goals / Non-Goals

**Goals**

- Un script qui lit sans écrire ne perd rien.
- Une clé inconnue qui disparaît laisse une trace dans le journal, sans fausse alerte.

**Non-Goals**

- Fusionner un fichier, réassocier des éléments de liste, demander ou refuser.

## Decisions

### 1. L'état écrit est la sortie de `Save`, complétée par l'état chargé

Chaque clé de l'état chargé absente de la sortie de `Save` est ajoutée à la fin, objets imbriqués compris. La sortie du script l'emporte toujours. Une liste que le script écrit est à lui : elle n'est pas complétée.

**La piste d'une sortie de `Save` prise juste après `Load` n'est pas retenue.** Elle demanderait un point d'appel de l'éditeur après chaque création de script, et un appel de `Save` de plus à l'ouverture. Elle ne changerait le résultat que dans un cas : un script qui écrit une clé seulement sous condition, et dont le code change l'état pendant que le monde est ouvert dans l'éditeur. Sans elle, la clé garde alors la valeur du fichier au lieu de disparaître. C'est le résultat voulu : l'auteur n'a rien modifié. Aucun code de jeu de plus n'est exécuté, ni à l'ouverture ni à l'enregistrement.

### 2. L'état appartient à une classe

`Entity` et `World` retiennent, avec l'état chargé, le nom de la classe lu dans le même fichier.

- Le script créé reçoit l'état seulement si sa classe est celle-là.
- L'enregistrement écrit la sortie de `Save` et l'état chargé seulement s'ils viennent de la classe choisie.
- Annuler le changement de classe rend l'état, qui n'a pas quitté la mémoire.
- Une classe introuvable garde tout son état, comme aujourd'hui.

Une classe renommée dans le code puis choisie de nouveau dans l'inspecteur perd donc son état. Pour le garder, on renomme aussi `script_class_name` dans le fichier.

### 3. Une erreur dans `Save` nomme le script

`TryPersistWorld` n'intercepte que trois types d'exception. Une autre exception levée par le `Save` d'un script n'est donc pas traitée comme un refus d'enregistrer. Le sérialiseur la convertit en `InvalidOperationException`, avec le nom du script et l'erreur d'origine.

### 4. Quelles clés disparues sont dites

Avant l'écriture, les noms de clés de l'ancien fichier sont comparés à ceux du nouveau contenu. Une clé est nommée quand son chemin, sans les numéros d'éléments, n'est plus dans le nouveau contenu **et** que son nom est inconnu du code.

**Un nom est connu** s'il est un texte littéral de l'assembly du moteur ou des services d'édition, ou le nom d'une `[SerializedProperty]`. Les textes littéraux sont lus une fois, dans les métadonnées des deux DLL. Un ancien nom converti (`coordinates`) ou un défaut explicite (`is_visible: true`) est forcément lu par le code, donc connu, sans liste à tenir.

Deux petites listes complètent la règle :

- les noms retirés exprès, que plus aucun code ne contient : `flow_graph` et `view_distance` (ADR-0529) ;
- les dictionnaires dont l'auteur choisit les clés, comme `custom_properties` ou les rôles d'une cutscene. Leur contenu n'est pas regardé, ni celui de `script` (décision 1).

Mesures sur les 2 165 fichiers :

| Règle | Fichiers signalés à tort |
|---|---|
| Toute clé disparue | 96 |
| Sauf les valeurs vides (`0`, `false`, `""`, `[]`) | 50 |
| Sauf les noms connus du code | 45, tous pour `flow_graph` ou `view_distance` |
| Sauf aussi ces deux noms | **0** |

- Une clé inconnue ajoutée à un objet de chaque fichier est signalée dans 2 160 cas. Dans les cinq autres, elle était dans une partie que la règle ne regarde pas : `flow_graph`, ou une animation d'écran, qui est gardée telle quelle.
- 2 556 listes vidées, comme si l'auteur effaçait leurs éléments : 3 fausses alertes, toutes pour les rôles et paramètres d'une cutscene. Ces dictionnaires sont dans la liste.
- Lecture des deux DLL : 54 à 209 ms, une fois par session. Comparaison : 51 ms pour tous les fichiers ensemble, sans leur lecture.
- Une centaine d'autres fichiers essayés (`.model`, `.skeleton`, `.skeletonAnim`, `.dialogue`, `.cameratrack`) ne contiennent aucun nom inconnu hors de ces dictionnaires. Leur enregistrement n'a pas été rejoué.

**Écarté** : recharger le fichier pour comparer. Il faudrait un chargement par format et exécuter du code de jeu, pour un résultat qui confond toujours défaut explicite et clé inconnue.

### 5. La ligne du journal ne gêne jamais l'enregistrement

Un ancien fichier absent, illisible ou qui n'est pas du JSON est ignoré. Une erreur de cette vérification est écrite au journal, et l'enregistrement continue. La ligne est écrite après une écriture réussie : un avertissement par fichier, avec toutes ses clés. L'ancien fichier est lu avant l'échange.

## Risks / Trade-offs

- [Une clé inconnue qui porte un nom déjà utilisé ailleurs dans le moteur, comme `speed`, disparaît sans ligne] → limite assumée et documentée ; l'alerte aide, elle ne garantit rien.
- [Un élément effacé par l'auteur, qui portait une clé inconnue, donne une ligne] → c'est exact, et utile.
- [Les anciennes clés d'un script restent dans le fichier] → le journal les nomme ; elles se retirent à la main.
- [Une DLL sans fichier sur le disque, dans une publication en un seul fichier] → pas de textes littéraux, donc pas de vérification ; un message le dit une fois.
- [Un nouveau dictionnaire libre oublié dans la liste] → une ligne de trop quand l'auteur en retire une clé, rien d'autre.

## Migration Plan

Aucune donnée à migrer. Les clés de script déjà perdues ne reviennent pas : elles se remettent à la main ou en régénérant le fichier. Chaque commit s'annule seul.

## Open Questions

Aucune. Les réserves de la relecture qui touchent ce périmètre sont levées : B4 par les décisions 3 et 5, B6 par la décision 2. B5 l'est déjà dans `main` par l'ADR-0529, qui lit `updates_enabled`, avertit et ne la réécrit pas.
