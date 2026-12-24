# Conception

## Dossier des sauvegardes

La session du jeu (`GameSession`) redirige `GameSettings.SaveGames` vers le dossier que donne l'hôte, et le rend en dernière étape de la fin, après l'arrêt de l'instance du jeu qui peut encore sauvegarder. Le dossier est demandé au premier appel de sauvegarde, comme le dossier par défaut : un nom de projet refusé par le jeu est refusé de la même façon. Aucune API publique ne change.

Le dossier est calculé par l'éditeur (`EditorPlaySaveGameFolder`) : `%LOCALAPPDATA%\<ProjectName>.editor-play-<clé>\SaveGames`, la clé venant du chemin du dossier du projet. Un nom de projet ne contient pas de point, donc aucun jeu ne peut avoir ce dossier. Écarté : un dossier dans le projet (versionné), et une propriété publique du service.

## Sourdine

La session note la sourdine de chaque bus (bus Editor exclu), celle du lecteur de musique de MonoGame et `IsAudioMuted` des réglages, et les rétablit à la fin. Toutes les fins passent par là : arrêt, démarrage en échec, arrêt sur erreur, fermeture de l'éditeur.

Décision enregistrée dans ADR-0454.
