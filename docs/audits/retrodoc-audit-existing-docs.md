# Rétrodocumentation : tri des documents existants

- Date : 2026-12-22
- Commit de référence : `a9ee85c17`
- Objet : annexe de `docs/audits/retrodoc-audit.md`. Elle classe les 114 documents existants de `docs/engine/` (80) et `docs/editor/` (34, dont 6 dans `docs/editor/ui-screen-editor/`) par système, leur attribue un rôle dans la future organisation et liste le travail prévu pour chacun.
- Statut : document d'audit. Rien n'est déplacé, fusionné ni renommé ; tout ce qui est marqué proposition attend l'approbation de l'auteur.

## Méthode et limites

Les faits viennent de trois mesures préparées avant la rédaction : l'inventaire de `docs/engine/`, l'inventaire de `docs/editor/` et un comptage des citations de chaque document.

- `docs/engine/` (80 documents) : seuls l'en-tête complet (`Status`, `Verified against`, `Summary`, `Code`) et la liste des titres ont été lus. Aucun corps n'a été lu en entier. La nature (U usage, A architecture, M mixte, N notes de vérification ou de migration, D conception, R référence) est donc une estimation tirée des en-têtes et des titres.
- `docs/editor/` (34 documents) : tous ont été lus en entier. L'inventaire de `docs/editor/` utilise en plus le code de nature G (guide d'usage). La nature reste un jugement de lecture.
- Les comptes de lignes sont ceux des inventaires. Les comptes de lignes en français sont approximatifs : pour `docs/engine/`, ils comptent les lignes qui contiennent un mot français courant (le, la, les, des, une, est, pour, dans, avec, qui, sont, donc, cette). La colonne Langue garde la valeur de l'inventaire (EN, FR, ou FR partiel avec le compte estimé). Un document est compté comme contenant du français dès que cette colonne contient « FR ».
- La colonne PSX n'existe que pour `docs/engine/` (recherche de « psx », insensible à la casse, ou de « décompil »). L'inventaire de `docs/editor/` n'a pas relevé cette information : elle est notée « non relevé ».
- La colonne Unverified donne le nombre d'occurrences de la chaîne dans le document actuel, d'après les inventaires. Pour `docs/engine/`, c'est un compte de lignes qui contiennent la chaîne.
- La mesure des citations cherche le nom de fichier de chaque document dans les fichiers suivis par git ; les sous-modules sont exclus. Groupes : `adr` (`docs/decisions/`), `audit` (`docs/audits/`), `spec` (`openspec/specs/`), `openspec-other`, `tasks` (`docs/tasks/`), `docs` (autres documents de `docs/`), `docs-readme` (index de dossier), `code` (fichiers `.cs`, `.csproj`, `.fx`, `.sh`, `.py`), `agent-rules`, `projects`, `other`. Une recherche par nom de fichier peut compter un document qui porte le même nom dans un autre dossier ; la mesure ne le distingue pas.
- Le rattachement à un système vient de la colonne Système ou Outil des inventaires. Quand il n'est pas évident, il est marqué « (rattachement à confirmer) ».

## Contraintes qui cadrent le tri

- ADR-0173 (Status : Proposed) : « a document of `docs/engine`, `docs/editor` or `docs/decisions` keeps its path, because code comments cite these paths ». Il ajoute : « Audits of `docs/audits/` stay read-only, and an existing ADR is never rewritten. Replacing the path of a moved document is allowed in both. »
- Mesure : 106 des 114 documents sont cités par au moins un ADR, un audit ou une spec ; 36 sont cités par du code.
- Décision de l'auteur D4 : les documents existants restent en place par défaut. L'audit propose pour chacun : conserver, fusionner dans un guide par système, ou déplacer vers `docs/architecture/`. Rien ne bouge sans approbation.
- Décision de l'auteur D5 : le chantier ne crée ni ne modifie aucune spec de `openspec/specs/`. Les 7 documents cités par une spec ne peuvent donc ni bouger ni disparaître.
- Décision de l'auteur D10 : un passage en français n'est traduit en anglais que lorsque le chantier modifie ce document. Aucun fichier n'est renommé.

**Proposition du coordinateur (à approuver par l'auteur).** Au vu d'ADR-0173 et de la mesure, aucun document existant n'est déplacé, fusionné ni renommé. Chaque document reçoit un rôle dans la future organisation. Les nouveaux dossiers (`docs/architecture/`, `docs/tutorials/`) ne reçoivent que des documents nouveaux, qui lient les existants.

**Conséquence.** Le nouvel ADR qui amende ADR-0173 (décision D6) devra aussi autoriser les nouveaux dossiers, car ADR-0173 énumère les dossiers de `docs/` (`docs/engine`, `docs/editor`, `docs/decisions`, `docs/tasks`, `docs/tasks/archive`, `docs/audits`).

Les rôles sont attribués par une règle mécanique, sans lecture complète pour `docs/engine/` :

- `notes de conception` : tout fichier `*-design-notes.md` (Status `Design only`) et tout document de nature D.
- `guide` : document de nature U ou G qui sert de point d'entrée de son système. S'il y a plusieurs documents d'usage pour un même système, le plus général est `guide` et les autres sont `page liée`.
- `page liée` : document d'usage ou mixte (M) qui détaille une partie d'un système ; il reste en place et le guide du système le lie.
- `référence d'architecture` : nature A ; il reste en place et sera lié depuis l'index de `docs/architecture/`.
- `référence` : nature R (tables, inventaires, matrices).
- `journal ou note` : nature N (notes de vérification, de migration).
- Quand la source ne permet pas de choisir entre `guide` et `page liée`, le rôle est noté `page liée (à confirmer à la lecture complète)`. Cette mention s'applique aux systèmes qui ont plusieurs documents d'usage sans qu'un seul soit évidemment le plus général d'après son titre. Le seul choix fait dans un système à plusieurs documents d'usage est `docs/engine/static-sprite-component.md` pour S15 (composant statique, face à l'orientation et à la semi-transparence PSX).

## Synthèse chiffrée

