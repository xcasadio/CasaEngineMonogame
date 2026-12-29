# Spec Delta

## Purpose

Donne un point d'accès unique aux outils de débogage du moteur et d'un jeu, pour un humain et pour un agent, et garantit leur absence du jeu publié.

## ADDED Requirements

### Requirement: Registre par jeu

Chaque jeu SHALL avoir son propre registre d'outils. Un outil SHALL porter un identifiant unique, un titre, une catégorie, une aide et un type : interrupteur, nombre, choix, vecteur, lecture ou action. Le registre MUST refuser un identifiant déjà pris.

#### Scenario: Deux jeux dans un processus

- **WHEN** deux jeux existent dans le même processus et l'un change un outil
- **THEN** l'outil de l'autre garde sa valeur

#### Scenario: Identifiant en double

- **WHEN** un outil est ajouté avec un identifiant déjà présent
- **THEN** l'ajout échoue avec une erreur qui nomme l'identifiant, et le premier outil reste

### Requirement: Valeurs validées par le registre

Le registre SHALL contrôler toute valeur avant de l'appliquer, quelle que soit son origine. Une valeur du mauvais type, hors bornes, non finie ou hors des choix MUST être refusée sans rien changer.

#### Scenario: Nombre hors bornes

- **WHEN** 3 est demandé pour un nombre borné de 0,05 à 1
- **THEN** la valeur ne change pas, et le refus donne les bornes et la valeur courante

### Requirement: Outils d'un jeu

Un jeu SHALL pouvoir ajouter ses propres outils. Ils SHALL apparaître dans le menu, dans le panneau et à distance sans autre code. Ils MUST quitter le registre à la fin de la session, même si le jeu les oublie.

#### Scenario: Fin de session

- **WHEN** un script a ajouté un outil pendant le Play, puis Stop
- **THEN** l'outil n'est plus listé et le registre ne garde aucune référence au code du jeu

### Requirement: Éteints au démarrage

Dans un jeu lancé seul, les outils SHALL être éteints tant que le jeu ou l'environnement ne les active pas. Éteints, ils MUST ne réagir à aucune touche et n'allouer aucune mémoire par image.

#### Scenario: Lancement ordinaire

- **WHEN** un jeu est lancé sans activer les outils et `F10` est pressée
- **THEN** aucun menu ne s'ouvre et le jeu reçoit la touche

#### Scenario: Activation par l'environnement

- **WHEN** le launcher démarre avec `CASAENGINE_DEBUG_TOOLS=1`
- **THEN** les outils sont actifs et les arguments du jeu sont transmis inchangés

### Requirement: Outils éteints en cours de jeu

Éteindre les outils pendant qu'un jeu tourne SHALL mettre fin à tout effet des outils du moteur : pause sur erreur, cadre d'inspection, mesure et courbe, caméra libre, et la pause, la vitesse et les volumes physiques que les outils ont posés. Une pause, une vitesse ou des volumes que le jeu a réglés lui-même MUST rester. Rallumer les outils MUST NOT relancer un effet.

#### Scenario: Éteints pendant une pause sur erreur

- **WHEN** le jeu est figé par `errors.pause` et les outils sont éteints
- **THEN** le jeu repart et une erreur suivante ne le met pas en pause, même après rallumage

#### Scenario: Pause du jeu

- **WHEN** le jeu s'est mis en pause lui-même et les outils sont éteints
- **THEN** le jeu reste en pause

### Requirement: Menu avec recherche

Une touche réglable SHALL ouvrir et fermer un menu qui liste les outils par catégorie. Un champ de recherche SHALL filtrer sur l'identifiant et le titre. Le menu SHALL rester utilisable pendant la pause et par-dessus l'interface du jeu.

#### Scenario: Recherche

- **WHEN** l'utilisateur tape `cam`
- **THEN** seuls les outils dont l'identifiant ou le titre contient `cam` restent visibles

#### Scenario: Interface de fenêtre du jeu

- **WHEN** le jeu affiche sa propre interface de fenêtre et le menu est ouvert
- **THEN** le menu est dessiné au-dessus et reçoit la souris

### Requirement: Panneau de l'éditeur

L'éditeur SHALL offrir le même contenu dans un panneau. Pendant une session, il SHALL montrer les outils du jeu en cours.

#### Scenario: Outil ajouté pendant le Play

- **WHEN** le jeu ajoute un outil pendant une session
- **THEN** le panneau le montre sans être rouvert

### Requirement: Commandes distantes

L'éditeur SHALL servir `debug.list`, `debug.get`, `debug.set` et `debug.run`, y compris pendant le Play. Chaque réponse SHALL donner l'identifiant, le type, l'aide, les bornes ou les choix, la valeur courante et, s'il y a lieu, la raison d'indisponibilité. L'accès SHALL rester local et éteint par défaut.

#### Scenario: Outil inconnu

- **WHEN** un client demande un identifiant inconnu
- **THEN** la commande est refusée et propose les identifiants proches

#### Scenario: Réglage pendant le Play

- **WHEN** un client appelle `debug.set` sur un interrupteur pendant une session
- **THEN** l'outil change et la réponse contient sa nouvelle valeur

#### Scenario: Outil d'un jeu à distance

- **WHEN** un jeu ajoute un outil pendant une session
- **THEN** `debug.list` le donne, sans redémarrer le serveur MCP

### Requirement: Aucune trace hors de la session

Pendant une session, un réglage d'outil MUST NOT modifier le monde édité, le projet, les préférences ni l'historique de l'éditeur. À Stop, chaque outil du moteur SHALL reprendre son état d'avant Play.

#### Scenario: Stop après réglages

- **WHEN** la pause, le ralenti, la caméra libre et les volumes physiques sont changés, puis Stop
- **THEN** l'éditeur est dans son état d'avant Play, sans modification à enregistrer, et les fichiers du projet sont identiques

### Requirement: Volumes physiques éteints par défaut

Le dessin de débogage de la physique SHALL être éteint par défaut dans un jeu et au début d'une session. L'éditeur SHALL le montrer hors session, comme avant ce changement.

#### Scenario: Entrée et sortie de Play

- **WHEN** l'auteur lance le Play, puis l'arrête
- **THEN** les volumes disparaissent au lancement et reviennent à l'arrêt, même si le jeu les a éteints

### Requirement: Absents du jeu publié

Une construction de publication SHALL retirer du moteur le menu, la caméra libre et les outils. Une DLL de jeu compilée avec les outils MUST encore se charger. Une demande d'activation MUST être sans effet et le dire une fois dans le journal.

#### Scenario: Preuve

- **WHEN** le script de publication se termine
- **THEN** il a vérifié que les types des outils existent dans une construction ordinaire et manquent dans la construction publiée

#### Scenario: Activation d'un jeu publié

- **WHEN** un jeu publié démarre avec `CASAENGINE_DEBUG_TOOLS=1`
- **THEN** le journal dit que cette construction n'a pas les outils, et `F10` ne fait rien
