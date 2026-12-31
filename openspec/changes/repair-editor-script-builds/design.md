## Context

Voir `proposal.md`. Une assembly chargée depuis une copie verrouille cette copie tant qu'elle n'est pas déchargée.

## Goals / Non-Goals

**Goals:** Play lance toujours le code présent sur le disque ; une erreur est un message ; le disque ne grossit plus sans limite.

**Non-Goals:** compiler sans figer l'éditeur (S07-D2) ; garantir le déchargement des assemblies.

## Decisions

- **D1. Échec du lancement.** `Build` rend un résultat en échec, avec le texte « dotnet could not be started » et la cause. L'appelant montre déjà un résultat en échec : rien à changer dans `GameEditor.cs`.
- **D2. Nettoyage (ADR-0578).** Après une compilation réussie, l'éditeur garde le dernier dossier réussi et celui de l'assembly chargée, et supprime les autres dossiers dont le nom est une date qu'il a écrite lui-même. Les copies de scripts vont dans un `EditorScratchFolder`, comme celles des plugins : un fichier marqueur tenu ouvert dit que le dossier est utilisé, et l’éditeur suivant supprime les dossiers que personne ne tient. Un fichier verrouillé est laissé, sans erreur. Les anciennes copies, sans marqueur, sont supprimées si elles ont plus de sept jours et ont la forme d’une copie (nom GUID, aucun sous-dossier, seulement `.dll`, `.pdb`, `.deps.json`). Le numéro de processus prévu d’abord n’est pas utilisé : le dépôt avait déjà ce mécanisme (décision du coordinateur pendant la tâche 1.2). Écarté : tout vider au démarrage, car un second éditeur peut tourner.
- **D3. Code à jour (ADR-0578).** Après une compilation réussie, la liste triée des sources est écrite à côté de l'assembly. Le code est périmé si une date est plus récente ou si la liste diffère. Sans liste (compilation d'avant), une recompilation a lieu une fois.
- **D4. XML.** Le chemin du moteur est écrit par l'API XML de .NET, pas par une chaîne assemblée à la main.

## Risks / Trade-offs

- [Supprimer un dossier qui n'est pas à l'éditeur] → seuls les noms au format écrit par l'éditeur, sous ses deux dossiers, sont visés ; un test pose un dossier étranger et le retrouve.
- [Conflit avec `xcasadio/editor-script-unload`] → la tâche 1.2 se fait après sa fusion si elle est proche ; sinon la seconde branche reprend le conflit, limité à une méthode.
