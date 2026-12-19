# Plan agent IA — Pivot des billboards de particules

Plan à approuver, exécution non lancée. ADR-0348 réservée. La recette de l'auteur précède toute fusion.

## Objectif

Placer un point choisi de l'image du billboard sur l'ancre de la particule. Par exemple, une étincelle s'affiche au-dessus d'un contact sans que sa naissance soit déplacée.

**Modern equivalent** : le [module Renderer d'Unity](https://docs.unity3d.com/Manual/PartSysRendererModule.html#properties) règle le pivot de rotation en multiples de la taille de la particule. Même principe ici : un réglage sans unité suit la taille du quad, sans dépendre de la résolution, de la distance à la caméra ni de l'échelle de l'atlas. Aucun décalage supplémentaire en pixels ou en unités monde.

## État vérifié du dépôt (2026-12-19)

- `main` à `a4867b0a4`, pointeur MGUI à `eef1f783`, arbre propre à la création du chantier.
- `ParticleRuntimeInstance.cs:319–348` transmet le point de l'événement à `EmitAtEvent` (`ParticleEmitterRuntime.cs:210–221`), qui fixe la position de chaque enfant à ce point. [ADR-0344](../decisions/0344-particle-meshes-and-contact-events.md) définit ces événements ; [ADR-0346](../decisions/0346-independent-particle-spawn-velocity-frames.md) ne change que le repère de la vitesse de naissance ordinaire. [ADR-0347](../decisions/0347-configurable-particle-ground-rest-speed.md) réserve la v4 au seuil d'appui explicite.
- `ParticleRenderPacketExtractor.cs:33–77` transforme la position locale en monde, calcule la distance de tri et applique au dessin un biais le long du rayon (`camera_offset`). `ParticleRendererComponent.cs:175–226,394–429` centre sur cette position les quads `Billboard` et `Sprite`, tourne leurs axes et applique le miroir aux UV de la cellule du flipbook. Aucun pivot dans le modèle, le JSON ou l'inspecteur (`ParticleEmitterDefinition.cs:497–548`, `ParticleEffectAssetJsonSerializer.cs:685–731`, `ParticleAssetInspectorPanel.cs:720–749`).
- `ParticlePreviewViewport.cs:227–240,264–285` utilise le runtime de particules et cadre ses bornes visibles ; `ParticleSystemComponent.cs:204–214,281–305` fournit les bornes et soumet les paquets au même rendu qu'en jeu.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Choix de l'auteur du 2026-12-19 : pivot de rendu dans le `.particle`, défaut centré identique bit pour bit, sans effet sur la simulation. |

## Contrat proposé

- **P1 — Format.** Champ par émetteur `renderer.billboard_pivot: {"x": 0.25, "y": -0.5}` (`Vector2`), fractions signées de la largeur et de la hauteur **courantes**, mesurées depuis le centre de la cellule non retournée. `+X` vers la droite, `+Y` vers le haut à rotation nulle ; `-0.5` en Y place le bord du bas sur l'ancre, taille et position simulée inchangées. Les deux composantes sont numériques et finies ; un pivot hors du quad est permis. Défaut `(0, 0)`, omis à l'écriture. Le champ s'applique à `Billboard` et `Sprite`, qui dessinent le même type de quad ; un pivot non nul est invalide en `Mesh`.
- **P2 — Dessin.** Après le biais caméra existant, décaler le centre de `−(2 × pivotX × rotatedRight + 2 × pivotY × rotatedUp)` ; les deux vecteurs du renderer sont déjà les demi-axes orientés et dimensionnés. Inverser au préalable la composante du pivot sur chaque axe retourné, comme les UV, pour que le même point de l'image reste ancré. Le flipbook change la cellule, pas le pivot local à cette cellule. La taille animée redimensionne le décalage ; la rotation tourne autour de l'ancre. Ne changer ni `Position` ni la distance de tri du paquet, ni l'ordre, les états de rendu, les UV ou le batching. Pour zéro, garder les opérations historiques sur les quatre sommets, sans ajouter une translation nulle.
- **P3 — Compatibilité.** Écrire `version` et `schema_version` en v5 uniquement si au moins un pivot est non nul. Même explicitement écrit, `(0, 0)` est neutralisé à la sauvegarde et ne requiert pas v5. Sans pivot actif, conserver exactement le choix v2/v3/v4, y compris `rest_speed` et `preserveEditorIds`. Lire v1–v5 ; refuser la clé dans les fichiers v1–v4 et les données invalides avec le chemin `emitters[i].renderer.billboard_pivot`. `MigrateToCurrent` ne réécrit que les en-têtes en mémoire ; `Save` choisit encore la version minimale. Un lecteur v4 refuse donc un fichier qui exige le pivot plutôt que de mal placer le sprite.

## Règles d'exécution pour l'agent

- Branche `chantier/particle-billboard-pivot` depuis `main` `a4867b0a4`. Attendre l'approbation du contrat proposé et le lancement explicite. Une tâche à la fois, un commit atomique par tâche avec le statut et sa note de validation ; indexer fichier par fichier, respecter le contrôle de confidentialité sur chaque commit. Aucun push ni merge.
- Passer en 🚧 au début, en ✅ après validation ou en 🧪 s'il manque une vérification. Sur blocage, passer en ⚠️, écrire la question dans « Points ouverts » et s'arrêter. Ne jamais finir en 🚧. Plan en français ; code, commits, docs moteur et ADR en anglais.

## Légende des statuts

⏳ Todo : à faire · 🚧 In progress : en cours · 🧪 Needs testing : validation incomplète · ✅ Done : validé et committé · ⚠️ Blocked : arrêt sur blocage.

## Validation globale

- `dotnet build CasaEngine.MonoGame.sln`, `dotnet build CasaEngine.Editor.MonoGame.sln`, `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj` et `bash Tools/check-docs.sh --strict`.
- Démo et aperçu avec le même asset : rejouer un contact, contrôler le point d'émission et le bord du quad sur un repère, puis soumettre la recette avant fusion.

## Phase 1 — Rendu, édition et recette

### ⏳ T1.1 — Calculer et sérialiser le pivot

- Objectif : déplacer seulement le dessin et conserver les anciens assets à l'identique.
- Fichiers : `ParticleEmitterDefinition.cs`, `ParticleEffectAsset.cs`, `ParticleEffectAssetJsonSerializer.cs`, `ParticleRenderPacket.cs`, `ParticleRenderPacketExtractor.cs`, `ParticleRendererComponent.cs`, `ParticleEmitterRuntime.cs` (bornes seulement), tests particules existants, ADR-0348 et son index, [documentation moteur](../engine/particle-system-features.md#serialization).
- Étapes :
  1. Avant le code, figer sur la base les bits des sommets et des UV de quads tournés, retournés et animés, et les octets produits par `Load` puis `Save` sur des témoins v2/v3/v4, avec et sans IDs éditeur. Les comparer au chemin sans pivot et à `(0, 0)` après modification.
  2. Implémenter P1–P3 : une valeur dans le paquet et les buffers existants, sans allocation après réservation, sans nouveau calcul dans l'intégration ou la sous-émission. Pour un pivot actif seulement, couvrir le quad pour toute caméra dans les bornes monde servant au rendu et au cadrage : autour de la position monde utilisée par l'extracteur, prendre la demi-diagonale maximale `hypot((0.5 + abs(px)) × largeur, (0.5 + abs(py)) × hauteur)` plus la valeur absolue du biais caméra. En espace local, transformer le point, pas la taille du quad ; laisser les bornes locales historiques. Ne pas modifier les bornes du chemin neutre ni celles des maillages.
  3. Ajouter l'ADR et la documentation du format dans ce commit (unités, convention, versions et limites).
- Validation : pour un quad 4 × 2, pivot `(0.25, -0.5)`, caméra aux axes canoniques et biais nul, le centre relatif vaut `(-1, +1)` à 0°, `(-1, -1)` à +90°, et `(-1, +1)` à +90° avec miroir X ; vérifier aussi le miroir Y, les UV d'une autre cellule, la variation de taille et les bornes avec un transform local à échelle non uniforme. Vérifier les mêmes positions, vitesses et événements (naissance et contact), la même distance et le même ordre de tri entre témoins, et zéro octet alloué sur les chemins chauds échauffés. Tester les entrées invalides, aller-retour v5 et retour à la version minimale après remise à zéro.
- Commit : `feat(particles): add a render pivot to billboard quads`

### ⏳ T1.2 — Éditer le pivot et montrer le point d'ancrage

- Objectif : régler le pivot et voir le même rendu dans l'éditeur et en exécution.
- Fichiers : `ParticleAssetInspectorPanel.cs`, `ParticleAssetInspectorPanelTests.cs`, `Projects/SkinnedAnimationSample` (assets, catalogue et README), `EffectAssetDemo.cs` et [documentation de l'inspecteur](../engine/particle-system-features.md#editor).
- Étapes :
  1. Ajouter **Billboard Pivot (size fractions)** dans **Rendering**, X/Y signés, réinitialisation à zéro, aide sur les axes et le miroir. Une modification validée passe par l'historique existant et rafraîchit l'aperçu par le runtime commun. Désactiver la ligne en mode `Mesh` ; effacer le pivot en entrant dans ce mode dans la même commande annulable.
  2. Ajouter au sample une comparaison côte à côte, sans changer le témoin existant : deux contacts équivalents et un marqueur au point de chacun, avec un quad centré à gauche et un quad calé sur son bord inférieur à droite. Documenter comment lire les deux cas, recadrer et avancer d'un pas.
- Validation : éditer, annuler/rétablir, sauvegarder, recharger et remettre à zéro ; vérifier la disparition de la clé et le retour à la version minimale. Vérifier la bascule et l'annulation de `Mesh`. Dans l'aperçu et la démo, vérifier au pas du contact que seul le quad décalé a son bord inférieur sur le marqueur, que **Frame effect** n'écarte pas le quad et que les deux enfants naissent à leur point de contact. Laisser 🧪 jusqu'à la recette de l'auteur.
- Commit : `feat(editor): expose and demonstrate billboard pivots`

## Points ouverts

P1–P3 à approuver avec le plan, puis lancement explicite et recette de l'auteur avant fusion. Aucun autre arbitrage identifié.

## Hors périmètre

Déplacement d'un point d'émission, colliders, trajectoires, changement de tri, pivot des maillages, pivot par image du flipbook et modification du `.vfx`.
