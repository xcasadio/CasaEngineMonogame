# Design

## Context

Voir [proposal.md](proposal.md) pour la raison, et l'[audit](../../../docs/audits/psx-audio-audit.md) pour le détail des fichiers.

Ce document ne nomme pas les projets qui utilisent le moteur (ADR-0448). « Convertisseur A » et « convertisseur B » sont nommés dans l'[inventaire](../../../docs/audits/psx-audio-removal-inventory.md), avec leurs branches, leurs copies de travail et les sessions à prévenir.

Faits vérifiés le 2026-12-26 :

- Le calcul tient en cinq fichiers sans dépendance au moteur : `PsxSpu`, `PsxSpuReverb`, `PsxSpuHardwareTables`, `PsxSpuInterpolation`, `PsxSpuDefaultReverbFir`.
- **Deux versions de `PsxSpu.cs` sont en service.** La seule différence est le générateur de bruit, corrigé dans le moteur par `32cff068a`. Le convertisseur A a la nouvelle version, le convertisseur B l'ancienne.
- Le convertisseur A compile les cinq fichiers par lien. Il utilise deux membres `internal` et une table `internal` ; son outil de contrôle lit le champ privé `_outx`.
- Le convertisseur B référence tout le moteur. Il n'est pas dans la branche `main` de son projet.
- Aucune branche ni copie de travail lue n'appelle `TryCreatePsxSpu`, `IPsxSpuHost`, `PsxSpuPort` ou `TrySetPsxSpuBus` hors du moteur.

## Goals / Non-Goals

**Goals :** un seul exemplaire du calcul ; aucun son changé par le déplacement ; aucun chantier en cours bloqué.

**Non-Goals :** améliorer la simulation ; changer un son de jeu ; faire un lecteur de partition dans le moteur.

## Decisions

### D1. Un projet `PsxSpuCore` dans le dépôt `PsxSdkMonogame`

- **Où** : le dépôt public `https://github.com/xcasadio/PsxSdkMonogame`, dossiers `PsxSpuCore/` et `PsxSpuCore.Tests/`, ajoutés à `PsxSdkMonogame.slnx`, à côté du projet existant, qui ne change pas. Décision de l'auteur du 2026-12-26 : pas de nouveau dépôt. Un premier dépôt local, `D:\development\repo\PsxSpuCore` (`7c1be81`, `f69960d`), a servi de source ; il reste en place tant que des agents le lisent.
- **Forme** : un projet `net9.0` sans dépendance, ni référence à MonoGame ni au projet voisin, un projet de tests xUnit et un `README.md`, qui porte les règles du projet et dit en quoi il diffère de `SpuCore.cs` du projet voisin.
- **Licence** : celle du dépôt, MIT, même titulaire que le moteur d'où vient le code.
- **Noms** : namespace `PsxSpuCore` ; les noms des types ne changent pas. Le champ `_outx` garde son nom.
- **Visibilité** : `AdpcmPositive`, `AdpcmNegative`, `ReverbFir` et `GaussianTable` deviennent publics, car un convertisseur en a besoin depuis un autre assemblage. Le reste d'`internal` est ouvert aux seuls tests.
- **Règle** : aucun son, aucune table ni aucun fichier d'un jeu ou d'un BIOS dans ce projet.

Écarté : une copie par convertisseur. Un correctif, comme celui du bruit, serait à faire deux fois.

### D2. Référence par sous-module Git

Chaque projet ajoute le dépôt `PsxSdkMonogame` en sous-module et référence `PsxSpuCore/PsxSpuCore.csproj` par `ProjectReference` ; cette référence n'apporte ni MonoGame ni le projet voisin. Les deux projets utilisent déjà des sous-modules ; le commit est épinglé et le code reste lisible.

Écarté : un paquet NuGet, qui demande un serveur de paquets et une publication à chaque correctif. Écarté aussi : un chemin direct vers le dossier voisin, qui casse dans une copie de travail placée ailleurs et n'épingle aucune version.

Un sous-module demande une adresse que les autres machines peuvent lire. Le dépôt existe et il est public ; le push de la branche `feat/psx-spu-core` et sa fusion attendent l'accord de l'auteur (1.3). La fusion garde les deux commits, sans squash ni rebase, car les convertisseurs les épinglent.

### D3. Deux commits pour les deux versions

Le projet partagé commence par l'ancienne version, puis reçoit la correction du bruit. Le convertisseur B se branche sur le premier commit, donc sans changer un son, puis avance dans une autre tâche. Le convertisseur A se branche sur le second.

Sans cela, le contrôle du convertisseur B mélangerait le déplacement et la correction du bruit.

### D4. Contrôle « WAV identiques octet pour octet »

