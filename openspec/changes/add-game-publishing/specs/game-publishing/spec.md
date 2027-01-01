# Spec Delta

## Purpose

Produire, à partir d'un projet, un dossier que l'on peut copier sur un autre PC Windows 64 bits et lancer sans rien installer.

## ADDED Requirements

### Requirement: Dossier jouable

La publication SHALL produire un dossier qui contient l'exécutable au nom du jeu, .NET, le moteur et son contenu, le projet dans `Game/`, et les licences. Le jeu SHALL démarrer sur Windows 64 bits sans .NET installé et sans le dépôt du moteur.

#### Scenario: Dossier copié

- **WHEN** le dossier publié est copié ailleurs et que son exécutable est ouvert sans argument
- **THEN** le jeu démarre

### Requirement: Licences

Le dossier publié SHALL contenir le texte de licence du moteur et de chaque dépendance redistribuée. La publication MUST s'arrêter en la nommant si le texte d'une dépendance livrée manque.

#### Scenario: Dépendance sans texte

- **WHEN** le launcher livre un paquet dont le moteur n'a pas la licence
- **THEN** la publication échoue et nomme le fichier attendu

### Requirement: Fichiers privés ou inconnus

Tout fichier qui n'est ni au catalogue, ni nommé par `publish.json`, ni d'un type que le moteur lit SHALL être écarté et signalé. Un fichier qui contient d'habitude une clé ou un mot de passe MUST ne jamais être publié, même catalogué ou nommé. Ces signalements SHALL apparaître dans la commande et dans l'éditeur.

#### Scenario: Fichier privé

- **WHEN** le dossier du projet contient `.env` et `notes.txt` que rien ne nomme
- **THEN** ni l'un ni l'autre n'est publié, et les deux sont signalés

### Requirement: Contenu du projet publié

`Game/` SHALL contenir le fichier de projet sous le nom `project.json`, le catalogue, les assets du catalogue, les fichiers d'un type que le moteur lit et les fichiers que `publish.json` nomme, sauf ceux que les règles d'exclusion écartent. L'outil SHALL lister les fichiers publiés qui ne sont pas au catalogue.

#### Scenario: Asset sans utilisateur connu

- **WHEN** un asset du catalogue n'est cité par aucun fichier
- **THEN** il est publié

#### Scenario: Fichier voisin

- **WHEN** un écran du catalogue utilise un fichier XAML absent du catalogue
- **THEN** ce fichier XAML est publié

### Requirement: Fichiers jamais publiés

La publication MUST ne contenir ni source d'effet ou de script, ni source Tiled ou Yarn, ni donnée d'import ou d'édition, ni module d'éditeur ou source d'un plugin, ni `.pdb`, ni `publish.json`. Un tel fichier présent au catalogue SHALL en être retiré dans la copie publiée.

#### Scenario: Plugin avec une partie éditeur

- **WHEN** PluginSample est publié
- **THEN** `Game/` contient le manifeste et le module runtime du plugin, sans `Binaries/Editor` ni `Source`

### Requirement: Réglages de publication

Un fichier facultatif `publish.json`, à côté du projet, SHALL pouvoir donner le nom du jeu, son icône et des motifs de fichiers à exclure. Sans lui, le nom SHALL être celui du projet et l'icône celle du moteur. Une clé inconnue ou une icône absente SHALL arrêter la publication avec un message.

#### Scenario: Projet sans réglages

- **WHEN** un projet sans `publish.json` est publié
- **THEN** la publication réussit avec le nom du projet

#### Scenario: Exclusion d'un asset du catalogue

- **WHEN** un motif d'exclusion écarte un asset du catalogue
- **THEN** l'asset et son entrée manquent dans la copie publiée, et le rapport le dit

### Requirement: Scripts et plugins compilés

Les scripts et les modules runtime des plugins qui ont un projet C# SHALL être compilés en Release, sans outils de débogage. Une DLL sans projet C# connu SHALL être copiée avec un avertissement. Une DLL attendue mais introuvable, ou une compilation en erreur, SHALL arrêter la publication.

