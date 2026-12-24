# Tasks

> Règle de l'auteur : « Toutes decission doit suivre cette regle : il faut implementer le jeu et les featurs comme si on le faisait dans un moteur de jeu moderne (unity, unreal, godot). On ne recréé pas le fonctionnement de la PSX et on ne rajoutes pas d'exception de feature qui ne sont pas dites 'moderne' dans le moteur et on ne contourne pas le features du moteur dans la DLL gameplay. »

Une tâche = un commit qui met aussi ce fichier à jour. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done, ⚠️ Blocked. Branche : `xcasadio/effect-uv-tracks`. Plan à approuver par le coordinateur, sous le mandat de l'auteur du 2026-12-23. Aucun code avant sa réponse.

Builds : `dotnet build -m:4` de `CasaEngine.MonoGame.sln` et de `CasaEngine.Editor.MonoGame.sln`. Tests ciblés seulement, sans autre `testhost` de CasaEngine, MGUI ou Alundra en cours. La suite complète se lance une seule fois, sur la branche commune `ce-union`, par le coordinateur.

## 1. Moteur

- [x] ✅ 1.1 Ajouter la sorte `Vector2`, les propriétés `uv_offset` et `uv_scale`, la version 11 et leur lecture, écriture et refus (design, décisions 1, 2, 4 et 6). Validation :
  - tests de `EffectTrack` : interpolation, saut, paramètre et bornes sur deux axes ;
  - tests de format : aller-retour à l'octet près, version 11 seulement si une piste existe, clé mal formée, version 10 refusée, les quatre types d'élément ;
  - les `.vfx` de `Projects/` gardent leurs octets (`VisualEffectTrailFormatTests`) ;
  - build de `CasaEngine.MonoGame.sln`, tests `CasaEngine.Tests.Effects` verts.
  - **Fait le 2026-12-24.** Vérifié par la session : `CasaEngine.MonoGame.sln` construite, 0 erreur ; tests des effets réussis (détail en 4.1). La première valeur des pistes dans `VisualEffectAssetEditing` est dans ce commit, car l'éditeur liste toutes les propriétés du format.
- [x] ✅ 1.2 Jouer les pistes et les combiner avec `flipbook` (design, décisions 3 et 5). Validation :
  - tests par pas et sur le temps du monde : défilement, sauts à rythme variable, une seule piste, case et pistes ensemble, élément qui commence après le début de l'effet ;
  - même résultat pour des avances différentes ; valeur dessinée par pas sur l'horloge de rendu ; aucune allocation sur 200 pas ;
  - test GPU : une zone de planche choisie par les pistes a les pixels attendus, sans autre test graphique en cours ;
  - contrôle négatif : l'ordre inverse, case puis pistes, fait échouer le test de combinaison ;
  - build de `CasaEngine.MonoGame.sln` et tests ciblés verts.
  - **Fait le 2026-12-24.** Vérifié par la session : tests par pas, sur le temps du monde, sur l'horloge de rendu et sans allocation, et test GPU réussis. Contrôle négatif fait : avec l'ordre inverse, `WithAFlipbook_TheTracksActInsideTheCell` et `TheUvTracksOfAnEffect_ShowTheirPartOfTheCell` échouent.

## 2. Éditeur et exemple

- [x] ✅ 2.1 Éditer les deux pistes dans l'éditeur d'effets (design, décision 7). Validation : tests d'édition et d'inspecteur (pistes proposées, première clé, deux champs, six décimales, annuler, rétablir), aperçu testé ; build de `CasaEngine.Editor.MonoGame.sln`.
  - **Fait le 2026-12-24.** Vérifié par la session : `CasaEngine.Editor.MonoGame.sln` construite, 0 erreur ; tests d'édition, d'inspecteur et d'aperçu réussis.
- [ ] 🧪 2.2 Ajouter `Effects/MeshUvTracks.vfx` à `Projects/SkinnedAnimationSample`, écrit par `Tools/generate-mesh-motion-sample.py`, avec la carte numérotée existante : une carte qui glisse sur sa planche, une carte qui saute à rythme variable, une carte avec `flipbook` et zoom dans la case. Validation : une seconde exécution du script ne change rien ; test d'octets étendu ; aperçu de l'éditeur capturé et regardé. La tâche reste 🧪 tant que l'auteur ne l'a pas vue.
  - **Fait le 2026-12-24, à voir par l'auteur.** Vérifié par la session : seconde exécution du script sans changement ; test d'octets réussi ; les 30 pas des deux premières cartes comparés dans l'aperçu par un test GPU ; aperçu de l'éditeur capturé et regardé au pas 0 (trois cases 1) et avec les valeurs de 1 s posées sur une copie (cases 5 et 8, centre agrandi de la case 3). Le script garde maintenant la place des entrées déjà au catalogue. Pas de lecture continue regardée.

## 3. Documentation

- [x] ✅ 3.1 Mettre à jour les documents de « Documentation Impact » et écrire l'ADR (skill `adr`, statut `Proposed`, premier numéro libre sur toutes les branches). Validation : liens, ancres et en-têtes des fichiers modifiés vérifiés par un contrôle ciblé, noté ici.
  - **Fait le 2026-12-24.** ADR-0421, numéro provisoire donné par le coordinateur, statut Proposed. Liens et ancres des fichiers modifiés contrôlés par un script ciblé : un seul lien cassé, dans `docs/engine/demos-check-notes.md` vers l'ancre `adr-0362-adr-0363` du README de l'exemple, déjà cassé avant ce changement. `Tools/check-docs.sh` non lancé (très lent).

## 4. Fin

- [x] ✅ 4.1 Lancer les deux builds, les tests ciblés des effets et de leur éditeur, puis `openspec validate --all --strict`. Relire le diff complet. Validation : sorties notées ici.
  - **Fait le 2026-12-24.** Les deux solutions et `CasaEngine.Tests` construites, 0 erreur. Tests des effets, de leur éditeur et du dessin : 742 réussis sur 743 ; l'échec venait du test (`base` manquait à son élément `trail`), corrigé, puis relancé avec les classes de format : 60 réussis sur 60. `openspec validate add-effect-mesh-uv-tracks --strict` : valide. `openspec validate --all --strict` signale 6 éléments, aucun de ce changement. Diff relu en entier. Suite complète : sur la branche commune.

## Points ouverts

- Aucun. Questions 1 à 3 tranchées par le coordinateur le 2026-12-23 : les trois recommandations sont retenues. ADR provisoire : 0421.

## Workflow follow-up

- Suite complète et `Tools/check-docs.sh --strict` : sur la branche commune, par le coordinateur.
- Relecture indépendante du changement : au coordinateur de la lancer ; ce travail se fait sans sous-agent.
- `add-effect-mesh-vertex-tracks` n'est pas commencé : il attend une mesure du jeu.