| Mesure | `docs/engine/` | `docs/editor/` | Total |
|---|---|---|---|
| Documents | 80 | 34 | 114 |
| Status `Implemented` | 51 | 18 | 69 |
| Status `Partial` | 14 | 7 | 21 |
| Status `Design only` | 15 | 9 | 24 |
| Nature U | 21 | 0 | 21 |
| Nature G | 0 | 5 | 5 |
| Nature A | 14 | 8 | 22 |
| Nature M | 24 | 9 | 33 |
| Nature R | 3 | 3 | 6 |
| Nature N | 3 | 0 | 3 |
| Nature D | 15 | 9 | 24 |
| Rôle : guide | 7 | 0 | 7 |
| Rôle : page liée | 26 | 9 | 35 |
| Rôle : page liée (à confirmer à la lecture complète) | 12 | 5 | 17 |
| Rôle : référence d'architecture | 14 | 8 | 22 |
| Rôle : référence | 3 | 3 | 6 |
| Rôle : journal ou note | 3 | 0 | 3 |
| Rôle : notes de conception | 15 | 9 | 24 |
| Documents contenant du français | 31 | 19 | 50 |
| Documents avec au moins un passage Unverified | 16 | 9 | 25 |
| Occurrences Unverified dans les documents | 51 | 10 | 61 |
| Documents nommant la PSX ou la décompilation | 19 | non relevé | non calculable |
| Documents cités par une spec | 4 | 3 | 7 |
| Documents cités par du code | 32 | 4 | 36 |

Remarques : `docs/editor/` compte 28 documents à la racine et 6 dans `ui-screen-editor/`. Le Status de `docs/editor/editor-inspector.md` est compté `Implemented` (son en-tête), bien que `docs/editor/README.md` dise `Partial`. Le document `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md` est compté comme contenant du français : l'inventaire le note « EN (≈1 ligne FR, titre FR) ».

## Tri par système

Colonnes : Status, Verified against, Lignes, Nature, Langue, Unverified (occurrences dans le document), PSX, Cité par, Rôle proposé, Travail prévu. L'ordre est celui des systèmes S01 à S34, puis `docs/engine/` avant `docs/editor/`.

### S02 — Monde, scène, entités et composants

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/engine/component-persistence.md` | Implemented | `20aedb99` | 58 | A | EN | 0 | non | audit 2, tasks 1, docs-readme 1 | référence d'architecture | ligne Verification à ajouter |
| `docs/engine/entity-component-lifecycle.md` | Implemented | `e4ad0255` | 268 | M | EN | 0 | non | adr 1, tasks 3, docs 1, docs-readme 1, code 1 | page liée | ligne Verification à ajouter |
| `docs/engine/gameplay-mode-design-notes.md` | Design only | `7bb760f7` | 30 | D | FR partiel (≈12) | 0 | non | audit 1, docs 1, docs-readme 1 | notes de conception | traduire si modifié; ligne Verification à ajouter |
| `docs/engine/gameplay-mode.md` | Partial | `7bb760f7` | 113 | M | FR partiel (≈29) | 0 | non | adr 1, audit 3, tasks 4, docs 1, docs-readme 1 | page liée | traduire si modifié; ligne Verification à ajouter |
| `docs/engine/gameplay-possession.md` | Implemented | `7bb760f7` | 61 | M | FR partiel (≈20) | 0 | non | audit 4, docs 3, docs-readme 1, code 1 | page liée | traduire si modifié; ligne Verification à ajouter |
| `docs/engine/world-execution-policy.md` | Implemented | `95cccdf8b` | 67 | A | EN | 0 | non | audit 1, tasks 2, docs 2, docs-readme 1 | référence d'architecture | ligne Verification à ajouter |

### S03 — Caméras et vues

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/engine/camera-behaviour-components.md` | Implemented | `bf5aa3c2` | 125 | U | EN | 0 | non | audit 1, tasks 4, docs 4, docs-readme 1 | page liée (à confirmer à la lecture complète) | ligne Verification à ajouter |
| `docs/engine/perspective-camera-component.md` | Implemented | `4b947e4c` | 90 | U | EN | 0 | non | audit 2, tasks 5, docs 1, docs-readme 1 | page liée (à confirmer à la lecture complète) | ligne Verification à ajouter |
| `docs/engine/rendering-2d-3d-spaces.md` | Implemented | `bf5aa3c2` | 423 | M | FR partiel (≈175) | 1 | non | adr 1, audit 5, tasks 9, docs 2, docs-readme 1, code 3 | page liée | traduire si modifié; lever 1 passage(s) Unverified; ligne Verification à ajouter |

### S04 — Entrées

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/engine/player-input.md` | Implemented | `7bb760f7` | 79 | U | FR partiel (≈15) | 0 | non | audit 4, docs-readme 1 | guide | traduire si modifié; ligne Verification à ajouter |

### S05 — Physique et collision

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/engine/collision-2d-3d-architecture-design-notes.md` | Design only | `fd3ea29c` | 89 | D | FR partiel (≈31) | 0 | non | audit 1, docs 1, docs-readme 1 | notes de conception | traduire si modifié; ligne Verification à ajouter |
| `docs/engine/collision-2d-3d-architecture.md` | Partial | `fd3ea29c` | 446 | A | FR partiel (≈208) | 0 | non | adr 7, audit 5, tasks 4, docs 2, docs-readme 1, code 3 | référence d'architecture | traduire si modifié; ligne Verification à ajouter |
| `docs/engine/ground-regions.md` | Implemented | `941f146a` | 78 | M | EN | 0 | non | tasks 1, docs 2, docs-readme 1 | page liée | ligne Verification à ajouter |
| `docs/engine/triangle-collision-field.md` | Implemented | `4b947e4c` | 117 | M | EN | 0 | non | audit 1, tasks 4, docs 1, docs-readme 1, code 1 | page liée | ligne Verification à ajouter |

