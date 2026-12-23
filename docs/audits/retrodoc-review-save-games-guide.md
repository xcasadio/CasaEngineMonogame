# Revue du système S08 — sauvegardes de partie

- Date : 2026-12-23
- Commit lu : `3a6ca7667`
- Objet : audit de revue du système S08, sauvegardes de partie, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.15). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S08 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

Commit lu : `3a6ca7667` (HEAD de la branche `xcasadio/docs-retrodocumentation-workflow-review`).

**Lu en entier :**
- `CasaEngine/Framework/SaveGames/` (14 fichiers, 3 084 lignes) : `SaveGameService.cs` (341), `SaveGameFileStorage.cs` (432), `SaveGameEnvelope.cs` (378), `SaveGameArchive.cs` (541), `BinarySaveGameArchive.cs` (483), `JsonSaveGameArchive.cs` (437), `SaveGameNames.cs` (83), `SaveGameSlotInfo.cs` (106), `SaveGameLoadResult.cs` (66), `SaveGameSaveResult.cs` (62), `SaveGameFormat.cs` (42), `Crc32.cs` (42), `ISaveGameData.cs` (38), `SaveGameDataException.cs` (33).
- `CasaEngine.Demos/Demos/SaveGameDemo.cs` (298).
- `CasaEngine/Core/Serialization/JsonHelper.cs` (191) et `CasaEngine/Core/Serialization/ISerializable.cs` (8), pour les doublons candidats de la fiche.
- `docs/decisions/0044-runtime-save-games.md` (74).
- `docs/engine/save-games.md` (118), lu comme source et non comme preuve.
- La fiche S08 de `docs/audits/retrodoc-audit-systems.md` (lignes 262-285).

**Lu en partie :**
- `CasaEngine.Tests/SaveGames/SaveGameFileStorageTests.cs:260-289` (test des noms de fichiers posés à la main). Les sept fichiers de tests ne sont lus que par `rg` (nombre de `[Fact]`/`[Theory]` : 26, 23, 28, 30, 24, 27 ; le septième, `SaveGameFormatTestSupport.cs`, est un support).
- `CasaEngine.Editor/Remote/EditorRemoteValidation.cs:1-60`, pour le doublon X3.
- `CasaEngine/Framework/Application/GameSettings.cs:19` et `CasaEngine.Demos/DemosGame.cs:191`, par `rg` seulement.
- `docs/audits/retrodoc-review-sprites.md` (modèle) : en-tête, D1-D2, P1, X1, sections 4 à 7.

## 1. Défauts de code

### D1 — `ListSlots` omet des slots que `Exists` et `TryLoad` trouvent
- Gravité : mineur
- Fichier : `CasaEngine/Framework/SaveGames/SaveGameFileStorage.cs:275-284`, comparé à `SaveGameFileStorage.cs:110-113` et `:386-391`
- Symbole : `SaveGameFileStorage.EnumerateSlots`, comparé à `SaveGameFileStorage.Exists` et `GetSlotPath`
- Preuve :
  - la liste filtre par comparaison ordinale : `string.Equals(Path.GetExtension(fileName), SaveGameNames.SlotFileExtension, StringComparison.Ordinal)` (ligne 275), puis `SaveGameNames.IsValidSlotName(slotName)` (ligne 281), qui n'accepte que `[a-z0-9_-]` (`SaveGameNames.cs:18`) ;
  - `Exists` et `TryRead` ouvrent le chemin `Path.Combine(ResolveFolderPath(), slotName + ".sav")` (lignes 112, 127, 390) ;
  - le test `EnumerateSlots_IgnoresHandPlacedInvalidNamesAndExtensions` pose `"Upper.sav"`, `"upper.SAV"`, `"other.Sav"` et attend la seule liste `{ "valid" }` (`SaveGameFileStorageTests.cs:267, 277`).
- Faits : un fichier posé à la main sous le nom `upper.SAV` ou `Upper.sav` est exclu de `ListSlots`. Le code ne fait rien pour que `Exists("upper")` et `TryLoad("upper", ...)` le refusent aussi.
- Hypothèses : sur un système de fichiers insensible à la casse (NTFS par défaut sous Windows), `Exists("upper")` rend `true` et `TryLoad` charge ce fichier, alors que le menu de chargement d'un jeu, construit avec `ListSlots`, ne l'affiche pas. Les fichiers écrits par le moteur sont toujours en minuscules : le cas ne se produit qu'avec un fichier renommé ou copié à la main.