1. Même commit du projet, mêmes données d'entrée, même configuration de build, même machine.
2. Convertir deux fois avant le changement : les deux résultats doivent être égaux. Sinon s'arrêter, car la comparaison ne prouverait rien.
3. Convertir après le changement, dans un autre dossier.
4. Comparer la liste des WAV et le SHA-256 de chacun. Il faut le même nombre de fichiers, supérieur à zéro, et zéro différence.

Les sorties vont sous `E:\temp-ai\` et sont supprimées à la fin. Ni son ni empreinte de son n'entre dans Git : seulement le nombre de fichiers et le résultat. Si tout est égal, aucune écoute n'est nécessaire.

### D5. Ordre, et projets jamais bloqués

`PsxSpuCore` → convertisseurs A et B → moteur.

- Chaque projet épingle sa version du moteur : la suppression ne casse rien chez lui tant qu'il n'avance pas cette version.
- Règle à donner aux sessions : **une branche n'avance le moteur au-delà du retrait qu'après avoir reçu le passage sur `PsxSpuCore`.**
- **Convertisseur B** : la tâche part de sa branche la plus avancée, avec l'accord de sa session, sans attendre la fusion dans son `main`. Les autres branches la reçoivent par leurs fusions normales. Ses fichiers touchés sont peu nombreux : le projet du convertisseur, deux sources et le fichier des sous-modules.
- **Convertisseur A** : la tâche part de son `main`. Les autres branches la reçoivent de la même façon.
- Le retrait dans le moteur attend que les deux passages soient commités et reçus par la branche principale de travail de chaque projet. Il n'attend pas la fusion du convertisseur B dans son `main`.

### D6. Origine des tables et filtres

Vérifié dans le code : rien ne vient d'un jeu commercial ni d'un BIOS.

| Élément | Origine |
|---|---|
| Cinq paires de coefficients ADPCM | Documentation publique psx-spx, sans licence déclarée ; usage accepté par l'auteur (ADR-0061) |
| Filtre de réverbération, 39 valeurs | Calculé par une formule de traitement du signal publiée (S. W. Smith, chapitre 16) |
| Table gaussienne | Absente : l'appelant la fournit |
| Règles d'enveloppe et de bruit | Écrites d'après psx-spx et vérifiées avec les captures publiques de `nugget` (MIT), qui ne sont pas copiées |
| Sons des tests | Blocs fabriqués par les tests |

Le `README.md` du nouveau projet reprend ce tableau et la section « Accuracy » de `docs/engine/psx-spu.md`. La table gaussienne lue par un convertisseur reste chez lui : elle n'entre jamais dans `PsxSpuCore`.

### D7. Retrait du moteur en deux commits

D'abord la démo et le panneau de l'éditeur, puis tout le reste d'un coup. L'ADR-0540 est écrit avec le second commit. Pas de `[Obsolete]` : décision de l'auteur.

### Chantiers voisins

- Des branches du moteur non fusionnées ajoutent un mode de sortie mono et modifient la même ligne de déclaration de `SoftwareAudioBackend`, ainsi que `AudioService`, `SoftwareMixer`, `MixerMessages` et la démo audio. Aucune n'appelle la puce. La seconde fusion aura un petit conflit : garder leur ajout et retirer `IPsxSpuHost`. La liste est dans l'inventaire.
- `openspec/changes/retrodocument-engine-and-editor` cite la puce dans ses tâches : c'est de l'historique, ne pas le modifier.

### Suites, sans tâche ici

- **Musiques Ogg lues en flux** : utile pour le poids des musiques, demandé par l'auteur pour plus tard. Ce sera un autre changement.
- Un troisième portage passera sur `PsxSpuCore`. Son rendu changera un peu : mesure et écoute nécessaires.
- Le quatrième garde sa simulation. Ses musiques trop longues, sans doute des boucles mal repérées selon l'auteur, sont étudiées à part.

## Risks / Trade-offs

- [Une conversion n'est pas répétable] → D4 le montre avant tout changement ; la tâche s'arrête.
- [Une branche d'un projet avance le moteur trop tôt] → le build échoue tout de suite, avec le nom du type manquant ; la réponse est de fusionner le passage sur `PsxSpuCore`.
- [Un ancien commit d'un projet doit être reconstruit] → il épingle son ancienne version du moteur : rien à faire.
- [Une branche inconnue utilise la puce] → la recherche est refaite juste avant le retrait (4.2).
- [Un projet hors de cette machine utilise l'API] → rupture acceptée par l'auteur ; l'ADR donne l'adresse du remplacement si le dépôt est public.
- Retour arrière : annuler les deux commits du moteur. Les convertisseurs n'en dépendent plus.
