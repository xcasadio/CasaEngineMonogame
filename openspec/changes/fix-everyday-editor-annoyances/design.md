## Context

Voir `proposal.md`. Les écrans d'interface savent déjà voir une modification extérieure et demander avant d'écraser (`UIScreenPreviewPanel.DecideExternalChange`, `History/ScreenOverwriteQuestions.cs`). Chaque document suit son fichier par `OpenAssetFile`.

## Goals / Non-Goals

**Goals:** un geste agit sur ce que l'auteur regarde ; un fichier changé ailleurs n'est pas écrasé sans question ; un refus dit pourquoi.

**Non-Goals:** fusionner deux versions d'un fichier ; redessiner l'interface ; découper `GameEditor.cs`.

## Decisions

- **D1. Raccourcis.** Copier, couper, coller et dupliquer agissent seulement si un écran est le document actif. Dans le monde, ils ne font rien tant que la copie d'entités n'existe pas (Q4).
- **D2. Fichier changé ailleurs (ADR, numéro à attribuer).** La règle des écrans vaut pour les assets d'entité et les aperçus : document non modifié, il est relu ; document modifié, l'éditeur avertit, puis demande avant d'écraser. La comparaison porte sur le contenu, pas sur la date. Une écriture de l'éditeur ne compte pas comme extérieure. Dépend de Q2.
- **D3. Dossier déposé.** Chaque fichier passe par le même import qu'un fichier déposé seul, sous-dossiers compris. Les fichiers cachés sont ignorés. Un bilan dit combien ont été importés, copiés sans import et refusés. Dépend de Q1.
- **D4. Nom d'une entité.** Une saisie est une seule annulation, validée par Entrée ou en quittant le champ, comme les champs de l'inspecteur.
- **D5. Catalogue.** L'écriture du catalogue se fait pendant la suspension de la surveillance, comme les autres écritures de ce service.
- **D6. Carte de tuiles.** L'ouverture suit le chemin des autres documents, qui active l'onglet existant. Le dessin est refait seulement quand une tuile animée visible change d'image.
- **D7. Menus.** « New Project » et « Open Project » ouvrent le lanceur sur la bonne page. « About » montre la version de l'éditeur. Fermer le lanceur sans projet ouvert ferme l'éditeur (Q3).
- **D8. Journal.** Le filtre montre le niveau choisi et les plus graves. La liste descend seulement si l'auteur était déjà en bas.

## Risks / Trade-offs

- [Un gros dossier déposé fige l'éditeur] → la tâche 1.3 mesure 200 fichiers ; si l'attente dépasse quelques secondes, elle passe en ⚠️ et la question revient à l'auteur.
- [Conflit avec les branches qui touchent `GameEditor.cs`] → modifications courtes, une méthode à la fois.
- [Renommer en changeant seulement la casse, sous Windows] → passage par un nom temporaire, avec retour arrière si la seconde étape échoue.
