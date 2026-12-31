## Context

Voir `proposal.md`. `GameEditor.cs` porte la plupart des points : les tâches se suivent dans un seul worktree. `EditorMessageBoxes` pose déjà les questions « Save changes ». `SafeFileWrite` (interne à `CasaEngine.EditorServices`) écrit déjà les assets.

## Goals / Non-Goals

**Goals:** aucune donnée de l'auteur n'est effacée, remplacée ou écrite ailleurs sans qu'il l'ait demandé.

**Non-Goals:** refaire le dock de MGUI ; surveiller les fichiers sur le disque ; annuler un Reload par Ctrl+Z.

## Decisions

- **D1. Une seule recherche de panneau.** Les appels directs à `FindPanelById` des ouvertures, du titre et de l'activation passent par `FindDocumentPanelNode` (`GameEditor.cs:4080`), qui voit l'arbre, les fenêtres flottantes et les panneaux masqués. Écarté : changer `FindPanelById` dans MGUI, qui est un autre dépôt et dont le sens est « dans l'arbre ».
- **D2. Les documents ouverts survivent à la disposition (ADR-0576).** Réinitialiser replace les documents ouverts, dockés ou flottants, dans la zone des documents ; leur contenu, leur historique et leur « * » restent. Au chargement, chaque sorte de document a sa fabrique ; un document dont le fichier n'existe plus est retiré avec un message.
- **D3. Écriture sûre.** Préférences, disposition et état des vues passent par `SafeFileWrite`. Un fichier illisible est copié en `<nom>.invalid` avant d'être remplacé ; une copie déjà présente est remplacée. Le message nomme les deux fichiers.
- **D4. Automation.** Une image n'est remise que si ses octets sont ceux que l'automation a écrits, comme pour les fichiers texte.
- **D5. Erreur de sauvegarde.** `TryPersistWorld` montre toute exception, sauf `OutOfMemoryException` et les autres erreurs fatales, avec sa trace dans le journal. Le document reste modifié.
- **D6. Catalogue.** La lecture se fait à part et ne remplace le catalogue qu'une fois complète : une erreur nomme le fichier, l'entrée et la valeur, et laisse le catalogue précédent. Supprimer une entrée donne l'index par fichier à l'entrée restante, comme `ReleaseName`.
- **D7. Vignette.** Le rendu d'une vignette utilise sa propre instance et n'écrit plus dans `AssetContentManager`.
- **D8. Reload.** Sans modification : recharge aussitôt. Avec : « Discard changes » ou « Cancel ». La question est dans le bouton ; `ReloadFromDisk()` reste utilisable par le code (reimport, commandes à distance).
- **D9. Réglages absents.** Une clé absente prend la valeur d'un `ProjectSettings` neuf. Les options de lancement s'appliquent après la lecture : le test le vérifie.
- **D10. Copie d'un asset (ADR-0577, accepté par l'auteur le 2026-12-31).** La copie reçoit un nouvel identifiant dans son contenu, pour toute sorte d'asset qui porte le sien. Déplacer un `.fnt` emporte les pages qu'aucun autre `.fnt` n'utilise ; sinon l'opération est refusée avec un message.

## Risks / Trade-offs

- [Une disposition enregistrée avant contient des panneaux de documents vides] → ils retrouvent leur contenu, ou sont retirés avec un message.
- [La vignette pouvait servir à recharger un sprite] → un test vérifie qu'enregistrer un sprite met toujours à jour les entités du monde.
- [Huit réglages changent quand on ouvre un second projet] → c'est la correction ; un projet qui écrit ces clés ne change pas.
