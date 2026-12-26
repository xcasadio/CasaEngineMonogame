# Spec Delta

## Purpose

Mettre à jour un asset importé depuis son fichier d'origine en gardant ses identifiants, ses liens et le travail fait dans l'éditeur.

## ADDED Requirements

### Requirement: Source retenue

L'éditeur SHALL retenir, à l'import d'un modèle, son fichier d'origine et les assets produits, sans changer le format d'un fichier existant. Si la source est inconnue ou absente, il SHALL demander le fichier et retenir la réponse.

#### Scenario: Modèle renommé puis réimporté
- **WHEN** l'auteur renomme ou déplace un modèle importé, puis le réimporte
- **THEN** la source est retrouvée sans question

#### Scenario: Modèle importé par un ancien éditeur
- **WHEN** aucune source n'est connue
- **THEN** l'éditeur demande le fichier, garde toutes les matières présentes, et retient la source

### Requirement: Identifiants gardés

Un réimport SHALL garder le fichier, le nom et l'identifiant de chaque asset encore présent dans la source, et ne SHALL écrire aucun monde, entité ni cutscene.

#### Scenario: Monde qui utilise le modèle
- **WHEN** un modèle placé dans un monde est réimporté
- **THEN** le monde montre le nouveau modèle, au même endroit, et son fichier n'a pas changé

### Requirement: Retouches gardées

Un réimport ne SHALL jamais écraser une matière retouchée, un choix de matière, un événement de clip, un réglage de texture ou une image modifiée dans le projet. Une matière jamais retouchée SHALL suivre la source.

#### Scenario: Une matière retouchée et une autre non
- **WHEN** la source change deux couleurs et l'auteur n'a retouché qu'une des deux matières
- **THEN** la matière retouchée ne change pas, l'autre suit la source, et le message nomme la première

#### Scenario: Événement ajouté à un clip
- **WHEN** le mouvement d'un clip qui a des événements change dans la source
- **THEN** le mouvement est mis à jour et les événements sont gardés

#### Scenario: Partie ajoutée au modèle
- **WHEN** la source gagne une partie et un monde a choisi une matière pour une autre partie
- **THEN** ce choix reste sur sa partie

### Requirement: Ajouts et disparitions

Un réimport SHALL ajouter ce qui est nouveau dans la source, et garder puis signaler ce qui n'y est plus. Il ne SHALL supprimer aucun fichier.

#### Scenario: Clip renommé dans la source
- **WHEN** `Walk` devient `Walk2`
- **THEN** `Walk2` est ajouté, le fichier de `Walk` reste, et le message cite les deux noms

#### Scenario: Clip disparu qui n'est plus lisible
- **WHEN** un clip absent de la source utilise un os disparu
- **THEN** il sort de la liste du modèle, son fichier reste, et le modèle se charge

#### Scenario: Son attaché à un os disparu
- **WHEN** un événement enregistré dans un clip joue un son sur un os disparu
- **THEN** le réimport est refusé avant toute écriture, avec le nom du clip et de l'os

### Requirement: Tout ou rien

Un réimport qui échoue SHALL laisser les fichiers, le catalogue et l'affichage comme avant. Si un fichier ne peut pas être remis, le message SHALL le nommer avec sa sauvegarde.

#### Scenario: Fichier tenu par un autre programme
- **WHEN** l'un des fichiers à remplacer ne peut pas être écrit
- **THEN** tous les autres sont identiques à l'octet près à ce qu'ils étaient

#### Scenario: Source illisible
- **WHEN** la source est vide ou abîmée
- **THEN** rien n'est écrit et le message en donne la raison

### Requirement: Modèle animé en plusieurs fichiers

Le réimport d'un `.gltf` animé qui cite d'autres fichiers SHALL mettre à jour son `.glb` autonome, et le créer si le modèle a été importé sans lui (ADR-0517). Il SHALL être refusé si un fichier cité manque ou est tronqué à côté de la source.

#### Scenario: Modèle importé sans son `.glb`
- **WHEN** un ancien modèle animé qui désigne la copie `.gltf` est réimporté
- **THEN** il se charge depuis le `.glb` autonome, avec le même identifiant, et la copie `.gltf` reste

#### Scenario: Fichier cité absent
- **WHEN** `hero.bin` n'est pas à côté du `hero.gltf` d'origine
- **THEN** rien n'est écrit et le message nomme `hero.bin`

### Requirement: Annulation et rétablissement

Un réimport SHALL être une seule entrée d'historique. L'annuler SHALL remettre chaque fichier à l'octet près et l'affichage ; le rétablir SHALL ne pas relire la source.

