## ADDED Requirements

### Requirement: Lecture de la marque non éclairée

Le lecteur de modèles à squelette SHALL lire l'extension glTF `KHR_materials_unlit` et garder la marque sur chaque matériau importé. Il MUST accepter un fichier qui déclare l'extension obligatoire, et MUST NOT écrire d'avertissement pour elle.

Source : ADR-0607

#### Scenario: Extension obligatoire

- **WHEN** un fichier déclare `KHR_materials_unlit` dans `extensionsRequired`
- **THEN** le modèle est chargé et son matériau est marqué non éclairé

#### Scenario: Modèle mixte

- **WHEN** un modèle a deux matériaux dont un seul porte la marque
- **THEN** seul ce matériau est marqué non éclairé

### Requirement: Import statique averti

L'import d'un modèle statique SHALL écrire un avertissement pour chaque matériau marqué non éclairé et utilisé, qui nomme le fichier et le matériau. Il MUST NOT refuser un fichier parce qu'il exige `KHR_materials_unlit`.

Source : ADR-0607

#### Scenario: Fichier marqué importé en statique

- **WHEN** un fichier au matériau marqué est importé comme modèle statique
- **THEN** le modèle est importé, et un avertissement dit que ce matériau restera éclairé

### Requirement: Dessin sans éclairage

Le moteur SHALL dessiner une partie de modèle à squelette au matériau marqué avec la couleur texture × couleur de sommet × `baseColorFactor`. Les lumières, l'ambiant, les reflets, l'émission et les ombres reçues MUST NOT changer cette couleur au dessin du modèle. La règle SHALL valoir pour les deux modes de skinning et les deux pipelines de couleur.

Source : ADR-0607

#### Scenario: Lumière ajoutée

- **WHEN** une lumière forte est ajoutée au monde
- **THEN** la couleur de la partie non éclairée ne change pas

#### Scenario: Monde sans lumière

- **WHEN** le monde n'a aucune lumière et un ambiant nul
- **THEN** la partie non éclairée garde sa couleur et les parties éclairées sont noires

#### Scenario: Ombre portée dessus

- **WHEN** un objet projette son ombre sur la partie non éclairée
- **THEN** sa couleur ne change pas

### Requirement: Passes plein écran

Les passes plein écran, dont l'occlusion ambiante d'écran, le bloom, l'exposition et le tone mapping, SHALL s'appliquer à une partie non éclairée comme au reste de la scène.

Source : ADR-0607

#### Scenario: Occlusion ambiante d'écran

- **WHEN** une vue `LinearHdr` active l'occlusion ambiante d'écran et que la partie non éclairée touche un mur
- **THEN** la partie est assombrie près du mur, comme un `unlit-texture` statique au même endroit

### Requirement: Fonctions conservées

Les teintes du composant, la dissolution, le flipbook, le brouillard, la découpe, le mélange, la double face et le tramage de caméra occultée SHALL agir sur une partie non éclairée, dans le même ordre que sur une partie éclairée. Une partie non éclairée et non mélangée SHALL projeter son ombre selon `cast_shadows`.

Source : ADR-0607

#### Scenario: Teinte de base et facteur de couleur

- **WHEN** le matériau a un `baseColorFactor` bleu et que la teinte de base du composant est rouge à la quantité 1
- **THEN** la partie a la couleur texture × rouge, sans trace de bleu

#### Scenario: Teinte finale

- **WHEN** le composant teinte le modèle en rouge à la quantité 1
- **THEN** la partie non éclairée est rouge

#### Scenario: Ombre projetée

- **WHEN** `cast_shadows` est vrai et qu'une lumière projette des ombres
- **THEN** l'ombre de la partie non éclairée se voit au sol

### Requirement: Priorité et compatibilité

Un matériau posé sur le composant SHALL l'emporter sur la marque du fichier. Un modèle sans la marque MUST être dessiné à l'identique, au bit près.

Source : ADR-0607

#### Scenario: Matériau de composant

- **WHEN** le composant d'un modèle marqué reçoit un matériau PBR
- **THEN** le modèle est éclairé par ce matériau

#### Scenario: Modèle sans marque

- **WHEN** un modèle sans la marque est dessiné avant et après ce changement
- **THEN** les deux images sont identiques
