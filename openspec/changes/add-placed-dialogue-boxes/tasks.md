# Tasks

Une tâche cochée est un commit, qui inclut la mise à jour de ce fichier. Statuts : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Taille : S petite, M moyenne.

- **Accepté par l'auteur le 2026-12-27** : les sept choix de `design.md` tels que retenus, et le début du code dans le moteur et dans MGUI. ADR de MGUI réservé : 0061. Arrêt après la partie 1, pour une relecture indépendante des touches et du focus. Réserves R1 à R10 de la relecture écrites dans `design.md`.
- **Builds** : `CasaEngine.Editor.MonoGame.sln` à chaque tâche de code ; aussi `CasaEngine.MonoGame.sln` pour 1.1, 1.5, 1.7, 4.1 et 4.2.
- **Test rouge d'abord.** Tests ciblés : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~<classe>"`. Suite complète en 4.2 seulement.
- **Documentation** : dans le commit de la tâche.

Ordre : 1.1 à 1.7, puis 2.1, 2.2, 3.1, 4.1 et 4.2. La partie 1 ne dépend d'aucune autre branche ; 1.2, 1.4 et 1.5 ne dépendent d'aucune autre tâche. **La partie 2 commence après la fusion de `feat/visual-effect-beam` et de `feat/effect-captures`.**

## 1. Runtime

- [x] ✅ 1.1 Garder plusieurs boîtes vivantes et choisir celle qui reçoit les touches (M ; D2, D3, R2). `Modal`, `AcceptsInput`, receveur parmi les écrans non gelés, focus des choix. Tests : deux frappes simultanées ; une pression n'agit que sur une boîte ; touches rendues à la fermeture ; menu modal de couche `Menu` au-dessus d'une boîte, qui reçoit Submit ; HUD poussé après une boîte modale, qui ne le reçoit pas ; boîte sans attente au-dessus de choix, même pendant son animation ; menu `DataDrivenScreen` sous une boîte sans attente ; clic ; écran qui n'implémente pas le nouveau membre ; tests actuels de la pile et du routeur inchangés. Docs : `ui-screens` (guide et architecture), guide du dialogue avec la différence entre `AcceptsInput` et `ContinueOnSubmit`. Commit : `feat(dialogue): keep several boxes alive with one that takes the keys`
- [x] ✅ 1.2 Placer la boîte dans un rectangle (S ; D1). Tests : trois tailles de fenêtre avec et sans `ScaleUI` ; rectangle hors de l'écran ramené dedans ; texte trop haut ; rectangle et ancrage refusés ; place sans réglage inchangée. Docs : guide du dialogue. Commit : `feat(dialogue): place a box in a rectangle of the design resolution`
- [x] ✅ 1.3 Bloquer ou laisser le joueur (M ; D4, R1, R3, R7). `BlocksPlayer`, pression cachée dans `InputComponent`. Tests : clavier, souris et manette coupés ou libres ; `ExitOnInput` au clavier et à la manette pendant une boîte qui bloque ; choix au stick sans mouvement du personnage, même avec `BlocksPlayer` faux ; même touche pour continuer et agir, au clavier et à la manette, lue une seule fois ; même chose pour valider un choix ; touche tenue pendant la fermeture de la boîte, le changement de monde et l'ouverture d'un menu, puis relâchée et de nouveau lue ; perte de focus de la fenêtre ; écran modal inchangé. Docs : `input` (guide et architecture). Commit : `feat(input): let a dialogue box block the player and hide the press it used`
- [x] ✅ 1.4 Lire et mettre en forme les valeurs (S ; D5, R10). Balise, `DialogueValues`, formats, refus, `trimwhitespace`. Tests : espace gardé après la balise au début, au milieu et avant une ponctuation ; `speed` et `pause` placés après la valeur, à la bonne position ; `\[value` ; `nomarkup` ; `trimwhitespace` écrit par l'auteur ; arrondi, négatif, 59,9 s, plus de 99 minutes ; format et `digits` invalides ; résultats identiques sous une culture à virgule. Commit : `feat(dialogue): read named live values in a line`
- [x] ✅ 1.5 Ajouter le bloc insécable à MGUI (M ; D10, R5). Un commit dans le sous-module, avec ses tests et son ADR ; un commit du moteur pour le pointeur et ce fichier. Tests MGUI : même place du texte suivant pour tout contenu qui tient ; bloc jamais coupé, à chaque largeur de ligne ; ponctuation collée ; contenu trop large ; bloc plus large que la ligne ; espace qui pend avant le bloc ; caractères visibles ; balises mal formées ; mêmes lignes pour les deux mises en page et mêmes blocs pour les deux lecteurs, sur le corpus existant complété ; aucune allocation ; tests actuels inchangés. Docs : `MGUI/Docs/text-architecture.md`. Commits : `feat(text): add a fixed-width inline block that never breaks`, puis `chore(mgui): take the fixed-width inline text block`
- [x] ✅ 1.6 Montrer les valeurs sans bouger la boîte (M ; D5, R5). Largeur réservée, frappe. Tests : taille, retours à la ligne et place du texte suivant constants de 0 au maximum, avec une police proportionnelle et à chaque largeur de boîte entre deux bornes ; décompte pendant la frappe ; dépassement ; nom inconnu ; aucune allocation quand le texte affiché ne change pas. Docs : guide et architecture du dialogue. Commit : `feat(dialogue): refresh live values without restarting or resizing the line`
- [x] ✅ 1.7 Donner les boîtes au monde (M ; D6, R3, R4, R6, R8). `World.DialogueBoxes`, options, `DefaultOptions`. Tests : ligne suivante au même nom ; police et animation données par les options et par défaut ; marcher aux flèches avec une boîte ouverte ; fermeture quand le monde est vidé ; monde qui dort puis reprend, boîte oubliée, valeurs gardées, `Show` qui rouvre une boîte visible ; `YarnDialogueRunner` sur une boîte ; aucune vue de jeu ; avertissement sans `UIInputMapping` ; ouverture et fermeture depuis un script pendant une mise à jour. Docs : guide, avec l'horloge gardée par le jeu. Note dans ADR-0022. Commit : `feat(dialogue): open named dialogue boxes from the world`

