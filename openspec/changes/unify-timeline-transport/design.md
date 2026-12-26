# Design

## Context

Voir les faits dans `proposal.md`. `TimelineControl` est partagé, les barres ne le sont pas. Les quatre aperçus n'avancent pas de la même façon : la cutscene et l'effet peuvent rejouer jusqu'au temps demandé, les particules rejouent depuis 0 pour reculer, l'animation 2D se place directement.

## Goals / Non-Goals

**Goals:**

- Une barre, une interface, un jeu de touches ; un document n'apporte que son lecteur.
- Aucun changement dans le runtime, MGUI ou les fichiers.

**Non-Goals:**

- Un lecteur unique pour tous les aperçus : chacun garde le sien.
- Ce que `proposal.md` met hors périmètre.

## Decisions

### D1 — Une interface d'aperçu, à la place de `ITimelinePlaybackController` (ADR-0550)

`ITimelineTransport`, dans `Controls/Timeline/Playback/`, donne un état en lecture seule et des demandes :

- état : disponible ou raison du refus, en pause, en lecture ou en déplacement, temps, durée, durée d'une image, avancement du déplacement, boucle, vitesse ;
- demandes : lire ou pause, aller à un temps, se déplacer d'une image, annuler le déplacement, changer boucle et vitesse.

Un aperçu sans fin, comme des particules qui bouclent, n'a pas de durée : la barre ne l'affiche pas et grise Fin.

Chaque document l'implémente avec ses méthodes actuelles (`TogglePreviewPlayback`, `SeekPreview`, `StepPreview`…). Celles que l'automatisation appelle gardent leur nom.

`ITimelinePlaybackController` est supprimée : un seul utilisateur, et une méthode `Update` vide. *Autre choix écarté* : l'étendre. Elle sépare Play et Pause, et ne dit ni durée, ni image, ni déplacement en cours.

### D2 — `TimelineTransportBar`, sur une ligne au-dessus de la règle (ADR-0550)

La barre est un contrôle de l'éditeur, placé par les panneaux au-dessus de `TimelineControl`, à gauche. *Écarté* : la case au-dessus des noms de pistes, comme Unity. Cette colonne s'adapte aux noms, et mesure environ 120 pixels dans l'animation 2D, contre environ 500 pour la barre. *Écarté* : le bas, comme Unreal, plus loin de la règle que l'on glisse.

- `MGWrapPanel` fait passer à la ligne, donc rien n'est coupé.
- Un emplacement reçoit ce qui est propre au document : Sound et les boutons `Press` et `Signal` de la cutscene.
- Les textes d'aide permanents des effets et des particules deviennent l'infobulle de la barre ; un refus d'édition s'affiche dans l'état.
- Icônes : `play` et `pause` existent. `skip-back`, `step-back`, `step-forward`, `skip-forward` et `repeat` viennent de Lucide, comme les autres, par `download-icons.ps1`. Chaque bouton a une infobulle avec sa touche.
- La barre compare des nombres à chaque mise à jour et ne refait un texte que si la valeur affichée change. En pause, elle n'alloue rien.

### D3 — Pas de Stop ni de Restart (ADR-0550)

« Début » met en pause et revient à 0. Pour la cutscene il appelle `StopPreview`, qui remet le monde d'aperçu dans son état d'avant lecture. Pour les particules il montre le pas 0, et non plus une vue vidée.

### D4 — Boucle et vitesse sont des réglages de vue (ADR-0550)

Elles vivent dans le document ouvert, hors de l'asset et de l'historique, comme la vitesse de la cutscene aujourd'hui (ADR-0280). L'animation 2D reçoit une boucle d'aperçu séparée de son type, comme les particules (`_loopOverride`). La vitesse multiplie le temps écoulé donné au lecteur ; la taille des pas de simulation ne change pas, donc le résultat à un temps donné reste le même. La boucle de la cutscene relance la lecture à sa fin, par le document.

La liste des vitesses devient commune ; le son d'une cutscene reste réservé à x1.

### D5 — Les touches appartiennent à la timeline (ADR-0550)

Le traitement actuel de `CutsceneTimelineControl` passe dans `TimelineControl`. Alt et les flèches, qui déplacent un clip, restent propres à la cutscene. Échap annule d'abord un glisser, puis un déplacement en cours.

Les boutons de la barre rendent le focus à la timeline après un clic, pour qu'Espace ne rappuie pas sur eux. Dans le viewport d'un document, seul Espace est repris : les flèches restent libres pour la caméra. Une recherche dans `CasaEngine.Editor` ne trouve aucun autre usage d'Espace ; les caméras du moteur restent à vérifier avant de coder.

### D6 — La timeline se montre avec son document (ADR-0551)

La ligne que la cutscene a déjà à l'ouverture s'applique aux cinq documents. Au retour sur un document déjà ouvert, l'onglet choisi en dernier pour ce type revient. `Windows > Timeline` ramène un panneau fermé. La recherche d'un panneau tient compte des fenêtres détachées, comme pour le panneau Audio (`GameEditor.cs:3042`).

*Écarté* : garder un petit bouton Play dans le viewport quand la timeline est fermée. C'est un double, et Espace y répond déjà.

### D7 — Timeline du clip de squelette (ADR-0550)

Un cinquième panneau, inscrit comme les autres, avec une barre de durée et les événements, en lecture seule. Le temps se place par `AnimationClipNode.TimeSeconds`, déjà public. En mode Blend, la barre suit le clip principal. `Reset`, qui remet le temps à 0, disparaît ; `Mode` reste près du viewport.

### D8 — Mode Play et pilotage

Rien ne change : les aperçus restent utilisables, et les touches de la vue du jeu restent au jeu (`LeaveNavigationToGame`). Les noms courts de `--activate-panel` couvrent les cinq timelines.

## Risks / Trade-offs

- [Chercher ses boutons au début] → timeline devant à l'ouverture, infobulles, guide unique.
- [Content Browser passe derrière à chaque ouverture] → un clic y revient, et ce choix est respecté ; Q1.
- [Reculer d'une image rejoue l'effet depuis le début] → déjà vrai en glissant dans la règle ; l'avancement et l'annulation sont dans la barre.
- [Focus : une touche prise deux fois] → tests par touche et par focus en 1.1 et 3.1.
- [`GameEditor.cs` et les grands panneaux changent aussi ailleurs] → une tâche par document, petits commits.
- [La vitesse des particules perd 0 à 3] → Q5.
