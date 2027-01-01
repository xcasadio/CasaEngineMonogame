## Context

Voir `proposal.md`. Un type peut être créé par son nom écrit dans un fichier, ou par réflexion : l'absence d'appel dans le code ne suffit pas.

## Goals / Non-Goals

**Goals:** ce que l'on lit dans le dépôt est vrai et utilisé.

**Non-Goals:** réorganiser le code ; renommer un type en service.

## Decisions

- **D1. Preuve avant suppression.** Pour chaque type : références par Serena, puis recherche du nom dans les fichiers de contenu, les projets d'exemple et les registres de types. Un doute garde le type et l'écrit dans « Points ouverts ».
- **D2. Suppression directe.** Pas d'`[Obsolete]`, pas de type de remplacement. Les tests qui ne testent qu'un type supprimé partent avec lui. Le rapport de fin liste chaque type public retiré.
  Retirer `OverlayPass` décale la valeur numérique des passes suivantes : vérifier d'abord qu'aucun code ni fichier n'utilise ce numéro, sinon la garder.
- **D3. `#if !FINAL`.** Le symbole n'est jamais défini : le contenu reste, les directives partent.

## Risks / Trade-offs

- [Un jeu hors du dépôt utilise un type supprimé] → Q1 ; les suppressions publiques sont dans un seul commit, facile à annuler.