### S06 — Déplacement du personnage

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/engine/character-controller-features-design-notes.md` | Design only | `7bb760f7` | 25 | D | FR partiel (≈7) | 0 | non | audit 1, docs 1, docs-readme 1 | notes de conception | traduire si modifié; ligne Verification à ajouter |
| `docs/engine/character-controller-features.md` | Partial | `4b947e4c` | 123 | M | FR partiel (≈52) | 0 | non | adr 1, audit 6, tasks 7, docs 3, docs-readme 1 | page liée | traduire si modifié; ligne Verification à ajouter |
| `docs/engine/walk-mesh.md` | Implemented | `15af0c4e` | 156 | U | EN | 0 | non | tasks 4, docs 3, docs-readme 1, projects 1 | guide | ligne Verification à ajouter |

### S07 — Scripts et coroutines

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/engine/coroutines_specifications-design-notes.md` | Design only | `caf1c6e8` | 212 | D | FR partiel (≈25) | 0 | non | audit 1, docs 1, docs-readme 1 | notes de conception | traduire si modifié; ligne Verification à ajouter |
| `docs/engine/coroutines_specifications.md` | Partial | `caf1c6e8` | 136 | M | FR partiel (≈44) | 0 | non | adr 1, audit 4, tasks 1, docs 2, docs-readme 1, code 1 | page liée | traduire si modifié; ligne Verification à ajouter |
| `docs/editor/gameplay-csproj-scaffolding-design-notes.md` | Design only | `6d3557a9` | 74 | D | FR | 1 | non relevé | audit 2, docs 1, docs-readme 1 | notes de conception | traduire si modifié; lever 1 passage(s) Unverified; ligne Verification à ajouter |
| `docs/editor/gameplay-csproj-scaffolding.md` | Partial | `6d3557a9` | 182 | A | FR | 0 | non relevé | audit 2, tasks 2, docs 1, docs-readme 1, code 2 | référence d'architecture | traduire si modifié; ligne Verification à ajouter |

### S08 — Sauvegardes de partie

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/engine/save-games.md` | Implemented | `20aedb99` | 118 | U | EN | 0 | non | audit 2, tasks 2, docs-readme 1, code 1 | guide | ligne Verification à ajouter |

### S09 — Assets : catalogue, chargement, sérialisation

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/engine/asset-handles-and-bitmap-fonts-design-notes.md` | Design only | `20aedb99` | 12 | D | EN | 0 | non | audit 1, docs 1, docs-readme 1 | notes de conception | ligne Verification à ajouter |
| `docs/engine/asset-handles-and-bitmap-fonts.md` | Partial | `20aedb99` | 158 | M | EN | 0 | non | audit 1, tasks 4, docs 2, docs-readme 1, code 1 | page liée | ligne Verification à ajouter |
| `docs/engine/texture-mipmaps.md` | Implemented | `5dce7cc7` | 79 | U | EN | 0 | non | adr 2, audit 1, tasks 2, docs 1, docs-readme 1 | guide | ligne Verification à ajouter |
| `docs/editor/asset-documents.md` (rattachement à confirmer) | Implemented | `6d3557a9`; glTF : `chantier/glb-preview-runtime` (ADR-0290) | 107 | M | EN | 0 | non relevé | adr 1, audit 2, tasks 8, docs-readme 1 | page liée | ligne Verification à ajouter |

### S10 — Pipeline de rendu 3D

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/engine/color-pipeline.md` | Implemented | `5dce7cc7` | 164 | M | EN | 2 | oui (1) | adr 1, audit 3, tasks 3, docs 4, docs-readme 1 | page liée | lever 2 passage(s) Unverified; ligne Verification à ajouter |
| `docs/engine/light-component.md` | Implemented | `5dce7cc7` | 96 | U | FR partiel (≈28) | 0 | non | audit 2, tasks 1, docs-readme 1, code 2 | page liée (à confirmer à la lecture complète) | traduire si modifié; ligne Verification à ajouter |
| `docs/engine/lit-ambient-and-ambient-source.md` | Implemented | `5dce7cc7` | 68 | A | EN | 0 | non | adr 1, audit 1, tasks 1, docs 4, docs-readme 1 | référence d'architecture | ligne Verification à ajouter |
| `docs/engine/render-stats-demo-workflow.md` (rattachement à confirmer) | Implemented | `5dce7cc7` | 96 | N | FR partiel (≈25) | 0 | non | audit 1, tasks 3, docs-readme 1, code 1, other 1 | journal ou note | traduire si modifié; ligne Verification à ajouter |
| `docs/engine/shadow-settings.md` | Implemented | `5dce7cc7` | 116 | U | EN | 0 | non | adr 1, audit 1, tasks 4, docs 3, docs-readme 1 | page liée (à confirmer à la lecture complète) | ligne Verification à ajouter |

### S11 — Environnement, ciel et lens flare

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/engine/environment-system-v1.md` | Implemented | `5dce7cc7` | 85 | M | FR partiel (≈20) | 0 | non | audit 2, tasks 1, docs-readme 1, code 1 | page liée | traduire si modifié; ligne Verification à ajouter |
| `docs/engine/lens-flare-component.md` | Implemented | `adb077ad9` | 158 | U | EN | 0 | non | tasks 2, docs-readme 1, code 1 | guide | ligne Verification à ajouter |