### D2 — Un slot verrouillé est journalisé deux fois en erreur par `ListSlots`
- Gravité : mineur
- Fichier : `CasaEngine/Framework/SaveGames/SaveGameService.cs:254-273`, `SaveGameFileStorage.cs:346-379` et `:120-167`
- Symbole : `SaveGameService.ReadSlotInfo`
- Preuve :
  - `_storage.TryGetLastWriteTimeUtc(slot, out DateTime lastWriteTime)` (ligne 254), dont l'échec passe par `LogIoError("last-write time read", ...)` (`SaveGameFileStorage.cs:373, 377`) ;
  - puis `_storage.TryRead(slot, out byte[] fileBytes)` (ligne 263), dont l'échec passe par `LogIoError("read", ...)` (`SaveGameFileStorage.cs:161, 165`) ;
  - `LogIoError` appelle `Logs.WriteError(message)` (`SaveGameFileStorage.cs:429`).
- Faits : pour un même fichier refusé par le système (verrou, accès refusé), chaque `ListSlots` écrit deux erreurs, l'une pour la date, l'autre pour la lecture. Le commentaire de la ligne 260 (« A time the file system could not give is logged by the storage; the slot is still listed ») prévoit le premier message, pas le doublon.
- Hypothèses : aucune.

### D3 — `Delete` et `Exists` peuvent répondre « absent » pour un fichier inaccessible
- Gravité : question
- Fichier : `CasaEngine/Framework/SaveGames/SaveGameFileStorage.cs:110-113` et `:230-252`
- Symbole : `SaveGameFileStorage.Exists`, `SaveGameFileStorage.Delete`
- Preuve :
  - `return File.Exists(GetSlotPath(slotName));` (ligne 112) ;
  - `if (!File.Exists(slotPath)) { return SaveGameStorageResult.NotFound; }` (lignes 236-239) ;
  - `SaveGameService.Delete` transforme `NotFound` en `SaveGameSaveStatus.NotFound`, non journalisé (`SaveGameService.cs:211-212`, `SaveGameSaveResult.cs:12`) ;
  - `SaveGameSaveResult.cs:28` promet `IoError` pour « locked file, access denied ».
- Faits : `Delete` décide « slot absent » sur le seul résultat de `File.Exists`, sans exception à attraper. `TryRead` et `TryGetLastWriteTimeUtc`, eux, ouvrent le fichier et distinguent `NotFound` de `IoError` par le type d'exception (lignes 151-166, 363-378).
- Hypothèses : `File.Exists` de .NET rend `false` quand l'appelant n'a pas le droit de lire le dossier (comportement documenté par .NET, non vérifié dans cette session). Dans ce cas, `Delete` rend `NotFound` sans log au lieu d'`IoError`, et `Exists` rend `false` pour un slot que `TryLoad` signale en `IoError`. À trancher par l'auteur : est-ce acceptable pour un dossier de l'utilisateur ?

### D4 — La lampe de la démo ne dit pas toujours si le fichier existe
- Gravité : mineur
- Fichier : `CasaEngine.Demos/Demos/SaveGameDemo.cs:150-154`, `:247-265`, `:87`
- Symbole : `SaveGameDemo.Initialize`, `SaveGameDemo.LoadGame`
- Preuve :
  - `HideMarker(); if (_saves.Exists(SlotName)) { LoadGame(); }` (lignes 150-154) ;
  - `LoadGame` rend la main sans rien changer quand le chargement échoue (lignes 250-254) ou quand la position est hors du sol (lignes 257-261) ; seul `ShowMarker` passe la lampe au vert (ligne 279) ;
  - le texte affiché : « The lamp at the back is green while the slot file exists, grey when there is no save. » (ligne 87).
- Faits : au démarrage, un fichier `demo.sav` présent mais corrompu, d'une version plus récente, ou édité hors du sol laisse la lampe grise et le marqueur caché, alors que le fichier existe. Le texte de la démo est alors faux.
- Hypothèses : aucune. C'est sans effet sur le service lui-même.

## 2. Imitations du matériel PSX

### 2.1 Établies

