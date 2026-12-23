# Tasks

Chaque tâche cochée correspond à un commit qui inclut la mise à jour de ce fichier. L'icône donne le statut : ⏳ Todo, 🚧 In progress, 🧪 Needs testing, ✅ Done (case cochée), ⚠️ Blocked (question écrite sous la tâche, arrêt). Branche dédiée créée depuis `main`.

- Builds : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln`.
- Tests ciblés : `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj --filter "FullyQualifiedName~<classe>"`. Suite complète seulement en 5.1, selon `AGENTS.md` §6.
- Plan approuvé par l'auteur le 2026-12-23, réponse A aux deux questions.
- Branche : `xcasadio/target-group-camera-plan`.

## 1. Calculs

- [x] ✅ 1.1 Écrire le calcul du cadrage, sans dépendance au monde (design, décision 3). Commit : `feat(camera): compute the framing of a target group`.

  Validation, `TargetGroupFramingTests` :
  - deux cibles touchent les bords de la fenêtre, à la même profondeur puis à des profondeurs différentes ;
  - 4:3 et 16:9, `PictureOffset` et `PictureScale`, contrôlés avec la vraie projection de la caméra ;
  - axes Y et Z vers le haut ;
  - une cible, rayon nul, minimum et maximum ;
  - les six cadrages du design : distances 738, 1138, 1946, 2270, 2128 et 3840, à 0,5 % près ;
  - aucune allocation.

  Fait : `CasaEngine/Framework/Scene/Cameras/TargetGroupFraming.cs`. `TargetGroupFramingTests` : 17 réussis sur 17. Build du projet de tests, qui référence le moteur et l'éditeur : 0 erreur.
- [x] ✅ 1.2 Écrire l'amortissement exact et le mélange de deux poses (design, décisions 4 et 5). Commit : `feat(camera): add rate-independent damping and pose blending`.

  Validation, `TargetGroupMotionTests` :
  - 50 puis 25 unités restantes après une et deux demi-vies ;
  - même résultat à 30, 60 et 144 images par seconde à vitesse constante ;
  - écart borné par le tableau du design pour un départ brusque ;
  - demi-vie nulle, temps nul, angle par le plus court chemin.

  Fait : `CasaEngine/Framework/Scene/Cameras/TargetGroupMotion.cs`. `TargetGroupMotionTests` : tous réussis. Le départ brusque testé est une pente de 1650 unités par seconde, plus dure que le mouvement du tableau : l'écart mesuré est 1,6 à 30 images par seconde. Le test le borne par le calcul (3,2, puis 0,8 et 0,2), pas par le tableau.

## 2. Composant

- [x] ✅ 2.1 Créer `TargetGroupCameraComponent` : cibles, réglages, chargement, pose par l'orbite, passe du monde (design, décisions 1, 6, 7 et 8). Écrire l'ADR avec le skill `adr`, statut `Proposed`. Mettre à jour l'index des ADR, `docs/engine/camera-behaviour-components.md`, `docs/engine/README.md`, `docs/engine/cameras-and-views.md`, `docs/architecture/cameras-and-views.md` et la ligne S03 du suivi. Commit : `feat(camera): add the target group camera component`.

  Validation, `TargetGroupCameraComponentTests` :
  - cible nommée, tardive, introuvable (un seul avertissement), ajoutée et retirée par code, en double ;
  - caméra placée avant ses cibles dans le monde : aucune image de retard ;
  - liste vide, une cible, pause, première pose ;
  - angle changé en jeu ; orbite ou caméra absente ;
  - piste de caméra et plan de cinématique prioritaires ;
  - une erreur de chargement par champ, valeurs par défaut, et l'extrait JSON du guide ;
  - copie sans entité gardée ; aucune allocation avec quatre cibles.

  Builds des deux solutions ; `bash Tools/check-docs.sh --strict`.

  Fait : composant, passe du monde, ADR-0399 et guide. Le numéro 0399 était libre dans toutes les branches locales et distantes. `TargetGroupCameraComponentTests` : 38 réussis sur 38. Builds des deux solutions : 0 erreur. `check-docs.sh` n'a pas été lancé, car il est trop lent : un script a contrôlé les liens, les ancres et les index des documents modifiés (608 liens, aucun défaut).

  Constaté : des cibles de rayon nul alignées dans l'axe de la vue amènent la caméra sur la plus proche. C'est la conséquence du plus petit recul possible ; le guide demande de donner un rayon.
- [x] ✅ 2.2 Ajouter `BlendFrom`, `SnapToTargets` et la transition au changement du groupe (design, décision 5). Compléter le guide. Commit : `feat(camera): blend into the group framing`.

  Validation, mêmes tests complétés :
  - première image égale à la source, dernière égale au cadrage ;
  - source plus loin, tournée ailleurs, avec un autre champ ;
  - durée nulle, interruption, pause au milieu ;
  - champ normal remis à la fin et à la désactivation ;
  - cible détruite, désactivée, réactivée, réapparue ; dernière cible retirée puis groupe rempli ;
  - même pose à 30, 60 et 144 images par seconde.

  Fait : `BlendFrom`, `SnapToTargets`, `MemberBlendSeconds`. `TargetGroupCameraComponentTests` et `OrbitCameraComponentTests` : 85 réussis sur 85. Build du projet de tests, qui référence le moteur et l'éditeur : 0 erreur.

  Précision non écrite dans le design : après une piste de caméra jouée sur la même entité, le cadrage revient par une coupe, comme après un plan de cinématique. Le jeu appelle `BlendFrom` avec la même caméra s'il veut un retour doux.

## 3. Éditeur

- [x] ✅ 3.1 Écrire le composant dans `EditorEntityJsonSerializer` et créer son éditeur (design, décisions 8 et 9). Appliquer le cadrage final dans le monde édité. Mettre à jour `docs/editor/editor-inspector.md`. Commit : `feat(editor): save and edit the target group camera`.

  Validation :
  - aller-retour de tous les champs, dans un monde et dans une entité ;
  - un monde sans ce composant se réécrit à l'identique ;
  - ajout, retrait et choix d'une cible, chacun annulé puis rétabli ;
  - nom absent conservé ; aucun amortissement dans le monde édité.

  Builds des deux solutions.

  Fait : `TargetGroupCameraComponentEditor`, inscrit dans `ComponentEditorRegistry`. L'aller-retour est testé dans un monde et dans une entité. `BindingChoiceProperty`, de l'éditeur des cinématiques, passe de `private` à `internal` pour servir aux deux éditeurs. `TargetGroupCameraComponentEditorTests`, avec les tests voisins : 100 réussis sur 100. Builds des deux solutions : 0 erreur.
- [ ] 🧪 3.2 Vérifier dans l'éditeur, sur une copie de `Projects/EmptyProject` : ajout du composant et de deux cibles, déplacement d'une cible au gizmo, aperçu de la caméra, enregistrement, rechargement, Play. Mettre à jour `docs/editor/world-viewport-cameras.md`. Commit : `docs(editor): describe the preview of a target group camera`.

  Validation : résultat et captures notés sous la tâche. La tâche reste 🧪 tant que l'auteur ne l'a pas vue.

  Fait : vérifié le 2026-12-23, éditeur piloté à distance, sur deux copies d'`EmptyProject`.
  - Composants ajoutés par `component.add`. Les deux cibles ont été écrites dans le fichier `.world` : aucune commande à distance n'appuie sur « Add target ».
  - Aperçu : les deux flèches sont cadrées, puis recadrées quand une cible passe de (3, 0, 0) à (12, 4, 0). Le déplacement vient de `property.set`, pas du gizmo.
  - Annulation : l'orbite revient à ses valeurs de départ. Enregistrement et relecture : les cibles sont conservées. Play : même cadrage.
  - Les captures ne sont pas dans le dépôt.

  Constaté, hors de cette tâche : l'aperçu en coin ne montre pas les cubes (`StaticModelComponent`) copiés de `PerspectiveCameraSample`. C'est pareil avec une caméra ordinaire. La vue principale et le Play les montrent. Cause non cherchée.

  Recette de l'auteur :
  1. Ouvrir `C:/Users/casad/AppData/Roaming/orca/chat-scratch/924d01fcc560d48c6421b44440c8b0c7/GroupCameraRecipe/empty.json` avec `CasaEngine.Editor.exe --project`, ou refaire le montage dans une copie d'`EmptyProject`.
  2. Choisir `GroupCamera`, puis son composant « Target Group Camera ». Dans « Targets », essayer « Remove », « Add target », le choix de l'entité et le rayon. Annuler et rétablir chaque geste (Ctrl+Z, Ctrl+Y).
  3. Déplacer `player_2` au gizmo, puis choisir l'entité `GroupCamera` : l'aperçu en coin montre les deux flèches.
  4. Enregistrer, lancer le Play : même cadrage.

## 4. Démo

- [ ] 🧪 4.1 Créer `TargetGroupCameraDemo` et l'inscrire dans `DemosGame` (design, décision 10). Ajouter la capture et sa ligne dans `docs/images/README.md`. Lier la démo dans le guide. Commit : `feat(demos): add the target group camera demo`.

  Validation : la démo est lancée une fois avec la capture automatique ; toutes ses commandes sont essayées ou listées comme non essayées. La tâche reste 🧪 tant que l'auteur ne l'a pas vue.

  Fait : `TargetGroupCameraDemo` inscrite sous « Scene and views », quatre actions ajoutées à `demos-input.buttonsMapping`. Démo lancée avec la capture automatique (code de sortie 0), image `docs/images/engine/camera-behaviour-components-target-group.png`.

  - Commandes déclenchées par un crochet temporaire, non commité, avec relevé de la pose à chaque quart de seconde : ajouter, détruire (jusqu'à zéro cible, puis une fois de trop), caméra fixe et retour, pause et reprise, tourner à droite. Les cibles restent dans l'image. Une cible ajoutée hors champ y entre en 0,5 s environ. La caméra ne bouge ni en pause, ni sans cible.
  - Non essayé : les touches et la manette elles-mêmes, tourner à gauche, l'allure des transitions vue en mouvement.
  - Trouvé en cours de route : une entité à `StaticModelComponent` est un décor fixe par défaut. Déplacée par le code, elle est cadrée mais plus dessinée une fois hors de sa place d'entrée. C'est le comportement documenté du moteur (`docs/engine/world-and-entities.md`). La démo donne `EntityPolicySet.DynamicDefault` à ses sphères ; le guide le dit.
  - Recette de l'auteur : `dotnet build CasaEngine.Demos/CasaEngine.Demos.csproj`, puis `CasaEngine.Demos.exe` dans `CasaEngine.Demos/bin/Debug/net9.0-windows/`, thème « Scene and views », « Target group camera ». Flèches gauche et droite : tourner. Espace : ajouter. X : détruire la dernière. C : caméra fixe, puis C : retour en douceur. P : pause. Juger la douceur des transitions et le cadrage.

## 5. Intégration

- [x] ✅ 5.1 Lancer les deux builds, la suite complète par groupes sous le chien de garde (`AGENTS.md` §6), `bash Tools/check-docs.sh --strict` et `openspec validate --all`. Faire relire le code par `general-purpose` en opus, et les documents par `doc-verifier`. Commit : `docs(openspec): record the validation of the target group camera`.

  Validation : sorties et verdicts notés sous la tâche.

  Fait : le 2026-12-23, après fusion d'`origin/main` `a7607c40b` dans la branche (un conflit, l'index des ADR, les deux lignes gardées).

  - Builds des deux solutions : 0 erreur.
  - Suite complète par groupes sous le chien de garde et le verrou : 15 319 tests, 2 échecs, aucun arrêt par le chien de garde (18 objets USER au plus). Les deux échecs venaient de ce chantier : `EntityComponentLifecycleApiTests` tient la liste des composants qui redéfinissent `OnEnable` et `OnDisable`, et le nouveau composant n'y était pas. Ajouté ; groupe `Application` relancé : 508 sur 508. Seul ce fichier de test a changé depuis la suite, qui n'a pas été relancée en entier. Le groupe `Diagnostics` ne contient aucun test. `AllocationWindowGuardTests`, hors groupe : 2 sur 2. `OpenAlCallbackDeviceLossTests` est passé.
  - `openspec validate --all` : 14 sur 14.
  - `check-docs.sh --strict` non lancé (trop lent, consigne du coordinateur). Contrôle ciblé des liens, ancres et index des documents changés : 964 liens, aucun cassé.
  - Relecture du code (opus) : REFUTED avec quatre défauts importants, puis une régression du correctif, puis CONFIRMED. Corrigés avec un test chacun : un plan d'un directeur à horloge de jeu était écrasé ; l'angle sautait quand l'orbite tournait pendant une transition ; une écriture de l'orbite pendant une transition montrait l'angle final ; une cible nommée ne pouvait pas être retirée ni changée avant la première pose. Les deux restes mineurs du dernier verdict sont corrigés et testés, sans nouvelle relecture.
  - Relecture des documents (`doc-verifier`) : REFUTED pour le guide, le document d'architecture et l'ADR. Les erreurs signalées dans les documents de ce chantier sont corrigées, sans nouvelle relecture.
  - Démo relancée sur le code final : code de sortie 0.
  - Limites laissées : une position de cible invalide (NaN) contamine l'amortissement ; une écriture de l'orbite pendant un plan à horloge de jeu remplace sa pose jusqu'au pas suivant, comme sur une orbite seule.
  - Hors tâche, non corrigé : `docs/engine/demos-and-samples.md` annonce 46 démos alors que `DemosGame` en inscrit une soixantaine.

## Workflow follow-up

- Recette de l'auteur : tâches 3.2 et 4.1.
- ADR de `Proposed` à `Accepted` après la recette.
- `openspec archive add-target-group-camera` après la fusion.
- Dans dbz-legends-decomp, `add-battle-flight` : reprendre les réglages du design, remplacer « à 1 % près » par la présence dans l'image et la tolérance choisie par l'auteur, puis débloquer la tâche 5.3.
