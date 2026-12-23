## ADDED Requirements

### Requirement: Écriture du document par un outil

Un outil SHALL pouvoir écrire, avec le code du moteur et sans écran ouvert ni élément d'interface vivant, le document `animation` d'une entrée de `ui_animations`, en nommant les éléments XAML visés par ses nœuds. Le document écrit SHALL être celui que l'écran relit au chargement. L'écriture SHALL refuser, avec un message qui nomme le nœud fautif, ce que le format refuse et un nom d'élément vide.

#### Scenario: Animation écrite par un outil puis jouée

- **WHEN** un outil écrit une séquence dont un nœud propriété `RenderTransform.Translation` de `-320,0` à `0,0` sur 0,2 s nomme l'élément `logo`, et un écran dont le XAML déclare `logo` la déclare dans `ui_animations`
- **THEN** l'écran se charge, et la lecture de l'animation fait glisser `logo` de 320 pixels vers sa place en 0,2 s

#### Scenario: Nom d'élément vide

- **WHEN** un outil écrit un document dont un nœud reçoit un nom d'élément vide
- **THEN** l'écriture échoue avec une erreur qui nomme ce nœud par son chemin dans l'arbre

#### Scenario: Chemin de propriété inconnu

- **WHEN** un outil écrit un nœud propriété dont le chemin n'est pas un chemin animable connu
- **THEN** l'écriture échoue avec une erreur qui nomme ce nœud, comme pour un document écrit depuis un écran ouvert
