# Plan agent IA — Annuler et rétablir depuis l'inspecteur

L'auteur a autorisé le correctif le 2026-12-19, selon le déroulement « plan et code d'un trait » : écrire le plan, le faire vérifier indépendamment, puis attendre le feu vert de la coordination avant T1. Après cette vérification, exécuter T1 puis T2 sans nouvelle approbation de l'auteur ; sa recette intervient à la fin.

L'icône au début de chaque tâche indique son statut courant.

## Objectif

Avec le focus dans l'inspecteur, Ctrl+Z annule et Ctrl+Y ou Ctrl+Maj+Z rétablit dans l'historique du document actif lorsqu'aucune saisie locale n'est en cours. Un champ de propriété peut garder le focus après validation sans garder la priorité sur l'historique du document.

**Modern equivalent (équivalent moderne).** Suivre le comportement Unity/Godot choisi par l'auteur : annuler et rétablir d'abord dans la saisie non validée ; après validation ou sans saisie en cours, utiliser l'historique du document, même si le champ garde le focus.

## État vérifié du dépôt (2026-12-19)

- Base d'exécution : `chantier/inspector-undo` à `60f474eb8`, sur `main` `7eb2df62b` (effets et particules intégrés). MGUI est épinglé à `6958902586b9391ffd527a740744bd5bca23ac10`. Les citations et mesures de référence ci-dessous ont été relevées avant le changement de base.
- [GameEditor.cs:8202–8234,8318,8496–8497](../../CasaEngine.Editor/GameEditor.cs) soumet les raccourcis à `ShouldCaptureGameplayInput` et les évalue avant `_desktop.Update()`. [MGDesktop.cs:635–638](../../MGUI/MGUI.Core/UI/MGDesktop.cs) capture le clavier quand un hôte de saisie éditable garde le focus, ou quand un menu contextuel ou un overlay modal est actif.
- [InspectorValueEditors.cs:156–285](../../MGUI/MGUI.Core/UI/Inspector/InspectorValueEditors.cs) valide le texte à Entrée ou à la perte de focus ; `IsEditing` mesure le focus, pas un brouillon. [MGTextBox.cs:184–194,842–935,1274–1290,1661–1670](../../MGUI/MGUI.Core/UI/MGTextBox.cs) garde ses piles locales, consomme Ctrl+Z et Ctrl+Y même s'ils ne changent rien, traite Ctrl+Maj+Z comme Ctrl+Z et peut rejouer un raccourci maintenu via `KeyRepeat`. [MGInspector.cs:38–43](../../MGUI/MGUI.Core/UI/Inspector/MGInspector.cs) expose un champ de recherche distinct des champs de propriété.
- [GameEditor.cs:2445–2477,3883–3899](../../CasaEngine.Editor/GameEditor.cs) utilise le contexte d'historique déjà actif ; [EditorHistoryContext.cs:20–36](../../CasaEngine.Editor/History/EditorHistoryContext.cs) y associe le document actif, notamment les particules et les effets visuels. `ParticleUndoRedoSmoke` fixe directement le contexte et appelle la pile sans simuler le focus ni les touches ([GameEditor.cs:11074–11096](../../CasaEngine.Editor/GameEditor.cs)).
- Mesure sur `main` avec l'effet `HandSparkPreview.vfx` du sample : la durée validée passe de 2 à 3 s ; avec le focus maintenu dans le champ, aucun des trois raccourcis ne change le document ; hors focus texte, les trois fonctionnent. Build Debug de la solution éditeur : 0 erreur. Tests ciblés de l'inspecteur et du contexte d'historique : 36 réussis, 0 échec, 0 ignoré.
- [Index des ADR MGUI](../../MGUI/Docs/decisions/README.md) : dernier numéro inscrit `0046` au commit épinglé, également dernier fichier de la série sur `origin/develop` local ; `0047` est le prochain numéro et a été réservé pour T1.

## Décisions verrouillées

| Réf | Décision |
|---|---|
| D1 | Les trois raccourcis utilisent l'historique existant du document actif depuis l'inspecteur hors saisie ; l'annulation locale du texte garde la priorité pendant la saisie. |
| D2 | Le contrôle de propriété distingue la transaction de saisie du focus dans MGUI (T1) ; le moteur adapte seulement la garde des trois raccourcis d'historique (T2). Menu ou modal et zones de saisie ordinaires, dont la recherche, conservent leur capture. |
| D3 | Deux commits d'exécution, un par dépôt et par tâche, après les commits du plan. ADR-0047 réservé à l'API MGUI dans T1 ; ADR-0345 réservé au routage moteur dans T2 et cite ADR-0047. Pas de push ni de merge. |
| D4 | La coordination donne le feu vert après vérification indépendante du plan. Pas de second passage chez l'auteur avant l'exécution ; recette de l'auteur à la fin. |

