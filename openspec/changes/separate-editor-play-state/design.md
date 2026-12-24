# Conception

## Dossier des sauvegardes

L'éditeur pose à son démarrage, sur `GameSettings.SaveGames`, un fournisseur de dossier interrogé à chaque appel : le dossier suit le projet ouvert et reste posé après Stop, donc du code du jeu encore vivant n'atteint pas le vrai dossier. Aucune API publique ne change.

Le dossier est calculé par l'éditeur (`EditorPlaySaveGameFolder`) : `%LOCALAPPDATA%\<ProjectName>.editor-play-<clé>\SaveGames`, la clé venant du chemin du dossier du projet. Un nom de projet ne contient pas de point, donc aucun jeu ne peut avoir ce dossier. Écarté : un dossier dans le projet (versionné), et une propriété publique du service.

## Sourdine

La session note la sourdine de chaque bus (bus Editor exclu), celle du lecteur de musique de MonoGame et `IsAudioMuted` des réglages, et les rétablit à la fin. Toutes les fins passent par là : arrêt, démarrage en échec, arrêt sur erreur, fermeture de l'éditeur.

Autour du début et de la fin, l'éditeur retire les sourdines et solos des documents de mixeur ouverts, puis les repose : la session ne les note ni ne les retire.

Décision enregistrée dans ADR-0454.
