# Plan agent IA — Annuler et rétablir depuis l'inspecteur

L'auteur a autorisé le correctif le 2026-12-19, selon le déroulement « plan et code d'un trait » : écrire le plan, le faire vérifier indépendamment, puis attendre le feu vert de la coordination avant T1. Après cette vérification, exécuter T1 puis T2 sans nouvelle approbation de l'auteur ; sa recette intervient à la fin.

L'icône au début de chaque tâche indique son statut courant.

## Objectif

Avec le focus dans l'inspecteur, Ctrl+Z annule et Ctrl+Y ou Ctrl+Maj+Z rétablit dans l'historique du document actif lorsqu'aucune saisie locale n'est en cours. Un champ de propriété peut garder le focus après validation sans garder la priorité sur l'historique du document.

**Modern equivalent (équivalent moderne).** Suivre le comportement Unity/Godot choisi par l'auteur : annuler et rétablir d'abord dans la saisie non validée ; après validation ou sans saisie en cours, utiliser l'historique du document, même si le champ garde le focus.

## État vérifié du dépôt (2026-12-19)

- `git status --short --branch` et `git rev-parse HEAD` : le moteur est propre sur `chantier/inspector-undo`, issu de `main` `3a4b8b5a2`. Le sous-module MGUI est propre et détaché au commit épinglé `6958902586b9391ffd527a740744bd5bca23ac10`.
- [GameEditor.cs:8202–8234,8496–8497](../../CasaEngine.Editor/GameEditor.cs) soumet les raccourcis à `ShouldCaptureGameplayInput`. [MGDesktop.cs:635–638](../../MGUI/MGUI.Core/UI/MGDesktop.cs) capture le clavier quand un hôte de saisie éditable garde le focus, ou quand un menu contextuel ou un overlay modal est actif.
- [InspectorValueEditors.cs:156–285](../../MGUI/MGUI.Core/UI/Inspector/InspectorValueEditors.cs) valide le texte à Entrée ou à la perte de focus ; `IsEditing` mesure le focus, pas un brouillon. [MGTextBox.cs:184–194,842–935,1661–1670](../../MGUI/MGUI.Core/UI/MGTextBox.cs) garde ses piles locales, consomme Ctrl+Z et Ctrl+Y même s'ils ne changent rien et traite Ctrl+Maj+Z comme Ctrl+Z. [MGInspector.cs:38–43](../../MGUI/MGUI.Core/UI/Inspector/MGInspector.cs) expose un champ de recherche distinct des champs de propriété.
- [GameEditor.cs:2445–2477,3883–3899](../../CasaEngine.Editor/GameEditor.cs) utilise le contexte d'historique déjà actif ; [EditorHistoryContext.cs:20–36](../../CasaEngine.Editor/History/EditorHistoryContext.cs) y associe le document actif, notamment les particules et les effets visuels. `ParticleUndoRedoSmoke` fixe directement le contexte et appelle la pile sans simuler le focus ni les touches ([GameEditor.cs:11074–11096](../../CasaEngine.Editor/GameEditor.cs)).
- Mesure sur `main` avec l'effet `HandSparkPreview.vfx` du sample : la durée validée passe de 2 à 3 s ; avec le focus maintenu dans le champ, aucun des trois raccourcis ne change le document ; hors focus texte, les trois fonctionnent. Build Debug de la solution éditeur : 0 erreur. Tests ciblés de l'inspecteur et du contexte d'historique : 36 réussis, 0 échec, 0 ignoré.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Les trois raccourcis utilisent l'historique existant du document actif depuis l'inspecteur hors saisie ; l'annulation locale du texte garde la priorité pendant la saisie. |
| D2 | Le contrôle de propriété distingue la transaction de saisie du focus dans MGUI (T1) ; le moteur adapte seulement la garde des trois raccourcis d'historique (T2). Menu ou modal et zones de saisie ordinaires, dont la recherche, conservent leur capture. |
| D3 | Deux commits d'exécution, un par dépôt et par tâche, après ce commit de plan. ADR-0345 réservé côté moteur pour la frontière d'API ; pas de push ni de merge. |
| D4 | La coordination donne le feu vert après vérification indépendante du plan. Pas de second passage chez l'auteur avant l'exécution ; recette de l'auteur à la fin. |

