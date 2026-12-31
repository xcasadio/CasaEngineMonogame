# Design

## Context

Les faits sont dans `proposal.md`. Le contrôle de timeline sait déjà choisir, déplacer, supprimer, dupliquer, copier et coller, seul ou en groupe. Il manque un document qui possède les événements, les annule et les enregistre, et un Inspector qui suit le choix.

## Goals / Non-Goals

**Goals:** les gestes de l'animation 2D, un Inspector réservé à l'événement choisi, aucune perte dans le fichier, aucun clip enregistré que le jeu refuserait.

**Non-Goals:** ce que `proposal.md` met hors périmètre ; réécrire le document de l'animation 2D.

## Decisions

### D1 — Le document possède les événements et le choix (ADR-0557)

`AnimationClipPreviewPanel` garde la liste de travail et les événements choisis. Chaque événement reçoit un identifiant en mémoire, jamais écrit : le choix survit à un tri, à un déplacement et à une annulation. La timeline et l'Inspector ne font que montrer cet état.

Les opérations (ajouter, déplacer, supprimer, dupliquer, coller, remplacer) sont des fonctions pures dans `CasaEngine.EditorServices/Animations/`, testées sans éditeur :

- **Tri** par temps, stable : au même instant, l'ordre de la liste est gardé, et un nouvel événement passe après.
- **Limites** : entre la première image (1/60 s) et la durée du clip. Un groupe s'arrête en bloc, ses écarts restent. Un événement que le fichier place déjà à 0 s ou après la fin garde son temps tant qu'on ne le déplace pas.
- **Clip plus court qu'une image** : l'événement va à la fin du clip.
- **Doublon** : deux événements égaux en tout (temps, nom, son) sont refusés avec un message, comme en 2D. L'événement déjà là est choisi.

*Écarté* : partager la logique du document 2D. Ses événements sont repérés par indice, mêlés aux clés de sept propriétés et rattachés à une partie (`Animation2dAssetInspectorPanel.cs`, 3747 lignes). L'extraire coûterait plus que ce changement.

### D2 — Gestes (ADR-0557)

| Action | Geste |
|---|---|
| Ajouter | double-clic dans le vide de la piste Events ; clic droit : `Add event at cursor`, `Add event at playhead` ; bouton **+ Event** et Inser, à la tête de lecture |
| Choisir | clic ; Ctrl+clic ajoute ou retire ; Échap ou clic dans le vide : plus rien |
| Déplacer | glisser ; le temps et l'image s'affichent près du curseur ; Échap annule |
| Supprimer | Suppr, Retour arrière ou menu |
| Dupliquer | Ctrl+D à la tête de lecture, Ctrl pendant le glisser |
| Copier, coller | Ctrl+C, Ctrl+V à la tête de lecture ; menu : au curseur |

- Un nouvel événement s'appelle `NewEvent`, comme en 2D ; il est choisi aussitôt, donc son nom est prêt à changer dans l'Inspector.
- Groupe : copier, coller et dupliquer gardent les écarts ; le premier événement va au temps demandé. Un clic droit ne garde que l'événement visé, comme dans la cutscene.
- Le presse-papiers est dans le panneau de timeline, commun à tous les clips : on peut coller dans un autre. Un os absent du nouveau squelette est signalé (D5).
- **Aimant** : `CutsceneTimelineSnap`, déjà pur et testé, est réutilisé : candidats à 8 pixels ou moins (tête de lecture, autres événements), puis alignement sur l'image. La fin du clip est une limite, atteinte exactement.
- **Même instant** : les losanges se superposent. L'infobulle les nomme tous, et le clic droit propose `Select <nom>` pour chacun.

Le contrôle commun reçoit deux options, éteintes par défaut : l'insertion par double-clic, et l'étiquette de temps pendant un glisser, dont le texte n'est refait que si la valeur change. Les autres timelines ne changent pas.

**+ Event** entre dans la barre par `TimelineTransportBar.AddExtra`, de `fix/timeline-bar-polish` : il a la hauteur des boutons de lecture.

### D3 — L'Inspector suit le choix (ADR-0557)

