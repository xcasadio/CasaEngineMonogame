# scene-transforms Specification

## Purpose

Définir l'échelle monde lue et écrite sous une attache d'os : taille, signe, miroirs, axes écrasés et absence d'allocation.

## Requirements

### Requirement: Échelle monde sous une attache d'os

Sous une attache d'os, `Scale` SHALL rendre sur chaque axe l'échelle locale multipliée par la longueur que le repère du parent donne à cet axe, échelle de l'os comprise quand l'attache la suit.

Source : `CasaEngine/Framework/Scene/Entities/Components/SceneComponent.cs`, `CasaEngine/Framework/Scene/Entities/Components/BoneAttachmentComponent.cs`

#### Scenario: Échelle de l'os suivie

- **WHEN** l'os a l'échelle 2, l'attache suit son échelle, et le modèle, l'attache et l'enfant sont à l'échelle 1
- **THEN** `Scale` rend 2 pour l'attache et pour l'enfant

#### Scenario: Échelle de l'os non suivie

- **WHEN** la même attache ne suit pas l'échelle de l'os
- **THEN** `Scale` rend 1 pour l'attache et pour l'enfant

#### Scenario: Taille d'un enfant sous une rotation du monde

- **WHEN** l'attache prend seulement sa rotation dans le repère du monde
- **THEN** la valeur absolue de `Scale` d'un enfant est, sur chaque axe, la longueur de l'axe de sa matrice monde avec échelle

### Requirement: Signe et écriture de l'échelle sous une attache

Le signe de `Scale` sous une attache SHALL rester, axe par axe, le produit des signes des échelles des parents comptés et de celui de l'échelle locale. Écrire puis relire `Scale` SHALL rendre la même valeur à la précision des flottants.

#### Scenario: Modèle en miroir sans règle du monde

- **WHEN** un modèle d'échelle (-1, 1, 1) porte une attache sans règle du monde, d'échelle 1, qui porte un enfant d'échelle 1
- **THEN** `Scale` de l'enfant est négative sur x et positive sur y et z

#### Scenario: Écriture sous un os étiré

- **WHEN** on écrit (5, -6, 7) dans `Scale` d'un enfant sous une attache qui suit un os d'échelle (2, 1, 3)
- **THEN** `Scale` relit (5, -6, 7) et sa matrice monde a des axes de longueur 5, 6 et 7

### Requirement: Miroirs sous une rotation du monde seule

Quand une attache prend sa rotation, mais pas son échelle, dans le repère du monde, `Scale` de ce qu'elle porte SHALL ne compter ni le signe de l'attache ni ceux de ce qui est au-dessus. `Scale` de l'attache elle-même SHALL garder le signe de son échelle locale seule.

#### Scenario: Modèle en miroir sous une rotation du monde

- **WHEN** un modèle d'échelle (-1, 1, 1) porte une attache de rotation du monde seule, qui porte un enfant d'échelle 1
- **THEN** `Scale` de l'enfant est positive sur les trois axes

#### Scenario: Signe de l'attache

- **WHEN** l'échelle locale de cette attache est (-2, 1, 1)
- **THEN** `Scale` de l'attache est négative sur x, et celle de l'enfant reste positive

### Requirement: Os en miroir

Une échelle négative de l'os SHALL compter pour la taille et ne pas changer le signe de `Scale`.

#### Scenario: Os négatif

- **WHEN** l'os suivi a l'échelle (-2, 1, 1) et que tout le reste est à l'échelle 1
- **THEN** `Scale` de l'enfant est (2, 1, 1)

### Requirement: Échelle du monde étendue à ce qui est sous l'attache

Quand une attache prend son échelle dans le repère du monde, son `Scale` SHALL être son échelle locale, lue et écrite exactement, et rien de ce qui est au-dessus d'elle SHALL ne changer la taille ni le signe de `Scale` de ce qu'elle porte.

#### Scenario: Modèle réduit

- **WHEN** un modèle à l'échelle 0,01 porte une attache d'échelle du monde 1, qui porte un sprite animé d'échelle 1
- **THEN** `Scale` du sprite rend 1, et il est dessiné à cette taille

#### Scenario: Modèle en miroir

- **WHEN** le modèle au-dessus de cette attache a une échelle négative sur un axe
- **THEN** `Scale` de l'enfant garde son signe local

#### Scenario: Modèle d'échelle nulle

- **WHEN** on écrit `Scale` de l'attache sous un modèle d'échelle nulle
- **THEN** son échelle locale prend exactement la valeur écrite

### Requirement: Axe écrasé sous une attache

Un axe que l'os ou un parent écrase SHALL rester inchangé quand on écrit `Scale`, et la lecture SHALL ne rendre ni NaN ni infini sous une échelle nulle.

#### Scenario: Os aplati

- **WHEN** l'os suivi a l'échelle 0 sur un axe et que l'on écrit `Scale` d'un enfant aligné sur l'os
- **THEN** l'échelle locale de l'enfant ne change pas sur cet axe et les deux autres axes relisent la valeur écrite

### Requirement: Échelle sans attache inchangée

`Scale` d'un composant sans attache d'os parmi lui et ses ancêtres SHALL garder ses valeurs au bit près.

#### Scenario: Chaîne ordinaire

- **WHEN** un composant est sous des parents tournés et étirés sans attache
- **THEN** `Scale` rend la même valeur qu'avant ce changement

### Requirement: Échelle sous une attache sans allocation

Lire et écrire `Scale` sous une attache SHALL ne rien allouer.

#### Scenario: Lecture par image

- **WHEN** `Scale` est lue et écrite mille fois sous une attache, avec et sans règle du monde
- **THEN** aucun octet n'est alloué
