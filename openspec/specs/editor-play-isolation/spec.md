# editor-play-isolation Specification

## Purpose

Décrire ce qu'une partie lancée depuis l'éditeur ne laisse pas derrière elle : ni sauvegarde dans le dossier du vrai jeu, ni sourdine.

## Requirements

### Requirement: Sauvegardes à part

L'éditeur SHALL écrire les sauvegardes de `GameSettings.SaveGames`, pendant et après une partie, dans un dossier propre au projet ouvert, distinct de celui du jeu. Le launcher et les jeux exportés SHALL garder leur dossier et leur format.

#### Scenario: Partie dans l'éditeur

- **WHEN** le jeu sauvegarde pendant Play, arrêt de son instance compris
- **THEN** le fichier est dans `<ProjectName>.editor-play-<clé>` et le dossier du jeu est intact

#### Scenario: Code encore vivant après Stop

- **WHEN** du code du jeu sauvegarde après la fin de la partie
- **THEN** le fichier est encore dans le dossier de l'éditeur

#### Scenario: Changement de projet

- **WHEN** un second projet, même de même nom, est ouvert et joué dans le même éditeur
- **THEN** il n'écrit jamais dans le dossier du premier

### Requirement: Sourdine rendue

La fin d'une partie lancée depuis l'éditeur SHALL rétablir les sourdines des bus, du lecteur de musique et le réglage de sourdine du projet tels qu'ils étaient à son début.

#### Scenario: Le jeu coupe le son

- **WHEN** le jeu coupe le son puis la partie finit, par arrêt, échec du démarrage ou fermeture de l'éditeur
- **THEN** le son et le réglage sont ceux d'avant, et la sauvegarde du projet n'écrit rien de la partie

#### Scenario: Sourdine de l'auteur

- **WHEN** l'auteur a coupé le son avant Play
- **THEN** il reste coupé après la partie, même si le jeu l'a rétabli

### Requirement: Sourdines du mixeur conservées

Une sourdine ou un solo que l'auteur change dans un document de mixeur ouvert pendant une partie SHALL être conservé à sa fin, et ce que le jeu a changé SHALL être annulé.

#### Scenario: Solo retiré pendant la partie

- **WHEN** un solo posé avant Play est retiré pendant Play, puis la partie finit
- **THEN** aucun bus ne reste muet