Corrections après la relecture indépendante du 2026-12-29 : un seul receveur pour Submit et les autres touches (D3), pression sans effet laissée au jeu et boîte qui se ferme (D4), dialogue Yarn arrêté avec sa boîte (D6), boîte retirée quand son ouverture échoue, test de l'égalité des valeurs affichées.

Corrections après la seconde relecture : suspension de Submit selon l'écran qui le reçoit (D3), dialogue relancé à la fin du précédent et plusieurs boîtes liées au même lecteur (D6), tests manquants. `UIRoot.Dispose` est testé depuis la tâche 3.1, avec une carte graphique (`CutscenePreviewDialogueGpuTests`).

## 2. Cutscenes

- [x] ✅ 2.1 Lire, valider, enregistrer et modifier les deux actions (M ; D7, D8, D9). Données, catalogue, Inspector, résumé, frise. Tests : aller-retour ; défauts non écrits ; fichiers actuels identiques à l'octet ; `text` avec `dialogue` ; place incomplète ; taille nulle ; ligne absente du `.dialogue` ; balise invalide ; création, édition, annulation et rétablissement ; passage d'un texte direct à une ligne d'asset ; barre égale à la frappe plus une seconde, avec `speed` et `pause` ; repère sans attente. Docs : guide de l'éditeur. Commit : `feat(cutscenes): describe and edit dialogue boxes`
- [x] ✅ 2.2 Jouer les deux actions (M ; D7, R4, R6). Tests : attente et fin immédiate ; deux boîtes en `Parallel` ; arrêt, échec, `ExitOnInput` et changement de monde ferment les boîtes de la lecture et elles seules ; échec sans `UIInputMapping`, avec un message qui le nomme ; action sans attente permise dans ce projet ; boîte attendue fermée par le jeu ; monde qui dort puis reprend pendant l'attente ; nom déjà pris ; horloge du monde et horloge pilotée. Docs : guides moteur et architecture des cutscenes. Commit : `feat(cutscenes): show and close dialogue boxes`

## 3. Éditeur

- [x] ✅ 3.1 Montrer les boîtes dans l'aperçu (M ; D8, R9). Vérifier d'abord que l'UI de la vue d'aperçu est dessinée ; sinon ⚠️. Tests : l'aperçu continue seul à la fin de la barre, en lecture et après un déplacement de la tête, au même instant ; frappe arrêtée en pause et suivant la vitesse ; résolution du projet gardée d'une image à l'autre ; boîte dans la vue de l'aperçu et dans aucune autre ; `RandomChoice` dont les branches ouvrent des boîtes différentes, même boîte après un déplacement ; aucune touche de l'éditeur prise ; boîtes fermées à `Stop` et à la fermeture du document ; projet sans `UIInputMapping`. Docs : guide de l'éditeur, une capture. Commit : `feat(editor): preview the dialogue boxes of a cutscene`

Corrections après la relecture de la partie 2 : boîtes du monde sans barre de titre, à la demande de l'auteur ; un gestionnaire qui lève à la fermeture d'une boîte n'arrête plus la cutscene et ne laisse aucune boîte ouverte ; interface de l'aperçu rendue avec son monde ; test d'une boîte rouverte par le jeu ; essai de l'auteur réécrit avec les touches.

## 4. Exemple et fin

