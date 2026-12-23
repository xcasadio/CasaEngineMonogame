# Spec Delta

## ADDED Requirements

### Requirement: Binding remplacé et restauré avec la valeur

L'éditeur SHALL remplacer le binding d'une propriété quand une valeur lui est affectée, SHALL rendre l'état d'avant à l'annulation, le fichier enregistré étant identique octet pour octet, et SHALL garder le binding d'un nœud dupliqué ou copié.

#### Scenario: Effacement d'une propriété liée

- **WHEN** l'utilisateur efface une propriété qui porte `{Binding A}`
- **THEN** elle n'est plus écrite, et Annuler rend `{Binding A}`

### Requirement: Historique vidé au rechargement d'un écran

L'éditeur SHALL vider l'historique d'annulation d'un écran quand son document est relu depuis ses fichiers.

#### Scenario: Réouverture d'un écran non modifié

- **WHEN** l'utilisateur rouvre un écran ouvert et non modifié
- **THEN** son historique est vide et il n'est pas marqué modifié

### Requirement: Commentaires gardés à l'enveloppe de la racine

L'éditeur SHALL, quand la racine est enveloppée par une duplication, un collage ou un ajout, garder à l'enregistrement les commentaires du XAML.

#### Scenario: Duplication de la racine

- **WHEN** un écran avec des commentaires a sa racine dupliquée puis est enregistré
- **THEN** les commentaires sont dans le fichier
