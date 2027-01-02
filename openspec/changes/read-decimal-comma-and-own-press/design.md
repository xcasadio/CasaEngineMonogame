## Lecture partagée

`InspectorNumberEditor<T>.TryRead` (interne, MGUI) : `Normalize` (virgule unique sans point = décimale, types fractionnaires), puis refus d'une virgule restante qui ne sépare pas des groupes de trois chiffres, puis `TryParse` invariant. L'éditeur l'appelle par `EditorNumberText`. « 1,000 » reste 1 dans un champ décimal (ADR 0053) ; un champ entier refuse toute virgule (revue du 2027-01-02). Les axes des vecteurs passent par la même lecture. Le `NumericField` entier, qui a le focus clavier, ne lit son texte qu'à Entrée ou quand on le quitte : sinon le « 1 » tapé avant la virgule refusée changerait la valeur.

Les textes à plusieurs nombres séparés par des virgules (vecteurs, marges, couleurs) ne changent pas.

## Curseurs

`MGSlider` reçoit un format provider interne, posé par le seul éditeur de curseur de l'Inspector. Aucune culture de thread n'est changée : les écrans de jeu (y compris en Play) gardent la culture du PC.

## Sélecteur de couleur

MGUI : `PreviewWhileEditing`, faux par défaut. Vrai, le champ prend la couleur pendant le choix, un relâchement dehors la garde (sauf si l'appui a commencé dans la fenêtre), l'annulation remet la valeur d'ouverture, non définie et mixte comprises ; tout est écrit avant `PopupClosed`.

Éditeur : `EditorColorPicks` active l'option sur tous ses champs, ouvre un geste d'historique à l'ouverture et le termine à la fermeture, ou l'annule (`EditorHistoryService.CancelGesture`, sans entrée) si la valeur finale est celle du départ. Ctrl+S, Play, changement de sélection, sortie et un champ qui quitte l'écran ferment le sélecteur en gardant la couleur.

Avant une commande à distance qui modifie (hors `input.replay`), le choix est validé : rien d'autre ne rejoint son geste. L'éditeur masque la ligne de texte du sélecteur, une bande blanche vide, par `ShowTextInput` ; le champ garde son texte.

Écarté : des boutons OK et Annuler (le sélecteur n'en dessine aucun ; le comportement accepté n'en demande pas).

## Appui

Chaque contrôle retient `PressedAt` de l'appui qu'il a reçu et le compare à `e.PressedArgs.PressedAt` au relâchement. Les contrôles ne reçoivent un appui que sur leur partie visible et non couverte (`ActualLayoutBounds`), ce qui règle aussi les zones cachées par le défilement. `WasPressedInside` est supprimé (ADR MGUI 0079).