## Règles d'exécution pour l'agent

- **Moteur** : `chantier/inspector-undo`, base `main` `3a4b8b5a2`, worktree `D:\development\repo\CasaEngineMonogame-insp-undo`. **MGUI** : au début de T1, créer `chantier/inspector-undo` dans le sous-module de cette worktree, depuis `69589025`. Ne jamais committer sur `main` ni sur `develop`.
- Une seule tâche à la fois : `⏳` → `🚧` → `✅`, `🧪` ou `⚠️`, avec note de validation. Le plan est suivi côté moteur : consigner le statut, le SHA et la validation de T1 après son commit dans MGUI ; intégrer ces notes, le statut de T2 et le pointeur MGUI au commit moteur de T2, sans commit intermédiaire. Ne pas laisser de `🚧` en fin de session.
- Un commit atomique par tâche, message en anglais, ajout fichier par fichier. Ne rien pousser, fusionner, ni indexer qui était déjà modifié par l'auteur. Vérifier D-23 sur le contenu et le message de chaque commit.
- En cas de fait ou de décision manquants, passer en `⚠️`, noter la question dans « Points ouverts » et s'arrêter. Ne pas élargir le périmètre ni ajouter d'allocation dans le traitement des entrées par frame. Plan et rapport en français ; code, commits, documentation technique et ADR en anglais.
- Vérifier l'absence du verrou de recette au chemin communiqué à l'exécutant avant chaque build ou test. Ne builder que dans la worktree dédiée et ne fermer aucun processus lancé par autrui.

## Légende des statuts

- ⏳ Todo : tâche non commencée.
- 🚧 In progress : modification locale en cours.
- 🧪 Needs testing : code écrit, validation incomplète ou en attente.
- ✅ Done : validé et committé.
- ⚠️ Blocked : décision manquante ou erreur non résolue.

## Validation globale

- Build éditeur Debug et tests ciblés MGUI et moteur sans régression ; consigner les résultats et le statut de toute validation manquante.
- Vérifier les valeurs du champ et du document après chaque frappe, pas seulement la disponibilité de la pile. Vérifier qu'une frappe fait au plus une opération et que la pile du document ne bouge pas quand la saisie, le menu, le modal ou la recherche en garde la priorité.
- Recette de l'auteur sur un effet du sample : garder le focus dans la durée, taper une valeur, annuler et rétablir avant validation, valider, puis annuler et rétablir dans le document sans cliquer dans l'aperçu. Vérifier aussi un contrôle non textuel et la recherche.

---

## Phase 1 — Transaction de saisie dans MGUI

### ⏳ T1 — Distinguer une saisie de propriété du simple focus

- Objectif : laisser l'hôte distinguer, sans effet de bord, un champ de propriété qui possède encore l'historique local d'une saisie d'un champ de propriété focalisé mais prêt à céder les commandes au document.
- Fichiers : `MGUI.Core/UI/Inspector/InspectorValueEditors.cs`, `MGUI.Core/UI/MGTextBox.cs` et, selon le point d'exposition retenu, `MGUI.Core/UI/Inspector/MGInspector.cs` ; tests dans `MGUI.Tests/Inspector/`.
- Étapes :
  1. Délimiter les piles locales des champs de saisie de propriétés : un texte validé ne doit pas revenir par la pile locale. Une validation effective, une fin de focus ou le remplacement/recyclage de l'éditeur ferme la transaction ; une validation au clavier ne requiert pas de perdre le focus. Une annulation locale qui revient au texte initial conserve le redo du brouillon tant que la transaction n'est pas fermée.
  2. Exposer un état en lecture seule et additif, limité aux champs de propriété : l'hôte doit distinguer une saisie locale et le simple focus d'un champ de propriété, sans prendre la recherche ou un champ ordinaire pour une propriété. Respecter les chemins existants d'Entrée et de perte de focus, y compris les refus de valeur. L'état ne déclenche ni validation ni opération d'historique.
  3. Dans les champs de propriété concernés, interpréter aussi Ctrl+Maj+Z comme redo local pendant la saisie ; ne pas changer les raccourcis des autres champs. Ne pas relâcher la capture clavier globale de MGUI.
