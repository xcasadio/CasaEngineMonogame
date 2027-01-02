## Lecture partagée

`InspectorNumberEditor<T>.TryRead` (interne, MGUI) : `Normalize` (virgule unique sans point = décimale, types fractionnaires), puis refus d'une virgule restante qui ne sépare pas des groupes de trois chiffres, puis `TryParse` invariant. L'éditeur l'appelle par `EditorNumberText`. « 1,000 » reste 1 dans un champ décimal (ADR 0053) ; un champ entier refuse toute virgule (revue du 2027-01-02). Les axes des vecteurs passent par la même lecture. Le `NumericField` entier, qui a le focus clavier, ne lit son texte qu'à Entrée ou quand on le quitte : sinon le « 1 » tapé avant la virgule refusée changerait la valeur.

Les textes à plusieurs nombres séparés par des virgules (vecteurs, marges, couleurs) ne changent pas.

## Curseurs

`MGSlider` reçoit un format provider interne, posé par le seul éditeur de curseur de l'Inspector. Aucune culture de thread n'est changée : les écrans de jeu (y compris en Play) gardent la culture du PC.

## Appui

Chaque contrôle retient `PressedAt` de l'appui qu'il a reçu et le compare à `e.PressedArgs.PressedAt` au relâchement. Les contrôles ne reçoivent un appui que sur leur partie visible et non couverte (`ActualLayoutBounds`), ce qui règle aussi les zones cachées par le défilement. `WasPressedInside` est supprimé (ADR MGUI 0079).
