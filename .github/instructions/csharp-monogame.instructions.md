---
name: csharp-monogame
description: Règles propres aux fichiers C# du dépôt, en complément d'AGENTS.md.
applyTo: "**/*.cs"
---

# Instructions — C# / MonoGame (tous fichiers .cs)

Les règles générales (chemins chauds, état GPU, API publique, style, erreurs, tests) sont dans `AGENTS.md` à la racine. Ce fichier n'ajoute que ce qui est propre au C#.

- Exceptions uniquement pour les erreurs de programmation (arguments invalides). Les erreurs de données et d'assets se signalent avec du contexte, sans lever à chaque frame.
- Un calcul pur (layout, intersections de rectangles, tri par z-order) touché par la tâche reçoit un test unitaire dans `CasaEngine.Tests`.

## Documentation

Toute tâche qui touche ces fichiers évalue son impact documentaire avec le skill `documentation-lifecycle` (`AGENTS.md` §10), avant, pendant et après. Sans impact, écrire `Documentation impact: None` avec une justification courte et factuelle.
