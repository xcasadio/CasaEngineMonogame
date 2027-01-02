# Spec Delta

## Purpose

Décrire le graphe de matériau : ce qu'il contient, l'effet qu'il produit, ses limites et son édition.

## ADDED Requirements

### Requirement: Preuve avant tout

Le gabarit SHALL respecter les seuils de D1 (temps de compilation, instructions, image) avant toute autre tâche. Un seuil manqué SHALL arrêter le changement jusqu'à la décision de l'auteur.

#### Scenario: Un pixel différent

- **WHEN** le gabarit rempli comme `UnlitTexture` donne un pixel différent dans un des cas comparés
- **THEN** aucune tâche suivante ne commence

### Requirement: Fichier du graphe

Un `.materialgraph` en version 1 SHALL contenir les nœuds, les liens, les positions, les commentaires, le mode de surface et les identifiants des fichiers produits. Deux enregistrements du même graphe SHALL donner les mêmes octets. Un fichier plus récent ou qui contient un nœud inconnu SHALL s'ouvrir en lecture seule et ne jamais être réécrit.

#### Scenario: Aller-retour

- **WHEN** un graphe qui utilise les 20 types de nœuds est lu puis enregistré
- **THEN** le fichier est identique

#### Scenario: Nœud inconnu

- **WHEN** le fichier contient un type de nœud que l'éditeur ne connaît pas
- **THEN** le graphe s'affiche, le nœud est nommé dans le message, et l'enregistrement est refusé

### Requirement: Effet produit

Un graphe valide SHALL produire un `.fx` complet, sans include, et son `.matdef`. Le même graphe SHALL produire les mêmes octets sur toute machine. Déplacer un nœud ou modifier un commentaire MUST ne pas changer ces fichiers.

#### Scenario: Nœud déplacé

- **WHEN** seule la position d'un nœud change, puis que l'on enregistre
- **THEN** seul le `.materialgraph` change

#### Scenario: Nœud sans effet

- **WHEN** un nœud n'atteint pas `surface`
- **THEN** il n'apparaît pas dans le `.fx`, sa texture n'est pas comptée, et l'éditeur le grise

### Requirement: Variantes sans compilation

Changer la valeur d'un réglage, ou créer un matériau de plus, SHALL ne lancer aucune compilation.

#### Scenario: Trois boucliers

- **WHEN** trois matériaux d'un même graphe ont trois couleurs
- **THEN** un seul effet est compilé et les trois s'affichent ensemble

### Requirement: Règles de liaison

L'éditeur et le traducteur SHALL appliquer la même règle : types égaux, ou un nombre recopié sur un vecteur ou une couleur. Une boucle et toute autre conversion SHALL être refusées avec le nœud et le port. Dans l'éditeur, un fil tiré vers une entrée déjà branchée SHALL remplacer l'ancien ; un graphe lu avec deux liens sur une même entrée SHALL être refusé avec le nœud et le port.

#### Scenario: Couleur vers nombre

- **WHEN** une couleur est tirée vers une entrée de nombre
- **THEN** le lien est refusé

#### Scenario: Entrée déjà branchée

- **WHEN** un fil est tiré vers une entrée déjà branchée
- **THEN** il remplace l'ancien, et une annulation rend l'ancien

#### Scenario: Deux liens sur une entrée dans le fichier

- **WHEN** un fichier de graphe porte deux liens sur une même entrée
- **THEN** la génération est refusée avec le nœud et le port

### Requirement: Limites de coût

Plus de 16 textures SHALL empêcher l'aperçu et la génération, avec le compte et la limite. Plus de 6 textures, de 128 instructions ajoutées ou de 16 réglages SHALL seulement avertir.

#### Scenario: Dix-sept textures

- **WHEN** un graphe relie 17 textures à `surface`
- **THEN** la génération est refusée, le graphe s'enregistre et les derniers fichiers valides restent

#### Scenario: Graphe lourd

- **WHEN** le graphe ajoute 200 instructions
- **THEN** un avertissement s'affiche et le matériau marche

### Requirement: Enregistrement sûr

