## Purpose

Moment où une coroutine arrêtée libère ce qu'elle tient, et comportement d'une attente réutilisée.

## ADDED Requirements

### Requirement: Une coroutine arrêtée libère tout de suite
Arrêter une coroutine SHALL exécuter ses blocs `finally` avant la fin de l'appel ; une coroutine qui s'arrête elle-même SHALL les exécuter dans la même mise à jour (source : `CasaEngine/Framework/Scripting/Coroutines/CoroutineManager.cs`).

#### Scenario: Monde vidé puis abandonné
- **WHEN** un monde est vidé et ne reçoit plus de mise à jour
- **THEN** les blocs `finally` de ses coroutines ont été exécutés

#### Scenario: Erreur dans un finally
- **WHEN** toutes les coroutines sont arrêtées et que l'un des blocs lève une erreur
- **THEN** l'erreur est journalisée et les autres blocs s'exécutent

### Requirement: Une attente réutilisée attend de nouveau
Un `WaitForSeconds`, un `WaitForSecondsRealtime` ou un `WaitForFrames` fini, gardé et rendu une seconde fois, SHALL attendre sa durée ou son compte entier ; une attente abandonnée en route garde ce qui restait (source : `CasaEngine/Framework/Scripting/Coroutines/` ; décision de l'auteur du 2026-12-31).

#### Scenario: Attente dans une boucle
- **WHEN** une coroutine rend trois fois la même attente de 1 s
- **THEN** elle finit après 3 s
