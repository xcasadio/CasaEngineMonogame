---
name: documentation-lifecycle
description: Évaluer et traiter l'impact documentaire d'une tâche avant, pendant et après son exécution ; à utiliser pour toute tâche qui touche le code, un format, l'interface de l'éditeur ou un workflow, et pour écrire la section « Documentation Impact » d'un plan.
---

# Skill : documentation-lifecycle

Ce skill porte le cycle de vie permanent de la documentation. Il vaut pour toute tâche future, après le chantier de rétrodocumentation. C'est le seul endroit où ce texte est écrit en entier : `AGENTS.md`, `openspec/config.yaml`, les règles par chemin et les agents y renvoient.

## Quand l'utiliser

- Toute tâche qui touche le code, un format sérialisé, l'interface de l'éditeur ou un workflow.
- Toute rédaction de la section « Documentation Impact » d'un plan (proposition OpenSpec).
- La fin d'une tâche, pour décider si elle peut passer en ✅.

Ce skill n'écrit pas les documents (skill `documentation-write`) et ne les vérifie pas de façon indépendante (skill `documentation-review`).

## Entrées attendues

- Le plan ou la description de la tâche.
- Les sous-systèmes touchés, et leurs lignes dans le suivi de couverture.
- Après la tâche : le diff réel (`git diff`).

Une entrée manque : la dire dans le rapport, ne pas la deviner.

## Où vit la documentation

- Quatre catégories, à plat : `docs/engine/` (moteur), `docs/editor/` (éditeur), `docs/architecture/` (architecture), `docs/tutorials/` (tutoriels). Chaque dossier a son `README.md`, qui cite chaque fichier.
- Les décisions vont dans `docs/decisions/` (ADR, skill `adr`).
- Suivi de couverture : `docs/documentation-coverage.md`, une ligne par système.
- Captures : `docs/images/`.
- L'en-tête, les valeurs de `Verification` et les modèles sont dans le skill `documentation-write`.

## Avant la tâche

Identifier les sous-systèmes touchés, lire leurs documents, prévoir les modifications. La section « Documentation Impact » du plan contient : Engine, Editor, Architecture, Tutorials, ADR, Screenshots, Examples, Documentation validation (voir « Format de sortie »).

## Pendant la tâche

L'agent qui implémente tient la liste des changements de comportement, d'usage, d'interface, de limitations, de formats sérialisés, de cycle de vie, et des exemples devenus faux. Il met à jour lui-même un document si le travail est simple et borné ; sinon le coordinateur délègue à l'agent `doc-writer`.

Une décision d'architecture, de format d'asset, d'API publique ou de backend prise pendant la tâche va en ADR (`docs/decisions/`, skill `adr`) : c'est la rubrique ADR de l'impact.

## Après la tâche

1. Repartir du diff réel (`git diff`), et non du plan.
2. Mettre à jour les documents, les index, les exemples et les captures.
3. Mettre à jour la ligne du système dans le suivi de couverture.
4. Mettre à jour `Verified against` et `Verification` seulement si la vérification a eu lieu (règles dans `documentation-write`).
5. Lancer les contrôles : `python -I Tools/check_docs.py --strict`, et `openspec validate --all` quand le plan est un changement OpenSpec.
6. Intégrer les documents au commit de la tâche.

Chaque passe se termine par une trace de ce qui a été contrôlé et de ce qui ne l'a pas été. Ne jamais déclarer contrôlé ce qui ne l'a pas été.

## Matrice d'impact

| Type de changement | Documents à traiter |
|---|---|
| Nouvelle fonctionnalité moteur | Engine obligatoire ; Architecture si le mécanisme interne est significatif ; Editor si elle est exposée dans l'éditeur ; Tutorials si un parcours est concerné. |
| Nouvelle fonctionnalité éditeur | Editor obligatoire ; Engine si l'usage du moteur change ; Architecture si les responsabilités internes changent ; Tutorials si une procédure change. |
| Refactoring interne | Architecture si le fonctionnement documenté change ; le reste seulement en cas d'impact réel. |
| Correction de bug | Corriger toute affirmation devenue fausse, les limitations et les exemples ; aucune modification artificielle si le document reste exact. |
| Modification d'interface | Editor, captures, raccourcis, procédures, tutoriels concernés. |
| Sérialisation ou format d'asset | Architecture, Engine, Editor si applicable, ADR, migration et compatibilité. |
| API utilisée dans un exemple | Corriger les exemples et vérifier leur compilation. |

## Aucun impact

Écrire `Documentation impact: None` avec une justification courte et factuelle. Ne jamais modifier un Markdown pour produire un diff.

## Fin de tâche

Une tâche n'est pas terminée parce que son code compile. Il faut :

1. implémentation validée ;
2. impact documentaire évalué ;
3. documents et index à jour ;
4. exemples vérifiés ;
5. limitations exactes ;
6. validations manuelles restantes signalées par le statut 🧪 ;
7. documents dans le commit de la tâche.

Toute dette documentaire apparaît dans le plan ou dans le suivi de couverture.

## Niveau de revue selon le risque

- Contrôle mécanique pour les index et les liens.
- Auto-vérification pour un changement mineur.
- Relecture sonnet pour une modification bornée.
- Agent `doc-verifier` (skill `documentation-review`) pour les documents complexes, l'architecture et les workflows transverses.

## Format de sortie

Section d'un plan, à écrire dans cet ordre et avec ces noms :

```markdown
## Documentation Impact

- **Engine:** None | <ce qui change, dans quel document>
- **Editor:** None | <ce qui change, dans quel document>
- **Architecture:** None | <ce qui change, dans quel document>
- **Tutorials:** None | <ce qui change, dans quel document>
- **ADR:** None | <décision à enregistrer, dans quel fichier de docs/decisions/>
- **Screenshots:** None | <captures à refaire ou à prendre>
- **Examples:** None | <exemples à corriger et à vérifier>
- **Documentation validation:** None | <contrôles prévus et niveau de revue>
```

Forme de repli quand aucune rubrique n'est touchée :

```markdown
Documentation impact: None
<justification courte et factuelle>
```

Rapport de fin de tâche : l'impact évalué (rubrique par rubrique ou `None` justifié), les documents modifiés, les contrôles lancés et leur résultat, ce qui n'a pas été contrôlé, la dette documentaire inscrite et où.

## Limites

- Ce skill évalue l'impact et rappelle les conditions de fin ; il ne dispense pas des règles de `documentation-write` pour écrire et de `documentation-review` pour vérifier.
- Les règles globales de l'utilisateur ne sont pas modifiées ; `AGENTS.md` porte les règles communes du dépôt.
- Un blocage (information manquante, sources contradictoires, décision à prendre) s'écrit dans le rapport ; l'agent s'arrête sur ce point.
