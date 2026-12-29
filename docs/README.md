# Documentation CasaEngine

Tous les documents du dépôt. Chaque dossier a un `README.md` qui cite chacun de ses fichiers sur une ligne : lire l'index du dossier, puis un seul fichier (ADR-0173).

| Dossier | Contenu | Index |
|---|---|---|
| `engine/` | Documentation du moteur, vérifiée contre le code | [engine/README.md](engine/README.md) |
| `editor/` | Documentation de l'éditeur, vérifiée contre le code | [editor/README.md](editor/README.md) |
| `architecture/` | Documents d'architecture par système, pour les contributeurs et les agents IA | [architecture/README.md](architecture/README.md) |
| `tutorials/` | Tutoriels pas à pas sur une démo ou un sample existant | [tutorials/README.md](tutorials/README.md) |
| `images/` | Captures d'écran des documents, avec le scénario qui refait chacune | [images/README.md](images/README.md) |
| `decisions/` | Architecture Decision Records, un fichier par décision, modèle [decisions/template.md](decisions/template.md) | [decisions/README.md](decisions/README.md) |
| `tasks/` | Plans des agents IA avec du travail restant | [tasks/README.md](tasks/README.md) |
| `tasks/archive/` | Plans terminés, réduits à un résumé | [tasks/archive/README.md](tasks/archive/README.md) |
| `audits/` | Audits, analyses et checklists, en lecture seule | [audits/README.md](audits/README.md) |

Suivi de couverture de la documentation, une ligne par système : [documentation-coverage.md](documentation-coverage.md) (ADR-0389).

Rapport final de la rétrodocumentation : [audits/retrodoc-final-report.md](audits/retrodoc-final-report.md). Il renvoie aux deux rapports globaux, [audits/retrodoc-psx-imitations.md](audits/retrodoc-psx-imitations.md) pour les imitations du matériel PSX et [audits/retrodoc-duplicates.md](audits/retrodoc-duplicates.md) pour les doublons, et aux audits de revue par système.

Modèle de plan : [plan-template.md](plan-template.md). Contrôle des index et des liens : `python -I Tools/check_docs.py --strict`.

## Voir aussi

- `MGUI/docs/` — documentation propre au framework MGUI (graph view, plans MGUI).
- [docs/tasks/README.md](tasks/README.md) — audits, analyses et suivi des tâches restantes.