#### Scenario: Script en erreur

- **WHEN** un script ne compile pas
- **THEN** aucun dossier n'est produit et l'erreur du compilateur est affichée

### Requirement: Effets sans sources

Chaque effet du catalogue donné par sa source SHALL être compilé puis publié sous forme compilée, avec le même identifiant et le même nom. Le jeu publié SHALL pouvoir le charger sans les sources.

#### Scenario: Effet avec fichier inclus

- **WHEN** SourceEffectSample est publié
- **THEN** l'effet `Ripple` se charge par son identifiant, et aucun `.fx` ni `.fxh` n'est présent

### Requirement: Projet intact

La publication MUST ne créer, modifier ni supprimer aucun fichier du dossier du projet, ni des dossiers de ses projets C#. L'outil SHALL le vérifier et SHALL échouer si un fichier a changé.

#### Scenario: Projet C# qui recopie sa DLL

- **WHEN** le projet C# d'un jeu contient une étape qui recopie sa DLL dans le dossier du projet
- **THEN** cette étape n'est pas exécutée et le dossier du projet reste identique

### Requirement: Résultat identique

Deux publications du même projet, avec le même moteur et le même SDK, SHALL donner les mêmes noms de fichiers et les mêmes contenus. Les dates des fichiers ne comptent pas.

#### Scenario: Deux publications de suite

- **WHEN** un projet est publié deux fois dans deux dossiers
- **THEN** les deux dossiers ont les mêmes fichiers, octet pour octet

### Requirement: Dossier de sortie protégé

L'outil SHALL travailler à côté de la sortie et ne donner son nom définitif au dossier qu'après les contrôles. Il MUST refuser une sortie placée dans le projet. Une ancienne publication MUST rester sur le disque tant que la nouvelle n'est pas en place.

#### Scenario: Dossier personnel

- **WHEN** la sortie demandée contient un fichier que la publication précédente n'a pas écrit, même à côté d'un `publication.json`
- **THEN** l'outil s'arrête sans rien supprimer et nomme ce fichier

#### Scenario: Échec d'un contrôle

- **WHEN** un contrôle échoue alors qu'une ancienne publication existe
- **THEN** l'ancienne publication reste intacte

### Requirement: Rien d'étranger n'est effacé

L'outil MUST ne remplacer un dossier non vide que s'il est une publication du même jeu et ne contient que ce que cette publication a écrit, inchangé, d'après la liste et les empreintes de son marqueur ; sinon il nomme ce qui est en trop ou modifié. Il MUST ne supprimer que les entrées de cette liste et ne jamais passer par un lien.

#### Scenario: Fichier ajouté à une publication

- **WHEN** un fichier a été ajouté à la publication précédente
- **THEN** l'outil nomme ce fichier et ne supprime rien

### Requirement: Contrôles avant la fin

L'outil SHALL refuser une publication qui contient un outil de débogage, un fichier du catalogue absent, ou un écran lié à un chemin absolu. Il SHALL ensuite lancer le jeu publié, et SHALL échouer si le jeu s'arrête en erreur ou écrit une erreur dans son journal. Une option SHALL permettre de ne pas lancer le jeu.

#### Scenario: Fichier absent

- **WHEN** le catalogue cite un fichier qui n'existe pas
- **THEN** l'outil nomme l'asset et le fichier, puis échoue

#### Scenario: Erreur au démarrage

- **WHEN** le jeu publié écrit une ligne `[Error]` pendant l'essai
- **THEN** la publication échoue et montre cette ligne

### Requirement: Publication depuis l'éditeur

L'éditeur SHALL proposer la même publication, avec le même résultat que la ligne de commande, sans bloquer son interface. Il SHALL refuser de commencer tant que des modifications ne sont pas enregistrées.

#### Scenario: Monde modifié

- **WHEN** l'auteur demande la publication avec un monde non enregistré
- **THEN** l'éditeur nomme ce qui reste à enregistrer et ne publie pas
