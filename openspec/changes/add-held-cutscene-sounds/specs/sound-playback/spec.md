## ADDED Requirements

### Requirement: Région de boucle d'un effet sonore

Le moteur SHALL jouer un son bouclé gardé en mémoire une fois depuis son début, puis en boucle de `loop_start_sample` à la fin des données du fichier joué. `loop_start_sample` compte des échantillons par canal à la cadence du fichier ; 0, la valeur par défaut, SHALL boucler sur tout le fichier. Un son non bouclé SHALL ignorer la clé.

Source : `CasaEngine/Framework/Audio/AudioService.cs`, `CasaEngine/Framework/Audio/SoundAsset.cs`, `CasaEngine/Framework/Audio/PcmAudioClip.cs`

#### Scenario: Attaque puis boucle

- **WHEN** un son de 3000 échantillons, bouclé, gardé en mémoire, avec `loop_start_sample` à 1000, est joué sur le backend logiciel
- **THEN** les échantillons 0 à 2999 sont joués une fois, puis seuls les échantillons 1000 à 2999 se répètent

#### Scenario: Clé absente

- **WHEN** un son bouclé n'a pas de `loop_start_sample`
- **THEN** il boucle sur tout le fichier, comme avant

#### Scenario: Début au-delà des données

- **WHEN** `loop_start_sample` est supérieur ou égal au nombre d'échantillons du fichier joué
- **THEN** un avertissement nomme le son, et la boucle porte sur tout le fichier

### Requirement: Son en flux

Un son en flux SHALL garder son début de boucle, appliqué par le lecteur de musique, et SHALL rester refusé par la lecture d'un effet sonore.

Source : `CasaEngine/Framework/Audio/Streaming/MusicPlayer.cs`, `CasaEngine/Framework/Audio/AudioService.cs`

#### Scenario: Effet sonore en flux

- **WHEN** un asset en flux est joué comme effet sonore
- **THEN** aucune voix n'est lancée, et un message nomme le son

### Requirement: Réglage du début de boucle dans l'éditeur

L'inspecteur d'un son SHALL montrer le début de boucle en échantillons, modifiable seulement si le son boucle, avec annulation et rétablissement. L'écoute SHALL jouer la région. L'enregistrement SHALL écrire la clé seulement si elle est non nulle.

Source : `CasaEngine.Editor/Controls/SoundAssetInspectorPanel.cs`, `CasaEngine.EditorServices/EditorAssetJsonSerializer.cs`

#### Scenario: Modification annulée

- **WHEN** l'utilisateur change le début de boucle, puis annule
- **THEN** le son retrouve sa valeur, et l'enregistrement donne les octets d'origine

#### Scenario: Son existant

- **WHEN** un son sans `loop_start_sample` est ouvert puis enregistré sans modification
- **THEN** la clé n'apparaît pas dans le fichier
