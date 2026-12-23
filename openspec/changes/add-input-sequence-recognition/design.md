# Design

## Context

Voir `proposal.md` pour le besoin et les faits vérifiés. Les suites s'ajoutent aux copies d'actions par joueur créées par `add-runtime-input-rebinding`. Elles lisent l'état des actions, jamais les touches.

## Goals / Non-Goals

**Goals:** une reconnaissance exacte et sans allocation ; un seul nom à lire pour le jeu ; des règles écrites pour chaque cas limite.

**Non-Goals:** un nouveau système d'actions ; des événements ou des fonctions rappelées ; un langage de motifs.

## Decisions

### 1. Un champ `sequences` dans `.buttonsMapping`

```json
"directions": { "up": "Up", "down": "Down", "left": "Left", "right": "Right" },
"sequences": [
  { "name": "Dash",
    "steps": [ { "press": "Right", "count": 2, "duration": 0.25 } ] },
  { "name": "FireballRight",
    "steps": [ { "press": "Down" }, { "press": "Right", "within": 0.2 }, { "press": "Attack", "within": 0.2 } ] },
  { "name": "FireballLeft",
    "steps": [ { "press": "Down" }, { "press": "Left", "within": 0.2 }, { "press": "Attack", "within": 0.2 } ] },
  { "name": "SpinAttack",
    "steps": [ { "rotation": "Clockwise", "degrees": 180, "duration": 0.4 }, { "press": "Attack", "within": 0.15 } ] },
  { "name": "Struggle",
    "steps": [ { "press": "Attack", "count": 6, "duration": 1.0 } ] }
]
```

Les étapes nomment des actions, comme le Combo d'Unreal. Une touche changée est donc suivie sans code en plus. `directions` ne sert qu'aux rotations ; il n'y en a qu'un par fichier.

*Écarté* : une nouvelle valeur de `button_behavior`. `InputMapping.Load` exige des champs de touche qui n'auraient aucun sens pour une suite. *Écarté* : un autre type de fichier, car les noms des actions seraient alors vérifiés entre deux fichiers.

Il n'y a pas d'étape « diagonale ». À 30 images par seconde, un geste rapide peut passer de bas à droite sans que la diagonale soit lue. Un quart de tour s'écrit `Down` puis `Right` : la diagonale entre les deux ne gêne pas.

### 2. Une date par étape, pas d'historique

Pour chaque suite, le moteur garde l'heure la plus récente à laquelle chaque début de suite a été réussi. Un nouvel appui franchit l'étape *k* si l'étape *k−1* a été réussie depuis moins de `within`.

Les délais n'imposent que des maximums. Le début le plus récent est donc toujours le meilleur, et ce calcul ne manque aucune suite valable. Il coûte une comparaison par étape, seulement quand une action vient d'être pressée.

*Écarté* : avancer une seule position dans la suite, car le scénario « Essais qui se chevauchent » échouerait. *Écarté* : relire un tampon d'appuis, plus cher et plus long à écrire.

**Même mise à jour.** Les étapes sont essayées dans l'ordre. Une étape préfère le début réussi avant cette mise à jour ; sinon elle utilise celui de cette mise à jour, si l'appui n'y a pas déjà servi. Un seul appui ne franchit donc jamais deux étapes de la même suite.

### 3. Appuis répétés et rotation en première étape seulement

- **Répétition** : un anneau fixe garde les heures des `count` derniers appuis.
- **Rotation** : un anneau fixe garde les derniers changements de direction. À chaque changement, le moteur remonte dans le temps jusqu'à l'angle demandé, un changement de sens ou la limite de durée. La durée commence quand la première direction est quittée, et finit au dernier changement compté : tenir la première direction ne compte pas.

Ces deux étapes ont aussi une limite de durée totale. Placées plus loin, elles rendraient fausse la règle « le plus récent est le meilleur ». Aucun besoin connu ne le demande.

### 4. Une horloge réelle

`InputComponent.Update` additionne en `double` le temps écoulé qu'il reçoit déjà, sans échelle de temps (Q2). Les comparaisons acceptent 0,1 ms d'écart, pour les arrondis.

**Limite.** MonoGame donne un état à chaque lecture, pas l'heure de l'appui. À 30 images par seconde, une heure peut avoir 33 ms de retard. Deux cadences peuvent donc différer quand un geste tombe à moins d'une mise à jour de la limite, ou quand deux appuis inversés tombent dans la même mise à jour. Le guide conseillera des délais d'au moins 0,1 s. Une rotation doit aussi rester sous 90 degrés par lecture.

