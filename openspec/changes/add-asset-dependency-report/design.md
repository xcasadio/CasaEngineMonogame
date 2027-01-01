# Design

## Context

Voir `proposal.md`. Le moteur a de nombreux types d'assets, et les plugins peuvent en ajouter. Écrire un lecteur de références par type recopierait la connaissance des formats et oublierait ceux des plugins.

## Goals / Non-Goals

**Goals:** ne jamais manquer une citation écrite dans un fichier ; expliquer d'où vient chaque lien ; rester inutile au runtime.

**Non-Goals:** une précision parfaite. Un lien en trop garde un asset ou affiche un nom de plus. Un lien manquant peut faire supprimer un asset utilisé. En cas de doute, l'index ajoute le lien.

## Decisions

### 1. Chercher les textes du catalogue, pas lire les formats (ADR-0603)

Pour chaque fichier texte du projet, l'index cherche :

1. les identifiants du catalogue, sous forme de GUID : lien certain ;
2. les textes entre guillemets égaux à un nom d'asset ou à un nom de fichier du catalogue, barres et majuscules normalisées, avec ou sans extension : lien probable.

Pour une DLL de scripts ou de plugin, il lit les chaînes écrites dans le code, par `System.Reflection.Metadata`, déjà utilisé dans le dépôt. La DLL n'est pas chargée.

Écarté : charger chaque asset et relever ce qu'il demande. Il faudrait une carte graphique, et ce que seul le jeu demande plus tard manquerait. Écarté : une méthode « donne tes références » par type d'asset. Elle change une API publique et dépend de la discipline de chaque type.

### 2. Peu de règles pour les fichiers voisins

Le XAML, les `.fnt` texte, les `.gltf` et les `.fx` sont des textes : ils sont lus comme les autres. Il faut seulement relier un fichier voisin à l'asset qui le cite, par son chemin relatif au fichier qui le cite. Les fichiers inclus d'un effet viennent de `ProjectEffectCache.ReadSources` quand l'effet est compilé, sinon de ses lignes `#include`. Un GLB contient ses citations dans sa partie JSON, lue seule.

Les autres formats binaires du moteur ne citent aucun asset (constaté pendant l'audit). Un test liste les extensions du runtime et exige que chacune soit déclarée « texte », « binaire sans citation » ou « règle propre ». Un nouveau format oublié fait donc échouer ce test.

### 3. Où il vit, et quand il se calcule

`CasaEngine.EditorServices/Dependencies/AssetDependencyIndex` : une classe sans interface graphique, construite à partir d'un dossier et d'une copie du catalogue. Le runtime ne la connaît pas.

Rien n'est écrit sur le disque. L'éditeur calcule l'index à la première demande, hors du fil de l'interface, puis ne relit que les fichiers dont la taille ou la date a changé. Un document ouvert et non enregistré n'est pas vu : la question de suppression le dit s'il y en a.

La vitesse sur un très grand projet n'est pas mesurée avec du code C#. La tâche 1.2 la mesure sur un projet fabriqué de 25 000 fichiers et 2 Go, taille proche du plus grand projet compté par l'audit. Mesuré sur 25 001 fichiers et 1,8 Go : 1,2 à 1,4 s sur des fichiers que le système a déjà lus, 11 à 13 s sur des fichiers jamais lus, dont 10,9 s pour les ouvrir et les lire seulement. L'auteur accepte ces chiffres (2027-01-01) à la place du critère de 5 s : le calcul ne bloque pas l'éditeur.

### 4. Suppression

`ContentBrowserPanel` a deux chemins, un élément et plusieurs. Les deux passent par une même fonction, qui reçoit les fichiers supprimés et rend le texte de la question. Elle montre au plus dix utilisateurs, puis leur nombre, certains d'abord. Pendant un calcul long, la question attend et l'éditeur reste utilisable.

### 5. `AlwaysInclude`

Nouvelle clé facultative de `publish.json` : des motifs sur le nom ou le chemin d'un asset.

Aujourd'hui, tout le catalogue est publié. La liste sert donc à dire « je sais que cet asset est utilisé », ce qui rend le rapport utile. Si l'on décide un jour de retirer des assets automatiquement, elle les protégera sans changement de format.

### 6. Avertir pour le code, pas pour les fichiers

Un écran XAML ne peut nommer une image que par son nom : avertir à chaque icône noierait le journal, et l'index voit déjà ce lien. La règle est donc :

- les méthodes publiques `AssetCatalog.Get(string)` et `GetByFileName`, que les scripts appellent, avertissent ;
- le moteur, quand il lit un nom dans un fichier du projet, passe par une méthode interne qui n'avertit pas. La tâche 3.1 classe chaque appel existant.

L'avertissement est inactif par défaut. Le launcher construit avec les outils de débogage l'active : l'éditeur, qui cherche souvent par nom de fichier, ne le déclenche donc jamais. Les noms déjà signalés sont dans un ensemble ; une recherche inactive ne coûte qu'un test, sans allocation.

## Risks / Trade-offs

- **Un nom banal, « Default » par exemple, crée un faux lien** → il est marqué « probable » ; on préfère un lien en trop.
- **Un nom fabriqué par du code reste invisible** → `AlwaysInclude`, l'avertissement au lancement et la formule « aucun utilisateur trouvé ».
- **Beaucoup d'avertissements dans un jeu existant** → un seul par nom, seulement en développement ; à relire avec l'auteur après l'essai.
- **Un script chargé par le rapport n'est pas à jour** → le rapport nomme la DLL lue et sa date ; la publication lit celle qu'elle vient de compiler.