### S12 — Matériaux et shaders

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/engine/effect-file-inventory.md` | Implemented | `5dce7cc7` | 59 | R | EN | 0 | oui (3) | audit 2, tasks 4, docs 1, docs-readme 1 | référence | ligne Verification à ajouter |
| `docs/engine/lit-detail-texture.md` | Implemented | `5dce7cc7` | 44 | U | EN | 0 | non | adr 1, audit 1, tasks 1, docs-readme 1 | page liée (à confirmer à la lecture complète) | ligne Verification à ajouter |
| `docs/engine/material-hot-reload-flow.md` | Implemented | `5dce7cc7` | 62 | A | EN | 0 | oui (1) | audit 3, tasks 2, docs-readme 1 | référence d'architecture | ligne Verification à ajouter |
| `docs/engine/materials-sources-of-truth.md` | Implemented | `5dce7cc7` | 61 | R | EN | 0 | non | adr 1, audit 4, docs 1, docs-readme 1 | référence | ligne Verification à ajouter |
| `docs/engine/materials-workflow.md` | Implemented | `5dce7cc7` | 162 | M | FR partiel (≈70) | 0 | non | adr 5, audit 8, tasks 12, docs-readme 1, code 1, other 1 | page liée | traduire si modifié; ligne Verification à ajouter |
| `docs/engine/pbr-rendering.md` | Implemented | `225eafe42` | 171 | U | EN | 2 | non | adr 4, audit 4, tasks 13, docs 6, docs-readme 1, code 1 | page liée (à confirmer à la lecture complète) | lever 2 passage(s) Unverified; ligne Verification à ajouter |
| `docs/engine/project-effect-cache.md` | Implemented | `447e4369` | 86 | A | EN | 0 | non | tasks 1, docs 2, docs-readme 1 | référence d'architecture | ligne Verification à ajouter |
| `docs/engine/shader-naming-convention.md` | Implemented | `5dce7cc7` | 35 | R | EN | 0 | oui (1) | adr 1, audit 4, tasks 1, docs 1, docs-readme 1 | référence | ligne Verification à ajouter |

### S14 — Animation squelettique

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/engine/animation-blend-demo.md` (rattachement à confirmer) | Implemented | `c164e603` | 39 | U | EN | 0 | non | audit 1, tasks 2, docs-readme 1, code 2 | page liée (à confirmer à la lecture complète) | ligne Verification à ajouter |
| `docs/engine/animation-clip-loop-period.md` | Implemented | `c164e603` | 37 | U | EN | 0 | oui (1) | audit 1, docs 1, docs-readme 1 | page liée (à confirmer à la lecture complète) | ligne Verification à ajouter |
| `docs/engine/animation-deformer-support-policy-design-notes.md` | Design only | `c164e603` | 34 | D | EN | 1 | non | audit 2, docs 1, docs-readme 1 | notes de conception | lever 1 passage(s) Unverified; ligne Verification à ajouter |
| `docs/engine/animation-deformer-support-policy.md` | Partial | `c164e603` | 29 | A | EN | 0 | non | adr 1, audit 4, tasks 1, docs 2, docs-readme 1 | référence d'architecture | ligne Verification à ajouter |
| `docs/engine/animation-foot-lock.md` | Implemented | `c164e603` | 91 | U | EN | 0 | non | audit 1, docs-readme 1 | page liée (à confirmer à la lecture complète) | ligne Verification à ajouter |
| `docs/engine/animation-ik-demo.md` (rattachement à confirmer) | Implemented | `c164e603` | 29 | U | EN | 0 | non | audit 2, tasks 1, docs-readme 1, code 1 | page liée (à confirmer à la lecture complète) | ligne Verification à ajouter |
| `docs/engine/animation-motion-matching.md` | Design only | `c164e603` | 127 | D | EN | 0 | non | adr 1, audit 4, tasks 1, docs-readme 1 | notes de conception | ligne Verification à ajouter |
| `docs/engine/skinned-mesh-animation.md` | Implemented | `225eafe42` | 74 | U | EN | 1 | non | audit 2, tasks 5, docs-readme 1, code 1 | page liée (à confirmer à la lecture complète) | lever 1 passage(s) Unverified; ligne Verification à ajouter |

### S15 — Sprites

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/engine/oriented-sprites.md` | Implemented | `bf5aa3c2` | 71 | U | EN | 0 | non | audit 1, tasks 1, docs 2, docs-readme 1 | page liée | ligne Verification à ajouter |
| `docs/engine/sprite-psx-semi-transparency.md` | Implemented | `bf5aa3c2` | 94 | U | EN | 0 | oui (21) | audit 2, spec 1, tasks 5, docs 5, docs-readme 1 | page liée | ligne Verification à ajouter; cité par une spec : chemin et titres stables |
| `docs/engine/static-sprite-component.md` | Implemented | `4b947e4c` | 107 | U | EN | 1 | oui (2) | audit 3, spec 1, tasks 6, docs 2, docs-readme 1 | guide | lever 1 passage(s) Unverified; ligne Verification à ajouter; cité par une spec : chemin et titres stables |

### S16 — Animation 2D

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/engine/animation2d-composed-format-v1.md` | Implemented | `c164e603` | 387 | A | EN | 3 | oui (2) | adr 1, audit 4, spec 1, tasks 5, docs-readme 1, code 2 | référence d'architecture | lever 3 passage(s) Unverified; ligne Verification à ajouter; cité par une spec : chemin et titres stables |
| `docs/editor/animation2d_editor_casaengine-design-notes.md` | Design only | `400d3b82` | 94 | D | FR | 0 | non relevé | audit 1, docs 1, docs-readme 1 | notes de conception | traduire si modifié; ligne Verification à ajouter |
| `docs/editor/animation2d_editor_casaengine.md` | Partial | `400d3b82` | 88 | M | FR | 1 | non relevé | adr 1, audit 5, tasks 3, docs 1, docs-readme 1 | page liée | traduire si modifié; lever 1 passage(s) Unverified; ligne Verification à ajouter |

### S17 — Cartes de tuiles

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/engine/tilemaps-gestion-profondeur-design-notes.md` | Design only | `2c6f8cae` | 367 | D | FR partiel (≈65) | 0 | non | audit 1, docs 1, docs-readme 1 | notes de conception | traduire si modifié; ligne Verification à ajouter |
| `docs/engine/tilemaps-gestion-profondeur.md` | Partial | `2c6f8cae` | 264 | M | FR partiel (≈64) | 1 | oui (2) | adr 1, audit 5, tasks 2, docs 3, docs-readme 1 | page liée | traduire si modifié; lever 1 passage(s) Unverified; ligne Verification à ajouter |

### S18 — Couches de fond 2D et effets d'écran

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/engine/cellular-layers.md` | Implemented | `bf5aa3c2` | 216 | A | FR partiel (≈92) | 3 | oui (3) | adr 1, audit 2, tasks 4, docs-readme 1, code 4 | référence d'architecture | traduire si modifié; lever 3 passage(s) Unverified; ligne Verification à ajouter |
| `docs/engine/effect-quads.md` | Implemented | `bf5aa3c2` | 70 | A | EN | 0 | oui (5) | audit 1, tasks 1, docs-readme 1, code 3 | référence d'architecture | ligne Verification à ajouter |
| `docs/engine/frozen-frame.md` | Implemented | `bf5aa3c2` | 82 | M | EN | 0 | non | audit 1, docs 1, docs-readme 1, code 1 | page liée | ligne Verification à ajouter |
| `docs/engine/screen-effects.md` | Implemented | `4b947e4c` | 281 | M | FR partiel (≈84) | 1 | oui (4) | audit 5, tasks 9, docs 3, docs-readme 1, code 4 | page liée | traduire si modifié; lever 1 passage(s) Unverified; ligne Verification à ajouter |
| `docs/engine/screen-feedback-pass.md` | Implemented | `9a2f907d` | 122 | M | EN | 0 | non | tasks 4, docs 1, docs-readme 1 | page liée | ligne Verification à ajouter |
| `docs/engine/scrolling-layers.md` | Implemented | `bf5aa3c2` | 126 | A | FR partiel (≈63) | 0 | oui (4) | adr 1, audit 1, tasks 3, docs 2, docs-readme 1, code 7 | référence d'architecture | traduire si modifié; ligne Verification à ajouter |

