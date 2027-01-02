# Tâches

Périmètre approuvé par l'auteur le 2027-01-02. Branche créée depuis `main` (`26ae6dd8d`), MGUI depuis `develop` (`140f9ae5`).

- [x] ✅ 1. `fix(inspector)` MGUI puis moteur : lecture partagée, champs entiers qui refusent « 1,5 ». Validation : tests rouges puis verts.
- [x] ✅ 2. `fix(editor)` : les champs de l'éditeur utilisent la lecture partagée. Validation : tests rouges puis verts.
- [x] ✅ 3. `fix(editor)` : valeur des curseurs de l'Inspector avec un point. Validation : tests rouges puis verts.
- [x] ✅ 4. `fix(controls)` MGUI : un contrôle n'agit que sur un appui qu'il a reçu. Validation : tests rouges puis verts.
- [x] ✅ 5. `docs` et validation : documentation de l'éditeur, ADR, builds, bundle MGUI.
- [x] ✅ 6. `fix` : corrections de la revue du 2027-01-02 (entiers sans aucune virgule, axes des vecteurs, « Zoom steps per notch » lu à la validation). Validation : tests rouges puis verts.
- [x] ✅ 7. `fix(editor)` : le nombre tapé dans « Zoom steps per notch » est pris au changement d'onglet, à la fermeture du panneau et à la sortie de l'éditeur ; test d'Entrée. Validation : tests rouges puis verts (la sortie de l'éditeur est testée par la même suite d'appels, `OnExiting` n'est pas joué).

## Points ouverts

Aucun.
