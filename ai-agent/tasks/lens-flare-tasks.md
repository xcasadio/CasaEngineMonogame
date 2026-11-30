# Plan agent IA — Composant de lens flare (T3 sur le contrat du cycle de vie)

Reprise de la tâche T3 de [render-fidelity-tasks.md](render-fidelity-tasks.md) (détail du 2026-11-22, relu READY puis mis en attente de l'audit du cycle de vie des composants), réécrite contre le contrat de [entity-component-lifecycle.md](../../docs/engine/entity-component-lifecycle.md) (ADR-0180 à ADR-0182). Le jeu consomme ce composant dans sa tranche F5, plan `ai-agent/tasks/rgce-lens-flare-tasks.md` du dépôt du jeu.
Les décisions D1 → D6 ci-dessous ont été arbitrées avec l'auteur le 2026-11-22 et le 2026-11-30 : **ce plan les applique, il ne les rediscute pas**.

Ce fichier doit être mis à jour pendant le travail : l'icône au début de chaque tâche indique son statut courant.

## Objectif

Le moteur sait dessiner un lens flare : un `LensFlareComponent` (liste d'éléments en données, source fixe ou relative à la caméra) que dessine un `LensFlareRendererComponent` en sprites additifs, après la courbe de tons et avant l'interface, sans occlusion. Le composant s'inscrit auprès du rendu par la paire `OnEnable` / `OnDisable` du contrat. Sérialisation, tests, ADR, page de doc et démo.

Hors périmètre : occlusion par la profondeur (D3 du plan de fidélité) ; flare calculé depuis les pixels brillants ; panneau d'éditeur propre ; lissage de l'intensité dans le temps ; tout changement de `RenderPipeline.cs`, `DefaultViewPipeline.cs` ou d'un shader.

## État vérifié du dépôt (2026-11-30)

Base : **`66f47ef97`** (« fix(video): stop a video sprite's sound when the component is disabled »), tête de `chantier/component-lifecycle` dans le dépôt du sous-module du worktree de l'audit (`D:/development/repo/RacingGame/.git/worktrees/modest-elbakyan-6eaef4/modules/CasaEngine`), vérifiée CONFIRMED par la session de l'audit le 2026-11-30 ; deux commits sur la fusion `f3257d3dc` : `c96f28163` (documents seuls : plan archivé, ADR-0173, `docs/engine/video.md`) et `66f47ef97` (le son d'une vidéo désactivée est coupé : `VideoSpriteComponent.cs`, `MdecVideoPlayer.cs`, tests vidéo dont `WorldVideoHarness.cs`, `docs/engine/video.md`) ; hors de ces fichiers vidéo, aucun code ne change depuis `f3257d3dc` (« merge: integrate origin/main 160c8566c into the component life cycle work »), dont les parents sont `fb5dd242f` (ADR du cycle de vie renumérotées 0157-0169 → 0173-0185) et `160c8566c` (`origin/main`). La note de l'audit dit que T3 part de la tête de la branche, `66f47ef97`. Chemins ci-dessous relatifs à la racine du dépôt du moteur ; lignes relevées par `git grep -n … f3257d3dc`, inchangées en `66f47ef97` hors des fichiers vidéo (`VideoSpriteComponent.cs` : `OnEnable` `:222`, `OnDisable` `:246` ; `WorldVideoHarness.cs:21` inchangée).

- **Contrat** : `EntityComponent.IsActiveInWorld` (`CasaEngine/Framework/Scene/Entities/Components/EntityComponent.cs:68`), `protected virtual void OnEnable()` (`:75`), `OnDisable()` (`:84`), seul point de bascule `SetActiveInWorld` (`:93`), `OnVisibilityChanged(bool)` (`:232`). `Entity.IsVisibleInHierarchy` tenu pour toute la chaîne des parents (`Entity.cs:220`, recalcul `:578-583`), `Entity.IsActiveInWorld` (`:228`), bascule `:586-633`. `Entity.Draw` sort si l'entité n'est pas active ou pas visible dans la hiérarchie (`Entity.cs:1193-1195`). ADR-0180 (contrat), ADR-0181 (inactif ni mis à jour ni dessiné), ADR-0182 (inscription dans `OnEnable`/`OnDisable`), toutes `Proposed`. Garanties détaillées : note `conclusion-pour-T3.md` de l'audit (dossier de notes partagé), recopiées en D2.
- **Exemple de réaction à la paire** : `VideoSpriteComponent` arrête et reprend sa lecture dans `OnDisable` / `OnEnable` (`CasaEngine/Framework/Scene/Entities/Components/VideoSpriteComponent.cs:27-29`, `:222-232`) ; il ne s'inscrit auprès d'aucun système : l'inscription d'un composant auprès d'un rendu par la paire est nouvelle ici, sur la règle d'ADR-0182.
- **Moment du dessin** : `IPostTonemapRenderer` (`CasaEngine/Framework/Rendering/IPostTonemapRenderer.cs:10`), vidé après la courbe de tons et avant l'interface en `LinearHdr` (`RenderPipeline.cs:1147-1162`) ; en `Legacy`, vidé dans la boucle normale des rendus. Modèle : `Renderer2DComponent` (`CasaEngine/Framework/Application/Components/Renderer2DComponent.cs:12`, `Flush` `:110`, `FlushPostTonemap` `:119`).
- **Vue rendue** : `RenderPipeline.BeforeViewRender` (`RenderPipeline.cs:158`, appelé `:550` avant le pipeline de la vue), affecté au seul rendu de débogage de la physique (`CasaEngine/Framework/Application/CasaEngineGame.cs:460`). Liste des rendus : `CasaEngineGame.cs:451-459` (`ParticleRendererComponent` `:456`, `Renderer2DComponent` `:458`).
- **`World.Draw`** (`World.cs:1210`) trie les entités par leur boîte dans le champ de la caméra : un flare relatif à la caméra n'y passerait presque jamais (raison de l'inscription, P1 de la première relecture de T3).
- **Textures** : `ParticleRendererComponent` (`CasaEngine/Framework/Application/Components/ParticleRendererComponent.cs`) acquiert un asset `Texture` (`CasaEngine/Framework/Assets/Textures/Texture.cs`, fichier `.texture` qui nomme son image et son échantillonneur) par identifiant, le charge et lit `.Resource` ; poignée gardée par identifiant, rendue dans `Dispose`.
- **Sérialisation** : `EditorEntityJsonSerializer.SaveComponentCore` (`CasaEngine.EditorServices/EditorEntityJsonSerializer.cs:225`), cas `SceneComponent` générique `:309-310` (un cas plus précis doit venir avant). `[SerializedProperty]` n'accepte pas de liste (`CasaEngine/Core/Serialization/SerializedProperties.cs:43-47`, `GetMembers` lève sur un autre type `:151-154`) : la liste des éléments s'écrit dans un cas propre et se lit dans `Load(JObject)`.
- **Montage de test** : `CasaEngine.Tests/Video/WorldVideoHarness.cs:21` (un vrai `World` dont les entités passent par l'entrée et la paire du contrat ; `VideoSpriteComponent` y réagit à `OnEnable` / `OnDisable`).
- Premier numéro d'ADR libre sur cette base : **0186** (`docs/decisions/` va jusqu'à 0185).
- Nombre de tests de référence : relevé en L0 (l'audit en compte 9284 avant l'intégration de `160c8566c`, `origin/main` 9100 de son côté).

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | **Composant de moteur sur le modèle du lens flare de Unity** (liste d'éléments en données, dessin additif), **sans occlusion** comme l'original (D3 du plan de fidélité, 2026-11-21). |
| D2 | **Inscription auprès du rendu par la paire du contrat** (réponse de l'auteur du 2026-11-30 à la question O9 : « Oui, OnEnable/OnDisable ») : le composant s'inscrit dans `OnEnable`, se retire dans `OnDisable` ; au vidage, le rendu dessine les inscrits dont le monde est celui de la vue et dont l'entité est visible dans la hiérarchie (`Owner.IsVisibleInHierarchy`, une lecture) ; **plus d'élagage, plus de remontée de la chaîne des parents, plus d'inscription idempotente**. Cela remplace la décision « inscription corrigée » du 2026-11-22. |
| D3 | **Base du moteur** : la branche de l'audit intégrée à `origin/main` `160c8566c` par la session de l'audit (réponse de l'auteur du 2026-11-30 : « Intégrer, par l'audit »), soit sa tête vérifiée **`66f47ef97`** (fusion `f3257d3dc`, plus une correction de documents et une correction du son des vidéos). |
| D4 | **ADR du contrat citées `Proposed`** (réponse de l'auteur du 2026-11-30 : « S'appuyer dessus, Proposed ») : l'ADR de T3 cite ADR-0180 et ADR-0182 pour le point d'inscription, sans règle propre. |
| D5 | **Mode AUTO** après approbation de ce plan (réponse de l'auteur du 2026-11-30), arrêt sur tout ⚠️. |
| D6 | **Rien n'est poussé**, `main` n'est pas avancé : fusion et push reviennent à l'auteur. |

## Points à valider par l'auteur

| Réf | Proposition |
|---|---|
| P1 | **Identifiant de texture d'un élément = asset `Texture`** (fichier `.texture`, comme `ParticleRendererComponent`, `ScrollingLayerComponent`, `Sprite`), pas l'image brute. Le rendu dessine toujours en `SamplerState.LinearClamp` (l'échantillonneur par défaut du `SpriteBatch` de l'original) : l'échantillonneur porté par l'asset n'est pas utilisé, ce que l'ADR écrit. Le jeu crée sept assets `Texture.<élément>` (tranche G3 de son plan). |
| P2 | **Démo** `LensFlareDemo` dans `CasaEngine.Demos` (déjà P7 du plan de fidélité), lancée une fois par la session principale sous le verrou, avec capture. |

## Règles d'exécution pour l'agent

- **Clone de travail** : le clone du sous-module `CasaEngine` du worktree du jeu `.claude/worktrees/rgce-render-fidelity-bffbce` (aujourd'hui sur `chantier/render-fidelity` `1dc1d3ca0`, sous-modules `MGUI` et `NvgSharp` initialisés). La branche de l'audit y est récupérée par la commande de L0, étape 1.
- **Branche dédiée `chantier/lens-flare`**, créée depuis `66f47ef97` (D3) dans ce clone. Elle y est extraite (HEAD symbolique `refs/heads/chantier/lens-flare`) avant chaque tâche de ce plan, contrôlé au début de chaque tâche à partir de L1 : `git -C CasaEngine symbolic-ref HEAD` = `refs/heads/chantier/lens-flare`, sinon ⚠️. Le jeu ne la change pas : ses tranches ne lancent pas `git submodule update` et ne font que lire le commit extrait (G0, G1, G2 de son plan). Ne jamais committer sur `main`. Branche recopiée dans le dépôt du moteur du checkout principal par `git fetch` après chaque commit.
- **Ordre, jeu compris** (le même que celui du plan du jeu) : L0 ; G0, G1 (jeu) ; L1 ; L2 ; L3 ; puis G2 à G6 (jeu). Chaque tâche porte ses prérequis.
- **Retour arrière** : rien n'est poussé. Avant le commit de L2, une tâche réfutée se défait par `git revert` de son commit. Après L2, un retour arrière de L1 défait **L3, L2 puis L1, dans cet ordre** (`git revert` de chacun ; L2 contient la démo qui utilise le composant), puis `dotnet build CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` à 0 erreur et `dotnet test` sous le verrou à N0 ; l'ADR-0186 reçoit une ligne « not applied » ; les tâches repassent en ⚠️ avec leur note. État de départ à restaurer si le chantier est abandonné : `git -C CasaEngine switch chantier/render-fidelity` (`1dc1d3ca0`) ; la branche locale `chantier/lens-flare` n'est supprimée que sur demande de l'auteur.
- **Parité réfutée** : si G2 du jeu (le jeu sur la tête de cette branche, sans composant de flare) n'est pas identique à G1, L1 repasse en ⚠️, le chantier s'arrête, et l'auteur choisit entre une tâche de correction relue avant exécution et le retour arrière (L3, L2, L1, règle « Retour arrière »).
- **Une seule tâche à la fois.** `⏳` → `🚧` avant de commencer ; à la fin, validation, icône `✅`, `🧪` ou `⚠️`, courte note sous la tâche, **un commit dédié** qui inclut la mise à jour de ce fichier.
- **Un commit par tâche**, atomique et compilable, message en anglais `type(area): summary`, terminé par `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- **Ne jamais pousser** (D6).
- **Ne rien inventer** : sinon ⚠️, question dans « Points ouverts », arrêt.
- **Build** `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` à 0 erreur ; **tests** `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` (jamais `--no-build`) **sous le verrou `D:/development/rgce-run.lock`**, comme tout lancement de démo.
- Aucun fichier de `MGUI` ni de `NvgSharp`, aucune commande git dans ces dossiers. `git add` fichier par fichier.
- Rappel moteur : pas d'allocation, de LINQ ni de closure dans les chemins chauds (vidage, mise en page) ; restaurer tout état GPU modifié ; le runtime ne dépend pas de l'éditeur ; sérialisation additive.
- Langue : ce plan en français ; code, commits, docs et ADR en anglais.

## Légende des statuts

- ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked (définitions du modèle `ai-agent/plan-template.md`).

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln` et `dotnet build CasaEngine.Editor.MonoGame.sln` : 0 erreur.
- `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` : 0 échec, compte = N0 de L0 plus les tests ajoutés ; un échec isolé du test audio connu (O7 du plan de fidélité) se relance une fois et se signale.
- Démo `LensFlareDemo` lancée et capturée ; cycle des démos existant sans nouvel avertissement.
- Vérification indépendante (`verifier` frais) : CONFIRMED.

---

## Phase L — Lens flare

### ✅ L0 — Branche, plan et référence des tests

- Prérequis : approbation de ce plan et du plan du jeu par l'auteur.
- Objectif : la branche existe, ce plan y est committé, le nombre de tests de la base est connu.
- Fichiers : `ai-agent/tasks/lens-flare-tasks.md` (ce plan), `ai-agent/README.md` (ligne d'index), `ai-agent/tasks/render-fidelity-tasks.md` (en tête de T3 : « détail remplacé par `lens-flare-tasks.md` », sans réécrire l'historique).
- Étapes :
  1. `git -C CasaEngine fetch D:/development/repo/RacingGame/.git/worktrees/modest-elbakyan-6eaef4/modules/CasaEngine chantier/component-lifecycle:chantier/component-lifecycle` (commande de la note de l'audit). Contrôles : `git rev-parse chantier/component-lifecycle` = `66f47ef97…` ; `git merge-base --is-ancestor f3257d3dc 66f47ef97` vrai ; `git diff --stat f3257d3dc 66f47ef97` ne touche que des documents (`ai-agent/`, `docs/`) et les fichiers vidéo nommés dans l'état vérifié ; si la tête a encore avancé, ou si un autre fichier apparaît : ⚠️ et question.
  2. Arbre du clone propre, puis `git -C CasaEngine switch -c chantier/lens-flare 66f47ef97`.
  3. `dotnet test` sous le verrou : N0 et la liste des noms, gardés dans `artifacts/lens-flare/l0/` du worktree du jeu.
- Validation : arbre propre hors des trois fichiers ; N0 relevé, 0 échec (ou l'échec audio connu, relancé) ; `git diff --stat 66f47ef97 HEAD` ne montre que les trois fichiers de `ai-agent/`. **Ce commit, documents seuls, est celui que le pointeur du jeu désigne en G1.**
- Commit : `docs(ai-agent): plan the lens flare component on the component life cycle contract`
- **Note de validation (2026-11-30)** : branche de l'audit récupérée, `chantier/component-lifecycle` = `66f47ef9736829a57cf577acd67a7fb4b253b6da` ; `f3257d3dc` en est l'ancêtre ; `git diff --name-only f3257d3dc 66f47ef97` : 8 fichiers, tous vidéo ou documents (`VideoSpriteComponent.cs`, `MdecVideoPlayer.cs`, `VideoSpriteComponentLifecycleGpuTests.cs`, `WorldVideoHarness.cs`, `WorldVideoTestFiles.cs`, plan archivé du cycle de vie, ADR-0173, `docs/engine/video.md`). `chantier/lens-flare` créée sur `66f47ef97` ; sous-modules `MGUI` `2f9773d05` et `NvgSharp` `9c0da031d` inchangés. Builds `CasaEngine.MonoGame.sln` et `CasaEngine.Editor.MonoGame.sln` : 0 erreur. **N0 = 9684 tests, 0 échec** (`dotnet test` sous le verrou, 1 min 29 s) ; résultats et liste des noms (9678 distincts : quelques cas de théories portent le même nom) dans `artifacts/lens-flare/l0/` du worktree du jeu.

### ⏳ L1 — Composant, mise en page, rendu, sérialisation, tests

- Prérequis : L0 ✅ ; **G1 du plan du jeu ✅** (`judge_full` PASS du jeu sur la tête de L0, ou la décision de l'auteur écrite dans la note de G1) ; `git -C CasaEngine symbolic-ref HEAD` = `refs/heads/chantier/lens-flare` et `git -C CasaEngine rev-parse HEAD` = le commit de L0, sinon ⚠️.
- Objectif : le contrat ci-dessous, avec ses tests.
- Fichiers attendus : `CasaEngine/Framework/Scene/Entities/Components/LensFlareComponent.cs`, `LensFlareElement.cs` ; `CasaEngine/Framework/Rendering/LensFlareLayout.cs` (et `LensFlareSprite`) ; `CasaEngine/Framework/Application/Components/LensFlareRendererComponent.cs` ; `CasaEngine/Framework/Application/CasaEngineGame.cs` (création, propriété, rang, délégué) ; `CasaEngine.EditorServices/EditorEntityJsonSerializer.cs` (un cas, un écrivain) ; tests sous `CasaEngine.Tests/`.
- Contrat (noms entre accents fixés, forme interne libre) :
  1. **Données** `LensFlareElement` (classe publique) : `Guid TextureAssetId` (asset `Texture`, P1) ; `float Position` (1 sur la source, 0 au centre de la vue, négatif du côté opposé) ; `float Scale` ; `Color Color` (teinte RGB, opacité A) ; `float Intensity` (défaut 1) ; `bool FadesAtScreenEdge` (défaut `true`).
  2. **Composant** `LensFlareComponent : SceneComponent`, `[DisplayName("Lens Flare")]`, constructeur public sans paramètre : `bool CameraRelative` (défaut `false` ; à `true`, la position de monde du composant est un décalage depuis la caméra de la vue) ; `float Intensity` (défaut 1 ; 0 ou moins : rien n'est dessiné) ; `float Size` (défaut 0,25 : taille de référence en fraction de la largeur de la vue) ; `float EdgeFadeStart` (défaut 0 : pas de fondu ; sinon distance du centre, en fraction de la hauteur de la vue, où le fondu commence, l'opacité tombant à zéro au double) ; `List<LensFlareElement> Elements`. `Clone` copie la liste en profondeur et ne copie aucun état d'inscription. `Load` lit les clés du point 5. Pas de `Update` : le composant n'a pas besoin d'être mis à jour. **Aucun de ces réglages ne porte `[SerializedProperty]`** : ils sont écrits par le cas propre du point 5 seulement (sinon `EditorSerializedPropertyWriter` les écrirait une seconde fois).
  3. **Mise en page**, fonction pure `LensFlareLayout` (classe statique, sans périphérique) — inchangée par rapport au détail READY du 2026-11-22 :
     - `TryComputeSourcePoint(Vector3 sourcePosition, Matrix viewProjection, int viewportWidth, int viewportHeight, out Point point)` : coordonnées de découpage ; `false` si `w <= 0` ; sinon `x = (int)Math.Round(ndc.x * (largeur / 2)) + largeur / 2`, `y = (int)Math.Round(-ndc.y * (hauteur / 2)) + hauteur / 2`, moitiés en division entière.
     - `Compute(Point source, int viewportWidth, int viewportHeight, float size, float edgeFadeStart, float intensity, IReadOnlyList<LensFlareElement> elements, List<LensFlareSprite> output)` : `référence = (int)(size * largeur)` ; `centre = (largeur / 2, hauteur / 2)` ; `rel = centre - source` ; fondu 1 si `edgeFadeStart <= 0`, sinon `début = edgeFadeStart * hauteur`, `distance = max(|rel.x|, |rel.y|)`, 1 jusqu'à `début`, puis `1 - (distance - début) / début`, 0 au-delà du double. Par élément, dans l'ordre : `côté = (int)(référence * Scale)` ; rectangle `((int)(centre.x - rel.x * Position - côté / 2), (int)(centre.y - rel.y * Position - côté / 2), côté, côté)` ; opacité `(A / 255f) * element.Intensity * intensity * (FadesAtScreenEdge ? fondu : 1)`, bornée à [0 ; 1] ; couleur `(R, G, B, (byte)(opacité * 255f))` (troncature). Un élément de côté nul ou d'octet d'opacité nul n'est pas rendu. `LensFlareSprite` : identifiant de texture, rectangle relatif à la vue, couleur. Pas d'allocation : `output` est vidée et remplie par l'appelant.
     - Formules de l'original (`RacingGameOriginal/Core/Graphics/LensFlare.cs:277-343`, `BaseGame.cs:1253-1284` du dépôt du jeu) à quatre écarts près, écrits dans l'ADR : (1) distance du fondu = plus grande des deux valeurs absolues (l'original prend `|max(rel.x, rel.y)|`) ; (2) les éléments sans fondu restent dessinés au-delà du double (l'original coupe tout) ; (3) source devant la caméra quand `w > 0` (l'original teste `z > w - plan proche`) ; (4) pas de lissage de l'intensité dans le temps (l'original monte de 0 à 0,75 par pas de 10 % par trame).
     - Façon de porter les données de l'original en régime établi (ADR et page de doc) : éléments `Sun` et `Glow` à `Intensity` 0,75 et sans fondu ; les autres à 0,5625 (0,75²) avec fondu ; `Intensity` du composant à 1 ; la couleur du soleil de l'original est neutre (blanc).
  4. **Rendu** `LensFlareRendererComponent : DrawableGameComponent, IViewFlushableRenderer, IPostTonemapRenderer`.
     - **Inscription (D2).** `LensFlareComponent.OnEnable` : rendu atteint par `Owner.World.Game.GetGameComponent<LensFlareRendererComponent>()` ; sans monde, sans jeu ou sans rendu, rien. Il s'inscrit (ajout à une liste du rendu ; l'inscription ne lève pas : O6 du plan du cycle de vie) et retient le rendu où il s'est inscrit. `OnDisable` : retrait de ce même rendu. Le contrat garantit l'alternance (ADR-0180) : pas de garde d'idempotence ; un `Debug.Assert` (ou un test) refuse une double inscription.
     - **`BeginView(RenderView view)`** note le monde de la vue rendue ; `CasaEngineGame` l'appelle depuis `BeforeViewRender`, à la suite de l'appel existant du rendu de débogage de la physique (un délégué qui fait les deux).
     - **Vidage.** Pour chaque inscrit : dessiné si `Owner.World` est le monde de la vue, si `Owner.IsVisibleInHierarchy` et si `Intensity > 0`. L'activité est garantie par l'inscription (ADR-0181). Aucun parcours de la chaîne des parents.
     - **Dessin.** `Flush` (`Legacy`, boucle normale) et `FlushPostTonemap` (`LinearHdr`) font le même dessin. Sans inscrit à dessiner pour la vue, **sortie avant de toucher au périphérique**. Sinon : source = position de monde du composant (translation de `WorldMatrixWithScale`), plus `frame.CameraPosition` si `CameraRelative` ; point par `TryComputeSourcePoint` avec `frame.ViewProjection` et la taille de `frame.ViewportRect` ; sprites par `Compute` ; `SpriteBatch` propre au rendu, `Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone)`, **rectangles en coordonnées locales à la vue, sans décalage de l'origine de `frame.ViewportRect`** ; ensuite les états changés sont remis (mélange, profondeur, rasteriseur, échantillonneur 0). Texture introuvable : élément sauté, avertissement une fois par identifiant. Textures : politique de `ParticleRendererComponent` (poignée gardée par identifiant, rendue dans `Dispose`). `Draw(GameTime)` ne dessine rien.
     - **Rang** : créé dans `CasaEngineGame` avec les autres rendus, exposé par une propriété, **placé dans la liste du pipeline juste avant `Renderer2DComponent`**.
     - **Limites, à écrire dans l'ADR** : un monde abandonné sans `Clear` garde ses inscrits (ADR-0178, contrat §10) ; le filtre par monde de la vue empêche de les dessiner ailleurs. Une entité jamais entrée (caméra par défaut, caméras d'outil) ne porte jamais de flare dessiné. Un `OnEnable` qui lèverait pendant une bascule laisserait l'activation partielle (O6 du plan du cycle de vie) : l'inscription ne lève pas.
  5. **Sérialisation.** Écriture : un cas `LensFlareComponent` dans `SaveComponentCore`, **avant** le cas `SceneComponent`, et un écrivain privé ; lecture dans `LensFlareComponent.Load`. Clés du composant, toutes facultatives : `camera_relative` (écrite si `true`), `intensity` (si ≠ 1), `size` (si ≠ 0,25), `edge_fade_start` (si ≠ 0), `elements` (tableau, toujours écrit ; absent : liste vide). Clés d'un élément : `texture_asset_id`, `position`, `scale`, `color` (forme des couleurs des autres composants), **obligatoires et toujours écrites** ; `intensity` (si ≠ 1), `fades_at_screen_edge` (si `false`). Clé obligatoire absente ou valeur mal formée : `InvalidDataException`. Aucune clé de monde, aucun autre format touché.
  6. **Rien d'autre** : ni `RenderPipeline.cs`, ni `DefaultViewPipeline.cs`, ni shader (le `SpriteBatch` utilise l'effet intégré de MonoGame : aucun `.xnb` de `Content/Shaders` ne change), ni panneau d'éditeur.
- Tests (`CasaEngine.Tests/`) :
  - `LensFlareLayoutTests` (sans GPU ; valeurs calculées à la main depuis `LensFlare.cs`, arithmétique `float` 32 bits, vue 1280 × 720, référence 312 avec `Size` = 250 / 1024) : source (400, 150), élément (1 ; 0,9) : carré de 280 en (260, 10) ; élément (1,2 ; 0,55) : carré de 171 en (267, 22) (limites d'arrondi en `float` : `240 * 1,2f` = 288 exactement, `210 * 1,2f` = 252,00002, commentées pas à pas) ; élément (-0,5 ; 0,2) : carré de 62 en (729, 434) ; source au centre : tous centrés sur (640, 360) ; fondu avec `EdgeFadeStart` = 1 / 1,75 : source (400, 150) fondu 1, source (100, 300) opacité × 0,6875 à 0,001 près, source (-200, 360) au-delà du double : éléments à fondu absents, autres présents ; opacité A = 100, intensité 0,75 : octet 75 ; A = 255, `Intensity` de l'élément 0,5 : octet 127 ; intensité 0 : sortie vide ; `TryComputeSourcePoint` : derrière la caméra `false`, sur l'axe de visée au centre, un point décalé contre le calcul à la main.
  - `LensFlareComponentTests` : défauts ; `Clone` profond ; `Load` sans clé facultative ; élément sans `color` ou sans `texture_asset_id` : `InvalidDataException` ; valeur mal formée.
  - Aller-retour : entité à `LensFlareComponent` de trois éléments par `EditorEntityJsonSerializer.SaveEntity` puis `Entity.Load` : mêmes valeurs, clés au défaut absentes ; même chose par `EditorWorldWriter.SaveWorld`. Un monde sans le composant, écrit par le test existant d'`EditorWorldWriterTests`, ne contient ni `LensFlareComponent` ni `elements`.
  - `LensFlareRendererGpuTests` (collection `GpuDeviceCollection`, texture blanche du test fournie par une couture interne de résolution de texture) : (1) rien d'inscrit : `Flush` et `FlushPostTonemap` laissent cible et états intacts ; (2) un élément sur cible noire : pixels du rectangle = teinte × opacité à 1/255 près, le reste noir ; deux éléments superposés s'additionnent ; (3) après le dessin, `BlendState`, `DepthStencilState`, `RasterizerState`, `SamplerStates[0]` sont les mêmes objets qu'avant ; (4) `CameraRelative` : la source suit la position de caméra de la trame ; (5) source derrière la caméra : rien ; (6) vue d'origine non nulle (100, 50), zone de dessin posée comme `BackBufferSurface.Apply` : pixels à l'origine de la vue plus le rectangle de la mise en page, nulle part ailleurs.
  - `LensFlareWorldTests` (vrai `World`, montage `WorldVideoHarness` auquel le test ajoute le rendu) :
    1. flare relatif à la caméra dont le décalage, pris comme position absolue, est hors du champ alors que caméra + décalage est devant : après `BeginView`, dessiné ;
    2. composant en racine, en enfant de la racine, en composant de l'entité, hiérarchie construite avant l'entrée : dessiné dans les trois cas ; **et ajouté après l'entrée** (enfant sous une racine déjà entrée, racine posée sur une entité déjà entrée, composant ajouté à une entité entrée) : inscrit et dessiné (A5, B2 du cycle de vie) ;
    3. vue d'un autre monde : pas dessiné ;
    4. entité invisible : inscrit, pas dessiné, de nouveau dessiné quand elle redevient visible ; `Intensity` 0 : rien ;
    5. retraits, chemin par chemin, **sans attendre `World.Update`** : `World.RemoveEntity` : plus inscrit tout de suite ; `World.RemoveEntityImmediate` : plus inscrit ; `World.ClearEntities(true)` : plus inscrit ; retrait du composant de l'entité : plus inscrit ;
    6. un second `InitializeWithWorld`, et un retrait puis un rajout d'enfant à la façon de l'éditeur : une seule inscription (autant de sprites qu'un seul composant) ;
    7. parents : flare porté par une entité enfant ; parent détruit (`RemoveEntity`, `RemoveEntityImmediate`) ou désactivé : **plus inscrit** ; parent invisible : **inscrit mais pas dessiné**, de nouveau dessiné quand il redevient visible ; mêmes assertions avec un grand-parent ;
    8. entité désactivée puis réactivée : retrait puis réinscription ;
    9. monde endormi (sommeil du monde d'édition pendant le Play, ADR-0184) : plus inscrit, réinscrit au réveil ; si le montage ne permet pas d'endormir un monde sans éditeur, le cas est fait au niveau de l'API qui endort le monde, sinon ⚠️ et question.
- Validation : builds à 0 erreur ; `dotnet test` sous le verrou, 0 échec, compte = N0 + ajoutés ; `git status` ne montre que les fichiers de la tâche.
- Arrêts : l'inscription ne peut pas se faire par `OnEnable`/`OnDisable` (contrat différent de ce que dit l'état vérifié) ; le monde de la vue ne peut pas être connu sans toucher `RenderPipeline.cs` ; une texture ne peut pas être résolue par identifiant sans API nouvelle ; un test existant échoue pour une raison que la tâche n'explique pas ; l'éditeur ou un outil casse à la présence du type nouveau.
- Retour arrière : `git revert` du commit de L1 tant que L2 n'est pas committée ; ensuite L3, L2, L1 (règle « Retour arrière ») ; « Parité réfutée » si G2 du jeu échoue.
- Commit : `feat(rendering): add a lens flare component`

### ⏳ L2 — ADR, page de doc, démo

- Prérequis : L1 ✅.
- Objectif : la décision et l'usage sont écrits ; la démo montre le flare.
- Fichiers : `docs/decisions/0186-<titre>.md` (skill `adr`, `Proposed`) et l'index ; `docs/engine/lens-flare-component.md` et l'index des docs ; `CasaEngine.Demos/` (démo `LensFlareDemo`, « Lens flare demo », thème du rendu de `DemosGame.cs` : une caméra, un fond, une entité à `LensFlareComponent` relative à la caméra, trois ou quatre éléments sur des textures déjà présentes dans le contenu des démos, à défaut une petite image ajoutée et nommée dans la note).
- ADR : contexte (D1 ; ce que fait l'original ; le rang « après la courbe de tons, avant l'interface ») ; décision (points 1 à 5 de L1 ; inscription par ADR-0180 et ADR-0182, sans règle propre) ; conséquences (addition dans l'espace d'affichage en `LinearHdr` ; dans une vue sans phase de scène, dessin avant la courbe de tons ; pas d'occlusion ; les quatre écarts à l'original et la façon d'en porter les données ; ce que `GenericComponentEditor` montre ; limites de L1).
- Validation : builds à 0 erreur ; démo lancée une fois par la session principale **sous le verrou**, capture gardée dans `artifacts/lens-flare/l2/` du worktree du jeu, le flare visible et suivant la caméra ; cycle des démos existant sans nouvel avertissement ; liens de l'ADR et de la page résolus.
- Commit : `docs(rendering): record the lens flare component and show it in a demo`

### ⏳ L3 — Vérification indépendante et clôture du moteur

- Prérequis : L2 ✅.
- Objectif : L1 et L2 vérifiés par un `verifier` frais avant que le jeu n'avance son pointeur sur le composant (G2 de son plan).
- Vérification, énoncés : (a) un monde sans `LensFlareComponent` s'écrit et se rend comme avant, sur les preuves du moteur seul (test GPU (1), aucun accès au périphérique sans inscrit, test d'`EditorWorldWriterTests`) ; la parité du jeu en G2, après L3, le confirme ensuite (règle « Parité réfutée ») ; (b) mise en page et sérialisation conformes au contrat de L1 ; (c) inscription conforme à D2 sur les neuf cas ; (d) états GPU remis ; (e) comptes de tests ; (f) rien de poussé, aucun fichier hors du périmètre.
- Validation : verdict CONFIRMED ; constats dispositionnés (`FIX`, `DEFER`, `REJECT`) selon les règles de sévérité.
- Fichiers : ce plan (note de clôture), `ai-agent/README.md`.
- Commit : `docs(ai-agent): record the verification of the lens flare component`

---

## Points ouverts

| Réf | Point | Tâche |
|---|---|---|
| O1 | Fusion de `chantier/lens-flare` (et de `chantier/component-lifecycle` qu'elle contient) dans `main`, push : à l'auteur (D6). ADR-0173 à 0186 `Proposed` à valider par l'auteur. | L3 |
