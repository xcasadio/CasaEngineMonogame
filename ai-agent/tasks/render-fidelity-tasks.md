# Plan agent IA — Évolutions du rendu pour la fidélité de RacingGame

Plan du moteur associé au plan du jeu `ai-agent/tasks/rgce-render-fidelity-tasks.md` du dépôt RacingGame (tranches F0 à F8), qui porte l'analyse, les mesures et les décisions de l'auteur du 2026-11-21. Les décisions D1 à D6 ci-dessous viennent de ses réponses : **ce plan les applique, il ne les rediscute pas**. Les points P1 à P6 sont des arbitrages de l'agent, à valider par l'auteur à l'approbation.

> Relecture du plan (2026-11-21, `plan-verifier` frais et contrôle des faits) : **REVISE**, trois P2, tous traités (`FIX`) dans cette version : (1) T0 dépend de l'initialisation de `MGUI` et de `NvgSharp` par la tranche F0 du plan du jeu, écrite en prérequis et à l'« État vérifié » ; (2) règles « Retour arrière » et « Parité réfutée » ajoutées ; (3) chaque tâche porte ses prérequis, T4 après T2. Une imprécision de l'« État vérifié » corrigée (ordre de la chaîne de couleur).
>
> Seconde relecture (2026-11-21, relecteur frais) : **REVISE** encore, deux P2, tous deux `FIX` avec une simplification : (1) les prérequis de ce plan contredisaient ceux du plan du jeu : ils sont retirés d'ici, la table « Dépendances » du plan du jeu est la seule source ; (2) `Lighting.fxh` est inclus par trois shaders et non deux, chacun déclarant ses uniformes d'ombre : les fichiers de T2 et de T4 sont complétés et le chemin skinné reçoit ces deux évolutions. Remarques P3 intégrées (plages de la référence de T4, mode `Legacy` de T5, garde aux valeurs neutres, statut du plan après un retour arrière). Une relecture de clôture suit ; un nouveau `REVISE` serait remonté à l'auteur.
>
> Relecture de clôture (2026-11-21, relecteur frais) : **READY** pour l'enveloppe et T0. Depuis, deux précisions venues de la relecture du plan du jeu, sans changement de périmètre : la place de la tâche de correction `T<n>b` renvoie à la table « Dépendances », et T1 dit si elle ajoute une capacité de shader.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Cinq évolutions du runtime, chacune optionnelle et **sans effet par défaut** (un monde ou un matériau qui ne s'en sert pas rend les mêmes images, à l'octet près) :

1. une clé d'ambiant par matériau sur `lit-pbr` ;
2. un motif par pixel du filtre d'ombre ;
3. un composant de lens flare ;
4. une projection en perspective de l'ombre directionnelle, depuis une lumière virtuelle, autour d'un point visé ;
5. des réglages de couleur de l'image (luminosité, contraste, décalage de couleur) dans la chaîne de couleur.

Ce plan ne règle aucune valeur pour RacingGame : le jeu le fait dans son plan, par mesure.

## État vérifié du dépôt (2026-11-21, `01cdf483f` = `main` = `origin/main`)

Relevés en lecture seule par des lecteurs, chacun recontrôlé fait par fait par un second ; **(relu)** : relu en plus par la session principale.