- [x] ✅ 4.1 Ajouter la démo (M). `CasaEngine.Demos`, catégorie UI : un personnage marche ; une cutscene ouvre deux boîtes placées, l'une avec un décompte ; un script ouvre une troisième boîte avec un choix ; une touche bloque ou libère le joueur ; une autre passe la cutscene. Clavier et manette. Docs : pages des démos, une capture. Commit : `feat(demos): add placed dialogue boxes with a running clock`
- [x] ✅ 4.2 Valider l'ensemble (S). Deux solutions, suite complète par groupes sous le chien de garde, tests de MGUI, `openspec validate add-placed-dialogue-boxes --strict`, `python -I Tools/check_docs.py --strict`, lignes S22 à S24 de la couverture, relecture indépendante. Commit : `docs(openspec): record the validation of the dialogue boxes`

Validation du 2026-12-31. L'auteur a fait l'essai ci-dessous et l'a accepté le 2026-12-31. L'ADR-0569 reste `Proposed` : il a accepté l'essai, pas l'ADR.

- Suite complète par groupes sous le chien de garde, sur `15bcf64f3` : 22 958 tests sur 22 958, 42 groupes. Le groupe `Diagnostics` ne contient aucun test.
- Après la fusion de `d49afe9d4` (index de visibilité), sur `cf2c4cf0d` : deux solutions sans erreur, 7 812 tests ciblés sur 7 812, puis 12 208 sur 12 208 dans les groupes `Scene`, `Physics`, `Rendering`, `DebugTools`, `Effects`, `Application`, `Graphics`, `Gameplay`, `CharacterMotion`, `Particles`, `TileMap` et `Editor`. La suite complète n'a pas été relancée.
- MGUI `cfba1a4a` : 5 699 tests sur 5 699, 23 groupes.
- Relecture indépendante de la partie 2 : remarques corrigées, voir plus haut.
- Étapes 1 à 7 ci-dessous jouées dans la démo compilée de `cf2c4cf0d`, au clavier et à la manette, avec des touches injectées dans le programme. L'étape 8 n'est couverte que par les tests et une capture.
- Manque vu pendant l'essai, qui existait avant : la réponse choisie ne se voyait pas. Corrigé ensuite pour tous les boutons (MGUI ADR-0062) : un cadre jaune la montre. L'auteur a fait l'essai de ce cadre et a accepté sa poussée le 2026-12-31. MGUI ADR-0062 reste `Proposed`.
- Ce correctif, après la fusion de `7488816f8` (tri commun des sprites et des meshes translucides), sur `95b5dd98f` : deux solutions sans erreur, 8 770 tests sur 8 770 dans les groupes `UI`, `Dialogue`, `ScreenEditor`, `Input`, `Editor.Inspector`, `EditorServices`, `Rendering` et `Scene`. MGUI `e9b29b02` : 5 750 tests sur 5 750, 23 groupes. La suite complète n'a pas été relancée par cette branche.

### Essai de l'auteur

Lancer, dans PowerShell, depuis le dossier du dépôt compilé :

```powershell
cd CasaEngine.Demos/bin/Debug/net9.0-windows
$env:CASAENGINE_START_DEMO = "Placed dialogue boxes demo"
dotnet CasaEngine.Demos.dll
```

| Action | Clavier | Manette |
|---|---|---|
| Marcher | flèches | croix |
| Continuer, choisir une réponse | Entrée ou Espace | A |
| Bloquer ou libérer le joueur | B | Y |
| Passer la scène, ou la rejouer | Tab | X |

1. Ne toucher à rien : le compteur descend en haut à droite pendant que l'autre boîte écrit sa phrase en bas à gauche. Aucune boîte n'a de barre de titre.
2. Marcher : le personnage avance pendant que la boîte est ouverte.
3. Appuyer sur B (Y), puis marcher : le personnage ne bouge pas. Appuyer encore sur B (Y) : il marche de nouveau.
4. Appuyer sur Entrée (A) : la phrase du bas s'affiche en entier si elle s'écrivait encore. Appuyer de nouveau : elle seule est remplacée par la seconde phrase. Le compteur continue et ne se réécrit pas. Dans la seconde phrase, le texte placé après l'heure ne bouge pas quand les chiffres changent.
5. Pendant la seconde phrase, bloquer le joueur avec B (Y), puis appuyer sur Tab (X) : les deux boîtes se ferment et la question s'ouvre au milieu.
6. Appuyer sur bas, puis sur haut : le personnage ne marche pas. Un cadre jaune montre la réponse choisie ; au départ, c'est la première. Il reste quand la souris bouge. Valider « Add 30 seconds » avec Entrée (A) : une nouvelle phrase s'affiche. Entrée (A) la ferme.
7. Appuyer sur Tab (X) : la scène recommence. Agrandir la fenêtre : les boîtes gardent leur place dans l'image.
8. Dans l'éditeur, ouvrir la cutscene de la démo et lancer `Play` : les répliques passent seules. Mettre en pause : la frappe s'arrête. Déplacer la tête de lecture après la dernière réplique : la scène de cet instant est montrée.
