# Spec Delta

## ADDED Requirements

### Requirement: Action FadeSound

Le moteur SHALL fournir FadeSound (`name`, `target_volume` de 0 à 1, `duration_seconds` supérieur ou égal à 0), qui amène linéairement le volume des sons tenus de ce nom (ADR-0419) à la cible, depuis le volume atteint, et attend la durée. `target_volume` SHALL avoir la même échelle que `volume` de PlaySound : 1 est le volume propre du son.

Source : `CasaEngine/Framework/Audio/AudioService.cs`, `CasaEngine/Framework/Cutscenes/CutsceneActionCoroutineFactory.cs`

#### Scenario: Volume propre du son

- **WHEN** l'asset a un volume de 0,5 et que FadeSound vise 1
- **THEN** la voix atteint 0,5, comme avec PlaySound et `"volume": 1`

#### Scenario: Durée nulle

- **WHEN** FadeSound porte `"duration_seconds": 0`
- **THEN** le volume visé s'applique aussitôt

#### Scenario: Volume nul

- **WHEN** FadeSound amène un son à 0
- **THEN** le son reste en cours, et un autre FadeSound peut le remonter

#### Scenario: Fondu interrompu par un autre

- **WHEN** un second FadeSound vise le même son avant la fin du premier
- **THEN** le volume repart de la valeur atteinte, sans saut

### Requirement: Nom de son absent ou terminé

La validation SHALL refuser un FadeSound dont le nom n'est donné par aucun PlaySound de la cinématique. À la lecture, un son terminé, pas encore lancé ou refusé par le service audio SHALL être ignoré sans erreur ; FadeSound SHALL quand même attendre sa durée, pour que le rythme de la scène ne dépende pas de l'audio.

Source : `CasaEngine/Framework/Cutscenes/CutsceneValidator.cs`

#### Scenario: Nom inconnu

- **WHEN** FadeSound nomme un son qu'aucun PlaySound ne déclare
- **THEN** la validation produit une erreur qui cite ce nom

#### Scenario: Son déjà terminé

- **WHEN** FadeSound dure une seconde et vise un son déjà fini
- **THEN** l'action dure une seconde et la cinématique continue

### Requirement: Son lié à la cinématique

PlaySound SHALL accepter `"lifetime": "Cutscene"` : la voix SHALL s'arrêter à la fin, à l'arrêt, à l'échec ou au remplacement de la lecture. PlayMusic SHALL refuser `Cutscene` à la validation.

Source : `CasaEngine/Framework/Cutscenes/CutsceneAudioLifetime.cs`

#### Scenario: Scène passée par le joueur

- **WHEN** la cinématique est arrêtée pendant un son en boucle de durée de vie `Cutscene`
- **THEN** le son s'arrête

### Requirement: Fondus de sons indépendants de la cadence

À un même temps écoulé, le volume atteint SHALL être le même à 30, 60 et 144 mises à jour par seconde, et le volume final SHALL être exact.

Source : `CasaEngine/Framework/Audio/AudioService.cs`

#### Scenario: Trois cadences

- **WHEN** le même fondu est joué à 30, 60 et 144 mises à jour par seconde
- **THEN** le volume à mi-durée et le volume final sont égaux
