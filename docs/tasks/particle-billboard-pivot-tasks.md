# Plan agent IA — Pivot des billboards de particules

Plan approuvé et lancé le 2026-12-19. Décision : [ADR-0375](../decisions/0375-particle-billboard-render-pivots.md). La recette de l'auteur précède toute fusion.

## Objectif

Placer un point choisi de l'image du billboard sur l'ancre de la particule. Par exemple, une étincelle s'affiche au-dessus d'un contact sans que sa naissance soit déplacée.

**Modern equivalent** : le [Renderer d'Unity](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/ParticleSystemRenderer-pivot.html) exprime le pivot de rotation en multiples du diamètre. La référence ne précise ni le signe de son axe Y ni le placement du quad à rotation nulle ; on reprend l'unité, pas une équivalence de dessin non vérifiée.

Le [Sprite Renderer de Niagara](https://dev.epicgames.com/documentation/en-us/unreal-engine/render-module-reference-for-niagara-effects-in-unreal-engine#sprite-renderer) place le pivot en UV, avec `(0.5, 0.5)` au centre. Ici le repère centré fait de `(0, 0)` le défaut omis ; on définit `+Y` vers le haut et le dessin se décale même sans rotation. Les fractions du quad ne dépendent ni de la résolution, ni de la distance à la caméra, ni de l'échelle de l'atlas ; pas de décalage supplémentaire en pixels ou en unités monde.

## État vérifié du dépôt (2026-12-19)

- `main` à `a4867b0a4`, pointeur MGUI à `eef1f783`, arbre propre à la création du chantier.
- `ParticleRuntimeInstance.cs:319–348` transmet le point de l'événement à `EmitAtEvent` (`ParticleEmitterRuntime.cs:210–221`), qui fixe la position de chaque enfant à ce point. [ADR-0371](../decisions/0371-particle-meshes-and-contact-events.md) définit ces événements ; [ADR-0373](../decisions/0373-independent-particle-spawn-velocity-frames.md) ne change que le repère de la vitesse de naissance ordinaire. [ADR-0374](../decisions/0374-configurable-particle-ground-rest-speed.md) réserve la v4 au seuil d'appui explicite.
- `ParticleRenderPacketExtractor.cs:33–77` transforme la position locale en monde, calcule la distance de tri et applique au dessin un biais le long du rayon (`camera_offset`). `ParticleRendererComponent.cs:175–226,394–429` centre sur cette position les quads `Billboard` et `Sprite`, tourne leurs axes et applique le miroir aux UV de la cellule du flipbook. Aucun pivot dans le modèle, le JSON ou l'inspecteur (`ParticleEmitterDefinition.cs:497–548`, `ParticleEffectAssetJsonSerializer.cs:685–731`, `ParticleAssetInspectorPanel.cs:720–749`).
- `BuildBillboardBuffers` et `_vertices` sont privés ; les tests appellent déjà le calcul UV interne via `CasaEngine/InternalsVisibleTo.Tests.cs`, mais n'observent pas les quatre sommets.
- `ParticlePreviewViewport.cs:227–240,264–285` utilise le runtime de particules et cadre ses bornes visibles ; `ParticleSystemComponent.cs:204–224,281–305,529–540` fournit les bornes et soumet les paquets au même rendu qu'en jeu.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Choix de l'auteur du 2026-12-19 : pivot de rendu dans le `.particle`, défaut centré identique bit pour bit, sans effet sur la simulation. |

## Contrat proposé

- **P1 — Format.** Champ par émetteur `renderer.billboard_pivot: {"x": 0.25, "y": -0.5}` (`Vector2`), fractions signées de la largeur et de la hauteur **courantes**, mesurées depuis le centre de la cellule non retournée. `+X` vers la droite, `+Y` vers le haut à rotation nulle ; `-0.5` en Y place le bord du bas sur l'ancre, taille et position simulée inchangées. Les deux composantes sont numériques et finies ; un pivot hors du quad est permis. Le champ s'applique à `Billboard` et `Sprite`, qui dessinent le même type de quad ; un pivot non nul est invalide en `Mesh`. Après validation de la finitude, « non nul » signifie `pivot != Vector2.Zero`, sans epsilon : même critère pour la version, l'omission de la clé et la branche du renderer ; `-0` vaut `0`.
- **P2 — Dessin.** Après le biais caméra existant, décaler le centre de `−(2 × pivotX × rotatedRight + 2 × pivotY × rotatedUp)` ; les deux vecteurs du renderer sont déjà les demi-axes orientés et dimensionnés. Inverser au préalable la composante du pivot sur chaque axe retourné, comme les UV, pour que le même point de l'image reste ancré. Le flipbook change la cellule, pas le pivot local à cette cellule. La taille animée redimensionne le décalage ; la rotation tourne autour de l'ancre. Ne changer ni `Position` ni la distance de tri du paquet, ni l'ordre, les états de rendu, les UV ou le batching. Pour zéro, garder les opérations historiques sur les quatre sommets, sans ajouter une translation nulle.
- **P3 — Compatibilité.** Écrire `version` et `schema_version` en v5 uniquement si au moins un pivot est non nul. Même explicitement écrit, `(0, 0)` est omis à la sauvegarde et ne requiert pas v5. Sans pivot actif, conserver exactement le choix v2/v3/v4, y compris `rest_speed` et `preserveEditorIds`. Lire v1–v5 ; refuser la clé dans les fichiers v1–v4 et diagnostiquer les composantes absentes, non numériques ou non finies avec le chemin `emitters[i].renderer.billboard_pivot`. `MigrateToCurrent` ne réécrit que les en-têtes en mémoire ; `Save` choisit encore la version minimale. Un lecteur v4 refuse donc un fichier qui exige le pivot plutôt que de mal placer le sprite.

## Règles d'exécution pour l'agent

- Branche `chantier/particle-billboard-pivot` depuis `main` `a4867b0a4`. Attendre l'approbation du contrat proposé et le lancement explicite. Une tâche à la fois, un commit atomique par tâche avec le statut et sa note de validation ; indexer fichier par fichier, respecter le contrôle de confidentialité sur chaque commit. Aucun push ni merge.
- Passer en 🚧 au début, en ✅ après validation ou en 🧪 s'il manque une vérification. Sur blocage, passer en ⚠️, écrire la question dans « Points ouverts » et s'arrêter. Ne jamais finir en 🚧. Plan en français ; code, commits, docs moteur et ADR en anglais.

## Légende des statuts

⏳ Todo : à faire · 🚧 In progress : en cours · 🧪 Needs testing : validation incomplète · ✅ Done : validé et committé · ⚠️ Blocked : arrêt sur blocage.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln`, `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` et `python -I Tools/check_docs.py --strict`.
- Démo et aperçu avec le même asset : rejouer un contact, contrôler le point d'émission et le bord du quad sur un repère, puis soumettre la recette avant fusion.

## Phase 1 — Rendu, édition et recette

### ✅ T1.0 — Rendre les sommets observables sans changer le dessin

- Objectif : figer un témoin de la géométrie historique avant tout code de pivot.
- Fichiers : `ParticleRendererComponent.cs` et `ParticleLegacyBaselineTests.cs`.
- Étapes :
  1. Extraire dans une méthode pure `internal static` la construction des quatre sommets, UV compris : un paquet, les axes caméra et une tranche de quatre sommets à remplir. `BuildBillboardBuffers` l'appelle sur son tampon existant. Garder le même ordre d'opérations flottantes, les mêmes indices et l'ordre des sommets ; n'exposer ni le tampon ni d'API publique.
  2. Figer dans ce commit les bits des positions et des UV obtenus sur ce chemin neutre (`BitConverter.SingleToInt32Bits`), avec des quads rectangulaires, une rotation non nulle et une cellule de flipbook retournée. T1.1 réutilise ces témoins sans changer les valeurs attendues.
- Validation : build moteur, tests du témoin et tests existants des particules (flipbook, miroir et rendu mixte) avant de commencer T1.1.
- Résultat : build Debug moteur réussi et 47 tests ciblés réussis, dont les bits des quatre positions et UV du témoin.
- Commit : `refactor(particles): isolate billboard vertex construction`

### ✅ T1.1 — Calculer et sérialiser le pivot

- Objectif : déplacer seulement le dessin et conserver les anciens assets à l'identique.
- Fichiers : `ParticleEmitterDefinition.cs`, `ParticleEffectAsset.cs`, `ParticleEffectAssetJsonSerializer.cs`, `ParticleRenderPacket.cs`, `ParticleRenderPacketExtractor.cs`, `ParticleRendererComponent.cs`, `ParticleEmitterRuntime.cs` (bornes seulement), tests particules existants, ADR-0375 et son index, [documentation moteur](../engine/particle-system-features.md#serialization).
- Étapes :
  1. Avant le code de pivot, figer aussi les octets produits par `Load` puis `Save` sur des témoins v2/v3/v4, avec et sans IDs éditeur. Après modification, comparer ces octets et les sommets de T1.0 au champ absent et à `(0, 0)`, dont le cas `-0`.
  2. Implémenter P1–P3. Ajouter l'interdiction du pivot non nul en `Mesh` à `GetMeshConfigurationError()` : le chargement strict, la validation et la préparation de l'aperçu utilisent cette règle. Vérifier la finitude dans `ParticleRendererModule.Validate` à côté de `CameraOffset`, et au décodage JSON pour le diagnostic avec son chemin.
  3. Porter le pivot dans le paquet et dessiner dans les buffers existants, sans allocation après réservation ni calcul dans l'intégration ou la sous-émission. Pour un pivot actif seulement, couvrir le quad pour toute caméra dans les bornes monde de rendu et de cadrage : autour de la position monde de l'extracteur, prendre `hypot((0.5 + abs(px)) × largeur, (0.5 + abs(py)) × hauteur)` plus la valeur absolue du biais caméra. En espace local, transformer le point, pas la taille du quad ; laisser les bornes locales historiques. Ne modifier ni les bornes neutres ni celles des maillages. `CalculateAuthoringFallbackBounds` reste inchangée : sans particule vivante, il n'y a pas de quad décalé à cadrer.
  4. Ajouter l'ADR et la documentation du format dans ce commit (unités, convention, versions et limites).
- Validation : pour un quad 4 × 2, pivot `(0.25, -0.5)`, caméra aux axes canoniques et biais nul, le centre relatif vaut `(-1, +1)` à 0°, `(-1, -1)` à +90°, et `(-1, +1)` à +90° avec miroir X ; vérifier aussi le miroir Y, les UV d'une autre cellule, la variation de taille, les bornes avec un transform local à échelle non uniforme et le repli sans quad vivant. Vérifier les mêmes positions, vitesses et événements (naissance et contact), la même distance et le même ordre de tri entre témoins, et zéro octet alloué sur les chemins chauds échauffés. Tester les entrées invalides (dont `Mesh` et pivot non nul), l'aller-retour v5 et le retour à la version minimale après remise à zéro.
- Résultat : build Debug moteur réussi ; 395 tests de particules réussis, dont les empreintes v2/v3/v4, les sommets neutres, les traces de contacts et le chemin chaud sans allocation.
- Commit : `feat(particles): add a render pivot to billboard quads`

### ✅ T1.2 — Éditer le pivot et montrer le point d'ancrage

- Objectif : régler le pivot et voir le même rendu dans l'éditeur et en exécution.
- Fichiers : `ParticleAssetInspectorPanel.cs`, `ParticleAssetInspectorPanelTests.cs`, `Projects/SkinnedAnimationSample` (assets, catalogue et README), `EffectAssetDemo.cs` et [documentation de l'inspecteur](../engine/particle-system-features.md#editor).
- Étapes :
  1. Ajouter **Billboard Pivot (size fractions)** dans **Rendering**, X/Y signés, réinitialisation à zéro, aide sur les axes et le miroir. Une modification validée passe par l'historique existant et rafraîchit l'aperçu par le runtime commun. Désactiver la ligne en mode `Mesh` ; effacer le pivot en entrant dans ce mode dans la même commande annulable.
  2. Ajouter au sample une comparaison côte à côte, sans changer le témoin existant : deux contacts équivalents et un marqueur au point de chacun, avec un quad centré à gauche et un quad calé sur son bord inférieur à droite. Documenter comment lire les deux cas, recadrer et avancer d'un pas.
- Validation : éditer, annuler/rétablir, sauvegarder, recharger et remettre à zéro ; vérifier la disparition de la clé et le retour à la version minimale. Vérifier la bascule et l'annulation de `Mesh`. Dans l'aperçu et la démo, vérifier au pas du contact que seul le quad décalé a son bord inférieur sur le marqueur, que **Frame effect** n'écarte pas le quad et que les deux enfants naissent à leur point de contact. Laisser 🧪 jusqu'à la recette de l'auteur.
- Résultat : builds Debug moteur et éditeur réussis ; 422 tests ciblés et 13 418 tests de la suite complète réussis. La copie du sample s'ouvre dans l'éditeur. Dans la démo arrêtée au pas 5, le repère est au centre à gauche et au milieu du bord inférieur à droite ; le journal confirme l'égalité des positions simulées du quad et du repère pour chaque contact. Recette manuelle de l'auteur en attente.
- Commit : `feat(editor): expose and demonstrate billboard pivots`

- Recette de l'auteur (éditeur) : acceptée le 2026-12-20 (« recette OK »). Vérification indépendante : CONFIRMED.

## Points ouverts

P1–P3 approuvés avec le plan. Recette de l'auteur avant fusion.

## Hors périmètre

Déplacement d'un point d'émission, colliders, trajectoires, changement de tri, pivot des maillages, pivot par image du flipbook et modification du `.vfx`.
