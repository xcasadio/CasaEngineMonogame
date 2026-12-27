# Plan agent IA — Gain de sortie de la réverbe du SPU logiciel — résumé

> Plan terminé, réduit à ce résumé (ADR-0173). Version complète : `git show 87a2aac82:docs/tasks/spu-reverb-output-gain-tasks.md`.

- **Sujet** : la sortie de la réverbe du SPU logiciel sortait à la moitié de son niveau (−6,02 dB) ; filtrage de sortie au gain 2.
- **Période** : 2026-11-30.
- **Branche** : `chantier/spu-reverb-output-gain`.
- **Fusion** : dans `main` le 2026-11-30, sur l'accord de l'auteur (point O1 du plan).
- **ADR produites** : [ADR-0263](../../decisions/0263-the-reverb-output-resampling-has-a-gain-of-two.md) (remplacée depuis par [ADR-0540](../../decisions/0540-the-playstation-spu-leaves-the-engine.md)).

## Résultat

- T1.1 ✅ : gain de sortie corrigé, test indépendant du modèle.
- T1.2 ✅ : ADR et documentation.
- La puce est sortie du moteur le 2026-12-26 (ADR-0540) : le code corrigé par ce plan vit dans `PsxSpuCore`.

## Restes à faire et points ouverts

- L'écoute du niveau de la réverbe par l'auteur n'a pas été notée comme faite ; elle n'a plus d'objet dans le moteur (ADR-0540).
- O1 du plan : la mise à jour du pointeur du sous-module dans le projet qui utilisait le SPU restait une décision de l'auteur.
