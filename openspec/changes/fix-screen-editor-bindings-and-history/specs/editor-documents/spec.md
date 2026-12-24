# Spec Delta

## ADDED Requirements

### Requirement: Enregistrement au chemin actuel de l'asset

L'éditeur SHALL écrire un asset ouvert au chemin que le catalogue donne à son identifiant, et SHALL refuser l'enregistrement avec un message quand ce chemin ne peut pas être établi. L'écran d'UI fait exception : il SHALL écrire au chemin du XAML qu'il a chargé, et SHALL demander avant d'y écraser un contenu différent de celui chargé ; un chemin resté libre (asset supprimé, déplacé ou renommé) est réécrit sans question.

#### Scenario: Sprite restauré sous un nom libre

- **WHEN** un sprite modifié est supprimé, son nom repris, puis la suppression annulée, et que l'utilisateur enregistre
- **THEN** le fichier restauré reçoit les modifications et le nouveau fichier ne change pas

#### Scenario: Mixeur déplacé, son nom repris

- **WHEN** un mixeur audio ouvert change de chemin dans le catalogue, qu'un autre fichier prend l'ancien, et que l'utilisateur enregistre
- **THEN** le mixeur est écrit à son nouveau chemin et l'autre fichier ne change pas

### Requirement: Message d'enregistrement du projet

L'éditeur SHALL ne journaliser « Project saved » que si tout est enregistré, et sinon avertir en nommant ce qui reste modifié.

#### Scenario: Écran non écrit

- **WHEN** un écran ne peut pas être écrit pendant l'enregistrement du projet
- **THEN** un avertissement le nomme
