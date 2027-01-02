## Why

Sur un PC dont le séparateur décimal est la virgule, « 1,5 » tapé dans l'éditeur est refusé par certains champs et lu 15 par les champs entiers de l'Inspector, et la valeur écrite à côté d'un curseur s'affiche « 1,00 » à côté de champs qui montrent « 2.5 ». Par ailleurs, la revue du 2027-01-02 a montré qu'un relâchement peut encore agir sur un contrôle qui s'est agrandi sous le point d'appui, ou sur une partie cachée par le défilement.

## What Changes

- Tous les champs décimaux de l'éditeur lisent une virgule unique comme séparateur décimal, avec la lecture déjà faite par les champs numériques de l'Inspector (ADR MGUI 0053), partagée et non recopiée.
- Les champs entiers refusent « 1,5 » au lieu de le lire 15.
- La valeur à côté des curseurs de l'Inspector s'écrit avec un point ; les curseurs des écrans de jeu ne changent pas.
- Six contrôles MGUI n'agissent au relâchement que s'ils ont eux-mêmes reçu l'appui.
- Le sélecteur de couleur montre la couleur pendant le choix ; un clic dehors ou Entrée la garde, Échap remet la précédente, un choix fait une seule entrée d'annulation, et la fenêtre reste entière à l'écran (option additive de MGUI, ADR MGUI 0080).
- Retaper sur une sélection un texte identique enlève la sélection ; Échap dans un champ entier en cours de saisie remet la valeur d'avant.
- Les fichiers enregistrés gardent le point ; le runtime ne change pas.

## Capabilities

### New Capabilities
- `editor-number-input` : lecture et affichage des nombres tapés dans l'éditeur.
- `editor-color-picking` : choix d'une couleur dans l'éditeur.

### Modified Capabilities

## Impact

`CasaEngine.Editor`, sous-module `MGUI` (`MGUI.Core`), `CasaEngine.Tests`, `MGUI.Tests`, `docs/editor/`, ADR MGUI 0053, 0079 et 0080. API publique additive : `MGColorField.PreviewWhileEditing`, `MGColorPickerPopup.PreviewWhileEditing` (fausses par défaut, le geste des jeux ne change pas ; leur fenêtre de sélecteur grandit à son contenu, de 220 à 230 avec alpha et texte).