- **Matériaux.** `lit-pbr` a 17 clés, aucune d'ambiant (`CasaEngine/Framework/Materials/Definitions/BuiltInMaterialDefinitions.cs:221-394`) ; elles sont lues par `Framework/Materials/Compilation/MaterialCompiler.cs` et portées par `Framework/Materials/Runtime/LitPbrMaterial.cs`. `lit-diffuse` a déjà une clé `ambient_color`. Dans `Content/Shaders/LitPbr.fx`, l'occlusion multiplie l'ambiant diffus et le reflet d'environnement ; l'émissive est ajoutée après, sans texture de détail (`:525-530`, relu) ; la texture de détail module la texture de base (`:258-269`, relu) ; la teinte d'ombre du mode `MultiplyLitColor` s'applique à tout le pixel sauf l'émissive (`:572`, relu). Un `lit-pbr` sur un maillage skinné passe par `skinEffect.fx`, sans IBL.
- **Ombre.** Une seule carte, orthographique, centrée sur la caméra, déplacée par texels entiers (`Framework/Rendering/Draw/ShadowPass.cs:255-267`, relu). `ShadowSettings` (`Framework/Rendering/Shadows/ShadowSettings.cs:13-23`) : `Resolution`, `DepthBias`, `NormalBias`, `MaxDistance`, `Mode`, `ShadowColor`, `FilterRadius`, `FilterTaps`, `FadeDistance`, `DepthRange` ; sérialisés sous `shadows` du monde, les champs optionnels écrits seulement s'ils diffèrent du défaut. Filtre : disque de Poisson de 12 points ou disque de Vogel de 32 ou 64 lectures, fixes (`Content/Shaders/Lighting.fxh:173-245`, relu). `Lighting.fxh` est inclus par trois shaders, `LitForward.fx`, `LitPbr.fx` et `skinEffect.fx`, qui déclarent chacun leurs uniformes d'ombre (`LitForward.fx:150-152`, `LitPbr.fx:231-233`, `skinEffect.fx:153-166`) ; les noms sont dans `Framework/Rendering/Shaders/ShaderParameterNames.cs` et liés par `ForwardLightBinder.cs`. Les lumières ponctuelles et les spots ne projettent pas. ADR-0102 (réglages d'ombre), 0126, 0127 acceptées ; l'ADR-0127 écrit : « A rotation or noise per pixel, a screen-space blur of the shadow and hardware or bilinear comparison remain out of scope. »
- **Chaîne de couleur.** `Framework/Rendering/Environment/ColorPipelineSettings.cs` : mode, courbe de tons, anticrénelage, exposition, bloom (seuil, intensité, rayon), SSAO ; sérialisés sous `color_pipeline`. En `LinearHdr`, `Framework/Rendering/RenderPipeline.cs` applique le SSAO (`:865`) et le bloom (`:1133`) à la cible HDR, puis la courbe de tons ou le FXAA (`:1072-1086`), puis vide les rendus d'après courbe de tons (`IPostTonemapRenderer`, `:1091`), puis compose l'interface ; l'ordre exact de ces appels dans la trame n'a pas été relu ligne à ligne (O4). En mode `Legacy`, aucune passe de courbe de tons ne tourne (`:672`, `:1064-1086`). `Content/Shaders/Tonemap.fx` : exposition, opérateur, encodage en 1/2,2. `BloomRenderer`, `FxaaRenderer`, `SsaoRenderer` sont internes ; aucun point d'extension de post-traitement pour un jeu.
- **Soleil, sprites.** Aucun composant de soleil ni de lens flare. `SpriteRendererComponent` dessine des quads avec un mode de fusion additif ; `Renderer2DComponent` est un `IPostTonemapRenderer` ; `SkyBackgroundViewPipeline` dessine un soleil en sprite additif avant la scène, sans profondeur.
- **Tests.** `CasaEngine.Tests` : 8314 réussis sur 8314 le 2026-11-19 (plan archivé `remote-path-segments-tasks.md`) ; à relever de nouveau en T0. Tests d'ombre et de shaders existants : `ShadowPassTexelSnappingTests`, `ShadowSettingsTests`, `LightingShaderCoverageTests`, `ShadowPipelineCoverageTests`.
- **Dépôt de travail.** Ce plan s'exécute dans le sous-module `CasaEngine` du worktree `rgce-render-fidelity-bffbce` du jeu, un clone distinct de celui du checkout principal (`D:/development/repo/RacingGame/.git/worktrees/rgce-render-fidelity-bffbce/modules/CasaEngine`), où `origin/main` vaut `01cdf483f` (`git rev-parse origin/main`, lancé le 2026-11-21). Les sous-modules `MGUI` et `NvgSharp` de ce clone ne sont pas initialisés : aucune des deux solutions ne se construit tant que l'étape 1 de la tranche F0 du plan du jeu ne les a pas initialisés, hors ligne, depuis le checkout principal.
- Dernier ADR : 0145.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Ambiant par matériau : une clé sur `lit-pbr`. |
| D2 | Ombre projetée en perspective comme le RacingGame d'origine : oui, dans le moteur. |
| D3 | Lens flare : un composant du moteur sur le modèle du composant Lens Flare (SRP) de Unity (liste d'éléments en données, dessin additif), sans occlusion ; l'occlusion par la profondeur est laissée pour plus tard. Référence : <https://docs.unity3d.com/6000.1/Documentation/Manual/urp/shared/lens-flare/lens-flare-srp-reference.html>. |
| D4 | Glow : le bloom existant, et des réglages de couleur de l'image ajoutés (luminosité, contraste, teinte) ; pas de flou radial ni de point d'extension de post-traitement. |
| D5 | Pénombre : motif par pixel du filtre d'ombre, réglage optionnel coupé par défaut ; pas de flou d'écran. |
| D6 | Facteur de reflet d'environnement par matériau : reporté, hors de ce plan. |
| D7 | **Approbation du 2026-11-21 : T0 seule**, avec la tranche F0 du plan du jeu. T1 à T6 attendent l'approbation de l'auteur. |

## Points à valider par l'auteur à l'approbation

| Réf | Arbitrage de l'agent |
|---|---|
| P1 | **Sans effet par défaut** : chaque évolution a un défaut qui laisse les images identiques ; la preuve est double, les tests du moteur et la parité du jeu rejouée à l'octet près sur le nouveau moteur avant que le jeu ne s'en serve (tranches F1, F4a à F7a de son plan). |
| P2 | **Sémantique de la clé d'ambiant** : `ambient_color`, couleur d'affichage, défaut (0, 0, 0). Elle ajoute `albédo × ambient_color` à la part diffuse du pixel : l'albédo porte la texture de détail ; l'occlusion du matériau **ne la multiplie pas** (elle sert à couper la lumière du ciel sur ce matériau en gardant son ambiant) ; la teinte d'ombre du mode `MultiplyLitColor` s'y applique comme au reste de la lumière. Le chemin skinné (`skinEffect.fx`) est hors périmètre, limite écrite dans l'ADR. |
| P3 | **L'ADR-0127 n'est pas réécrite** : la tâche T2 écrit une nouvelle ADR qui lève l'exclusion du motif par pixel, et l'ADR-0127 reçoit une ligne d'état. |
| P4 | **Point visé de l'ombre en perspective** : fourni par le jeu au moteur (une position de monde, mise à jour chaque trame) ; sans point fourni, la caméra. La forme exacte de cette entrée est fixée à la relecture de T4. |
| P5 | **Éditeur** : les réglages nouveaux apparaissent dans l'éditeur seulement si ses panneaux les listent d'eux-mêmes ; aucun panneau n'est écrit par ce plan. Ce que l'éditeur montre de chaque évolution est noté à la tâche. |
| P6 | **Branche** `chantier/render-fidelity` créée depuis `origin/main` dans le clone du worktree ; après chaque tâche terminée, elle est copiée dans le dépôt du moteur du checkout principal par `git fetch` d'une référence (P2 du plan du jeu). Jamais de commit sur `main`, jamais de push. **Validé par l'auteur le 2026-11-21.** |
| P7 | **Démos** (`AGENTS.md` §6 : un sample minimal pour toute feature visible non triviale) : chaque évolution de T1 à T5 a sa démo minimale dans `CasaEngine.Demos`, nouvelle ou ajoutée à une démo existante du même sujet ; le choix est fixé à la relecture de la tâche, et la démo est lancée une fois avant le ✅, sous le verrou de lancement du plan du jeu. |
| P8 | **Réglages de couleur et mode `Legacy`** : T5 les applique dans la passe de courbe de tons, donc en `LinearHdr` seulement ; en `Legacy`, où aucune passe ne tourne, ils sont sans effet, limite écrite dans l'ADR. Ajouter une passe au mode `Legacy` serait une décision d'architecture : elle n'est pas prise ici. **Validé par l'auteur le 2026-11-21.** |
| P9 | **Chemin skinné** : T2 et T4 touchent le code d'ombre commun de `Lighting.fxh`, donc les maillages skinnés reçoivent le motif par pixel et la projection en perspective comme les autres. T1 (clé d'ambiant) reste hors du chemin skinné (P2). |

## Règles d'exécution pour l'agent

- **Branche dédiée `chantier/render-fidelity`** (P6). Ne jamais committer sur `main`. Ne jamais pousser.
- **Une seule tâche à la fois**, passée en 🚧 avant, en ✅, 🧪 ou ⚠️ après, avec une note de validation ; **un commit par tâche**, qui inclut ce plan ; message en anglais `type(area): summary`, terminé par `Co-Authored-By: Claude Fable 5.2 <noreply@anthropic.com>` ; `git add` fichier par fichier ; jamais `.serena/`, `.codegraph/`. Aucune commande git dans `MGUI` ni `NvgSharp`, à la seule exception de leur initialisation hors ligne par l'étape 1 de F0 du plan du jeu (son point P9).
- **Retour arrière** d'une tâche : `git revert` de son commit sur `chantier/render-fidelity`, branche recopiée par le `fetch` de P6 ; l'ADR de la tâche, encore `Proposed`, reçoit une ligne d'état qui dit qu'elle n'est pas appliquée (elle n'est ni supprimée ni réécrite). Le `revert` défait aussi la mise à jour de ce plan : le commit d'annulation remet la tâche en ⚠️ avec sa note.
- **Parité réfutée** : si la parité du jeu (commit (a) d'une tranche de son plan) montre qu'une tâche ✅ change une image par défaut, la tâche repasse en ⚠️ avec le constat ; la cause est cherchée par la session principale ; la correction est une tâche nouvelle de ce plan (`T<n>b`), placée par la table « Dépendances » juste après le ⚠️ et avant toute autre tâche du moteur, dont le détail est relu avant exécution, vérifiée après, puis la parité est rejouée. Si la cause n'est pas trouvée, retour arrière de la tâche ; la tâche reste en ⚠️, les tranches du jeu qui en dépendent (table « Dépendances ») ne démarrent pas, les autres continuent.
- **Ne rien inventer** : toute API citée existe dans le dépôt ou vient d'une documentation officielle citée. Sinon ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build et tests** avant tout ✅ : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` à 0 erreur ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` (jamais `--no-build`), 0 échec, compte au moins égal à celui de T0 plus les tests ajoutés.
- **Rappels du moteur** : pas d'allocation, de LINQ ni de closure dans les chemins chauds ; tout état GPU modifié est restauré ; le runtime ne dépend pas de l'éditeur ; sérialisation additive (un champ nouveau est optionnel à la lecture et écrit seulement s'il diffère du défaut, comme les champs d'ombre de l'ADR-0102).
- **Lancements** : une démo, l'éditeur ou le jeu ne se lancent qu'un à la fois sur la machine, sous le verrou `D:/development/rgce-run.lock` du plan du jeu (créé avant, supprimé après, erreur comprise), jamais pendant un build.
- **Prérequis** : ceux de la table « Dépendances » du plan du jeu, seule source pour les deux plans ; ce plan ne les répète pas. L'ordre est T0, T1, T2, T3, T4, T5, T6, chaque tâche juste avant la tranche du jeu qui la consomme.
- **Sans effet par défaut, par construction** : aux valeurs par défaut, le code nouveau d'un shader est sauté par un garde (comme `EmissiveShadowFactor > 0` aujourd'hui), pas neutralisé par un calcul qui redonnerait la même valeur à l'arrondi près.
- **Chaque tâche** : son détail d'exécution (fichiers, signatures, tests) est écrit dans ce plan avant la tâche et relu par un `plan-verifier` frais ; l'implémentation va à un `executor` avec un contrat complet ; un `verifier` frais contrôle la tâche finie contre son énoncé exact (les tâches touchent la sérialisation et les shaders). Le détail ne peut pas élargir le périmètre approuvé ici.
- **ADR** : une par évolution, en anglais, `Proposed`, au premier numéro libre au moment de la tâche (0146 aujourd'hui), avec le skill `adr` ; index mis à jour.
- **Documentation** : la page de `docs/` qui décrit le sujet touché est mise à jour dans la tâche (matériaux, ombres, chaîne de couleur) ; une page courte est créée pour le lens flare.
- **Langue** : ce plan en français ; code, commits, docs et ADR en anglais. Fins de ligne des fichiers existants conservées.

## Légende des statuts

⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 0 échec.
- Parité du jeu sur le moteur de chaque tâche, avant usage : 76 images identiques octet pour octet (plan du jeu).
- Démonstration : la démo de chaque évolution (P7) lancée une fois ; chaque évolution est en plus vue dans le jeu par les tranches F2 à F7 de son plan, mesurée contre l'original.

---

## Tâches

### ✅ T0 — Branche et compte de départ

- Objectif : la branche du chantier existe et le compte des tests de départ est relevé.
- Fichiers : ce plan, `ai-agent/README.md`.
- Étapes :
  1. Après l'étape 1 de la tranche F0 du plan du jeu (`MGUI` et `NvgSharp` initialisés) : `git switch -c chantier/render-fidelity origin/main` dans le clone du worktree ; `git rev-parse HEAD` = `01cdf483f5ddbd73cd83b249bb61c2fb855f0ab8`.
  2. `dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln`, puis `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` ; le compte (réussis, échoués, ignorés) est écrit dans la note.
- Validation : builds à 0 erreur ; 0 échec. Un échec au départ est un arrêt : il n'est pas attribuable à ce plan et doit être compris avant toute tâche.
- Commit : `docs(ai-agent): add the render fidelity plan`

> Validation (2026-11-21), sorties dans `artifacts/render-fidelity/f0/` du worktree du jeu (`t0-build-engine.txt`, `t0-build-editor.txt`, `t0-tests.txt`, `t0-tests/t0-tests.trx`).
> - Prérequis : `MGUI` (`2f9773d05`) et `NvgSharp` (`9c0da031d`) initialisés hors ligne par l'étape 1 de F0, aux commits que `git ls-tree HEAD` désigne.
> - Branche `chantier/render-fidelity` créée sur `origin/main` dans le clone du worktree, `git rev-parse HEAD` = `01cdf483f5ddbd73cd83b249bb61c2fb855f0ab8` ; le suivi d'`origin/main` posé par `git switch -c` est retiré (`git branch --unset-upstream`).
> - `dotnet build CasaEngine.MonoGame.sln` : 0 erreur (275 avertissements) ; `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur (349 avertissements).
> - `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj`, lancé sous le verrou `D:/development/rgce-run.lock` : **8314 réussis, 0 échec, 0 ignoré** (durée 1 min 7 s). C'est le compte de départ de ce plan.
> - Relevé utile à la suite : le build du moteur dans le worktree produit lui-même ses 95 fichiers `.xnb`, dont les 18 shaders de `Content/Shaders`.

### ⏳ T1 — Clé d'ambiant de `lit-pbr`

- Objectif : un matériau `lit-pbr` peut porter son propre ambiant plat (P2).
- Fichiers attendus : `BuiltInMaterialDefinitions.cs`, `MaterialCompiler.cs`, `LitPbrMaterial.cs`, `Content/Shaders/LitPbr.fx`, tests, ADR, page de doc des matériaux.
- Énoncé à vérifier : (a) un matériau sans la clé, ou à (0, 0, 0), se compile, se sérialise et se dessine exactement comme avant ; (b) avec la clé, la part ajoutée vaut `albédo × ambient_color` décodée comme les autres couleurs d'affichage, détail compris, occlusion non appliquée, teinte d'ombre appliquée en `MultiplyLitColor` ; (c) la clé fait l'aller-retour d'un fichier `.material`. La note de la tâche dit si une `ShaderFeature` est ajoutée pour la clé et laquelle : le plan du jeu l'admet dans ses comparaisons d'export.
- Tests : défaut et lecture de la clé ; aller-retour ; écriture de l'uniforme au `Bind` ; couverture du shader sur le modèle de `LightingShaderCoverageTests`.
- Hors périmètre : `skinEffect.fx` ; `lit-diffuse` ; l'ambiant du monde.
- Commit : `feat(materials): give lit-pbr a per-material ambient colour`

### ⏳ T2 — Motif par pixel du filtre d'ombre

- Objectif : un réglage `ShadowSettings` (proposé : `FilterRotation`, clé `filter_rotation`, défaut coupé) fait tourner le disque de lectures à chaque pixel, pour les trois nombres de lectures.
- Fichiers attendus : `ShadowSettings.cs`, le liant des uniformes d'ombre (`ForwardLightBinder.cs`), `ShaderParameterNames.cs`, `Content/Shaders/Lighting.fxh` et la déclaration de l'uniforme nouveau dans les trois shaders qui l'incluent (`LitForward.fx`, `LitPbr.fx`, `skinEffect.fx`, P9), tests, ADR (P3), page de doc des ombres.
- Énoncé à vérifier : (a) coupé, le shader lit les mêmes points qu'aujourd'hui ; (b) actif, l'angle dépend du pixel et de lui seul (deux trames identiques donnent la même image : le banc du jeu reste déterministe) ; (c) aller-retour du réglage, écrit seulement s'il diffère du défaut.
- Tests : `ShadowSettingsTests` étendus ; couverture du shader ; le fichier d'un monde existant inchangé à l'enregistrement.
- Hors périmètre : flou d'écran ; comparaison matérielle ou bilinéaire ; bruit temporel.
- Commit : `feat(shadows): rotate the shadow filter per pixel on request`

### ⏳ T3 — Composant de lens flare

- Objectif : un composant d'entité dessine une liste d'éléments additifs le long de l'axe qui joint une source (une position relative à la caméra, comme le soleil du RacingGame d'origine) au centre de l'écran.
- Périmètre : données par élément (texture, position sur l'axe, échelle, couleur), taille de référence, intensité, fondu vers le bord de l'écran, coupure par le jeu ; dessin après la courbe de tons et avant l'interface ; sérialisation dans un monde ; calcul des positions, tailles et opacités dans une fonction pure, testée sans GPU contre des valeurs calculées à la main depuis `LensFlare.cs` de l'original.
- Fichiers attendus : un composant et ses données sous `Framework/`, son enregistrement et sa sérialisation, tests, ADR, page de doc.
- Énoncé à vérifier : (a) un monde sans le composant est inchangé ; (b) la fonction de mise en page rend les valeurs attendues pour une table d'éléments donnée ; (c) le composant fait l'aller-retour d'un fichier de monde ; (d) le dessin ne laisse aucun état GPU modifié.
- Hors périmètre : occlusion (D3) ; lens flare calculé depuis les pixels brillants ; panneau d'éditeur (P5).
- Commit : `feat(rendering): add a lens flare component`

### ⏳ T4 — Projection en perspective de l'ombre directionnelle

- Objectif : `ShadowSettings` peut demander, au lieu de la carte orthographique centrée sur la caméra, une carte vue en perspective depuis une lumière virtuelle placée à une distance donnée d'un point visé, avec une largeur et une hauteur de volume indépendantes, des plans proche et lointain, un fondu de bord, et rien d'ombré hors de la carte.
- Référence à reproduire, dans le dépôt du jeu : `RacingGameOriginal/Core/Shaders/ShadowMapShader.cs:208-266` (constantes, projection, vue) et `:135-146`, `:335-346` (matrice d'échelle et de biais de texture, transformation à la réception) ; `Core/Content/Shaders/ShadowMap.fx:100-126` et `:172-184` (profondeur linéaire, plan proche interne `farPlane / 10`), `:198-240` (lectures, test de bord, fondu, plan lointain).
- Fichiers attendus : `ShadowSettings.cs`, `ShadowPass.cs`, `ShadowDepth.fx`, `Lighting.fxh` et les déclarations d'uniformes des trois shaders qui l'incluent (`LitForward.fx`, `LitPbr.fx`, `skinEffect.fx`, P9), `ShaderParameterNames.cs`, `ForwardLightBinder.cs`, l'entrée du point visé (P4), tests, ADR, page de doc des ombres.
- Énoncé à vérifier : (a) en mode orthographique (défaut) tout est inchangé, déplacement par texels compris ; (b) la construction des matrices du mode perspective est une fonction pure, testée contre des valeurs calculées à la main avec les constantes de l'original ; (c) hors de la carte et au-delà du plan lointain, le facteur d'ombre vaut 1 ; (d) aller-retour des réglages ; (e) un maillage skinné reçoit et projette l'ombre en mode perspective comme un maillage statique.
- Hors périmètre : cascades ; ombre des spots et des lumières ponctuelles ; flou d'écran.
- Commit : `feat(shadows): add a perspective projection of the directional shadow`

### ⏳ T5 — Réglages de couleur de l'image

- Objectif : `ColorPipelineSettings` porte une luminosité, un contraste (autour de 0,5) et un décalage de couleur, appliqués à l'image d'affichage après la courbe de tons, avant l'interface ; défauts neutres.
- Fichiers attendus : `ColorPipelineSettings.cs`, `Content/Shaders/Tonemap.fx` et le chemin FXAA, `RenderPipeline.cs`, tests, ADR, `docs/engine/color-pipeline.md`.
- Énoncé à vérifier : (a) aux défauts, images inchangées dans les deux modes de couleur et avec ou sans FXAA, le calcul étant sauté aux valeurs neutres ; en `Legacy` les réglages sont sans effet à toute valeur (P8) ; (b) la formule appliquée est celle écrite dans l'ADR, dans l'ordre luminosité, contraste, décalage, établi à la relecture de la tâche depuis `PostScreenGlow.fx` de l'original ; (c) aller-retour des réglages.
- Hors périmètre : flou radial, vignette, LUT, point d'extension de post-traitement ; toute modification du bloom.
- Commit : `feat(rendering): add brightness, contrast and colour offset to the colour pipeline`

### ⏳ T6 — Vérification d'ensemble et clôture

- Objectif : validation globale ; `verifier` frais sur l'ensemble ; index des ADR et `ai-agent/README.md` à jour ; branche copiée (P6).
- Validation : verdict `CONFIRMED`, ou constats dispositionnés un à un ; `git status` propre.
- Commit : `docs(ai-agent): close the render fidelity plan`

---

## Points ouverts

| Réf | Sujet | Tâche concernée |
|---|---|---|
| O1 | Contenu de la texture de fondu `ShadowDistanceFadeoutMap` de l'original : non lu ; il décide si le fondu de bord est une formule ou une texture. | T4 |
| O2 | Le lecteur d'ombre du shader fait-il déjà la division perspective et quelle profondeur compare-t-il ? À lire avant d'écrire le détail. | T4 |
| O3 | Chemin exact du dessin d'après courbe de tons accessible à un composant du runtime pour un dessin additif. | T3 |
| O4 | Où le chemin FXAA applique la courbe de tons, pour y placer les réglages de couleur au même endroit. | T5 |
| O5 | Ce que l'éditeur liste de lui-même des clés de matériau, des réglages de monde et des composants nouveaux (P5). | T1 à T5 |
| O6 | Validation des ADR, avance de `main`, push : à l'auteur, après le plan. | T6 |

## Hors périmètre

- Le facteur de reflet d'environnement par matériau (D6) ; le chemin skinné de `lit-pbr`.
- Le flou d'écran de l'ombre ; l'occlusion du lens flare ; le flou radial ; un point d'extension de post-traitement.
- Tout panneau d'éditeur ; toute valeur réglée pour RacingGame.
- `MGUI` et `NvgSharp` ; l'avance de `main` ; tout push.