- Validation : build Debug de `MGUI.Tests/MGUI.Tests.csproj` et tests ciblés `FullyQualifiedName~Inspector` ; cas de saisie annulée jusqu'au texte initial puis rétablie, validation avec focus conservé, changement de champ et contrôle de recherche hors contrat.
- Commit : `fix(inspector): scope local text history to property edits` (dans MGUI).

## Phase 2 — Routage vers le document dans le moteur

### ⏳ T2 — Acheminer les trois raccourcis d'historique

- Objectif : utiliser l'état de T1 pour appliquer les trois raccourcis au document actif sans doubler une action locale ni modifier les autres raccourcis.
- Fichiers : `CasaEngine.Editor/GameEditor.cs`, tests ciblés dans `CasaEngine.Tests/Editor/Inspector/`, pointeur `MGUI`, [documentation de l'historique](../editor/editor-history.md), ADR-0345 et [index des ADR](../decisions/README.md), ce plan.
- Étapes :
  1. Adapter uniquement la garde de Ctrl+Z, Ctrl+Y et Ctrl+Maj+Z. Une frappe va à un seul historique : le texte pendant sa transaction, sinon `TryUndo`/`TryRedo` dans le contexte déjà actif. Garder la priorité des menus contextuels, overlays modaux et autres champs de saisie, y compris la recherche. Ne pas modifier le modèle de focus, la capture du runtime ni les autres raccourcis.
  2. Ajouter des régressions du routage et de ses effets : brouillon local avec document inchangé ; valeur validée avec focus maintenu et undo puis chacun des deux redo ; contrôle non textuel ; menu contextuel ouvert et overlay modal ; recherche focalisée. Vérifier les pressions distinctes et l'absence de répétition lors du maintien d'une touche.
  3. Épingler le SHA de T1. Écrire dans `docs/decisions/` l'ADR-0345 `Proposed` en anglais selon le [modèle](../decisions/template.md), sur la frontière entre l'état de saisie MGUI et l'historique détenu par l'hôte ; l'indexer et documenter les raccourcis dans le guide d'historique.
- Validation : `dotnet build CasaEngine.Editor.MonoGame.sln -c Debug` ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj -c Debug` avec les régressions du routage et les tests existants `DocumentInspectorHistoryTests`, `AssetDocumentHistoryContextTests`, `VisualEffectAssetInspectorPanelTests` et `ParticleAssetInspectorPanelTests`. Exécuter `bash Tools/check-docs.sh --strict` et rejouer le scénario dans l'éditeur de la worktree dédiée, sur une copie d'un sample compatible. Noter la recette de l'auteur si elle reste en attente.
- Commit : `fix(editor): route inspector undo and redo to the active document` (dans le moteur).

---

## Points ouverts

Aucune décision de comportement à demander avant la vérification du plan. Le contrat d'API est à consigner dans l'ADR-0345 lors de T2.

## Hors périmètre

- Refonte de `GameEditor`, du focus clavier, des piles d'historique, des menus ou de la saisie générale.
- Changement des commandes distantes, de `ParticleUndoRedoSmoke`, des formats d'assets ou des données de sample.
- Push, fusion, modification des branches de référence ou de la worktree de recette de l'auteur.
