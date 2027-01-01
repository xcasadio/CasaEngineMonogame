## Context

Voir `proposal.md`. AGENTS.md §9.7 demande de valider au chargement, avec du contexte. `JsonHelper` a déjà `ReadRequiredEnum` et `ReadOptionalEnum` (`JsonHelper.cs:68-77`).

## Goals / Non-Goals

**Goals:** rien n'est perdu en silence ; chaque message nomme le fichier et le champ ; une erreur locale reste locale.

**Non-Goals:** réparer un fichier abîmé ; changer un format ; prendre en charge tout ce que Tiled sait écrire.

## Decisions

- **D1. Émetteur invalide.** Le chargement de l'effet échoue et nomme l'émetteur par son rang. Écarté : avertir et sauter, car l'enregistrement suivant l'effacerait.
- **D2. Listes de valeurs (ADR, numéro à attribuer).** Une valeur est refusée quand elle ne correspond à aucun nom connu. Les combinaisons d'un type à options multiples restent acceptées. Le message donne le champ et la valeur.
- **D3. Propriété non publique (même ADR).** Elle est refusée au premier usage du type, comme l'est déjà une propriété publique sans écriture publique. Écarté : l'enregistrer, ce qui changerait le contenu des fichiers.
- **D4. Groupes Tiled.** Les calques sont importés à plat, dans l'ordre de Tiled, sous le nom « Groupe/Calque ». Un décalage, une opacité ou un calque masqué n'est pas repris : l'import le dit. Un calque d'objets est signalé, pas importé. Une tuile XML sans `gid` est une case vide. Dépend de Q1.
- **D5. Erreur locale.** Sans son `.anim2d`, l'entité démarre et l'animation manque, avec un message. Un réglage de son invalide prend sa valeur par défaut, avec un message. Un son illisible n'est plus relu tant que son fichier n'a pas été rechargé. Une erreur de shader est écrite une fois par variante, et de nouveau après une recompilation.
- **D6. Messages.** Le lecteur ajoute le nom du fichier au plus près de la lecture et garde l'erreur d'origine en cause interne.
- **D7. Dialogue.** Un nœud inconnu ou un texte absent est écrit une fois au journal, avec le nom du dialogue. Le retour des méthodes ne change pas.

## Risks / Trade-offs

- [Un projet existant contient un numéro accepté jusqu'ici] → le message dit quoi corriger ; la tâche 1.2 commence par chercher de tels numéros dans les projets d'exemple du dépôt.
- [Trop de messages] → une ligne par fichier et par chargement, jamais par image.