#### Scenario: Annuler puis rétablir
- **WHEN** l'auteur annule un réimport, supprime la source, puis rétablit
- **THEN** l'ancien puis le nouveau modèle reviennent, sur le disque et à l'écran

#### Scenario: Fichier changé entre-temps
- **WHEN** un fichier du réimport a été enregistré depuis
- **THEN** l'annulation est refusée, nomme ce fichier et ne change rien

#### Scenario: Étape refusée
- **WHEN** une annulation ou un rétablissement est refusé, puis redemandé
- **THEN** l'entrée reste à sa place, l'opération d'avant n'est pas annulée, et la commande à distance répond `done: false` avec la raison

#### Scenario: Étape refusée pour de bon
- **WHEN** une annulation ou un rétablissement est refusé dans l'éditeur parce qu'un fichier a changé ou disparu
- **THEN** le message propose « Forget this step », qui n'est pas le bouton par défaut ; Entrée et Échap laissent tout en place, et oublier l'étape ne touche aucun fichier et rend accessible l'étape d'avant

#### Scenario: Refus passager
- **WHEN** l'étape est refusée pendant le Play, pour un document non enregistré ou pour un fichier verrouillé
- **THEN** rien n'est proposé et l'étape reste

#### Scenario: Refus pour de bon à distance
- **WHEN** la commande à distance rencontre un refus pour de bon
- **THEN** l'entrée reste et la réponse dit de passer par l'éditeur

#### Scenario: Glb retouché
- **WHEN** un `.glb` converti retouché par l'auteur est réécrit parce que la source a changé
- **THEN** une note le dit

#### Scenario: Matière ouverte
- **WHEN** une matière ouverte et non modifiée est changée par un réimport, son annulation ou son rétablissement
- **THEN** le panneau la relit et vide son historique, et l'enregistrer ne remet pas l'ancienne

### Requirement: Refus sans perte

L'éditeur SHALL refuser un réimport pendant le Play, quand un document touché n'est pas enregistré, ou quand un modèle passe de statique à animé ou l'inverse.

#### Scenario: Matière ouverte non enregistrée
- **WHEN** une matière du modèle est ouverte avec des changements non enregistrés
- **THEN** rien n'est écrit et le message nomme l'onglet

#### Scenario: Play en cours
- **WHEN** un réimport est demandé pendant le Play, par le menu ou à distance
- **THEN** il est refusé et le jeu continue

### Requirement: Message de résultat

L'éditeur SHALL résumer un réimport : mis à jour, gardé, ajouté, devenu inutile, os et clips disparus.

#### Scenario: Source inchangée
- **WHEN** la source n'a pas changé depuis le dernier import
- **THEN** le message dit que tout est à jour, et l'historique ne change pas

### Requirement: Question au glisser

À l'import d'un modèle dont le nom est déjà celui d'une source du dossier, l'éditeur SHALL proposer de remplacer, de garder les deux ou d'annuler. Il SHALL poser une seule question pour plusieurs fichiers.

#### Scenario: Remplacer
- **WHEN** l'auteur glisse un `hero.glb` modifié et choisit de remplacer
- **THEN** le modèle est réimporté et aucun « hero (1) » n'est créé

#### Scenario: Autre casse
- **WHEN** l'auteur glisse `CRATE.OBJ` sur un dossier qui contient `crate.obj` et son modèle
- **THEN** la question vient

#### Scenario: Deux fichiers du même nom
- **WHEN** deux fichiers du même nom sont glissés ensemble
- **THEN** la question les nomme tous les deux, Remplacer ne fait rien pour ce nom et rien n'est écrasé

#### Scenario: Copie du projet
- **WHEN** l'auteur remplace avec la copie que le projet garde déjà
- **THEN** le chemin d'origine mémorisé ne change pas

#### Scenario: Garder les deux
- **WHEN** l'auteur choisit de garder les deux
- **THEN** l'import crée « hero (1) » comme aujourd'hui

### Requirement: Réimport à distance

La commande `asset.reimport` SHALL suivre les mêmes règles, rendre le même résumé et pouvoir s'annuler à distance. Elle ne SHALL accepter aucun chemin de fichier et ne SHALL pas rendre celui de la source.

#### Scenario: Source inconnue
- **WHEN** la commande vise un modèle sans source connue
- **THEN** elle est refusée, sans ouvrir de fenêtre, et dit de passer par l'éditeur

### Requirement: Images, sons et cartes

Un réimport d'image, de son ou de carte Tiled SHALL suivre les mêmes règles : identifiant gardé, retouche gardée, tout ou rien, annulation. Un `.sound` ne SHALL jamais être écrit.

#### Scenario: Son remplacé
- **WHEN** un fichier audio utilisé par un `.sound` est réimporté
- **THEN** le `.sound` ne change pas et joue le nouveau contenu
