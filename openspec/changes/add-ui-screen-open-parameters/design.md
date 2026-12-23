# Design

## Context

Voir les faits vérifiés de `proposal.md`. Un écran en données est lu depuis une enveloppe JSON et un XAML. L'enveloppe est contrôlée en entier au chargement ; une erreur arrête l'écran en nommant le champ. Il n'y a ni code ni modèle de vue par écran (ADR-0038, ADR-0078).

## Goals / Non-Goals

**Goals:**

- Un seul fichier pour des écrans qui ne diffèrent que par quelques valeurs.
- Toute erreur visible au chargement, pour toutes les valeurs, pas seulement celle demandée.
- Rien ne change pour un écran ou une action sans paramètre.

**Non-Goals:**

- Un langage d'expressions, une liaison de données générale, un transport de données entre mondes.

## Decisions

### 1. L'écran déclare ses paramètres

```json
"parameters": [
  {
    "name": "player",
    "default": "one",
    "options": [
      { "value": "one", "markers": [ "titlePlayer1" ] },
      { "value": "two", "markers": [ "titlePlayer2" ] }
    ]
  }
]
```

Au moins deux valeurs, uniques. `default` est obligatoire et fait partie des valeurs : `FirstScreenName`, une ouverture par code et les appels existants marchent donc toujours. Forme proche d'un réglage `choice` et des options d'un sélecteur, déjà connus.

*Alternative écartée* : texte libre inséré dans les champs (Q1, B).

### 2. Des marqueurs pour ce qui se voit

Les éléments nommés par `markers` ne sont visibles que pour leur valeur. Cachés, ils gardent leur place, comme les marqueurs de sélecteur. `markers` est une liste, car les éléments propres à une valeur peuvent être à plusieurs profondeurs du dessin (cas de l'entrée complète de `ModeSelect`).

Un élément n'apparaît que dans une option d'un seul paramètre, et n'est pas déjà piloté par `focus_markers`, un sélecteur ou `held_marker` : deux pilotes se contrediraient.

### 3. Une forme unique pour choisir un contenu

```json
"input_binding_rows": {
  "setting": { "parameter": "player", "values": { "one": "input.player1", "two": "input.player2" } }
}
```

Cette forme est acceptée à la place du texte dans une liste fermée :

| Champ | Usage |
|---|---|
| `default_focus` | premier élément choisi |
| `on_open_command` | arrivée de l'écran |
| `input_binding_rows.setting` | boutons du bon joueur |
| `selectors[].setting` | réglage du bon joueur |
| `target` d'une action `reset_setting` | remise au défaut du bon joueur |

Toutes les valeurs du paramètre sont présentes, aucune autre. Partout ailleurs, l'objet reste une erreur de format. Étendre la liste plus tard sera additif.

*Alternative écartée* : autoriser la forme dans tous les champs. Chaque champ demanderait ses contrôles et ses tests, sans besoin connu.

### 4. L'appelant donne des valeurs

```json
{ "type": "open_screen", "target": "Buttons", "parameters": { "player": "two" } }
```

- Un paramètre absent prend sa valeur par défaut.
- Un nom ou une valeur inconnus sont refusés au chargement de l'écran appelant. L'enveloppe visée n'est lue que si l'action porte `parameters`, donc le chargement des écrans existants ne coûte rien de plus.
- `parameters` sur une autre action est refusé.
- La cinématique OpenScreen porte le même champ. Son contrôle se fait à l'exécution, là où l'écran visé est déjà cherché ; l'erreur suit le chemin de « no screen asset ». Sous la gestion externe des vues de l'éditeur, l'action reste sautée.

### 5. Valeurs fixées à l'ouverture

Les valeurs sont résolues une fois, au chargement, avant la commande d'ouverture et avant la première image. Elles ne changent plus. Aucun temps n'entre en jeu : le résultat est le même à 30, 60 et 144 images par seconde, et rien ne s'ajoute à `Update` ni à `Draw`.

L'asset n'est pas modifié : l'écran garde ses valeurs résolues à part, car le même asset peut servir à deux écrans ouverts.

### 6. Contrôle de toutes les valeurs

Au chargement, chaque champ de la décision 3 est contrôlé pour chaque valeur, avec les règles qu'il a déjà (élément focalisable, commande existante et admise à l'ouverture, réglage déclaré du bon type). S'ajoute : l'élément de `default_focus` ne doit pas être dans un marqueur caché pour cette valeur.

### 7. Mémoire par jeu de valeurs

La clé de `ScreenMemory` devient l'identifiant de l'asset plus les valeurs, dans l'ordre de déclaration. Sans paramètre, la clé est équivalente à celle d'aujourd'hui. Le focus retenu garde sa priorité sur `default_focus`.

### 8. API publique additive

- `UIScreenActionContext` gagne un membre facultatif pour ouvrir avec des valeurs et un autre pour lire les paramètres d'un écran. `OpenScreen` reste `required` et sert aux ouvertures sans paramètre.
- `DataDrivenScreen` gagne un constructeur ; les deux existants prennent les valeurs par défaut.
- `DefaultFocus` et `OnOpenCommand` restent des textes. La forme par paramètre vit dans une propriété voisine, et le texte porte alors le contenu de la valeur par défaut, pour les lecteurs existants.
- Un contexte construit par code sans les nouveaux membres refuse au chargement une action avec `parameters`.

### 9. Éditeur

L'aperçu ajoute une ligne de choix par paramètre, sur le modèle de la ligne des animations. Changer de valeur montre les bons marqueurs. Ce choix n'est ni une modification du document ni une entrée d'historique. L'aperçu n'exécute toujours aucune commande : il ne montre donc pas l'effet de `on_open_command`.

L'éditeur de cinématiques propose, pour OpenScreen, les paramètres et les valeurs de l'écran visé.

### 10. ADR

Un ADR enregistre les décisions 1, 3, 4, 7 et la réponse à Q2. Son numéro est pris à l'écriture, après lecture de l'index et des branches ouvertes.

## Risks / Trade-offs

- [Un écran à beaucoup de variantes devient difficile à lire] → liste fermée de champs ; au-delà, deux écrans restent possibles.
- [Un écran visé change de valeurs après coup] → l'appelant est refusé à son chargement, avec les deux noms ; une cinématique ne le dit qu'à l'exécution.
- [Lire l'enveloppe visée coûte au chargement] → seulement pour une action avec `parameters`. Coût non mesuré.
- [Deux écrans qui s'ouvrent l'un l'autre] → le contrôle lit la déclaration `parameters` de la cible sans charger ses commandes : pas de récursion.
- [Conflit avec les deux changements non archivés] → exigences ajoutées seulement.

## Migration Plan

Aucune migration. Un fichier sans les nouveaux champs se lit et se réécrit à l'identique. Un fichier qui les utilise n'est pas lisible par une version antérieure du moteur pour les champs de la décision 3 (erreur de format).

## Open Questions

Q1 et Q2 de `proposal.md`. Une réponse B à l'une d'elles demande de revoir les décisions 1 à 4 avant tout code.