### 5. Lecture et consommation

- `IsActionJustPressed`, `IsActionPressed`, `GetActionValue` et `GetButtonState` acceptent le nom d'une suite. Ordre : actions du joueur, suites du joueur, liste partagée.
- `PlayerInput.TryConsumeAction(string name, float withinSeconds)` prend une action ou une suite du joueur (Q1, Q5). Le moteur garde l'heure et le numéro du dernier appui de chaque action. Prendre une suite marque son dernier appui comme utilisé.
- Un nom qui n'existe que dans la liste partagée lève `InvalidOperationException` avec une explication : ses appuis ne sont pas datés.

```csharp
if (input.TryConsumeAction("FireballRight", 0.1f)) { /* ... */ }
else if (input.TryConsumeAction("Attack", 0.1f)) { /* ... */ }
```

Les lectures simples ne consomment rien. Une suite qui finit par une rotation n'a pas de dernier appui : la prendre ne bloque qu'elle.

### 6. Effacement quand le joueur ne joue plus

À chaque mise à jour, le moteur teste pour chaque joueur la même condition que `FindReadableAction`, et l'activité de la fenêtre. Si l'une est fausse, tout est effacé pour ce joueur. Au retour, la première mise à jour ne fait que relever les actions tenues.

- **Condition du joueur** : `PlayerInput` s'inscrit à sa construction auprès de `PlayerInputMappings`. Pour un même joueur, la dernière façade construite décide. Sans façade, l'entrée est considérée ouverte. Les inscriptions sont oubliées avec les copies, et celle d'un joueur remplace la précédente : la liste ne grandit pas d'un monde à l'autre. Une inscription efface aussi la progression et les appuis du joueur, car le monde change. `GameManager.ResumeWorld` ne construit aucune façade : il réinscrit celles du monde repris.
- **Fenêtre active** : une fonction donnée à `InputComponent`, comme pour `MonoGameWindowInputSource`. Le jeu et l'éditeur donnent chacun la leur, car l'éditeur a sa propre fenêtre (`GameEditor.cs:433-437`).
- **Pause** : le moteur ne devine pas une pause à partir d'une échelle de temps nulle, car elle sert aussi aux arrêts sur image. Le jeu coupe `PlayerController.IsInputEnable`, ce que montre déjà `PlayerInputDemo`.
- **Manette et interface** : la capture du clavier par l'interface ne coupe pas la manette (limite D3 de `player-input.md`). Le guide le rappellera. Ce changement ne corrige pas cette limite.

### 7. Une suite par côté

Le moteur n'inverse rien (Q3). Le jeu déclare une suite pour chaque côté, et demande celle du côté où regarde le personnage :

```csharp
string fireball = isFacingLeft ? "FireballLeft" : "FireballRight";
if (input.TryConsumeAction(fireball, 0.1f)) { /* ... */ }
```

Si le personnage se retourne pendant le geste, c'est le côté au moment de la lecture qui compte. L'autre suite, si elle est signalée, n'est simplement pas lue.

### 8. Mémoire et coût

Au chargement, chaque étape reçoit une référence vers son action, et tous les tableaux sont créés. Pendant le jeu : une boucle `for` sur les actions du joueur, puis sur les suites seulement si une action vient d'être pressée ou si la direction a changé. Ni LINQ, ni fonction capturante, ni chaîne.

### 9. Éditeur

Sur le modèle de `TextureAssetDocument` et `TextureAssetDocumentPanel` : la logique sans interface dans `CasaEngine.EditorServices`, le panneau dans `CasaEngine.Editor/Controls`, une route `.buttonsMapping` dans `GameEditor`. Les choix d'action sont des listes tirées du fichier. La validation est celle du runtime, appelée par les deux. L'essai d'une suite se fait en Play.

### 10. ADR

Un seul, pour les décisions 1 à 7. Prendre le premier numéro libre au moment d'écrire.

## Contrôle avec le besoin d'origine

Ce tableau vérifie que la fonction suffit. Rien de ce jeu n'entre dans le moteur. Un pas de combat dure 3 / 59,826 = 0,0501 s. Les limites sont en pas entre deux appuis.

