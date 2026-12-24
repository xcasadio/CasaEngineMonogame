# Spec Delta

## ADDED Requirements

### Requirement: Binding remplacé et restauré avec la valeur

L'éditeur SHALL remplacer le binding d'une propriété quand une valeur lui est affectée, SHALL rendre l'état d'avant à l'annulation et SHALL garder le binding d'un nœud dupliqué ou copié. Sans enregistrement entre l'action et son annulation, le fichier enregistré ensuite SHALL être identique octet pour octet à celui d'avant ; après un enregistrement intermédiaire qui a retiré l'attribut, la valeur revient mais l'attribut est écrit après les autres.

#### Scenario: Effacement d'une propriété liée

- **WHEN** l'utilisateur efface une propriété qui porte `{Binding A}`
- **THEN** elle n'est plus écrite, et Annuler rend `{Binding A}`

#### Scenario: Valeur écrite sur un élément de propriété

- **WHEN** une valeur est affectée à `Content`, écrit `<Button.Content>…</Button.Content>`, puis annulée
- **THEN** le contenu est de nouveau un élément, et non un attribut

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

## MODIFIED Requirements

### Requirement: Limites connues de la sérialisation

L'éditeur SHALL, pour un nœud déplacé vers un autre parent ou ajouté dans l'éditeur, le réécrire sans la mise en forme d'origine (attributs triés par nom, namespace par défaut `clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core`) ; les commentaires que contenait un nœud déplacé vers un autre parent sont perdus, et une balise fermante est toujours réécrite `</nom>`. L'enveloppe de la racine fait exception : l'ancienne racine est déplacée telle quelle.

Source : `docs/editor/ui-screen-editor/xaml-support-matrix.md`

#### Scenario: Déplacement vers un autre parent

- **WHEN** un nœud contenant un commentaire est déplacé sous un autre parent
- **THEN** il est réécrit sans mise en forme d'origine et le commentaire est perdu