### S19 — Particules

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/engine/particle-system-features-design-notes.md` | Design only | `2c6f8cae` | 801 | D | FR partiel (≈93) | 0 | non | audit 1, docs 1, docs-readme 1 | notes de conception | traduire si modifié; ligne Verification à ajouter |
| `docs/engine/particle-system-features.md` | Partial | `2c6f8cae` | 182 | M | EN | 0 | non | adr 1, audit 1, tasks 2, docs 2, docs-readme 1, code 1 | page liée | ligne Verification à ajouter |
| `docs/engine/particle-system-v1-v2-migration-design-notes.md` | Design only | `2c6f8cae` | 65 | D | FR partiel (≈22) | 0 | non | audit 1, docs 1, docs-readme 1 | notes de conception | traduire si modifié; ligne Verification à ajouter |
| `docs/engine/particle-system-v1-v2-migration.md` | Partial | `2c6f8cae` | 84 | A | EN | 0 | non | audit 2, docs 3, docs-readme 1 | référence d'architecture | ligne Verification à ajouter |

### S20 — Audio

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/engine/audio-system-design-notes.md` | Design only | `c88976c1` | 18 | D | EN | 0 | oui (3) | audit 1, docs 1, docs-readme 1 | notes de conception | ligne Verification à ajouter |
| `docs/engine/audio-system.md` | Partial | `4b947e4c` | 862 | M | FR partiel (≈384) | 5 | oui (7) | adr 2, audit 8, tasks 11, docs 3, docs-readme 1, code 2 | page liée | traduire si modifié; lever 5 passage(s) Unverified; ligne Verification à ajouter |
| `docs/engine/psx-spu.md` | Implemented | `c88976c1` | 128 | M | EN | 2 | oui (19) | audit 3, tasks 4, docs 3, docs-readme 1 | page liée | lever 2 passage(s) Unverified; ligne Verification à ajouter |
| `docs/editor/audio-mixer-panel.md` | Implemented | `6d3557a9` | 62 | G | EN | 1 | non relevé | audit 2, tasks 2, docs 3, docs-readme 1 | page liée (à confirmer à la lecture complète) | lever 1 passage(s) Unverified; ligne Verification à ajouter |
| `docs/editor/audio-profiler-panel.md` | Implemented | `6d3557a9` | 44 | G | EN | 0 | non relevé | audit 1, tasks 1, docs 1, docs-readme 1 | page liée (à confirmer à la lecture complète) | ligne Verification à ajouter |

### S21 — Vidéo MDEC

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/engine/video.md` | Implemented | `4b947e4c` | 527 | M | EN | 1 | oui (17) | adr 4, audit 4, tasks 10, docs 5, docs-readme 1, code 6 | page liée | lever 1 passage(s) Unverified; ligne Verification à ajouter |

### S22 — Cutscenes

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/engine/cutscene_commandes_sequentielles_async_coroutine-design-notes.md` | Design only | `caf1c6e8` | 1435 | D | FR partiel (≈136) | 0 | non | audit 1, docs 1, docs-readme 1 | notes de conception | traduire si modifié; ligne Verification à ajouter |
| `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md` | Partial | `95cccdf8b` | 435 | M | EN (≈1 ligne FR, titre FR) | 0 | oui (1) | adr 1, audit 5, openspec-other 2, tasks 14, docs 9, docs-readme 1, code 4 | page liée | traduire si modifié; ligne Verification à ajouter |
| `docs/editor/cutscene-editor-design-notes.md` | Design only | `a3cc4a29` | 16 | D | EN | 0 | non relevé | audit 1, tasks 1, docs 1, docs-readme 1 | notes de conception | ligne Verification à ajouter |
| `docs/editor/cutscene-editor.md` | Implemented | `37f17913f` | 546 | M | EN | 0 | non relevé | adr 1, audit 3, openspec-other 2, tasks 21, docs 5, docs-readme 1 | page liée | ligne Verification à ajouter |

### S23 — Dialogue et polices bitmap

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/engine/dialogue-choices-and-bitmap-fonts.md` | Implemented | `7bb760f7` | 207 | A | FR partiel (≈84) | 0 | oui (1) | audit 2, tasks 1, docs 2, docs-readme 1 | référence d'architecture | traduire si modifié; ligne Verification à ajouter |
| `docs/engine/yarn_spinner_integration-design-notes.md` | Design only | `caf1c6e8` | 470 | D | FR partiel (≈60) | 0 | non | audit 1, docs 1, docs-readme 1 | notes de conception | traduire si modifié; ligne Verification à ajouter |
| `docs/engine/yarn_spinner_integration.md` | Partial | `caf1c6e8` | 126 | M | FR partiel (≈31) | 1 | non | adr 1, audit 5, tasks 3, docs 2, docs-readme 1 | page liée | traduire si modifié; lever 1 passage(s) Unverified; ligne Verification à ajouter |

### S24 — Écrans d'UI

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/engine/casaengine-mgui-backend-extensibility-design-notes.md` | Design only | `20aedb99` | 16 | D | EN | 0 | non | audit 1, docs 1, docs-readme 1 | notes de conception | ligne Verification à ajouter |
| `docs/engine/casaengine-mgui-backend-extensibility.md` | Partial | `20aedb99` | 79 | A | EN | 0 | non | audit 1, docs 1, docs-readme 1, code 1 | référence d'architecture | ligne Verification à ajouter |
| `docs/engine/casaengine-mgui-backend.md` | Implemented | `20aedb99` | 70 | M | EN | 1 | non | audit 5, tasks 3, docs-readme 1, code 3 | page liée | lever 1 passage(s) Unverified; ligne Verification à ajouter |
| `docs/engine/data-driven-screens.md` | Implemented | `4b947e4c` | 509 | U | EN | 25 | non | audit 4, spec 1, tasks 14, docs 4, docs-readme 1, projects 2 | page liée (à confirmer à la lecture complète) | lever 25 passage(s) Unverified; ligne Verification à ajouter; cité par une spec : chemin et titres stables |
| `docs/editor/ui-screen-editor/architecture-design-notes.md` | Design only | `531d3c42` | 15 | D | FR | 0 | non relevé | audit 1 | notes de conception | traduire si modifié; ligne Verification à ajouter |
| `docs/editor/ui-screen-editor/architecture-entry-points.md` | Implemented | `531d3c42` | 80 | R | FR | 0 | non relevé | audit 2, tasks 1 | référence | traduire si modifié; ligne Verification à ajouter |
| `docs/editor/ui-screen-editor/architecture.md` | Partial | `531d3c42` | 156 | A | FR | 1 | non relevé | adr 1, audit 4, spec 1, tasks 1 | référence d'architecture | traduire si modifié; lever 1 passage(s) Unverified; ligne Verification à ajouter; cité par une spec : chemin et titres stables |
| `docs/editor/ui-screen-editor/screen-authoring-conventions.md` | Implemented | `531d3c42` | 308 | G | EN | 1 | non relevé | adr 1, audit 3, spec 1, tasks 4, code 1 | page liée (à confirmer à la lecture complète) | lever 1 passage(s) Unverified; ligne Verification à ajouter; cité par une spec : chemin et titres stables |
| `docs/editor/ui-screen-editor/xaml-support-matrix-design-notes.md` | Design only | `531d3c42` | 15 | D | FR | 0 | non relevé | audit 1 | notes de conception | traduire si modifié; ligne Verification à ajouter |
| `docs/editor/ui-screen-editor/xaml-support-matrix.md` | Partial | `531d3c42` | 77 | R | FR | 0 | non relevé | audit 1, spec 1, tasks 2 | référence | traduire si modifié; ligne Verification à ajouter; cité par une spec : chemin et titres stables |