**Prouvé** : règles lues dans la transcription `FighterInput.cs` et `FighterAction.cs`. Les fonctions marquées G ont été relues dans Ghidra (VS.EXE), en lecture seule. Les noms des boutons sont **probables**, comme dans l'étude.

| Ordre | Règle du jeu | Fonction | Avec ce changement |
|---|---|---|---|
| 0x26, 0x27 | Haut (ou bas), puis Rond, 2 pas au plus | 0x80047FB8 G, 0x8004808C | Deux appuis |
| 0x28 | Une direction horizontale, l'opposée 3 pas au plus après, puis Rond 3 pas au plus après | 0x80047E18 G | Trois appuis ; une suite par côté |
| 0x25 | La même direction horizontale deux fois, de 1 à 3 pas d'écart, puis Rond 2 pas au plus après | 0x80048160 G | `count` 2, puis un appui ; une suite par côté |
| 0x25, autre lecture | Rond 3 fois en 10 pas | 0x8004B5AC G | `count` 3 |
| 0x23, 0x24 | Demi-tour au moins, dans les 8 derniers pas, puis Rond | 0x800487DC, 0x800489FC | Rotation de 180, puis un appui |
| 0x1C | La même direction deux fois, de 1 à 4 pas d'écart, avec Triangle ou selon l'état | 0x80048C20 | `count` 2, puis un appui ; ou `count` 2 et un test du jeu |
| Lecture tardive | Rond cherché dans les 4 derniers pas, puis les suites | 0x8004B68C G | `TryConsumeAction` avec une tolérance |

**Le besoin reste couvert sans inversion.** Trois suites dépendent du côté, donc trois de plus à déclarer : 0x28, 0x25 (première lecture) et la lecture tardive de 0x28. Le jeu d'origine juge aussi tout le geste avec le côté du moment de la lecture, comme la décision 7. Les rotations 0x23 et 0x24 ne regardent pas le côté. Pour 0x1C, les quatre directions ont déjà chacune leur suite.

La lecture tardive de 0x28 (0x8004B4A4) cherche une seule direction, celle du côté, 3 pas au plus avant Rond : deux appuis, une suite par côté.

L'ordre des essais change selon l'état du combattant (0x80049A24, 0x800496A8, 0x8004B68C). C'est ce qui motive la décision Q1.

**L'étude est à corriger sur deux points**, dans `CASAENGINE_BATTLE_STUDY.md` §4.4. Je ne l'ai pas modifiée.
- « Haut deux fois, bas deux fois » (0x26, 0x27) est en fait « haut puis Rond, bas puis Rond ». **Prouvé.**
- « Vers l'adversaire puis à l'opposé » (0x28) semble inversé : la direction lue en dernier est celle que 0x25 demande deux fois. **Prouvé** pour l'ordre. Le sens « vers l'adversaire » est **probable** : le bit 0x40000000 compare les positions après une transformation dont la matrice n'est pas établie (`FighterTask.cs`, `UpdateFighterFacingFlag`).

**Mesures qui manquent**, sans effet sur ce plan. L'émulateur n'a pas été utilisé.
- La cadence réelle d'un combat chargé, déjà demandée par l'étude (§8, n° 4). Elle fixe les délais en secondes du jeu.
- Le côté lu par le bit 0x40000000, avec l'adversaire à gauche puis à droite de l'écran.

## Risks / Trade-offs

- **Des limites courtes diffèrent d'une cadence à l'autre** → limite écrite, délais conseillés, tests à 30, 60 et 144.
- **Un jeu oublie de couper l'entrée dans un menu de pause** → un appui récent pourrait être pris au retour. Le guide et la démo montrent la bonne façon.
- **Le clavier est partagé** → une suite au clavier est reconnue pour les quatre joueurs, comme toute action. Limite d'ADR-0398, rappelée dans le guide.
- **Une action analogique sans zone de relâchement tremble autour de son seuil** → elle peut compter plusieurs appuis. Le guide conseille les demi-axes d'`additional_bindings`, qui ont un seuil de relâchement.
- **Le changement dépend d'une branche encore en mouvement** → la fusionner au commit donné par le coordinateur (tâche 0.1), puis relire les fichiers cités.

## Migration Plan

Rien à migrer. Un moteur plus ancien ignore les nouveaux champs à la lecture, mais son éditeur les perd s'il réécrit le fichier.

## Open Questions

Aucune. L'auteur a répondu à Q1 à Q5 le 2026-12-23 (`proposal.md`, « Décisions de l'auteur »).
