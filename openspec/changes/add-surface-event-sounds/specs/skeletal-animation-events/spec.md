## ADDED Requirements

### Requirement: Sons par surface d'un événement

Le moteur SHALL lire la clé optionnelle `surfaces` du `sound` d'un événement de clip à squelette : un tableau d'objets `{ surface, sound_asset_id }`, tous deux requis. Le `sound_asset_id` du `sound` SHALL rester requis et servir de son par défaut ; `volume`, `bone`, `follow` et `group` SHALL s'appliquer au son choisi.

Source : `CasaEngine/Framework/Assets/Animations/AnimationEventAssetJsonSerializer.cs`

#### Scenario: Entrée de surface

- **WHEN** un événement porte `"sound": { "sound_asset_id": "<défaut>", "bone": "LeftFoot", "surfaces": [ { "surface": "wood", "sound_asset_id": "<bois>" } ] }`
- **THEN** le clip chargé a un son par défaut `<défaut>` et une entrée `wood` → `<bois>`, à l'os `LeftFoot`

### Requirement: Aller-retour des sons par surface

Un `surfaces` vide ne SHALL pas être écrit ; l'ordre des entrées SHALL être conservé. La clé SHALL être lue aussi dans `animation_events` d'un `.model` et conservée à l'aller-retour d'un `.anim2d`, sans y être jouée.

Source : `CasaEngine.EditorServices/Animations/AnimationEventAssetJsonWriter.cs`

#### Scenario: Aller-retour avec surfaces

- **WHEN** un `.skeletonAnim` dont un `sound` porte deux entrées `wood` puis `grass` est chargé puis sauvegardé
- **THEN** le fichier réécrit porte les deux entrées dans le même ordre

#### Scenario: Événement d'ADR-0444 inchangé

- **WHEN** un `.skeletonAnim` dont les `sound` n'ont pas de `surfaces` est chargé puis sauvegardé
- **THEN** le fichier réécrit est identique à celui d'avant ce changement

### Requirement: Validation des sons par surface

Le moteur SHALL refuser à la lecture du fichier un `surfaces` qui n'est pas un tableau ou une entrée mal typée. Il SHALL refuser à la création du clip, avec un message qui nomme le clip, l'événement et la clé, une `surface` vide, un `sound_asset_id` d'entrée vide, et deux `surface` égales sans tenir compte de la casse.

#### Scenario: Surface en double

- **WHEN** un événement porte deux entrées `"surface": "Wood"` et `"surface": "wood"`
- **THEN** la création du clip échoue avec un message qui nomme le clip, l'événement et `surfaces`

### Requirement: Valeurs facultatives mal typées d'un son d'événement

Le moteur SHALL donner leur valeur par défaut aux clés `volume`, `follow`, `bone` et `group` d'un `sound` quand leur type est faux, avec un avertissement qui nomme l'asset, l'événement et la clé. Une clé absente ou nulle SHALL prendre sa valeur par défaut sans avertissement.

Source : `CasaEngine/Framework/Assets/Animations/AnimationEventAssetJsonSerializer.cs`

#### Scenario: Volume en texte

- **WHEN** un événement porte un `sound` valide dont `volume` vaut `"loud"`
- **THEN** le clip est chargé, le volume vaut 1 et un avertissement nomme le clip, l'événement et `volume`

### Requirement: Son d'entrée non chargé

Un `.sound` d'entrée qui ne peut pas être chargé SHALL être journalisé une fois au chargement ; l'entrée ne SHALL alors rien jouer, et le défaut ne SHALL pas être joué à sa place.

#### Scenario: Son d'entrée introuvable

- **WHEN** le `.sound` de l'entrée `wood` n'existe pas et qu'une entité sur un sol de tag `wood` franchit l'événement
- **THEN** aucun son n'est joué, sans exception

### Requirement: Choix du son selon la surface

Pour un événement qui a des `surfaces`, le moteur SHALL lire une fois par mise à jour le tag du sol sous l'entité (capacité `ground-surface`) et jouer l'entrée dont `surface` lui est égale sans tenir compte de la casse ; sans tag ou sans entrée, il SHALL jouer le défaut. Le choix ne SHALL allouer aucune mémoire managée ni lire aucun fichier.

Source : `CasaEngine/Framework/Scene/Entities/Components/AnimationEventSoundPlayer.cs:148-187`, `:240-282`

#### Scenario: Pas sur bois

- **WHEN** une entité dont le sol a le tag `wood` franchit un événement dont le `sound` a une entrée `wood`
- **THEN** le `.sound` de l'entrée `wood` est joué, à l'os du `sound`, et pas le défaut

#### Scenario: Surface inconnue

- **WHEN** le tag du sol est `stone` et que l'événement n'a pas d'entrée `stone`
- **THEN** le son par défaut est joué

#### Scenario: Aucun sol

- **WHEN** l'entité n'a pas de contrôleur au sol et que le monde n'a pas de champ de collision
- **THEN** le son par défaut est joué

### Requirement: Règles d'ADR-0444 conservées par le choix

Le choix de surface ne SHALL changer ni la file, ni le dédoublonnage par événement et par groupe, ni la position, le suivi et le groupe par composant. Dans un monde dont la politique est `IsEditorPreview`, rien ne SHALL être joué et aucun sol ne SHALL être lu.

#### Scenario: Groupe conservé

- **WHEN** deux événements du groupe `feet` sont franchis dans des mises à jour successives sur des sols `wood` puis `grass`
- **THEN** la voix du premier pas est arrêtée au départ du second

#### Scenario: Aperçu de l'éditeur

- **WHEN** l'événement est franchi dans un monde dont la politique est `IsEditorPreview`
- **THEN** aucun son n'est joué et aucun échantillon du champ n'est pris