Aucune relevée à la lecture. Cherché : `rg -i "psx|playstation|alundra|decompil|frame"` dans `CasaEngine/Framework/SaveGames/` et `SaveGameDemo.cs` (seuls résultats : `DemoCameraFraming.Frame` et un commentaire « never every frame », sans rapport). ADR-0044 nomme le portage d'Alundra comme premier consommateur (`0044-runtime-save-games.md:7`, D5 ligne 46), mais rien dans le code n'imite le matériel : pas de bloc de carte mémoire, pas de taille de 128 Kio (la limite est 1 Mio, `SaveGameFileStorage.cs:49`), pas d'en-tête de carte. Le modèle cité est celui d'Unreal, Godot et Unity (`0044-runtime-save-games.md:20-24`).

### 2.2 Hypothèses, à confirmer par l'auteur

Aucune relevée à la lecture. Aucune partie du système n'avance par frame : le service est synchrone, sans `Update` (`SaveGameService.cs:33`). La démo déplace le cube avec le temps écoulé (`SaveGameDemo.cs:169, 217`).

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Contrôle des surrogates UTF-16 écrit deux fois
- Fichiers et symboles :
  - A = `SaveGameEnvelope.IsWellFormedUtf16` (`SaveGameEnvelope.cs:298-314`) ;
  - B = la boucle de `SaveGameArchive.ThrowIfInvalidString` (`SaveGameArchive.cs:451-464`).
- Preuve : la même condition `if (char.IsHighSurrogate(c) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1])) { i++; } else if (char.IsSurrogate(c))` aux lignes 303-307 de A et 454-458 de B. B rend en plus l'index fautif dans son message (ligne 462).
- Ce qu'ils font en commun : refuser une chaîne avec un surrogate isolé, que l'UTF-8 strict ne peut pas encoder.
- Qui appelle A : `SaveGameEnvelope.ValidateAndSortMetadata` (lignes 326, 336) et `JsonSaveGameArchive.TryOpenFile` (ligne 218). Qui appelle B : `SaveGameArchive.Value(string, ref string)` (lignes 176, 181).
- Systèmes qui en dépendent : S08 seulement.
- Piste : B pourrait appeler une variante de A qui rend l'index.

### X2 — Lecture d'une chaîne préfixée par sa longueur écrite deux fois dans le format binaire
- Fichiers et symboles :
  - A = `BinarySaveGameArchive.TryReadMetadataString` (`BinarySaveGameArchive.cs:339-375`) ;
  - B = `BinarySaveGameArchive.ReadStringCore` (`BinarySaveGameArchive.cs:257-283`).
- Preuve : les deux lisent un int32 de longueur, refusent `length < 0` (lignes 350 et 260), refusent `length > end - position` (lignes 356 et 265), décodent par `SaveGameEnvelope.StrictUtf8.GetString` et attrapent `DecoderFallbackException` (lignes 362-370 et 272-279). A rend une erreur en sortie, B lève une `SaveGameDataException`.
- Ce qu'ils font en commun : décoder une chaîne UTF-8 bornée.
- Qui appelle A : `BinarySaveGameArchive.TryOpenFile` (lignes 184-185), pour les métadonnées. Qui appelle B : `SaveGameArchive.Value(string, ref string)` (`SaveGameArchive.cs:175`), pour la charge utile.
- Systèmes qui en dépendent : S08 seulement.
- Piste : un seul décodeur borné, l'appelant choisissant entre résultat et exception.

### X3 — Liste des noms de périphériques réservés de Windows écrite deux fois
- Fichiers et symboles :
  - A = `SaveGameNames.WindowsReservedNames` et `IsWindowsReservedName` (`CasaEngine/Framework/SaveGames/SaveGameNames.cs:21-26, 68-82`) ;
  - B = `EditorRemoteValidation.ReservedDeviceNames` et `IsValidWorldName` (`CasaEngine.Editor/Remote/EditorRemoteValidation.cs:19-24, 30-46`).