## Règles d'exécution pour l'agent

- **Moteur** : `chantier/inspector-undo`, base `main` `7eb2df62b`, worktree `D:\development\repo\CasaEngineMonogame-insp-undo`. **MGUI** : au début de T1, créer `chantier/inspector-undo` dans le sous-module de cette worktree, depuis `69589025`. Ne jamais committer sur `main` ni sur `develop`.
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

### ✅ T1 — Distinguer une saisie de propriété du simple focus

- Objectif : laisser l'hôte distinguer, sans effet de bord, un champ de propriété qui possède encore l'historique local d'une saisie d'un champ de propriété focalisé mais prêt à céder les commandes au document.
- Fichiers (dans MGUI) : `MGUI.Core/UI/Inspector/InspectorValueEditors.cs`, `MGInspector.cs` et `InspectorRow.cs` dans le même dossier, `MGUI.Core/UI/MGTextBox.cs`, `MGUI.Core/UI/MGDesktop.cs`, tests dans `MGUI.Tests/Inspector/`, ADR-0047 et index dans `Docs/decisions/`.
- Étapes :
  1. Ouvrir la transaction seulement sur une action de saisie de l'utilisateur qui change le texte, y compris une coupe ou un collage ; ni `Show` ni `RestoreShownText` ne l'ouvrent. Une annulation locale qui revient au texte initial conserve le redo du brouillon tant que la transaction n'est pas fermée. Toute tentative de validation (Entrée quand elle valide, perte de focus ou `CommitPendingEdit`), qu'elle soit acceptée, refusée ou à texte inchangé, ferme la transaction et vide les deux piles locales. Faire de même à chaque `Show`, `RestoreShownText`, `Detach` ou recyclage, même si le texte ne change pas. Une validation au clavier ne requiert pas de perdre le focus.
  2. Ajouter la propriété publique en lecture seule `bool MGDesktop.IsFocusedInspectorPropertyFieldIdle`, à côté de `ShouldCaptureGameplayInput`. Elle vaut `true` uniquement si le focus est sur un champ éditable d'`InspectorTextField` dont la transaction est fermée ; recherche et champs ordinaires en sont exclus. L'hôte interroge `MGDesktop` sans connaître la classe interne `InspectorTextField`. La lecture n'alloue pas, ne change pas le focus et ne valide ni ne modifie aucun historique ; `ShouldCaptureGameplayInput` reste inchangé.
  3. Dans `MGTextBox`, ajouter une option d'instance interne `UseShiftZForRedo`, désactivée par défaut et activée uniquement par `InspectorTextField`. Le gestionnaire existant traite lui-même Ctrl+Maj+Z comme redo local quand l'option est active ; ne pas installer un second gestionnaire après celui de `MGTextBox`. La recherche garde l'ancien comportement.
  4. Consigner ce contrat dans l'ADR-0047 MGUI en anglais selon le [modèle MGUI](../../MGUI/Docs/decisions/template.md), ajouter l'entrée à son index et inclure les deux fichiers dans le commit T1.
  5. Extension approuvée après la recette sur une copie du sample : reconstruire l'inspecteur après une annulation pouvait recycler le contrôle focalisé sur une autre propriété. Le réserver à la même ligne logique (identifiant et fabrique inchangés), ou rendre le contrôle au pool sans son focus si la ligne disparaît. Vérifier qu'une frappe après l'annulation atteint encore la bonne ligne, puis que le rétablissement garde ce focus. Aucun changement d'API publique pour cette extension.
- Validation : build Debug de `MGUI.Tests/MGUI.Tests.csproj` et tests ciblés `FullyQualifiedName~Inspector` ; brouillon annulé jusqu'au texte initial puis rétabli, Entrée à texte inchangé qui ferme la transaction, validation acceptée et refusée, changement de champ, remise en place par l'hôte et recyclage. Vérifier que Ctrl+Maj+Z rétablit le brouillon de propriété mais garde le comportement Ctrl+Z dans `SearchBox`.
- Commit : `fix(inspector): scope local text history to property edits` (dans MGUI).
- Résultat : `eef1f783` ; build Debug réussi, 73 tests ciblés et 5 389 tests de la suite MGUI complète réussis. Contrôle D-23 sans correspondance. Voir [MGUI ADR-0047](../../MGUI/Docs/decisions/0047-inspector-property-text-drafts.md).

## Phase 2 — Routage vers le document dans le moteur