Enregistrer SHALL toujours garder le graphe, et SHALL n'écrire le `.fx` et le `.matdef` que s'ils compilent et qu'aucun autre graphe ne les nomme. Un fichier généré puis modifié à la main MUST ne pas être écrasé sans confirmation.

#### Scenario: Deux graphes pour les mêmes fichiers

- **WHEN** un `.materialgraph` copié hors de l'éditeur nomme les mêmes fichiers générés qu'un autre et que l'on enregistre l'un des deux
- **THEN** le graphe enregistré est écrit, le `.fx` et le `.matdef` restent, et un message nomme les deux graphes et dit comment en sortir sans rien perdre

#### Scenario: Nom repris d'un graphe renommé

- **WHEN** un nouveau graphe prend le nom d'un graphe renommé, dont les fichiers générés gardent ce nom, et qu'on l'enregistre
- **THEN** le nouveau graphe est écrit, ces fichiers restent, et un message les nomme avec leur graphe et conseille un autre nom

#### Scenario: Erreur de compilation

- **WHEN** le graphe ne compile pas et que l'on enregistre
- **THEN** le graphe est sur disque, les derniers fichiers valides restent, et le monde se dessine toujours

#### Scenario: Gabarit plus récent

- **WHEN** un projet aux graphes produits par un ancien gabarit est ouvert
- **THEN** aucun fichier n'est réécrit, un message donne leur nombre, et la commande de régénération les met à jour

### Requirement: Erreur montrée sur le nœud

Une erreur de graphe ou de compilation SHALL marquer le nœud responsable et nommer le port quand il est connu. Une erreur hors de la zone du graphe SHALL être présentée comme un défaut du gabarit. L'aperçu SHALL garder le dernier effet valide.

#### Scenario: Ligne fautive

- **WHEN** le compilateur signale une ligne produite par un nœud `noise`
- **THEN** ce nœud est entouré en rouge et le message l'accompagne

### Requirement: Aperçu

L'éditeur SHALL montrer le graphe sur une sphère, un cube ou un plan. Une valeur changée SHALL se voir à l'image suivante ; une liaison changée SHALL se voir après Apply. Apply MUST ne pas modifier les fichiers du projet ni le monde.

#### Scenario: Apply

- **WHEN** l'auteur branche un nœud et presse Apply
- **THEN** l'aperçu change, et le monde garde l'ancienne surface jusqu'à Save

### Requirement: Annulation du graphe

Chaque geste (ajout, suppression, déplacement, liaison, valeur, collage, réglage de surface) SHALL être une entrée de l'historique de l'éditeur, annulable par Ctrl+Z, par le menu et par la commande à distance.

#### Scenario: Suppression annulée

- **WHEN** un nœud relié est supprimé puis l'action annulée
- **THEN** le nœud, ses valeurs et ses liens reviennent

### Requirement: Commande à distance du graphe

Un agent SHALL pouvoir créer, lire, modifier, appliquer et enregistrer un graphe, et lire ses erreurs et son coût. Une adresse inconnue ou une liaison refusée SHALL rendre une erreur claire, sans rien modifier.

#### Scenario: Construire le bouclier

- **WHEN** un agent ajoute les nœuds du bouclier, les relie, applique et enregistre
- **THEN** les fichiers sont ceux que le même graphe donne par la souris

### Requirement: Ombre annoncée

Tant que les ombres ne suivent pas le masque, un graphe dont `Opacity Mask` est branché SHALL afficher un avertissement qui le dit et donne le contournement.

#### Scenario: Dissolution

- **WHEN** la dissolution perce le modèle
- **THEN** l'ombre reste pleine et le nœud `surface` porte l'avertissement

### Requirement: Surface indépendante de l'hôte

Aucun nœud SHALL lire une donnée absente de `SurfaceInput`, pour que le même graphe serve plus tard aux particules.

#### Scenario: Contrôle automatique

- **WHEN** le code produit par chaque type de nœud est inspecté par un test
- **THEN** il ne cite que `SurfaceInput`, ses réglages et les fonctions communes