- Preuve : les mêmes 22 noms, `"CON", "PRN", "AUX", "NUL", "COM1"…"COM9", "LPT1"…"LPT9"`, comparés en `StringComparison.OrdinalIgnoreCase` (A ligne 75, B ligne 39). Les deux s'accompagnent d'une expression régulière de nom de dossier proche : A `\A[A-Za-z0-9](?:[A-Za-z0-9 _-]{0,62}[A-Za-z0-9_-])?\z` (`SaveGameNames.cs:19`), B `^[A-Za-z0-9_][A-Za-z0-9 _-]{0,63}$` plus `name.EndsWith(' ')` (`EditorRemoteValidation.cs:26, 32`).
- Différences : A retire une extension avant la comparaison (`con.txt` refusé, lignes 70-71), B compare le nom entier ; A interdit `_` en premier caractère, B l'accepte.
- Ce qu'ils font en commun : refuser un nom de fichier que Windows réserve.
- Qui appelle A : `SaveGameNames.IsValidSlotName` et `IsValidProjectFolderName` (lignes 36, 47), donc tout le stockage des sauvegardes. Qui appelle B : la validation des noms de world du pilotage à distance de l'éditeur (ADR-0092, d'après la doc de la classe, ligne 11).
- Systèmes qui en dépendent : S08 (runtime) et le pilotage à distance de l'éditeur. La séparation runtime/éditeur (§9.9) n'empêche pas l'éditeur de réutiliser A, mais A est `internal`.
- Piste : à décider par l'auteur ; une aide commune dans `CasaEngine` serait une nouvelle API.

### 3.2 Candidats

Aucun nouveau candidat relevé à la lecture. Cherché : autres CRC-32 (`rg "0xEDB88320"` : seul `CasaEngine.Tests/Cutscenes/SpriteCutsceneSampleImages.cs:127`, dans les tests, hors audit), autres contrôles de surrogates (`rg "IsHighSurrogate"` : seulement X1), autres listes de noms réservés (X3). Les deux candidats de la fiche sont traités en section 4.

## 4. Réponses aux points de la fiche S08

1. Périmètre « 14 fichiers `.cs` » : confirmé (`fd` liste 14 fichiers).
2. « Taille maximale d'un slot 1 Mio (`SaveGameService.cs:64`) » : confirmé. La ligne 65 renvoie à `SaveGameFileStorage.MaxSlotSizeBytes = 1024 * 1024` (`SaveGameFileStorage.cs:49`), vérifié avant écriture (`SaveGameService.cs:99`) et avant allocation à la lecture (`SaveGameFileStorage.cs:129`).
3. « Format JSON ou binaire, enveloppé avec un CRC32 » : à corriger. Seul le binaire porte un CRC-32 ; le JSON n'a pas de somme de contrôle (`SaveGameEnvelope.cs:10` : « no checksum (debugging format) », `JsonSaveGameArchive.cs:9-10`).
4. « Les erreurs de fichier sont renvoyées en résultat et journalisées » : confirmé, avec deux réserves : D2 (double log) et D3 (`Delete`/`Exists` sur `File.Exists`). `NotFound` n'est pas journalisé, par choix (`SaveGameLoadResult.cs:12`).
5. Types d'entrée et lignes : tous confirmés (`SaveGameService` sealed ligne 36, `SaveGameArchive` abstrait ligne 61, `JsonSaveGameArchive` ligne 39, `BinarySaveGameArchive` ligne 34, `SaveGameEnvelope` ligne 79, `SaveGameFileStorage` ligne 46, `ISaveGameData` ligne 25, `Crc32` statique ligne 8). `ISaveGameData.Serialize` existe (`ISaveGameData.cs:37`).
6. Composants d'entité exposés : aucun, confirmé.
7. Outil d'éditeur associé : rien, confirmé par `rg "SaveGame"` hors du dossier et des tests (seuls résultats : `GameSettings.cs`, `DemosGame.cs`, `SaveGameDemo.cs`).
8. Démo `SaveGameDemo` (`CubeSave`, sauvegarde sur disque) : confirmée, inscrite dans `DemosGame.cs:191`. Elle construit son service sur un dossier à côté de l'exécutable (`SaveGameDemo.cs:42, 100`), comme le permet l'amendement de D4 d'ADR-0044. Défaut mineur D4.
9. Tests `CasaEngine.Tests/SaveGames/` (7 fichiers) : confirmé.
10. Fonctionnalité partielle : rien dans le code. Les reports d'ADR-0044 (API asynchrone, nettoyage des `.tmp` orphelins, chiffrement, etc., `0044-runtime-save-games.md:69-71`) sont des limites déclarées, pas des fonctions à moitié faites.
11. Mentions PSX ou décompilation : rien dans le code, confirmé. ADR-0044 nomme le portage d'Alundra comme consommateur (D5), sans imitation du matériel (section 2.1).
12. Soupçons d'imitation PSX : rien, confirmé (section 2.2).
13. Doublon candidat `JsonSaveGameArchive` / `JsonHelper` : écarté. `JsonHelper` est un jeu d'extensions de lecture permissives pour les assets, par `element.Value<T>()` sans contrôle de type ni de présence (`JsonHelper.cs:29-52`), et sans écriture. `JsonSaveGameArchive` lit et écrit de façon symétrique, contrôle le `JTokenType` de chaque valeur, refuse `null` et les entiers hors 64 bits (`JsonSaveGameArchive.cs:21-26, 252-261, 391-404`), et ne passe jamais par `JsonHelper`. Leur seul point commun est Newtonsoft `JToken`. La rigueur différente est voulue pour un fichier non fiable (ADR-0044, ligne 60).
14. Doublon candidat `ISerializable` / `ISaveGameData` : écarté. `ISerializable` n'a que `Load(JObject element)` (`ISerializable.cs:8`), en un seul sens et lié au JSON ; il est implémenté par 11 types de `CasaEngine` (`rg ": .*ISerializable\b"`), dont `AssetInfo` et `ObjectBase`. `ISaveGameData` a une méthode symétrique `Serialize(SaveGameArchive)` indépendante du format, plus `LatestDataVersion` (`ISaveGameData.cs:30-37`). Les deux ne sont pas interchangeables.
15. Limites de lecture de la fiche (`SaveGameService.cs` lu lignes 1-70, autres types en noms seuls) : levées, tout le dossier est lu en entier.