### S25 — IA : navigation et steering

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/engine/navigation-engine-features-design-notes.md` | Design only | `7bb760f7` | 1884 | D | FR partiel (≈191) | 0 | non | audit 1, docs 1, docs-readme 1 | notes de conception | traduire si modifié; ligne Verification à ajouter |
| `docs/engine/navigation-engine-features.md` | Partial | `7bb760f7` | 70 | M | FR partiel (≈23) | 0 | non | adr 1, audit 4, tasks 1, docs 1, docs-readme 1, code 1 | page liée | traduire si modifié; ligne Verification à ajouter |

### S26 — IA : décision et apprentissage

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/engine/world-message-bus-migration-notes.md` | Implemented | `7bb760f7` | 53 | N | FR partiel (≈16) | 0 | non | audit 3, tasks 1, docs-readme 1 | journal ou note | traduire si modifié; ligne Verification à ajouter |

### S28 — Shell de l'éditeur

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/editor/editor-history.md` | Implemented | `6d3557a9` | 97 | A | EN | 0 | non relevé | audit 1, tasks 1, docs-readme 1 | référence d'architecture | ligne Verification à ajouter |
| `docs/editor/editor-input-routing-architecture.md` | Implemented | `6d3557a9` | 137 | A | EN | 0 | non relevé | audit 2, docs-readme 1 | référence d'architecture | ligne Verification à ajouter |
| `docs/editor/editor-inspector.md` | Implemented | `5e5463e02` | 92 | M | EN | 0 | non relevé | tasks 4, docs-readme 1 | page liée | ligne Verification à ajouter |
| `docs/editor/editor-message-boxes.md` | Implemented | `6d3557a9` | 104 | M | EN | 2 | non relevé | audit 2, tasks 3, docs 4, docs-readme 1 | page liée | lever 2 passage(s) Unverified; ligne Verification à ajouter |
| `docs/editor/editor-preferences.md` | Implemented | `6d3557a9` | 77 | R | EN | 0 | non relevé | audit 2, tasks 5, docs 4, docs-readme 1 | référence | ligne Verification à ajouter |
| `docs/editor/editor-workspace-layouts.md` | Implemented | `6d3557a9` | 97 | A | FR | 0 | non relevé | adr 1, audit 3, tasks 4, docs-readme 1 | référence d'architecture | traduire si modifié; ligne Verification à ajouter |
| `docs/editor/graph_node_architecture_recommendation-design-notes.md` | Design only | `a3cc4a29` | 117 | D | FR | 0 | non relevé | audit 1, docs 1, docs-readme 1 | notes de conception | traduire si modifié; ligne Verification à ajouter |
| `docs/editor/graph_node_architecture_recommendation.md` | Partial | `a3cc4a29` | 109 | A | FR | 1 | non relevé | audit 3, docs 1, docs-readme 1 | référence d'architecture | traduire si modifié; lever 1 passage(s) Unverified; ligne Verification à ajouter |
| `docs/editor/timeline-generic-design-notes.md` | Design only | `400d3b82` | 124 | D | FR | 0 | non relevé | audit 1, docs 2, docs-readme 1 | notes de conception | traduire si modifié; ligne Verification à ajouter |
| `docs/editor/timeline-generic.md` | Partial | `37f17913f` | 153 | A | FR | 1 | non relevé | adr 1, audit 6, tasks 7, docs 4, docs-readme 1 | référence d'architecture | traduire si modifié; lever 1 passage(s) Unverified; ligne Verification à ajouter |
| `docs/editor/timeline_control_architecture-design-notes.md` | Design only | `400d3b82` | 37 | D | FR | 0 | non relevé | audit 1, docs 1, docs-readme 1 | notes de conception | traduire si modifié; ligne Verification à ajouter |
| `docs/editor/timeline_control_architecture.md` | Partial | `400d3b82` | 103 | A | FR | 1 | non relevé | audit 2, docs 1, docs-readme 1 | référence d'architecture | traduire si modifié; lever 1 passage(s) Unverified; ligne Verification à ajouter |

### S29 — Édition du monde

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/editor/editor-2d-viewport.md` | Implemented | `6d3557a9` | 110 | M | FR | 0 | non relevé | audit 1, tasks 3, docs 3, docs-readme 1 | page liée | traduire si modifié; ligne Verification à ajouter |
| `docs/editor/viewport-camera-controls.md` | Implemented | `6d3557a9` | 87 | G | EN | 0 | non relevé | audit 3, tasks 7, docs 3, docs-readme 1, code 1 | page liée (à confirmer à la lecture complète) | ligne Verification à ajouter |
| `docs/editor/world-viewport-cameras.md` | Implemented | `15af0c4e` | 72 | G | EN | 0 | non relevé | tasks 2, docs 2, docs-readme 1 | page liée (à confirmer à la lecture complète) | ligne Verification à ajouter |
| `docs/editor/world-viewport-hidden-entities-and-up-axis.md` | Implemented | `15af0c4e` | 50 | M | EN | 0 | non relevé | tasks 3, docs 1, docs-readme 1 | page liée | ligne Verification à ajouter |