- **Un événement choisi** : catégories Event (Time, Name), Sound (Sound, Volume, Bone, Follow, Group) et Surfaces, puis **Play sound**. Rien du clip, sauf son nom, **Save** et **Reload** en tête.
- **Plusieurs** : leur nombre et la liste des gestes possibles. Pas de champs communs.
- **Rien** : le clip, en lecture seule (squelette, modèle d'aperçu, clip de mélange, Root Motion Δ, dernier événement), et une phrase qui dit comment ajouter un événement.
- **Pas de répétition** (ADR-0552) : ni la durée, que la barre donne, ni le nombre d'événements, visible dans la piste. **Loop period** ne paraît que si elle dépasse la durée ; sinon le moteur boucle sur la durée (`AnimationAssetDataConverter.cs:39`). La piste Duration reste : elle montre où finit le clip.
- **Revenir au clip** : bouton **Back to the clip** en haut de l'Inspector, Échap, clic dans le vide ou sur la piste Duration. Un clic dans le vide déplace aussi la tête de lecture, comme en 2D ; le bouton et Échap ne la déplacent pas.
- Sans son, la catégorie Sound ne montre que le choix de l'asset. Le vider retire tout le son ; Ctrl+Z le rend.
- L'os se choisit dans la liste des os du squelette. `PreviewJointProperty`, dans le document d'effet, sort dans son propre fichier et sert aux deux.
- Une saisie en cours est validée avant tout changement de choix.

La liste d'événements en lecture seule (`AddEventsCategory`, `AddSurfaceRows`, `DescribeEventSound`) est supprimée, sans `[Obsolete]` : la timeline la remplace.

### D4 — Root Motion et Blend Weight au-dessus du viewport (ADR-0558)

La barre d'outils devient **Mode**, case **Root Motion**, puis **Blend Weight** et sa valeur, visibles seulement en mode mélange. L'infobulle dit que 0 montre le clip de mélange et 1 le clip ouvert. La barre passe à la ligne si elle manque de place.

Ces réglages sortent de l'historique, comme la boucle et la vitesse (ADR-0550) : sinon ils marqueraient le clip « modifié ». ADR-0558 amende ADR-0315 sur ce point.

*Écarté* : la barre de lecture, commune à toutes les timelines. *Écarté* : l'Inspector du clip, où ils disparaîtraient dès qu'un événement est choisi, alors qu'on les règle en regardant le personnage.

### D5 — Annuler et enregistrer (ADR-0557)

- **Annulation** : `DocumentInspectorHistory.ApplySnapshot`, avec la liste et le choix pour cliché ; seule la liste compte pour décider s'il y a un changement. Un geste, une entrée, même pour un groupe. Annuler remet aussi le choix d'avant.
- **Écriture** : relire le fichier, remplacer la seule clé `events`, écrire par `EditorAssetWriterService.SaveDocument`. Les clés de mouvement et les clés inconnues restent, même si le fichier a changé depuis l'ouverture. *Écarté* : réécrire tout l'asset, qui pourrait remettre un ancien mouvement après un réimport.
- **Vérifier avant** : les événements passent par `AnimationAssetDataConverter.CreateEventKeyframe` et par `AnimationEventTrack`, comme au chargement. En cas d'erreur, rien n'est écrit, et le message nomme l'événement et le champ. L'Inspector montre la même erreur sous la ligne. Sans modèle d'aperçu, le squelette vient du `skeleton_asset_id` du clip.
- **Document** : ` *`, Ctrl+S, question à la fermeture, Save All et changement de projet par les listes existantes. Rouvrir un clip modifié garde ses changements, comme un sprite. **Reload** relit le fichier.
- **Après l'enregistrement** : `ReloadModelAssets` avec l'identifiant du clip, pour que les modèles ouverts aient les nouveaux événements (ADR-0515). L'aperçu garde son temps, sa lecture et son mode. Interdit pendant le Play : le rechargement attend alors la fin de la session.
- **Réimport** : le clip modifié s'ajoute à `ModifiedModelDocuments`, donc le réimport est refusé tant qu'il n'est pas enregistré. Après un réimport, un document non modifié relit son fichier.

### D6 — Son de l'aperçu (ADR-0557)

- Un haut-parleur dans la zone de la barre réservée au document, barré quand le son est coupé, coupé au départ, de la hauteur des boutons de lecture. L'infobulle dit l'état. C'est le bouton que `fix/timeline-bar-polish` donne à la cutscene (`AddSoundButton`, icônes `Volume` et `VolumeOff`) : il sort de `CutsceneTimelinePanel` pour servir aux deux.
- L'aperçu cherche déjà les événements franchis (`RecordCrossedEvent`). Cette recherche lira la liste de travail, donc un événement ajouté compte tout de suite, sans enregistrer.
- Le son passe par `EditorAudioPreviewPlayer` : un seul son à la fois, bus Editor, volume de l'événement appliqué. Si une mise à jour franchit plusieurs événements, le dernier qui a un son est joué.
- Rien ne sonne en pause, pendant un déplacement de la tête de lecture ou d'un événement, ni quand l'onglet n'est pas actif. **Play sound** joue le son de l'événement choisi à la demande.
- Les sons sont chargés quand on active le son ou quand la liste change, et rendus à la fermeture. La lecture n'alloue rien.
- En mode mélange, seuls les événements du clip ouvert comptent.

## Risks / Trade-offs

- [Un clip enregistré que le jeu refuse] → mêmes contrôles qu'au chargement, avant d'écrire.
- [Conflit avec `fix/timeline-bar-polish`] → partir après sa fusion. Les numéros de ligne cités ici auront alors bougé.
- [Une option du contrôle commun change une autre timeline] → éteinte par défaut ; test que l'animation 2D et la cutscene n'insèrent rien au double-clic.
- [Le premier clic d'un double-clic met l'aperçu en pause et déplace la tête] → voulu : l'événement naît là où l'on regarde.
- [Le rechargement relance les animations du monde ouvert] → comportement connu d'ADR-0515, seulement à l'enregistrement.
- [Un son coupe le précédent] → limite écrite dans le guide ; l'écoute fidèle reste le jeu.

## Migration Plan

Aucune donnée à migrer. Revenir en arrière : annuler les commits ; les fichiers enregistrés restent lisibles.
