# Tâches

Périmètre approuvé par l'auteur le 2027-01-02. Branche créée depuis `main` (`26ae6dd8d`), MGUI depuis `develop` (`140f9ae5`).

- [x] ✅ 1. `fix(inspector)` MGUI puis moteur : lecture partagée, champs entiers qui refusent « 1,5 ». Validation : tests rouges puis verts.
- [x] ✅ 2. `fix(editor)` : les champs de l'éditeur utilisent la lecture partagée. Validation : tests rouges puis verts.
- [x] ✅ 3. `fix(editor)` : valeur des curseurs de l'Inspector avec un point. Validation : tests rouges puis verts.
- [x] ✅ 4. `fix(controls)` MGUI : un contrôle n'agit que sur un appui qu'il a reçu. Validation : tests rouges puis verts.
- [x] ✅ 5. `docs` et validation : documentation de l'éditeur, ADR, builds, bundle MGUI.
- [x] ✅ 6. `fix` : corrections de la revue du 2027-01-02 (entiers sans aucune virgule, axes des vecteurs, « Zoom steps per notch » lu à la validation). Validation : tests rouges puis verts.
- [x] ✅ 7. `fix(editor)` : le nombre tapé dans « Zoom steps per notch » est pris au changement d'onglet, à la fermeture du panneau et à la sortie de l'éditeur ; test d'Entrée. Validation : tests rouges puis verts (la sortie de l'éditeur est testée par la même suite d'appels, `OnExiting` n'est pas joué).
- [x] ✅ 8. `feat` : sélecteur de couleur (aperçu en direct, clic dehors qui garde, Échap qui remet, une seule entrée d'annulation, fenêtre entière). Validation : tests MGUI et moteur ; essai dans l'éditeur en tâche 11.
- [x] ✅ 9. `fix(textbox)` MGUI : un texte identique retapé sur une sélection enlève la sélection. Validation : test rouge puis vert.
- [x] ✅ 10. `fix(editor)` : Échap dans un champ entier en cours de saisie remet la valeur d'avant. Validation : test rouge puis vert.
- [x] ✅ 11. Essai dans l'éditeur (`input.replay`, captures `couleur-lot9-*.png`), bundle MGUI, arrêt pour relecture. Vu : matériau, clé de dégradé, clé de `.vfx`, teinte ambiante du monde ; pas d'écran de graphe avec champ de couleur sur cette branche, et aucun champ de couleur dans les préférences.
- [x] ✅ 12. `fix(editor)` : revue du sélecteur (sortie et `project.save` avec le sélecteur ouvert, commande à distance pendant le choix, bande blanche masquée, clic dehors dans la vue 3D : il traversait jusqu'à la vue et changeait la sélection, il ne fait plus que fermer le sélecteur). Validation : tests rouges puis verts.

  **Suite complète.** Lot jour 9 (`integration/day-lot-9`, `2cbe37f33`, MGUI `0421eae0d`), 2027-01-02 : suite complète par groupes sous le chien de garde, MGUI 6135 tests réussis (24 groupes), moteur 26197 réussis et 1 mesure non lancée (43 groupes), aucun échec. Les tâches encore ouvertes le restent.

## Points ouverts

Aucun.