### S30 — Play dans l'éditeur

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/editor/play-in-editor-design-notes.md` | Design only | `6d3557a9` | 11 | D | FR | 0 | non relevé | audit 1, docs 1, docs-readme 1 | notes de conception | traduire si modifié; ligne Verification à ajouter |
| `docs/editor/play-in-editor.md` | Implemented | `6d3557a9` | 122 | M | FR | 0 | non relevé | adr 1, audit 3, tasks 2, docs 3, docs-readme 1, code 1 | page liée | traduire si modifié; ligne Verification à ajouter |

### S32 — Pilotage à distance et automation

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/editor/editor-remote-control.md` | Implemented | `6d3557a9` | 142 | M | EN | 0 | non relevé | adr 1, audit 5, tasks 5, docs 1, docs-readme 1, agent-rules 1 | page liée | ligne Verification à ajouter |

### S33 — Démos et projets d'exemple

| Document | Status | Verified against | Lignes | Nature | Langue | Unverified | PSX | Cité par | Rôle proposé | Travail prévu |
|---|---|---|---|---|---|---|---|---|---|---|
| `docs/engine/demos-check-notes.md` | Implemented | `225eafe42` | 276 | N | EN | 0 | non | audit 2, tasks 15, docs 1, docs-readme 1, code 3 | journal ou note | ligne Verification à ajouter |
| `docs/engine/demos-main-menu.md` | Implemented | `09f78dab0` | 187 | U | EN | 0 | non | audit 2, tasks 13, docs 4, docs-readme 1, code 2, other 1 | guide | ligne Verification à ajouter |

## Systèmes sans document existant

Aucun document existant n'est rattaché à ces systèmes canoniques :

- S01 Application et boucle de jeu
- S13 Modèles 3D statiques et skinnés
- S27 Utilitaires du socle
- S31 Content Browser
- S34 Outillage du dépôt

S13 n'a aucun document : les inventaires placent `docs/engine/skinned-mesh-animation.md` dans l'animation squelettique (S14).

## Documents dont le nom de fichier est en français

Quatre documents de `docs/engine/` ont un nom de fichier en français. Aucun ne sera renommé (D10). L'inventaire de `docs/editor/` n'en relève aucun.

- `docs/engine/cutscene_commandes_sequentielles_async_coroutine.md`
- `docs/engine/cutscene_commandes_sequentielles_async_coroutine-design-notes.md`
- `docs/engine/tilemaps-gestion-profondeur.md`
- `docs/engine/tilemaps-gestion-profondeur-design-notes.md`

Le nom de `docs/engine/dialogue-choices-and-bitmap-fonts.md` contient « dialogue », identique en anglais : il n'est pas compté.

## Passages Unverified

Source : `docs/audits/docs-restructure-unverified.md`, figé au 2026-11-30. Il annonce 62 passages dans 26 documents ; il contient 63 occurrences du mot, dont 1 dans son texte d'introduction. La colonne « Document actuel » donne le compte des inventaires de `docs/engine/` et `docs/editor/` à `a9ee85c17`.

