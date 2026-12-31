## Context

Voir `proposal.md`. Une assembly chargée depuis une copie verrouille cette copie tant qu'elle n'est pas déchargée.

## Goals / Non-Goals

**Goals:** Play lance toujours le code présent sur le disque ; une erreur est un message ; le disque ne grossit plus sans limite.

**Non-Goals:** compiler sans figer l'éditeur (S07-D2) ; garantir le déchargement des assemblies.

## Decisions

- **D1. Échec du lancement.** `Build` rend un résultat en échec, avec le texte « dotnet could not be started » et la cause. L'appelant montre déjà un résultat en échec : rien à changer dans `GameEditor.cs`.
- **D2. Nettoyage (ADR-0578).** Après une compilation réussie, l'éditeur garde le dernier dossier réussi et celui de l'assembly chargée, et supprime les autres dossiers dont le nom est une date qu'il a écrite lui-même. Les copies portent le numéro du processus ; au démarrage du service, celles d'un processus qui n'existe plus sont supprimées. Un fichier verrouillé est laissé, sans erreur. Les anciennes copies, sans numéro de processus, sont supprimées si elles ont plus de sept jours. Écarté : tout vider au démarrage, car un second éditeur peut tourner.
- **D3. Code à jour (ADR-0578).** Après une compilation réussie, la liste triée des sources est écrite à côté de l'assembly. Le code est périmé si une date est plus récente ou si la liste diffère. Sans liste (compilation d'avant), une recompilation a lieu une fois.
- **D4. XML.** Le chemin du moteur est écrit par l'API XML de .NET, pas par une chaîne assemblée à la main.

## Risks / Trade-offs

- [Supprimer un dossier qui n'est pas à l'éditeur] → seuls les noms au format écrit par l'éditeur, sous ses deux dossiers, sont visés ; un test pose un dossier étranger et le retrouve.
- [Conflit avec `xcasadio/editor-script-unload`] → la tâche 1.2 se fait après sa fusion si elle est proche ; sinon la seconde branche reprend le conflit, limité à une méthode.
