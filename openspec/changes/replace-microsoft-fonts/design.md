# Design

## Context

Voir `proposal.md` pour les faits et la comparaison. Deux points guident l'approche :

- FontStashSharp dessine les textes à partir du `.ttf`. La police convertie (`SpriteFont`) ne sert qu'à régler la taille et l'espace (`MatchSpriteFontSizing`). La largeur d'un texte est donc celle du nouveau `.ttf`.
- MGUI est un dépôt à part : son commit passe avant, puis la référence est mise à jour ici. Entre les deux, le moteur doit toujours compiler.

## Goals / Non-Goals

**Goals:** plus aucune police de Microsoft dans ce qui est livré ; un nom de famille qui survivra au prochain changement de police ; un contrôle qui empêche le retour du problème.

**Non-Goals:** changer la taille des textes, le moteur de texte ou le nombre de tailles converties.

## Decisions

### 1. Une seule police pour MGUI et pour les jeux (ADR-0600)

Liberation Sans remplace Arial et Tahoma. Les fichiers sont ceux de la version 2.1.5, sans modification.

Alternative : DejaVu Sans Condensed pour les jeux seulement, plus proche de Tahoma. Écartée comme conseil : deux polices et deux licences pour un écart moyen de 2 %. Si l'auteur la préfère, seuls les noms de fichiers des tâches 1.1 et 2.1 changent.

Alternative : JetBrains Mono, déjà présente. Écartée par l'auteur, qui veut une largeur variable.

### 2. La famille s'appelle `Sans` (ADR-0065 de MGUI)

Garder « Arial » pour une police qui n'est pas Arial serait trompeur. L'appeler « Liberation Sans » obligerait à renommer au prochain changement. De plus, la licence OFL réserve ce nom aux versions non modifiées, et je ne veux pas trancher si une conversion en image en est une. `Sans` évite les deux problèmes.

Pas de second nom « Arial » gardé pour compatibilité : l'auteur ne veut pas de membres dépréciés. Un écran XAML retombe déjà sur la famille par défaut.

### 3. Les `.spritefont` désignent le fichier du dépôt

`<FontName>` contient le nom du `.ttf` voisin. La construction ne dépend plus des polices installées. Les 39 combinaisons de tailles et de styles restent.

### 4. Licences

- `Licences/LiberationSans.txt` et `Licences/JetBrainsMono.txt` dans ce dépôt.
- Le même texte est copié par le pipeline de contenu à côté de chaque police, dans `Content/Fonts/`. Il suit donc toute publication, avec ou sans l'outil de publication.
- Un test parcourt les polices livrées et exige un texte de licence dans leur dossier. Il lit aussi la table `name` de chaque `.ttf` et refuse un fabricant Microsoft ou Monotype : renommer un fichier ne suffit pas à passer.

### 5. Gizmos

`TransformGizmoComponent` utilise la police déjà chargée par le jeu dans `FontSystem`, au lieu d'ajouter celle de Windows.

## Risks / Trade-offs

- **Un texte dépasse d'une boîte de largeur fixe** → captures avant et après de chaque écran cité, correction de la mise en page seulement où un défaut se voit.
- **Les empreintes de pixels des tests graphiques changent** → les relever de nouveau sur cette machine, après avoir regardé les images ; l'autre machine les relève à son tour.
- **Un caractère absent de la nouvelle police** → comparer les deux répertoires de caractères dans la tâche 1.1 et citer les manques dans l'ADR.
- **Un jeu ouvert avec un moteur à jour change légèrement d'aspect** → le dire dans l'ADR ; chaque jeu contrôle ses écrans.

## Migration Plan

Aucun fichier de jeu à convertir. Retour arrière : annuler le commit du moteur, qui ramène aussi l'ancienne référence de MGUI.