| Document | Système | Passages (audit) | Document actuel | Remarque |
|---|---|---|---|---|
| `docs/engine/animation-deformer-support-policy-design-notes.md` | S14 | 1 | 1 |  |
| `docs/engine/animation2d-composed-format-v1.md` | S16 | 2 | 3 | écart de 1 avec l'audit |
| `docs/engine/audio-system.md` | S20 | 5 | 5 |  |
| `docs/engine/casaengine-mgui-backend.md` | S24 | 1 | 1 |  |
| `docs/engine/cellular-layers.md` | S18 | 3 | 3 |  |
| `docs/engine/color-pipeline.md` | S10 | 2 | 2 |  |
| `docs/engine/data-driven-screens.md` | S24 | 25 | 25 |  |
| `docs/engine/pbr-rendering.md` | S12 | 2 | 2 |  |
| `docs/engine/psx-spu.md` | S20 | 3 | 2 | écart de 1 avec l'audit (sens inverse) |
| `docs/engine/rendering-2d-3d-spaces.md` | S03 | 1 | 1 |  |
| `docs/engine/screen-effects.md` | S18 | 1 | 1 |  |
| `docs/engine/skinned-mesh-animation.md` | S14 | 1 | 1 |  |
| `docs/engine/static-sprite-component.md` | S15 | 1 | 1 |  |
| `docs/engine/tilemaps-gestion-profondeur.md` | S17 | 1 | 1 |  |
| `docs/engine/video.md` | S21 | 1 | 1 |  |
| `docs/engine/yarn_spinner_integration.md` | S23 | 1 | 1 |  |
| `docs/editor/animation2d_editor_casaengine.md` | S16 | 1 | 1 |  |
| `docs/editor/audio-mixer-panel.md` | S20 | 1 | 1 |  |
| `docs/editor/cutscene-editor.md` | S22 | 1 | 0 | marqueur absent du document actuel |
| `docs/editor/editor-message-boxes.md` | S28 | 2 | 2 |  |
| `docs/editor/gameplay-csproj-scaffolding-design-notes.md` | S07 | 1 | 1 |  |
| `docs/editor/graph_node_architecture_recommendation.md` | S28 | 1 | 1 |  |
| `docs/editor/timeline-generic.md` | S28 | 1 | 1 | ligne L148 dans l'audit, L153 aujourd'hui (la ligne s'est déplacée) |
| `docs/editor/timeline_control_architecture.md` | S28 | 1 | 1 |  |
| `docs/editor/ui-screen-editor/architecture.md` | S24 | 1 | 1 |  |
| `docs/editor/ui-screen-editor/screen-authoring-conventions.md` | S24 | 1 | 1 |  |
| Total | | 62 | 61 | |

Écarts relevés :

- Le marqueur est absent de `docs/editor/cutscene-editor.md` : l'audit lui en attribue un à la ligne 261, le document actuel n'en a plus.
- Dans `docs/editor/timeline-generic.md`, le passage est à la ligne 153 et non plus 148.
- 16 documents de `docs/engine/` contiennent encore la chaîne, avec 51 occurrences au total, ce qui égale le total de l'audit pour `docs/engine/`. Les comptes diffèrent toutefois document par document : `docs/engine/animation2d-composed-format-v1.md` a 3 occurrences contre 2 dans l'audit, `docs/engine/psx-spu.md` en a 2 contre 3.
- Dans `docs/editor/`, 9 documents contiennent 10 marqueurs (l'audit en compte 11 dans 10 documents). Le total des documents actuels est donc de 61 occurrences contre 62 passages dans l'audit.
- Les comptes de `docs/engine/` sont des comptes de lignes contenant la chaîne, non des marqueurs vérifiés un à un.

**Sort proposé (proposition du coordinateur, à approuver par l'auteur).** Chaque passage est traité dans la tâche du système de son document. Vérifié sur le code, il est corrigé et le marqueur est retiré. Non tranchable par le code, il reste marqué et devient une question à l'auteur dans l'audit de revue du système.

## Specs OpenSpec et documents cités

| Capacité | Titre | Exigences | Documents de `docs/` cités |
|---|---|---|---|
| `animation2d` | animation2d Specification | 17 | `docs/engine/animation2d-composed-format-v1.md` |
| `cutscene-actions` | cutscene-actions Specification | 18 | aucun |
| `screen-editor` | screen-editor Specification | 14 | `docs/editor/ui-screen-editor/architecture.md`, `docs/editor/ui-screen-editor/screen-authoring-conventions.md`, `docs/editor/ui-screen-editor/xaml-support-matrix.md` |
| `sprite-rendering` | sprite-rendering Specification | 14 | `docs/engine/static-sprite-component.md`, `docs/engine/sprite-psx-semi-transparency.md` |
| `ui-screen-commands` | ui-screen-commands Specification | 12 | `docs/engine/data-driven-screens.md` |

Total : 75 exigences. Les sept chemins cités existent sur le disque. Ces 7 documents portent la mention « cité par une spec : chemin et titres stables » (D5). Les specs n'ont été lues que pour le titre, le nombre d'exigences et les chemins de `docs/` cités.

## Écarts relevés

Faits seulement, sans correction.

- `docs/editor/README.md` décrit `docs/editor/editor-inspector.md` comme « Partial » alors que l'en-tête du document dit « Implemented ». La description du README ajoute que les autres inspecteurs d'assets gardent leurs propres lignes ; le corps du document dit « Every Inspector view uses the control ».
- `docs/editor/ui-screen-editor/` est un sous-dossier, alors qu'ADR-0173 dit « Themes are sections of the README.md, not sub-folders ». ADR-0173 ne mentionne pas ce dossier. Écart à soumettre à l'auteur ; aucune conclusion n'est tirée ici.
- `docs/editor/ui-screen-editor/README.md` n'a pas d'en-tête (ni `Status`, ni `Verified against`). Il compte 37 lignes, est en français et sert d'index et de cadrage du UI Screen Editor. Il n'est pas dans le comptage des 114 documents ni dans la mesure des citations.
- L'inventaire de `docs/editor/` contient 35 lignes (34 documents plus `docs/editor/ui-screen-editor/README.md`). Il annonce 20 documents au corps français en comptant ce README ; son tableau en donne 19 parmi les 34 documents, soit 20 avec le README.
- L'inventaire de `docs/engine/` a été corrigé après sa première version : `docs/engine/world-message-bus-migration-notes.md` a 0 occurrence de « Unverified » (et non 1). Parmi les deux documents évoqués, seul `docs/engine/yarn_spinner_integration.md` a 1 occurrence.
- La nature des documents de `docs/engine/` est une estimation tirée des en-têtes et des titres : les rôles qui en découlent restent à confirmer à la lecture complète.

Commits `Verified against` : commits distincts et nombre de documents par commit (premier hachage de chaque en-tête).

| Commit | Documents `docs/engine/` | Documents `docs/editor/` | Total |
|---|---|---|---|
| `6d3557a9` | 0 | 15 | 15 |
| `5dce7cc7` | 13 | 0 | 13 |
| `7bb760f7` | 9 | 0 | 9 |
| `4b947e4c` | 8 | 0 | 8 |
| `bf5aa3c2` | 8 | 0 | 8 |
| `c164e603` | 8 | 0 | 8 |
| `20aedb99` | 7 | 0 | 7 |
| `2c6f8cae` | 6 | 0 | 6 |
| `531d3c42` | 0 | 6 | 6 |
| `400d3b82` | 0 | 5 | 5 |
| `caf1c6e8` | 5 | 0 | 5 |
| `15af0c4e` | 1 | 2 | 3 |
| `225eafe42` | 3 | 0 | 3 |
| `a3cc4a29` | 0 | 3 | 3 |
| `37f17913f` | 0 | 2 | 2 |
| `95cccdf8b` | 2 | 0 | 2 |
| `c88976c1` | 2 | 0 | 2 |
| `fd3ea29c` | 2 | 0 | 2 |
| `09f78dab0` | 1 | 0 | 1 |
| `447e4369` | 1 | 0 | 1 |
| `5e5463e02` | 0 | 1 | 1 |
| `941f146a` | 1 | 0 | 1 |
| `9a2f907d` | 1 | 0 | 1 |
| `adb077ad9` | 1 | 0 | 1 |
| `e4ad0255` | 1 | 0 | 1 |
| 25 commits distincts | 80 | 34 | 114 |

Notes : `docs/editor/asset-documents.md` cite aussi la branche `chantier/glb-preview-runtime` (ADR-0290) pour la partie glTF ; il est compté sous `6d3557a9`. Les hachages `95cccdf8b`, `09f78dab0`, `225eafe42`, `adb077ad9`, `37f17913f` et `5e5463e02` ont 9 caractères et les autres 8 ; ils sont comptés tels qu'écrits dans les en-têtes.