### ✅ T2 — Acheminer les trois raccourcis d'historique

- Objectif : utiliser l'état de T1 pour appliquer les trois raccourcis au document actif sans doubler une action locale ni modifier les autres raccourcis.
- Fichiers : `CasaEngine.Editor/GameEditor.cs`, tests ciblés dans `CasaEngine.Tests/Editor/Inspector/`, pointeur `MGUI`, [documentation de l'historique](../editor/editor-history.md), ADR-0345 et [index des ADR](../decisions/README.md), ce plan.
- Étapes :
  1. Consulter `IsFocusedInspectorPropertyFieldIdle` seulement pour la garde de Ctrl+Z, Ctrl+Y et Ctrl+Maj+Z. Une frappe va à un seul historique : le texte pendant sa transaction, sinon `TryUndo`/`TryRedo` dans le contexte déjà actif. Garder la priorité des menus contextuels, overlays modaux et autres champs de saisie, y compris la recherche. Ne pas modifier le modèle de focus, la capture du runtime ni les autres raccourcis.
  2. Garder l'ordre de la frame : le moteur décide sur l'état laissé par la mise à jour précédente du bureau, puis `_desktop.Update()` peut livrer cette même pression au champ. Transaction fermée, le traitement local reste sans effet : les deux piles sont vides et le `Show` déclenché par le changement du document n'ajoute aucune entrée. Les régressions reproduisent cet ordre avec la même pression et vérifient à la fois le texte affiché et la valeur du document.
  3. Couvrir le brouillon local (document inchangé), la validation avec focus maintenu (undo et chacun des deux redo), un contrôle non textuel, un menu contextuel, un overlay modal et la recherche focalisée. Ajouter trois contre-épreuves :
     - **Pas de résurrection** : valider A → B en gardant le focus, annuler dans le document (champ à A), taper C, puis faire Ctrl+Z local : le champ revient à A et jamais à B. Un Ctrl+Z supplémentaire ne rétablit pas B.
     - **Valeur refusée** : après le refus, Ctrl+Z et Ctrl+Y visent le document et ne ressuscitent pas le texte rejeté.
     - **Maintien de touche** : maintenir Ctrl+Z après validation au-delà du délai de répétition produit exactement une annulation du document et aucune opération locale, même si `KeyRepeat` est livré.
  4. Épingler le SHA de T1. Écrire dans `docs/decisions/` l'ADR-0345 `Proposed` en anglais selon le [modèle](../decisions/template.md), sur la frontière entre l'état de saisie MGUI et l'historique détenu par l'hôte ; citer l'ADR-0047 MGUI, indexer l'ADR moteur et documenter les raccourcis dans le guide d'historique.
- Validation : `dotnet build CasaEngine.Editor.MonoGame.sln -c Debug` ; `dotnet test CasaEngine.Tests/CasaEngine.Tests.csproj -c Debug` avec les régressions du routage et les tests existants `DocumentInspectorHistoryTests`, `AssetDocumentHistoryContextTests`, `VisualEffectAssetInspectorPanelTests` et `ParticleAssetInspectorPanelTests`. Exécuter `bash Tools/check-docs.sh --strict` et rejouer le scénario dans l'éditeur de la worktree dédiée, sur une copie d'un sample compatible. Noter la recette de l'auteur si elle reste en attente.
- Commit : `fix(editor): route inspector undo and redo to the active document` (dans le moteur).
- Résultat : build Debug, 70 tests ciblés et recette instrumentée sur une copie du sample réussis. Suite moteur complète : 13 329 réussites et deux échecs (`WalkMeshStep_DoesNotAllocate` et le test OpenAL de latence après perte du périphérique), tous deux réussis en relance isolée. Les trois raccourcis fonctionnent, et la saisie qui suit l'annulation atteint encore la même propriété. Recette de l'auteur en attente. Voir [ADR-0345](../decisions/0345-route-inspector-history-by-text-draft.md).
- Recette de l'auteur au clavier : acceptée le 2026-12-19 (« editeur recette OK »). Vérification indépendante : CONFIRMED.

---

## Points ouverts

Aucune décision de comportement ouverte. Le contrat d'API est consigné dans l'ADR-0047 MGUI ; l'ADR-0345 décrit son usage par le moteur.

## Hors périmètre

- Refonte de `GameEditor`, du focus clavier, des piles d'historique, des menus ou de la saisie générale.
- Changement des commandes distantes, de `ParticleUndoRedoSmoke`, des formats d'assets ou des données de sample.
- Push, fusion, modification des branches de référence ou de la worktree de recette de l'auteur.