## 5. Rattachements (P21)

Rien à signaler. Remarques : le point d'accès `GameSettings.SaveGames` (`GameSettings.cs:19`) reste en S01, comme l'a déjà noté `retrodoc-review-application-and-game-loop.md:380` ; le dossier par défaut dépend de `GameSettings.ProjectSettings.ProjectName` (`SaveGameFileStorage.cs:68`), donc de la configuration de projet, sans que cela appelle un déplacement.

## 6. Limites de lecture

- Tests : lus seulement par `rg` et sur `SaveGameFileStorageTests.cs:260-289`, comme preuve d'usage ; je ne les ai pas relus pour vérifier qu'ils couvrent chaque chemin.
- Le comportement de `File.Exists` sur un dossier refusé (D3) et l'insensibilité à la casse de NTFS (D1) viennent de la documentation de .NET et de Windows, pas d'une lecture faite dans cette session : ils restent des hypothèses.
- `Logs.WriteError` et `Logs.WriteWarning` (`CasaEngine.Core.Logging`) ne sont pas lus.
- Je n'ai utilisé ni CodeGraph ni Serena : les appelants viennent de `rg` sur `*.cs`, et l'absence d'un appelant dans `rg` n'est pas une preuve absolue.
- Choix examinés et écartés comme défauts, parce qu'ils sont documentés comme voulus : la version de conteneur binaire lue avant le CRC, ce qui fait d'une corruption de ces 4 octets un `UnsupportedContainer` et non un `Corrupted` (`BinarySaveGameArchive.cs:22-23`) ; aucune synchronisation du dossier après `File.Move` (`save-games.md` dans `docs/engine/`, section Limits) ; les `.tmp` orphelins (ADR-0044, ligne 70).
- Écart relevé au passage dans la doc `save-games.md` de `docs/engine/` (ligne 67) : elle donne `^[a-z0-9_-]{1,32}$` pour les noms de slot, alors que le code utilise `\A…\z`, justement pour refuser `"slot\n"` (`SaveGameNames.cs:16-18`). C'est un point de doc, pas un défaut de code.
- Aucun build ni test n'a été lancé, conformément à la consigne.

## 7. Décompte

- Défauts (D) : 4 (0 bloquant, 0 majeur, 3 mineurs, 1 question)
- Imitations PSX établies (P) : 0
- Hypothèses PSX (H) : 0
- Doublons constatés (X) : 3
- Doublons candidats (C) : 0
