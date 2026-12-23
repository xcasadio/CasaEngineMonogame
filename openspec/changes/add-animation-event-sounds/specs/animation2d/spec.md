## ADDED Requirements

### Requirement: Son d'un événement conservé

Le moteur SHALL lire la clé optionnelle `sound` d'un événement de `.anim2d`, au même format que l'événement d'un clip à squelette, et la réécrire à l'identique à la sauvegarde ; dans ce changement, elle SHALL rester sans effet sur la lecture 2D : l'événement est déclenché comme un événement sans son, et aucun son n'est joué.

Source : `CasaEngine/Framework/Assets/Animations/AnimationEventAssetJsonSerializer.cs`, `CasaEngine/Framework/Assets/Animations/Animation2dData.cs:298`

#### Scenario: Son conservé sans être joué

- **WHEN** un `.anim2d` dont un événement porte une clé `sound` est chargé, joué puis sauvegardé
- **THEN** l'événement est déclenché sans qu'aucun son ne soit joué, et le fichier réécrit porte la même clé `sound`

#### Scenario: Événement sans son

- **WHEN** un `.anim2d` existant, sans clé `sound`, est chargé puis sauvegardé
- **THEN** le fichier réécrit est identique à celui d'avant ce changement
