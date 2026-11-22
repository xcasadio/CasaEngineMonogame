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
| D8 | **Approbation conditionnelle du 2026-11-21 : T1 à T6**, avec les tranches F1 à F8 du plan du jeu, à la condition qu'un relecteur frais juge l'enveloppe du plan du jeu prête (sa décision D10). La règle « tout ⚠️ met le chantier en pause » (P11 du plan du jeu) est validée par l'auteur. **Condition tenue le 2026-11-21** (`READY`) : T1 à T6 sont approuvées. |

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
- **Parité réfutée** : si la parité du jeu (commit (a) d'une tranche de son plan) montre qu'une tâche ✅ change une image par défaut, la tâche repasse en ⚠️ avec le constat, et le chantier est en pause (P11 du plan du jeu). La session principale cherche la cause et la rapporte à l'auteur avec sa proposition : une tâche de correction `T<n>b`, relue avant exécution et vérifiée après, ou le retour arrière de la tâche. Rien d'autre n'est entamé avant sa décision.
- **Ne rien inventer** : toute API citée existe dans le dépôt ou vient d'une documentation officielle citée. Sinon ⚠️ Blocked, question dans « Points ouverts », arrêt.
- **Build et tests** avant tout ✅ : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` à 0 erreur ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` (jamais `--no-build`), 0 échec, compte au moins égal à celui de T0 plus les tests ajoutés.
- **Rappels du moteur** : pas d'allocation, de LINQ ni de closure dans les chemins chauds ; tout état GPU modifié est restauré ; le runtime ne dépend pas de l'éditeur ; sérialisation additive (un champ nouveau est optionnel à la lecture et écrit seulement s'il diffère du défaut, comme les champs d'ombre de l'ADR-0102).
- **Lancements** : une démo, l'éditeur ou le jeu ne se lancent qu'un à la fois sur la machine, sous le verrou `D:/development/rgce-run.lock` du plan du jeu (créé avant, supprimé après, erreur comprise), jamais pendant un build.
- **Prérequis** : ceux de la table « Dépendances » du plan du jeu, seule source pour les deux plans ; ce plan ne les répète pas. L'ordre est T0, T1, T2, T3, T4, T5, T6, chaque tâche juste avant la tranche du jeu qui la consomme. Une tâche close en ⚠️ met le chantier en pause (P11 du plan du jeu) ; ce qui n'est pas committé est mis de côté selon la règle « Tranche arrêtée » de ce plan-là.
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

### ✅ T1 — Clé d'ambiant de `lit-pbr`

- Objectif : un matériau `lit-pbr` peut porter son propre ambiant plat (P2).
- Fichiers attendus : `BuiltInMaterialDefinitions.cs`, `MaterialCompiler.cs`, `LitPbrMaterial.cs`, `Content/Shaders/LitPbr.fx`, tests, ADR, page de doc des matériaux.
- Énoncé à vérifier : (a) un matériau sans la clé, ou à (0, 0, 0), se compile, se sérialise et se dessine exactement comme avant ; (b) avec la clé, la part ajoutée vaut `albédo × ambient_color` décodée comme les autres couleurs d'affichage, détail compris, occlusion non appliquée, teinte d'ombre appliquée en `MultiplyLitColor` ; (c) la clé fait l'aller-retour d'un fichier `.material`. La note de la tâche dit si une `ShaderFeature` est ajoutée pour la clé et laquelle : le plan du jeu l'admet dans ses comparaisons d'export.
- Tests : défaut et lecture de la clé ; aller-retour ; écriture de l'uniforme au `Bind` ; couverture du shader sur le modèle de `LightingShaderCoverageTests`.
- Hors périmètre : `skinEffect.fx` ; `lit-diffuse` ; l'ambiant du monde.
- Commit : `feat(materials): give lit-pbr a per-material ambient colour`

#### Détail d'exécution de T1 (écrit le 2026-11-21, avant la tâche)

> Relecture du détail (2026-11-21, `plan-verifier`) : **REVISE**, un P2, traité (`FIX`) : deux tests existants de `PbrShaderCoverageTests` comptent exactement 4 `DecodeColor(` dans `LitPbr.fx` ; le contrat les porte à 5 et interdit ce texte dans les commentaires ajoutés. Remarques intégrées : lieu du test d'aller-retour, lecture d'« albédo », preuve du « comme avant », ce que l'éditeur montre.
>
> Seconde relecture (2026-11-21, relecteur frais) : **REVISE**, un P2, traité (`FIX`) : le sérialiseur des `.material` écrit toute valeur posée, zéro compris ; le détail fixe la lecture de l'énoncé (a) et interdit de toucher au sérialiseur. Remarques intégrées : objet de la démo hors de sa configuration de validation, preuve du décodage, comparaison à la couleur de base réelle, mots interdits dans les commentaires du shader. Une relecture de clôture suit ; un nouveau `REVISE` met la tâche en pause (P11).
>
> Relecture de clôture (2026-11-21, relecteur frais) : **READY**.

Modèle à suivre fichier par fichier : le commit `ce14b7453` (`feat(materials): let a lit-pbr material shadow its emissive`, clé `emissive_shadow_factor`, ADR-0126), qui a ajouté une clé de `lit-pbr` sans permutation de shader. `git show ce14b7453` en donne la forme exacte pour le code, les tests et les documents.

Faits relus le 2026-11-21 dans `CasaEngine/` :
- `Content/Shaders/LitPbr.fx`, fonction `ShadePbr` (`:506-575`) : `linearBaseColor = DecodeColor(baseColor.rgb)` (`:508`), `baseColor` portant déjà la texture de base et le détail (`SamplePbrBaseColor`, `:261-273`) ; l'occlusion ne multiplie que `ambient.Diffuse` et `ambient.Specular` (`ComputePbrAmbient(surface, occlusion)`, `:559`) ; la somme finale est `lightResult.Diffuse * diffuseOpacity + lightResult.Specular + ambient.Diffuse * diffuseOpacity + ambient.Specular + emissive` (`:565-569`), puis `ApplyShadowTint(color, emissive, lightResult.ShadowFactor)` (`:572`), qui laisse l'émissive seule hors de la teinte.
- Le nom d'uniforme `MaterialAmbientColor` existe déjà dans `LitForward.fx:124` et `skinEffect.fx:133`, où il **multiplie** le terme ambiant (`ComputeAmbientTerm(AmbientColor, MaterialAmbientColor)`), et `LitDiffuseMaterial.Bind` l'écrit (`ShaderParameterNames.MaterialAmbientColor`). Un `lit-pbr` sur un maillage skinné est dessiné par `skinEffect.fx` : y écrire `MaterialAmbientColor` depuis `LitPbrMaterial.Bind` changerait son éclairage. **La clé prend donc un uniforme d'un autre nom.**
- `emissive_color` porte les drapeaux `SupportsOverrides | AffectsShaderCompilation` (`BuiltInMaterialDefinitions.cs:323-331`) ; `emissive_shadow_factor` n'en porte aucun (`:332-341`).
- `CasaEngine.Tests/Rendering/LitPbrSampleMaterialTests.cs:70` attend 17 descripteurs ; `LitPbrMaterialDefinitionTests.cs` liste les clés attendues ; l'éditeur construit ses contrôles depuis ces définitions.

Contrat (ce que l'exécutant écrit) :
1. **Définition** (`Framework/Materials/Definitions/BuiltInMaterialDefinitions.cs`, définition `lit-pbr`, juste après `emissive_shadow_factor`) : clé `ambient_color`, `displayName` « Ambient Color », `MaterialPropertyType.Vector3`, groupe `Lighting`, **aucun drapeau** (ni `SupportsOverrides` ni `AffectsShaderCompilation`), défaut `Vector3.Zero`, `editorControlHint: "ColorPicker"`, description en anglais qui dit : couleur d'affichage ; ajoute `base colour × ambient_color` au pixel ; indépendante de l'ambiant du monde et de l'occlusion du matériau ; (0, 0, 0) n'ajoute rien.
2. **Matériau** (`Framework/Materials/Runtime/LitPbrMaterial.cs`) : propriété publique `Vector3 AmbientColor { get; set; }` (défaut zéro) avec sa doc XML (sémantique du point 4, ADR citée) ; `Bind` écrit `shader.SetParameter(ShaderParameterNames.PbrMaterialAmbientColor, AmbientColor)` à côté de `EmissiveShadowFactor`. Si la classe a une méthode de copie ou de clonage qui recopie ses propriétés une à une, la nouvelle y est ajoutée.
3. **Nom et lecture** : `Framework/Rendering/Shaders/ShaderParameterNames.cs` gagne `public const string PbrMaterialAmbientColor = "PbrMaterialAmbientColor";` à côté de `EmissiveShadowFactor` ; `Framework/Materials/Compilation/MaterialCompiler.cs` lit `material.AmbientColor = GetVector3(effectiveValues["ambient_color"], "ambient_color");` à côté de la ligne d'`emissive_shadow_factor`.
4. **Shader** (`Content/Shaders/LitPbr.fx`) : constante `float3 PbrMaterialAmbientColor;` dans le bloc de constantes, sans emplacement réservé, avec sa ligne dans le commentaire d'en-tête (comme `EmissiveShadowFactor`). Dans `ShadePbr`, **après** la somme `float3 color = …` et **avant** `ApplyShadowTint` :
   ```hlsl
   if (dot(PbrMaterialAmbientColor, float3(1.0f, 1.0f, 1.0f)) > 0.0f)
   {
       color += linearBaseColor * DecodeColor(PbrMaterialAmbientColor) * diffuseOpacity;
   }
   ```
   avec un commentaire qui dit : ambiant plat du matériau (ADR de la tâche) ; multiplie la couleur de base décodée, détail compris, **quel que soit le métal** (c'est l'ambiant d'un matériau d'avant le PBR, pas un terme physique) ; n'est pas multiplié par l'occlusion ; reçoit la teinte d'ombre de `MultiplyLitColor` puisqu'il est ajouté avant `ApplyShadowTint` ; en mode d'ombre par défaut il n'est pas ombré ; à (0, 0, 0) rien ne s'exécute. Aucune autre ligne du shader ne change ; `skinEffect.fx` et `LitForward.fx` ne sont pas touchés. **Aucun commentaire ajouté au shader ne contient le texte `DecodeColor(`** (des tests comptent ses occurrences), ni `DiffuseColor`, `SpecularColor` ou `SpecularPower` (`PbrShaderCoverageTests.cs:452-454` les interdit dans le corps de `ShadePbr`).
5. **Aucune `ShaderFeature`** nouvelle, aucune permutation, aucun changement de `RenderFeatureResolver`.
6. **Sérialisation : aucun changement.** `Framework/Materials/Serialization/MaterialAssetJsonSerializer.cs` et `Framework/Materials/Runtime/MaterialAsset.cs` ne sont pas touchés. Dans le format `.material`, toute valeur posée est écrite, zéro compris (`MaterialAssetJsonSerializer.cs:34-43`, `MaterialAsset.cs:105-116`) ; la règle « écrit seulement s'il diffère du défaut » de ce plan y veut donc dire : **un matériau qui ne pose pas la clé n'écrit rien**. Lecture de l'énoncé (a) : « se sérialise exactement comme avant » vaut pour le matériau **sans** la clé ; un (0, 0, 0) posé explicitement est écrit comme toute autre clé (comme `emissive_shadow_factor`) ; les deux **se compilent et se dessinent** comme avant.

Tests (dans `CasaEngine.Tests/Rendering/`, sur le modèle des tests du commit `ce14b7453`) :
- `LitPbrMaterialDefinitionTests` : `ambient_color` dans `ExpectedKeys` ; un test de la clé (type, groupe, défaut zéro, aucun drapeau, pas d'alias) ; un test d'aller-retour d'un fichier `.material` sur le modèle de `MaterialFile_WithTheEmissiveShadowKey_RoundTrips_AndWithoutItReadsZero` (`:383-419`), en trois cas : sans la clé, le fichier n'a aucun nœud `ambient_color` et `AmbientColor` est nul ; avec une valeur, elle fait l'aller-retour ; avec (0, 0, 0) posé explicitement, le nœud est écrit, `AmbientColor` est nul à la compilation et les `Features` du matériau valent `ShaderFeature.None`.
- `LitPbrSampleMaterialTests` : 18 descripteurs (`:70`) ; une ligne `InlineData("ambient_color", "Emission", "ColorPicker")` (l'éditeur range la clé dans sa section « Emission », `MaterialDefinitionEditorRegistry.cs:119-124`, et la montre par un sélecteur de couleur : c'est la réponse à P5 pour cette tâche, à écrire dans la note).
- `LitPbrMaterialTests` : défaut de la propriété ; `Bind` écrit `PbrMaterialAmbientColor`.
- `PbrShaderCoverageTests` : **les deux assertions existantes `Assert.Equal(4, CountOccurrences(source, "DecodeColor("))` (`:443`, test `LitPbrEffect_DecodesTheMaterialColoursOnceInsideShadePbrNeverInTheLightSlots`, et `:599`, test `LitPbrEffect_NeverReadsTheIblThroughACubeLevelNorDecodesAnIblSample`) passent à 5**, et leurs commentaires nomment trois décodages dans `ShadePbr` (couleur de base, émissive, ambiant du matériau) plus les deux cubes de sonde. Test nouveau : `LitPbr.fx` déclare `float3 PbrMaterialAmbientColor`, contient le garde `dot(PbrMaterialAmbientColor`, le corps de `ShadePbr` contient `DecodeColor(PbrMaterialAmbientColor)`, le terme lit `linearBaseColor` et `diffuseOpacity`, il est placé après `+ emissive;` et avant `ApplyShadowTint(` ; `skinEffect.fx` et `LitForward.fx` ne contiennent pas `PbrMaterialAmbientColor`.
- Nouveau `LitPbrMaterialAmbientGpuTests`, collection `GpuDeviceCollection`, sur le montage de `LitPbrEmissiveShadowGpuTests` (un pixel, cible flottante, ambiant du monde nul, pas d'IBL, lumière noire) : (1) clé à zéro : pixel identique bit pour bit à celui du même matériau dont la propriété n'a pas été touchée (contrôle de non-régression du montage : `Bind` écrit toujours l'uniforme, donc la preuve du « comme avant » repose sur le garde du shader et sur la parité du jeu en F1, ce que la note de la tâche dit) ; (2) base grise posée par `Color`, ambiant (1 ; 1 ; 1), pipeline non linéaire : le pixel vaut la base, comparée à `BaseColor.ToVector4()` et non à une constante ; ambiant (0,5 ; 0,25 ; 0) : base × ambiant canal par canal ; (3) texture d'occlusion noire et `occlusion_strength` 1 : le terme reste entier ; (4) `MultiplyLitColor`, pixel en pleine ombre : le terme est multiplié par la teinte ; mode par défaut, pleine ombre : le terme reste entier ; (5) base métallique (métal 1) : le terme reste `base × ambiant`.

Documents : ADR `Proposed` au premier numéro libre (0146 aujourd'hui), en anglais, avec le skill `adr` : contexte (RacingGame d'origine : ambiant par matériau), décision (points 1 à 5), la lecture d'« albédo » retenue, dite en toutes lettres (le terme multiplie la couleur de base décodée, détail compris, quel que soit le métal, et non la part diffuse du modèle physique), limites (chemin skinné non couvert : un `lit-pbr` skinné ignore la clé ; terme non physique ; non ombré en mode d'ombre par défaut), source (ce plan, D1) ; index `docs/decisions/README.md` ; `docs/engine/pbr-rendering.md` (ligne de la table des clés et un paragraphe) ; `docs/engine/materials-workflow.md` si la liste des clés y figure.

Démo (P7) : `CasaEngine.Demos/Demos/PbrMaterialDemo.cs` reçoit un objet de plus dont le matériau porte `ambient_color`, placé de façon qu'une de ses faces soit à l'opposé de la lumière ; le texte d'aide de la démo le nomme. L'objet n'est **pas** ajouté dans la configuration de validation de la démo (`CASAENGINE_PBR_DEMO_VALIDATION=1`), dont la capture et les pixels de mesure servent de référence à d'autres plans (`PbrMaterialDemo.cs:40-41`, `:272`) : il suit la règle de la rangée vernie. Lancée une fois, sous le verrou `D:/development/rgce-run.lock`, par la session principale après le retour de l'exécutant.

Critères de fin : `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` à 0 erreur ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` (jamais `--no-build`) à 0 échec, compte au moins égal à 8314 plus les tests ajoutés ; `git status` ne montre que les fichiers de la tâche ; aucun fichier de `MGUI` ni de `NvgSharp`.

Arrêts : un test existant, hors les deux assertions nommées plus haut, échoue pour une raison que la tâche n'explique pas ; le shader ne compile plus (limites du profil) ; le garde ne peut pas s'écrire sans changer une autre ligne de `ShadePbr` ; la clé demande une permutation de shader.

Retour arrière : `git revert` du commit de la tâche (règle « Retour arrière »).

> Validation (2026-11-21). Implémentée par un `executor` sur ce détail, diff relu par la session principale. Statut 🧪 jusqu'à la vérification indépendante.
> - Code : clé `ambient_color` (`BuiltInMaterialDefinitions.cs`, après `emissive_shadow_factor`, `Vector3`, groupe `Lighting`, aucun drapeau, défaut zéro, `ColorPicker`) ; propriété `LitPbrMaterial.AmbientColor` et écriture de `PbrMaterialAmbientColor` au `Bind` ; lecture dans `MaterialCompiler.cs` ; nom dans `ShaderParameterNames.cs` ; `LitPbr.fx` : constante `float3 PbrMaterialAmbientColor;` sans emplacement, et dans `ShadePbr`, après la somme et avant `ApplyShadowTint`, `if (dot(PbrMaterialAmbientColor, float3(1.0f, 1.0f, 1.0f)) > 0.0f) { color += linearBaseColor * DecodeColor(PbrMaterialAmbientColor) * diffuseOpacity; }`. **Aucune `ShaderFeature` n'est ajoutée**, aucune permutation ; `skinEffect.fx`, `LitForward.fx`, le sérialiseur des `.material` et `RenderFeatureResolver` ne sont pas touchés.
> - Builds : `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` à 0 erreur. Tests, sous le verrou de lancement : **8324 réussis, 0 échec, 0 ignoré** (8314 au départ ; 10 de plus : définition, aller-retour en trois cas, couverture du shader, 6 cas GPU, 1 cas de l'éditeur). Les deux assertions de `PbrShaderCoverageTests` sur `DecodeColor(` sont passées de 4 à 5.
> - Valeurs lues par les cas GPU : ambiant (1 ; 1 ; 1) sur base 128 : 0,50195 ; `MultiplyLitColor` en pleine ombre : 0,1255 / 0,1305 / 0,1355 (base × teinte 0,25 / 0,26 / 0,27) ; mode d'ombre par défaut en pleine ombre : 0,5020 (non ombré) ; occlusion noire : 0,5020 (non appliquée) ; pipeline linéaire : 0,04776 (base et ambiant décodés) ; métal 1 : base × ambiant.
> - Preuve du « comme avant » : `Bind` écrit toujours l'uniforme, donc le cas GPU « clé à zéro » ne la porte pas seul ; elle repose sur le garde du shader et sur la parité du jeu, tranche F1 de son plan.
> - Éditeur (P5) : la clé apparaît d'elle-même dans la section « Emission » du panneau de matériau, avec un sélecteur de couleur (`LitPbrSampleMaterialTests`, 18 descripteurs).
> - Documents : ADR-0146 `Proposed` (« A lit-pbr material can carry its own flat ambient colour »), qui dit la lecture d'« albédo » retenue et les limites ; index des ADR ; `docs/engine/pbr-rendering.md` ; `docs/engine/materials-workflow.md`.
> - Démo (P7) : `PbrMaterialDemo` reçoit une sphère grise d'ambiant (0,45 ; 0,25 ; 0,1), absente de la configuration de validation sauf `CASAENGINE_PBR_DEMO_AMBIENT=1`. Lancée une fois sous verrou (`CASAENGINE_START_DEMO="PBR material demo"`), capture `artifacts/render-fidelity/t1/pbr-demo-ambient.png` du worktree du jeu : sa face à l'opposé de la lumière est brun orangé là où les sphères voisines sont sombres.
> - Relevé sans suite : la variable `CASAENGINE_PBR_DEMO_AMBIENT` n'est pas listée dans `docs/engine/demos-check-notes.md` (elle l'est dans `pbr-rendering.md` et la doc de la démo).
>
> Vérification indépendante du commit `78ed78a9d` (2026-11-21, `verifier` frais) : **REFUTED** sur un point, tout le reste confirmé (compilation, sérialisation, (b), (c), aucune `ShaderFeature`, fichiers interdits intacts, chemin skinné inchangé, 8324 tests).
> - Constat (P2, introduit par le commit, reproduit) : en mode `MultiplyLitColor`, sur un pixel ombré dont l'émissive n'est pas nulle, un matériau **sans** la clé ne se dessinait plus comme avant au dernier bit (écart maximal 4,8e-7 en flottant, un à quatre pixels sur huit bits pour 600 jeux de paramètres). Cause lue dans le code généré : le garde placé **entre** la somme et `ApplyShadowTint` empêchait le compilateur de réduire `(somme + émissive) - émissive` à la somme, comme il le faisait avant. C'est le cas que la règle « sans effet par défaut, par construction » veut exclure ; les tests de la tâche ne pouvaient pas le voir (ils comparent le shader nouveau à lui-même).
> - Correction (passe 1 sur 2 du budget, faite par la session principale) : le terme est ajouté **après** `ApplyShadowTint`, et il est multiplié explicitement par `ComputeShadowTint(lightResult.ShadowFactor)` en `MultiplyLitColor`, ce qui donne le même produit. Le point 4 du contrat ci-dessus (« après la somme et avant `ApplyShadowTint` ») est remplacé par ce placement ; la sémantique de l'énoncé (b) ne change pas. Fichiers : `LitPbr.fx`, `PbrShaderCoverageTests.cs` (le test exige maintenant que rien, ni garde ni lecture de la clé, ne s'intercale entre la somme et la teinte), et l'ADR-0146, encore `Proposed` et jamais soumise, dont les deux phrases sur le placement sont corrigées dans la même tâche.
> - Recontrôle du constat d'origine, avec le montage du vérificateur (`artifacts/render-fidelity/t1/verify/harness`, shader d'avant le commit contre shader corrigé, 600 jeux de paramètres, trois techniques, deux passes, sous verrou) : **0 différence en flottant dans les six configurations**, dont `MultiplyLitColor` ombré avec émissive (`artifacts/render-fidelity/t1/fix/harness-run1.txt`, `harness-run2.txt`).
> - Builds à 0 erreur ; tests : 8324 réussis, 0 échec au second lancement et à un troisième limité à la classe en cause. Au premier lancement, **un** test a échoué, `OpenAlCallbackDeviceLossTests.After_the_device_is_lost_game_commands_beyond_the_ring_capacity_do_not_wait_and_the_backend_stays_available` (« A game command waited 11,88 ms », borne de 5 ms d'horloge réelle, `:108`, `:146`) : aucun fichier audio n'est dans le diff de la tâche, et ce test avait passé aux trois lancements complets précédents du jour. Test sensible à la charge de la machine, relevé pour l'auteur (O7).
>
> Contre-vérification du correctif `9b9b5e60e` (2026-11-21, `verifier` frais) : **CONFIRMED** sur les quatre points, aucun constat P0 à P2.
> - Il a recompilé lui-même le shader aux trois commits (empreintes égales à celles des passes précédentes) et élargi la comparaison de pixels : six techniques, textures de base, de détail, de métal et rugosité, d'occlusion, d'émissive et de normale, IBL et sondes, jusqu'à trois lumières directionnelles, deux ponctuelles et deux spots, vernis, deux pipelines, `ReceiveShadows` 0 ou 1, filtres d'ombre. Shader d'avant la tâche contre shader corrigé, clé à zéro, 600 scènes : **0 différence en flottant**, dont 98 scènes dans le cas du constat d'origine (`artifacts/render-fidelity/t1/verify2/harness-run1.txt`).
> - Sémantique : avec la clé non nulle, le shader corrigé donne le produit du shader d'avant le correctif à l'arrondi près (écart relatif maximal 5,8e-6).
> - Builds à 0 erreur ; `dotnet test` : 8324 réussis, 0 échec, 0 ignoré. Le nouveau test de couverture échouerait bien sur le shader fautif (cinq contrôles).
> - Avis non bloquants, reportés : (A1, P4) dans son propre montage, une partie des pixels restent à zéro, ce qui réduit la couverture réelle de sa comparaison à environ 1,07 million de pixels ; non levé, le montage étant soumis au verrou de lancement. (A2, P4) la garde du test de couverture est textuelle : une copie de la clé dans une variable avant la somme lui échapperait. La preuve de fond reste la parité du jeu (F1 de son plan).
> - Portée de la preuve : un GPU, un pilote, DesktopGL.

### ✅ T2 — Motif par pixel du filtre d'ombre (close sans rien appliquer)

- Objectif : un réglage `ShadowSettings` (proposé : `FilterRotation`, clé `filter_rotation`, défaut coupé) fait tourner le disque de lectures à chaque pixel, pour les trois nombres de lectures.
- Fichiers attendus : `ShadowSettings.cs`, le liant des uniformes d'ombre (`ForwardLightBinder.cs`), `ShaderParameterNames.cs`, `Content/Shaders/Lighting.fxh` et la déclaration de l'uniforme nouveau dans les trois shaders qui l'incluent (`LitForward.fx`, `LitPbr.fx`, `skinEffect.fx`, P9), tests, ADR (P3), page de doc des ombres.
- Énoncé à vérifier : (a) coupé, le shader lit les mêmes points qu'aujourd'hui ; (b) actif, l'angle dépend du pixel et de lui seul (deux trames identiques donnent la même image : le banc du jeu reste déterministe) ; (c) aller-retour du réglage, écrit seulement s'il diffère du défaut.
- Tests : `ShadowSettingsTests` étendus ; couverture du shader ; le fichier d'un monde existant inchangé à l'enregistrement.
- Hors périmètre : flou d'écran ; comparaison matérielle ou bilinéaire ; bruit temporel.
- Commit : `feat(shadows): rotate the shadow filter per pixel on request`

> **Close sans rien appliquer (décision de l'auteur du 2026-11-22).** Le détail de la tâche avait été écrit et relu (un `REVISE` : des tests de couverture de texte non nommés) ; deux essais faits avant de le réviser ont changé la question, et l'auteur a tranché : la tâche n'est pas faite, aucun code du moteur n'est touché, aucune ADR n'est écrite (l'ADR-0127 et l'ADR-0102 restent telles quelles : la rotation par pixel reste hors périmètre).
>
> Essais du 2026-11-21, sur des copies des shaders et sur un build temporaire jamais committé (`artifacts/render-fidelity/t2/` du worktree du jeu : `facts/`, `spike/`, `probe-single/`, `probe-on/`, `probe-on-zoom.jpg`) ; les shaders du moteur ont été remis à l'identique (`git status` : le plan seul) et le jeu reconstruit :
> - **Compilation.** Le moteur se compile pour `DesktopGL` : profil `OpenGL`, shaders de pixel en `ps_3_0`. `LitPbr.fx` y tient aujourd'hui dans 182 des 224 registres de constantes (68 constantes littérales et 114 uniformes), et ses 112 lectures de la carte d'ombre (64, 32, 12 et 4) sont toutes exécutées à chaque pixel : le compilateur aplatit les branches du filtre. La position du pixel se lit sur les deux profils (`VPOS` en `ps_3_0`, traduit en `gl_FragCoord` ; membre `SV_Position` en `ps_5_0`).
> - **La forme que demande la règle « sans effet par défaut, par construction » ne compile pas.** Garder le code actuel et lui ajouter, derrière un garde, une copie tournée des trois disques dépasse la limite : `error X4507: maximum ps_3_0 constant register index (224) exceeded`. Forcer un vrai branchement (`[branch]`) est refusé : `error X3528: can't force branch with gradients on non-inputs` (les lectures d'ombre sont des `tex2D` sur ce profil).
> - **Seule une forme à chemin unique compile** : chaque lecture devient `shadowUv + o.x * axeX + o.y * axeY`, les deux axes valant `(rx, 0)` et `(0, ry)` quand la rotation est coupée (69 constantes, 112 lectures). Le « comme avant » n'y tient plus à un garde mais à l'arithmétique. Mesuré dans le jeu sur un build temporaire, rotation coupée : **les 15 vues et les 3 vues de tunnel en `linear` et les 15 vues en `legacy` sont identiques octet pour octet à la référence**.
> - **Rotation active, le gain dans le jeu est nul à la mesure.** RacingGameCasaEngine filtre déjà ses ombres sur 64 lectures (ADR-0127). Deux rejeux identiques entre eux ; 12 vues sur 15 et les 3 vues de tunnel changent, de 1,09 niveau en moyenne sur les pixels touchés ; écart moyen à l'original 14,131 -> 14,130 ; moucheture de la paroi d'`Expert-tunnel` 0,426 % -> 0,429 % (original 0,363 %). Sur la planche agrandie trois fois (`probe-on-zoom.jpg`), la pénombre n'a pas de paliers visibles avant, et après elle porte un grain fin à peine visible.
>
> À retenir pour une tâche future du moteur : les shaders éclairés sont proches de la limite de constantes de `ps_3_0` (point ouvert O8).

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
| O7 | `OpenAlCallbackDeviceLossTests.After_the_device_is_lost_…` borne un appel à 5 ms d'horloge réelle et a échoué une fois sur cinq lancements complets du 2026-11-21 (11,88 ms), sans lien avec ce plan. À l'auteur : élargir la borne ou la rendre indépendante de la charge. | hors plan |
| O8 | Limite de `ps_3_0` : `LitPbr.fx` tient dans 182 des 224 registres de constantes du profil `OpenGL`, et ses 112 lectures de la carte d'ombre s'exécutent à chaque pixel quel que soit le réglage (branches aplaties). Relevé par les essais de T2 ; toute évolution qui ajoute des constantes aux shaders éclairés (T4 en particulier) doit compiler sur ce profil avant d'être écrite en détail. | T4, rapport de fin |

## Hors périmètre

- Le facteur de reflet d'environnement par matériau (D6) ; le chemin skinné de `lit-pbr`.
- Le flou d'écran de l'ombre ; l'occlusion du lens flare ; le flou radial ; un point d'extension de post-traitement.
- Tout panneau d'éditeur ; toute valeur réglée pour RacingGame.
- `MGUI` et `NvgSharp` ; l'avance de `main` ; tout push.
