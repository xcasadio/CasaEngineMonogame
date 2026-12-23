# Revue du système S20 — Audio

- Date : 2026-12-23
- Commit lu : `f422e1ab8`
- Objet : audit de revue du système S20, Audio, pour le chantier de rétrodocumentation (changement OpenSpec `retrodocument-engine-and-editor`, tâche 4.37). Il relève dans la même passe les défauts de code, les imitations du matériel PSX et les doublons.
- Méthode : lecture seule par un agent `general-purpose` en opus, à partir de la fiche S20 de [retrodoc-audit-systems.md](retrodoc-audit-systems.md) et des règles d'`AGENTS.md` §9. Le coordinateur a recopié le rapport de l'agent sans en changer le fond. La revue n'a lancé ni build ni test.
- Portée : rien n'est corrigé par ce chantier. Un défaut qui touche un comportement documenté est repris dans les limitations du document concerné, avec un lien vers cet audit. Les imitations PSX et les doublons seront repris dans les deux rapports globaux de fin de chantier. Un défaut trouvé plus tard, pendant la rédaction ou la vérification des documents, est ajouté dans une partie « Défauts ajoutés pendant la vérification des documents » (`design.md`, D26).
- Échelle de gravité : `bloquant` (plantage, perte de données, résultat faux), `majeur` (comportement contraire à une spec, à un ADR ou à une règle d'`AGENTS.md` §9), `mineur` (le reste), `question` (ne se tranche pas par le code).

## Périmètre lu

Commit lu : `3488c77ec` (HEAD). Outils : Read, `rg`, `fd`, `wc`, `sed` en lecture. Ni Serena ni CodeGraph : les appelants cités sont cherchés par `rg` sur le dépôt (tests compris, sauf mention).

**Lu en entier :**
- `CasaEngine/Framework/Audio/` (racine) : `AudioService.cs` (2681 lignes), `IAudioBackend.cs` (84), `AudioBackendSelection.cs` (58), `AudioBackendKind.cs` (13), `AudioVoiceHandle.cs` (56), `AudioVoiceState.cs` (12), `AudioFadeCompletion.cs` (11), `IAudioClip.cs` (18), `IAudioClipProvider.cs` (17), `IAudioClipSamples.cs` (17), `IStereoVoiceBackend.cs` (29), `IAudioStreamPositionBackend.cs` (28), `IAudioVoiceModulationBackend.cs` (38), `IAudioBusBackend.cs` (126), `IAudioMeteringBackend.cs` (94), `AudioLogThrottle.cs` (95), `AssetContentManagerAudioClipProvider.cs` (97), `PcmAudioClip.cs` (80), `ProjectAudioSettings.cs` (78), `SoundPlaybackOverrides.cs` (80), `AudioVoiceParameters.cs` (144), `SoundAsset.cs` (508), `SoundVariation.cs` (132).
- `Backends/` : `MonoGameAudioBackend.cs` (583), `MonoGameAudioClip.cs` (73), `NullAudioBackend.cs` (65), `SoftwareAudioBackend.cs` (1187).
- `Mixing/` : `AudioMixer.cs` (204), `AudioBus.cs` (245), `AudioBusSend.cs` (4), `AudioBusNames.cs` (42), `AudioMixerAsset.cs` (46), `AudioMixerBusData.cs` (33), `AudioMixerEffectData.cs` (67), `ProjectAudioMixer.cs` (97), `AudioMixerAssetApplier.cs` (463), `AudioMixerAssetValidator.cs` (536), `AudioMixerAssetJsonSerializer.cs` (264), `AudioMixerSnapshot.cs` (127).
- `Effects/` : `AudioEffect.cs` (59), `EffectDspState.cs` (43), `BiquadFilterType.cs` (17), `BiquadFilterEffect.cs` (206), `LimiterEffect.cs` (153), `DuckingEffect.cs` (185).
- `Software/` : `SoftwareMixer.cs` (2538), `SpscRingBuffer.cs` (74), `SampleChunk.cs` (25), `SampleChunkPool.cs` (86), `MixerMessages.cs` (135), `PsxSpuSource.cs` (451).
- `Psx/` : `PsxSpu.cs` (694), `PsxSpuReverb.cs` (229), `PsxSpuPort.cs` (176), `IPsxSpuHost.cs` (19), `PsxSpuHardwareTables.cs` (114), `PsxSpuDefaultReverbFir.cs` (51), `PsxSpuInterpolation.cs` (69).
- `Output/` : `IAudioOutput.cs` (45), `NullAudioOutput.cs` (29) ; `Output/OpenAl/` : `OpenAlAudioOutput.cs` (510), `OpenAlCallbackFeeder.cs` (267), `OpenAlRefillLoop.cs` (75), `OpenAlStream.cs` (59), `IOpenAlStream.cs` (22), `OpenAlLatencyWindow.cs` (81).
- `Decoding/` : `WavDecoder.cs` (361), `AdpcmDecoder.cs` (249), `OggDecoder.cs` (84), `PcmConversion.cs` (19).
- `Streaming/` : `MusicPlayer.cs` (651), `StreamingWorker.cs` (292), `StereoVoiceMixer.cs` (383), `WavStreamReader.cs` (331), `BoundedReadStream.cs` (152), `WindowedReadStream.cs` (175), `WavFormatInfo.cs` (48).
- `Spatial/` : `AudioDistanceAttenuation.cs` (106), `AudioDoppler.cs` (79), `AudioGameParameterRegistry.cs` (86), `AudioParameterBinding.cs` (84), `AudioSpatialMath.cs` (64), `AudioListenerPose.cs` (75) (lignes de commentaire `///` filtrées pour ces six fichiers).
- Hors dossier : `Application/Components/AudioSystemComponent.cs` (209), `Scene/Entities/Components/SoundEmitterComponent.cs` (327), `AudioListenerComponent.cs` (148), `AudioScenePose.cs` (65), `Assets/Loaders/AudioClipLoader.cs` (56), `AudioMixerAssetLoader.cs` (28), `SoundAssetLoader.cs` (28), `Cutscenes/CutsceneAudioLifetime.cs` (11), `PlaySoundCutsceneActionData.cs` (46).
- Éditeur : `CasaEngine.Editor/Controls/AudioProfilerPanel.cs` (294), `Remote/EditorRemoteSoundCommands.cs` (351), `Runtime/EditorAudioPreviewPlayer.cs` (133).

**Lu en partie :**
- `Effects/CompressorEffect.cs` (187) : lignes 140-187 et `rg` ; `Effects/ReverbEffect.cs` (285) : lignes 1-104 et `rg`.
- `Software/MixerVoice.cs` (101) : champs, par `rg`. `Output/OpenAl/OpenAlNative.cs` (209) : `rg` seulement (liaisons `DllImport` et `alGetProcAddress`).
- `Spatial/AudioDistanceModel.cs` (29), `AudioSpatialMode.cs` (14), `AudioParameterTarget.cs` (11), `Streaming/MusicTrackHandle.cs` (40) : non ouverts, énumérations et poignée citées par leurs usages.
- `CasaEngine.Editor/Controls/AudioProfilerModel.cs` (650) : lignes 380-650 et `rg` ; `AudioMixerPanel.cs` (1661) : lignes 495-534, 1200-1424 et `rg` des `Update`, `Refresh`, `$"`, `catch` ; `AudioMixerBusDetailView.cs` (1224) : lignes 186-255 et `rg` ; `AudioMeterControl.cs` (160) : lignes 60-159.
- `CasaEngine/Video/MdecVideoAsset.cs` : lignes 24-30 et `rg` ; `Core/Serialization/JsonHelper.cs` : lignes 15-35.
- Documents (contexte, non preuve) : `psx-spu.md` lignes 1-40 et `rg`. ADR 0055, 0056, 0058, 0061, 0084, 0133 : section « Decision ».

**Non lu** (voir partie 6) : `AudioEnvelopeControl.cs` (234, `rg` seulement), `AudioLevelHistory.cs` (138), `AudioMixerGestureTracker.cs` (125), `SoundAssetInspectorPanel.cs` (864), `Inspector/SoundBusValueEditor.cs` (114, `rg` seulement), `CasaEngine.EditorServices/Audio/*` (1638 lignes), `EditorProjectAudioMixerSync.cs` (60), `EditorProjectAudioMuteSync.cs` (72), les parties `GameEditor` audio, `SoundEffectLoader.cs` (124, déjà revu par l'audit des assets), les docs `audio-system.md`, `audio-system-design-notes.md`, `audio-mixer-panel.md`, `audio-profiler-panel.md`.

## 1. Défauts de code

### D1 — La doc de `PsxSpu` dit que l'hébergement par le mixeur n'existe pas encore
- Gravité : mineur (commentaire faux sur l'état du code)
- Fichier : `CasaEngine/Framework/Audio/Psx/PsxSpu.cs:14, 17-18`, comparé à `CasaEngine/Framework/Audio/Software/PsxSpuSource.cs:47-50`
- Symbole : `PsxSpu` (doc de classe), `PsxSpuSource`
- Preuve :
  - `PsxSpu.cs:14` : « Not yet implemented: hosting by the software mixer (T4.4). » ; lignes 17-18 : « (the ring between the game and audio threads is T4.4) » ;
  - `PsxSpuSource.cs:48` : « One PsxSpu hosted by the software mixer (plan T4.4). The game thread (single producer) feeds a register ring ».
- Faits : T4.4 est fait (`PsxSpuSource`, `PsxSpuPort`, `IPsxSpuHost`). La doc du type public dit le contraire.
- Hypothèses : aucune.

### D2 — `.sound` et `SoundEmitterComponent` : une partie des clés est lue sans contrôle de type
- Gravité : mineur (AGENTS.md §9.7, validation au chargement inégale ; le fichier entier est perdu là où une clé voisine ne coûte qu'un avertissement)
- Fichier : `CasaEngine/Framework/Audio/SoundAsset.cs:271-279`, comparé à `SoundAsset.cs:390-405` ; `CasaEngine/Framework/Scene/Entities/Components/SoundEmitterComponent.cs:272-280` ; `CasaEngine/Core/Serialization/JsonHelper.cs:17-32`
- Symbole : `SoundAsset.Load`, `SoundAsset.ReadNumber`, `SoundEmitterComponent.Load`
- Preuve :
  - `SoundAsset.cs:275` : `Volume = element.ContainsKey("volume") ? element["volume"].GetSingle() : 1f;` (même forme pour `pitch`, `is_looped`, `bus_name`, `is_streaming`, `audio_file_asset_id`) ;
  - `JsonHelper.cs:29-31` : `GetSingle` est `element.Value<float>()`, `GetGuid` fait `Guid.Parse(element.Value<string>()!)` ;
  - `SoundAsset.cs:398-401` : pour `priority` et les clés suivantes, « anything but a JSON number keeps the default and warns ».
- Faits :
  - Six clés de `.sound` sont lues sans test de type ; les autres (`ReadNumber`, `ReadInteger`) gardent la valeur par défaut avec un avertissement nommant l'asset et la clé.
  - Une valeur mal typée sur les six premières lève une exception. `SoundAssetLoader.LoadAsset` l'attrape et rend `null` avec le nom du fichier (`SoundAssetLoader.cs` lignes 15-25 du fichier, sortie `cat -n` 99-110) : le son entier est perdu.
  - `SoundEmitterComponent.Load` lit `sound_asset_id`, `volume_override`, `pitch_override` de la même façon.
- Hypothèses : l'effet exact d'une exception dans `SoundEmitterComponent.Load` sur le chargement du monde n'est pas lu (S01 ou S04).

### D3 — `MonoGameAudioBackend.Play` perd son slot si `Bind`, `ApplyParameters` ou `Play` lève autre chose que les deux exceptions attendues
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Audio/Backends/MonoGameAudioBackend.cs:122-139`
- Symbole : `MonoGameAudioBackend.Play`
- Preuve : `try { slot.Bind(monoGameClip); slot.ApplyParameters(parameters); slot.Instance.Play(); } catch (InstancePlayLimitException) { ReturnSlot(...) } catch (NoAudioHardwareException exception) { ReturnSlot(...) }`.
- Faits : le slot est pris avant le `try` ; seules deux exceptions le rendent. `CreateStreamingVoice` du même fichier a, lui, une branche générique (lignes 299-304 relevées à la lecture complète).
- Hypothèses : je n'ai pas établi quelle autre exception MonoGame peut lever ici ; si elle survient, le slot reste occupé et l'exception remonte au gameplay.

### D4 — Un clip qui ne se charge pas est redemandé à chaque `PlaySound`
- Gravité : mineur (AGENTS.md §9.10 si un son cassé est joué souvent : exception levée et attrapée à chaque appel)
- Fichier : `CasaEngine/Framework/Audio/AssetContentManagerAudioClipProvider.cs:29-44`
- Symbole : `AssetContentManagerAudioClipProvider.GetClip`
- Preuve : seul le succès est mis en cache (`_clipHandles.Add(audioFileAssetId, clipHandle);`) ; l'échec passe par `catch (Exception exception) { _log.WriteError(...); return null; }`.
- Faits : le journal est limité (`AudioLogThrottle`, ligne 14), pas l'appel : chaque lecture du même son refait `Acquire`. `AudioClipLoader.LoadAsset` journalise de son côté sans limite (`Logs.WriteException`, sortie `cat -n` ligne 32 du fichier).
- Hypothèses : le coût de `Acquire` sur un asset en échec (relecture du fichier ou non) dépend d'`AssetContentManager`, non lu (S09).

### D5 — L'ajout d'un effet de bus recrée l'état DSP à chaque tentative de la file
- Gravité : mineur (allocations répétées sur le thread du jeu)
- Fichier : `CasaEngine/Framework/Audio/Backends/SoftwareAudioBackend.cs:811-814` ; `CasaEngine/Framework/Audio/Software/SoftwareMixer.cs:505-506`
- Symbole : `SoftwareAudioBackend` (envoi d'effet), `SoftwareMixer.TryAddEffect`
- Preuve :
  - `while (!(sent = add ? _mixer.TryAddEffect(busIndex, effect) : _mixer.TryRemoveEffect(busIndex, effect)) && wait.Next())` ;
  - `TryAddEffect` : `EffectState = effect.CreateAudioState(OutputSampleRate)` puis `return _commands.TryEnqueue(in command);`.
- Faits : tant que la file est pleine, chaque tour recrée l'état (les lignes à retard d'une réverbération, par exemple) et le jette.
- Hypothèses : aucune sur le fait ; la fréquence (file pleine) n'est pas mesurée.

### D6 — Un envoi de bus ajouté ou retiré change de niveau d'un coup, sans rampe
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Audio/Software/SoftwareMixer.cs:1617-1631, 1639-1641`, comparé à `SoftwareMixer.cs:1380-1381`
- Symbole : `SoftwareMixer.SetBusSend`
- Preuve :
  - ajout : `_busSendLevel[first + count] = level; _busSendApplied[first + count] = level;` ;
  - retrait (niveau 0) : le slot est supprimé et les suivants décalés, sans passer par la rampe ;
  - changement de niveau : `_sendIncrement[s] = (_busSendLevel[slot] - _busSendApplied[slot]) / frameCount;` (rampe sur le bloc).
- Faits : seul un changement de niveau d'un envoi existant est rampé.
- Hypothèses : le saut de niveau d'un bloc à l'autre peut s'entendre comme un clic ; non écouté.

### D7 — Gain, pan et débit de modulation publiés en trois écritures séparées
- Gravité : question
- Fichier : `CasaEngine/Framework/Audio/Software/SoftwareMixer.cs:959-962`
- Symbole : `SoftwareMixer.PublishVoiceModulation`
- Preuve : trois `Volatile.Write` successifs sur `_modGain[slot]`, `_modPan[slot]`, `_modRate[slot]`, chacun étiqueté par la génération.
- Faits : l'étiquette protège contre une voix recyclée, pas contre une lecture entre deux écritures : le thread audio peut lire le nouveau gain avec l'ancien pan pendant un bloc.
- Hypothèses : l'effet audible d'un bloc mixte est probablement nul ; à trancher par l'auteur si l'atomicité du triplet est voulue.

### D8 — Types concrets de backend testés hors du mécanisme des capacités optionnelles
- Gravité : mineur (AGENTS.md §9.2, frontière de backend ; ADR-0056 P9 prévoit la détection par interface `backend is I…`)
- Fichier : `CasaEngine/Framework/Audio/AudioService.cs:103` ; `CasaEngine.Editor/Controls/AudioProfilerModel.cs:579` ; `CasaEngine/Framework/Video/MdecVideoAsset.cs:26, 29`
- Symbole : constructeur d'`AudioService`, `AudioProfilerModel.ReadStats`, `MdecVideoAsset.MinAudioSampleRate` et `MaxAudioSampleRate`
- Preuve :
  - `Music = new MusicPlayer(this, _backend is Backends.SoftwareAudioBackend or Backends.MonoGameAudioBackend);` ;
  - `var software = backend as SoftwareAudioBackend;` (compteurs de voix, latence, sous-remplissages) ;
  - `public const int MinAudioSampleRate = MonoGameAudioBackend.MinStreamingSampleRate;` (« the lowest every audio backend streams »).
- Faits :
  - Le service, qui se veut sans backend nommé, choisit le mode du lecteur de musique (thread de streaming ou lecture en ligne) sur deux types concrets ; un troisième backend réel serait lu en ligne sur le thread du jeu.
  - Le profiler lit ses statistiques sur le type concret, alors que les mesures passent par `IAudioMeteringBackend`.
  - La vidéo (S21) dépend d'une constante du backend MonoGame pour borner sa fréquence.
- Hypothèses : ADR-0056 vise les features qui atteignent le backend ; le choix du mode de streaming n'en est peut-être pas une, d'où `mineur`.

### D9 — Le validateur du `.audioMixer` ignore les envois et les duckings du mixeur vivant
- Gravité : mineur
- Fichier : `CasaEngine/Framework/Audio/Mixing/AudioMixerAssetValidator.cs:320-345, 384-407, 456-469`
- Symbole : `AudioMixerAssetValidator` (graphe de cycles)
- Preuve : pour le mixeur vivant, seul le parent entre dans le graphe : `graph.SetParent(liveBuses[i].Name, liveBuses[i].Parent?.Name);` ; les arêtes d'envoi (`graph.AddEdge(planBus.Name, target)`, ligne 469) et de ducking (ligne 407) ne viennent que de l'asset.
- Faits : un envoi ou un ducking posé par le code du jeu sur un bus vivant n'est pas vu ; un cycle qui le traverse passe la validation. `AudioBus` refuse le cycle lui-même (`AudioBus.cs:123, 216`, `AudioMixer.Reaches`).
- Hypothèses : l'applicateur attrape alors l'exception avec un avertissement, comme pour la création de bus (`AudioMixerAssetApplier.cs:120-123`) ; je n'ai pas relu le chemin des envois pour le confirmer.

### D10 — `sound.set_property` ne peut pas rendre sa distance illimitée à un son
- Gravité : mineur
- Fichier : `CasaEngine.Editor/Remote/EditorRemoteSoundCommands.cs:64, 132-133`
- Symbole : `EditorRemoteSoundCommands.Keys` (`max_distance`), commande `sound.get`
- Preuve : `new("max_distance", ValueKind.Number, 0f, MaxDistanceRange, ...)` avec `MaxDistanceRange = 100000f` ; `sound.get` rend `max_distance = sound.MaxDistance == float.MaxValue ? (float?)null : ...` et `max_distance_unlimited`.
- Faits : « illimité » vaut `float.MaxValue` ; la commande refuse toute valeur au-delà de 100000 et n'a pas de clé `max_distance_unlimited`. Un agent lit l'état illimité mais ne peut pas le rétablir.
- Hypothèses : l'inspecteur a peut-être une case « illimité » (non lu, `SoundAssetInspectorPanel.cs`).

### D11 — `sound.get` est déclaré en lecture seule mais ouvre le son dans son panneau
- Gravité : question
- Fichier : `CasaEngine.Editor/Remote/EditorRemoteSoundCommands.cs:105, 109, 333-338`
- Symbole : commande `sound.get`, `OpenSound`
- Preuve : `readOnly: true` ; `RemoteAssetReference asset = OpenSound(call, host);` ; `OpenSound` appelle `host.OpenAsset(asset.FullPath, asset.Type)`.
- Faits : la commande ne change pas le son, mais change l'état de l'éditeur (un onglet ouvert). Sa description le dit (« Opens a sound in its panel »).
- Hypothèses : le sens de `readOnly` dans le protocole distant (ADR-0093) n'est pas lu ; à trancher.

### D12 — Attente active bornée du thread du jeu quand la file de commandes est pleine
- Gravité : question (AGENTS.md §9.3, chemin chaud)
- Fichier : `CasaEngine/Framework/Audio/Backends/SoftwareAudioBackend.cs:48, 1152-1186`
- Symbole : `SoftwareAudioBackend.RingWait`
- Preuve : `public const int CommandRetryMilliseconds = 100;` ; `RingWait.Next` fait `_spin.SpinOnce()` jusqu'à l'échéance.
- Faits : chaque commande refusée par une file pleine peut bloquer le thread du jeu jusqu'à 100 ms ; la boucle n'alloue rien (« a struct so the retry path allocates nothing »). Une sortie morte abandonne aussitôt.
- Hypothèses : le cas « file pleine » suppose un thread audio en retard ; voulu (ADR-0055) ou non, à trancher par l'auteur.

## 2. Imitations du matériel PSX

Base de temps commune, établie par le code : le SPU avance par trame audio de sortie à 44 100 Hz, jamais par frame de jeu ni par appel d'`Update`. `PsxSpu.Render(Span<short>, frames)` (`PsxSpu.cs:336`) traite `frames` trames ; le bruit et l'enveloppe avancent « once per output frame » (`PsxSpu.cs:426, 450`) ; la réverbération une trame sur deux (22 050 Hz, `PsxSpuReverb.cs:10, 97-102`). `PsxSpuSource` rend le SPU dans le bloc du mixeur et rééchantillonne à la fréquence de sortie. Les écritures de registres et les envois de RAM du jeu sont appliqués « at the start of every block » (`PsxSpuSource.cs:49-50`) : leur effet est quantifié au bloc audio (temps audio écoulé), pas à la frame du jeu. Rien ne relève donc de la règle « tout avance avec le temps écoulé ».

### 2.1 Établies

### P1 — Cœur de SPU PlayStation logiciel, au niveau des registres
- Fichiers : `CasaEngine/Framework/Audio/Psx/PsxSpu.cs` (en entier), `PsxSpuHardwareTables.cs`, `IPsxSpuHost.cs`
- Symboles : `PsxSpu`, `PsxSpu.KeyOn` (283), `KeyOff` (321), `WriteRam` (109), `Render` (336)
- Preuve :
  - `PsxSpu.cs:4-7` : « Software PlayStation SPU core … Written from the psx-spx description of the SPU (https://psx-spx.consoledev.net/soundprocessingunitspu/ … cdromformat/) » ;
  - ADR-0058, décision : « A pure SPU core (`PsxSpu` …): register-level, 44,100 Hz, 16-bit, written from psx-spx formulas only ».
- Ce que la feature reproduit : 512 KB de RAM SPU, 24 voix, key on et key off par masque, ENDX, sortie stéréo 16 bits à 44 100 Hz. `PsxSpu.cs:303` : « psx-spx: key on "automatically initializes ADSR Volume to zero" ».
- Systèmes qui en dépendent : S20 (`PsxSpuSource`, `PsxSpuPort`, `AudioService.TryCreatePsxSpu`), l'éditeur (`AudioProfilerModel.cs:595`, `backend is IPsxSpuHost`), `AudioDemo` (`AudioDemo.cs:172`, `PsxSpuPort _spuPort`).
- Piste : les seuls usages relevés hors du dossier sont la démo et le profiler ; `psx-spu.md` dans `docs/engine/` le dit sans séquenceur (ADR-0061).

### P2 — Décodage ADPCM du SPU par bloc de 16 octets
- Fichiers : `PsxSpu.cs:523-579`, `PsxSpuHardwareTables.cs:76-86`
- Symboles : `PsxSpu.DecodeBlock`, `PsxSpuHardwareTables.CreateDefault`
- Preuve :
  - `PsxSpu.cs:6-7` : « for the sample decoding the SPU shares with CD-XA, https://psx-spx.consoledev.net/cdromformat/ » ;
  - `PsxSpu.cs:565` : « AMBIGUOUS: no capture plays the other nibbles, the rule is extended to them (ADR-0084). » ;
  - ADR-0084, décision : « The predictor adds each term shifted right by 5, then shifts the sum right by 1. Shifts 13 to 15 give -128 for a negative nibble ».
- Ce que la feature reproduit : décalage et filtre de l'en-tête de bloc, historique gardé entre blocs, drapeaux loop start, loop end, repeat ; boucle silencieuse sans arrêt possible (`PsxSpu.cs:591`, « there is no way to stop the output (psx-spx) »).
- Systèmes qui en dépendent : ceux de P1.
- Piste : la règle des captures nugget (ADR-0084) est étendue aux nibbles non capturés par décision de l'auteur.

### P3 — Compteur de hauteur et modulation par la voix précédente (PMON)
- Fichiers : `PsxSpu.cs:370-424`
- Symboles : boucle de `PsxSpu.Render`, pas de hauteur (`_counter`)
- Preuve :
  - `PsxSpu.cs:410` : « Pitch counter step of psx-spx "Pitch Counter": PMON modulates the step with the output of the previous voice » ;
  - `PsxSpu.cs:388` : `var advance = _counter[v] >> 12;` ;
  - `PsxSpu.cs:373` : « AMBIGUOUS (psx-spx): the factor of PMON uses the value of the previous voice computed in this same frame. »
- Ce que la feature reproduit : 1000h = 44 100 Hz ; le décalage de 12 bits extrait le nombre d'échantillons à avancer du compteur en virgule fixe 4.12 du matériel. La fiche le classait en soupçon : il est établi.
- Systèmes qui en dépendent : ceux de P1.
- Piste : aucune.

### P4 — Générateur de bruit
- Fichiers : `PsxSpu.cs:83, 426-448`
- Symbole : `PsxSpu.StepNoise`
- Preuve :
  - `PsxSpu.cs:426` : « Noise generator of psx-spx "SPU Noise Generator", once per output frame, before the voices. » ;
  - `PsxSpu.cs:433` : `var parity = ((_noiseLevel >> 15) ^ (_noiseLevel >> 12) ^ (_noiseLevel >> 11) ^ (_noiseLevel >> 10) ^ 1) & 1;` ;
  - `PsxSpu.cs:427` : « AMBIGUOUS (psx-spx): the initial timer and noise level are not specified (both zero) ».
- Ce que la feature reproduit : le registre à décalage du matériel et son horloge (NON, horloge validée par `PsxSpuPort`). Le second soupçon de la fiche (ligne 433) est établi.
- Systèmes qui en dépendent : ceux de P1.
- Piste : aucune.

### P5 — Enveloppe ADSR, volumes fixes et balayages
- Fichiers : `PsxSpu.cs:450-500, 602-683`
- Symboles : `PsxSpu.StepAdsr`, `StepSweep`, `StepEnvelope`
- Preuve :
  - `PsxSpu.cs:450` : « One envelope step of a voice (psx-spx "ADSR Register" and "Envelope Operation"), once per output frame » ;
  - `PsxSpu.cs:623` : « The psx-spx "Envelope Operation depending on Shift/Step/Mode/Direction", shared by the volume sweep and the ADSR » ;
  - ADR-0084 : « An exponential decrease of the ADSR rounds toward minus infinity. »
- Ce que la feature reproduit : attaque, déclin, maintien, relâche, linéaire et exponentiel, ENVX ; balayage des volumes de voix (phase inversée pour une valeur négative). Choix marqués `AMBIGUOUS` aux lignes 306, 475, 655, 672.
- Systèmes qui en dépendent : ceux de P1.
- Piste : aucune.

### P6 — Unité de réverbération du SPU, à 22 050 Hz
- Fichiers : `CasaEngine/Framework/Audio/Psx/PsxSpuReverb.cs` (en entier), `PsxSpuDefaultReverbFir.cs:3-15`, `PsxSpu.cs:232-260`
- Symboles : `PsxSpuReverb.Process`, `Tick`, `Same`, `Comb`, `Apf`, `Fir`
- Preuve :
  - `PsxSpuReverb.cs:4-6` : « Reverb unit of the software SPU (task T4.3), written from psx-spx (… "SPU Reverb Registers", "SPU Reverb Formula" …) » ;
  - `PsxSpuReverb.cs:148` : « AMBIGUOUS (psx-spx): vIIR = -8000h negates the stored value on the hardware; not reproduced. » ;
  - `PsxSpuReverb.cs:111-113` : gain de deux en sortie (ADR-0263).
- Ce que la feature reproduit : zone de travail ESA à 7FFFEh, étages same, diff, comb, all-pass, adresse de tampon `MAX(ESA, (BufferAddress + 2) AND 7FFFEh)` (ligne 167-168), saturation 16 bits des intermédiaires, décimation par le FIR de 39 coefficients. Sans FIR, l'unité est contournée.
- Systèmes qui en dépendent : ceux de P1.
- Piste : l'écart vIIR = -8000h est une différence connue avec le matériel, à reporter dans les limites de `psx-spu.md` (dans `docs/engine/`) si elle n'y est pas.

### P7 — Interpolation gaussienne du SPU, ou cubique par défaut
- Fichiers : `CasaEngine/Framework/Audio/Psx/PsxSpuInterpolation.cs:19-68`, `PsxSpu.cs:92-100`
- Symboles : `PsxGaussianInterpolator`, `PsxCubicInterpolator`, `IPsxSpuInterpolator`
- Preuve :
  - `PsxSpuInterpolation.cs:19-21` : « psx-spx does not define a cubic interpolation, so the segment choice is an engine decision » ;
  - ADR-0084 : « The Gaussian interpolation adds its four terms shifted right by 14, then shifts the sum right by 1. » ;
  - `PsxSpu.cs:100` : `tables.HasGaussianTable ? new PsxGaussianInterpolator(tables) : PsxCubicInterpolator.Instance`.
- Ce que la feature reproduit : la gaussienne à 4 points du matériel, quand l'appelant fournit la table ; sinon une cubique du moteur.
- Systèmes qui en dépendent : ceux de P1.
- Piste : voir X1 pour la cubique.

### P8 — Hébergement : anneau de registres et envois de RAM bornés par bloc
- Fichiers : `CasaEngine/Framework/Audio/Software/PsxSpuSource.cs` (en entier), `Psx/PsxSpuPort.cs` (en entier), `Backends/SoftwareAudioBackend.cs:485-521`
- Symboles : `PsxSpuSource`, `PsxSpuPort`, `IPsxSpuHost`
- Preuve :
  - `PsxSpuSource.cs:48-50` : « One PsxSpu hosted by the software mixer (plan T4.4). The game thread (single producer) feeds a register ring and an upload staging buffer; the audio thread … applies them in order at the start of every block » ;
  - `PsxSpuPort.cs:122-124` : envoi limité à 256 KB par bloc, « a 512 KB bank takes two ».
- Ce que la feature reproduit : l'écriture de registres par un pilote son PlayStation, depuis le thread du jeu. Le port valide voix, index et horloge de bruit (exceptions d'arguments).
- Systèmes qui en dépendent : `AudioService.TryCreatePsxSpu`, `AudioDemo`.
- Piste : le pas des écritures est le bloc audio ; voir la base de temps en tête de partie.

### 2.2 Hypothèses, à confirmer par l'auteur

Aucune relevée à la lecture. Cherché : `rg -i "psx|playstation|alundra|decompil|reverse.engineer|original (game|engine)"` dans `CasaEngine/Framework/Audio` (aucune mention de jeu ni de décompilation ; toutes les mentions PSX sont dans `Psx/`, `PsxSpuSource`, `SoftwareAudioBackend`, `SoftwareMixer`, `MixerMessages`, `IAudioBusBackend`, `AudioService`, et nomment le SPU), et les avances par frame ou par `Update` : fondus, listener, vitesses Doppler et lecteurs avancent avec `elapsedSeconds` (`AudioService.cs:1609-1618, 1718-1720, 1776, 1824, 2416-2418`), le DSP par échantillon audio. Les séquences (SEQ, VAB, libsnd) n'existent pas : `rg -i "sequenc|libsnd|\bvab\b|\bseq\b"` ne renvoie que des compteurs internes (`AudioService.cs:316`, `SoftwareAudioBackend.cs:438`, `MixerMessages.cs:134`).

## 3. Doublons

### 3.1 Constatés à la lecture

### X1 — Interpolation cubique Catmull-Rom écrite trois fois
- Fichiers : `CasaEngine/Framework/Audio/Software/SoftwareMixer.cs:2507-2515`, `Software/PsxSpuSource.cs:441-448`, `Psx/PsxSpuInterpolation.cs:23-40`
- Symboles : A = `SoftwareMixer.Hermite` ; B = `PsxSpuSource.Hermite` ; C = `PsxCubicInterpolator.Interpolate`
- Preuve : A et B ont le même corps (`var c1 = 0.5f * (y2 - y0); var c2 = y0 - 2.5f * y1 + 2f * y2 - 0.5f * y3; …`) ; B le dit : « Catmull-Rom, the same cubic as the voices (see SoftwareMixer) » ; C : « 4 point cubic Hermite (Catmull-Rom, like the engine mixer) », écrite en forme développée sur des entiers.
- Ce qu'ils font en commun : la même cubique à quatre points.
- Qui appelle A : le rendu des voix (`SoftwareMixer.cs:2263, 2272-2273`). Qui appelle B : le rééchantillonnage du SPU (`PsxSpuSource.cs:300-301`). Qui appelle C : `PsxSpu` sans table gaussienne (`PsxSpu.cs:100`).
- Systèmes qui en dépendent : S20.
- Piste : une seule cubique flottante pour A et B ; C reste à part (entiers, arrondi du SPU).

### X2 — Détecteur de niveau à attaque et relâche copié dans trois effets
- Fichiers : `CasaEngine/Framework/Audio/Effects/CompressorEffect.cs:148-172`, `LimiterEffect.cs:109-137`, `DuckingEffect.cs:139-168`
- Symboles : `CompressorEffect.Process`, `LimiterEffect.Process`, `DuckingEffect.Process`
- Preuve : les trois calculent `state.AttackCoefficient = Math.Exp(-1.0 / (parameters.AttackSeconds * sampleRate));` et le `ReleaseCoefficient` de même, puis `envelope = reduction > envelope ? … : …` (Eq. 16 de Giannoulis et al., citée en `CompressorEffect.cs:4, 169`, `LimiterEffect.cs:4`, `DuckingEffect.cs:12`).
- Ce qu'ils font en commun : le même suiveur d'enveloppe à deux constantes de temps.
- Qui appelle chacun : le rendu des effets de bus du mixeur logiciel (`SoftwareMixer`, par `AudioEffect.Process`).
- Systèmes qui en dépendent : S20.
- Piste : un suiveur partagé, si l'auteur veut qu'une correction vaille pour les trois.

### X3 — Détection de cycle du graphe de bus écrite trois fois
- Fichiers : `CasaEngine/Framework/Audio/Mixing/AudioMixer.cs:131-181`, `Mixing/AudioMixerAssetValidator.cs:89-144`, `Software/SoftwareMixer.cs:639-685`
- Symboles : A = `AudioMixer.Reaches` (sur `AudioBus`) ; B = `AudioMixerAssetValidator.Graph.Reaches` (sur des noms) ; C = `SoftwareMixer.ProducerReaches` (sur des index)
- Preuve : A suit parent, envois et duckings (`AudioMixer.cs:149, 158, 173`) ; B les mêmes arêtes (`AudioMixerAssetValidator.cs:514-529`) ; C sert aux mêmes refus (`SoftwareMixer.cs:520, 585`).
- Ce qu'ils font en commun : refuser un envoi ou un ducking qui fermerait une boucle.
- Qui appelle A : `AudioBus` (`AudioBus.cs:123, 216`). Qui appelle B : le validateur (`AudioMixerAssetValidator.cs:401, 463, 534`). Qui appelle C : `SoftwareMixer.cs:520, 585`.
- Systèmes qui en dépendent : S20, l'éditeur du mixeur.
- Piste : C est côté thread audio (index, sans allocation) et peut rester ; A et B portent la même règle sur deux représentations. Voir aussi D9.

### X4 — Deux vues en lecture seule sur une plage d'un flux
- Fichiers : `CasaEngine/Framework/Audio/Streaming/BoundedReadStream.cs` (152), `Streaming/WindowedReadStream.cs` (175)
- Symboles : A = `BoundedReadStream` ; B = `WindowedReadStream`
- Preuve : A, lignes 3-6 : « A read-only, seekable view on a byte range of another stream … so a reader that expects a file to start at byte 0 (WavStreamReader) can read a file stored inside a container » ; B, lignes 3-7 : « A read-only, seekable view on the range [offset, offset + length) of another stream … this is how a WavStreamReader reads a wav stored inside a larger file ».
- Ce qu'ils font en commun : position propre, recalage du flux interne avant chaque lecture, `SetLength` et `Write` refusés. Écart : A refuse un `Seek` hors plage, B l'accepte et rend 0 en lecture.
- Qui appelle A : `MdecVideoAsset.cs:245`, `MdecVideoPlayer.cs:313` (S21). Qui appelle B : aucun appelant de production (`rg "new (BoundedReadStream|WindowedReadStream)\("` hors tests) ; tests `WindowedReadStreamTests.cs`, `MusicPlayerReaderPlayTests.cs`, `VideoSampleDataTests.cs`, et l'exemple de `audio-system.md` (dans `docs/engine/`, ligne 492).
- Systèmes qui en dépendent : S20, S21.
- Piste : garder un seul type, sur décision de l'auteur.

### X5 — Deux lecteurs d'en-tête RIFF/WAVE
- Fichiers : `CasaEngine/Framework/Audio/Decoding/WavDecoder.cs:49-187, 336-352`, `Streaming/WavStreamReader.cs:130-216, 277-293`
- Symboles : A = `WavDecoder.Decode` ; B = `WavStreamReader.ReadHeader`
- Preuve : même parcours de blocs `fmt `/`data` avec octet de bourrage (« RIFF chunks are word aligned », A:160, B:265) et même `Matches` octet par octet (A:336-352, B:277-293).
- Ce qu'ils font en commun : lire le format et trouver les données. Écarts voulus et écrits (A:25-26) : A accepte 8 à 32 bits, flottant, ADPCM, extensible, et refuse une taille de données fausse ; B n'accepte que le PCM 16 bits et fait confiance à la longueur du fichier.
- Qui appelle A : `AudioClipLoader.LoadAsset` (sortie `cat -n` ligne 27). Qui appelle B : `MusicPlayer.OpenReader` (`MusicPlayer.cs:553`), `MdecVideoPlayer.cs:313`.
- Systèmes qui en dépendent : S20, S21.
- Piste : partager le parcours des blocs ; les règles d'acceptation restent propres à chacun.

### X6 — Constantes de l'effet biquad recopiées dans la donnée d'asset
- Fichiers : `CasaEngine/Framework/Audio/Mixing/AudioMixerEffectData.cs:15-19`
- Symboles : `AudioMixerEffectData.BiquadQ`, et la constante privée de `BiquadFilterEffect`
- Preuve : « Butterworth Q (1 / sqrt(2)); copied here because the engine's constant is private. »
- Ce qu'ils font en commun : la valeur par défaut du Q.
- Qui appelle chacun : l'asset `.audioMixer` et son éditeur pour la copie ; `BiquadFilterEffect` pour l'original.
- Systèmes qui en dépendent : S20, l'éditeur du mixeur.
- Piste : rendre la constante d'origine visible.

### 3.2 Candidats

### C1 — Rééchantillonnage d'une voix mono stéréo écrit deux fois
- Fichiers : `CasaEngine/Framework/Audio/Streaming/StereoVoiceMixer.cs:188-320`, `Software/SoftwareMixer.cs:2263-2273`
- Symboles : `StereoVoiceMixer.WriteFrames` (linéaire ou moyenne par blocs), rendu des voix de `SoftwareMixer` (cubique)
- Preuve : `StereoVoiceMixer.cs:11-13` : « unchanged in that range, linearly interpolated below it, averaged in blocks above it » ; ADR-0056 P10 : sous le backend logiciel, `PlayClipStereo` passe par le mixeur « with the mixer's cubic resampling ».
- Ce qu'ils font en commun : jouer un clip mono avec deux gains et l'amener à la fréquence de sortie.
- Qui appelle chacun : `StereoVoiceMixer` pour un backend sans `IStereoVoiceBackend` (MonoGame) ; `SoftwareMixer` sinon.
- Systèmes qui en dépendent : S20.
- Piste : voulu par ADR-0056 (deux chemins) ; à confirmer que le chemin MonoGame doit rester.

## 4. Réponses aux points de la fiche S20

1. Périmètre : confirmé. Les 91 fichiers du dossier sont lus en entier ou en partie (partie « Périmètre lu ») ; `AudioService.cs` est lu en entier, pas seulement les lignes 1-70.
2. Types d'entrée : confirmés. `AudioService` n'utilise aucun type MonoGame, mais teste deux backends concrets (D8). `IAudioBackend` « 2D only » confirmé. `DefaultKind = Software` confirmé (`AudioBackendSelection.cs`). `OpenAlAudioOutput` : thread « CasaEngine Audio », device et contexte propres, mode callback ou 4 tampons (ADR-0133).
3. `AudioSystemComponent` : lu ; il crée le backend (logiciel, repli MonoGame, repli nul), avance le service avec `ElapsedGameTime` (ligne 112) et applique le mixeur du projet. Rattachement : partie 5.
4. `SoundEffectLoader` obsolète : déjà consigné, `retrodoc-review-assets.md` X3 ; non réécrit.
5. `AMBIGUOUS (psx-spx)` : confirmés aux lignes 306, 373, 427, 475, et aussi 523, 565, 655, 672 de `PsxSpu.cs`, `PsxSpuReverb.cs:39, 109, 132, 134, 148`, `PsxSpuInterpolation.cs:66`. Ce sont des choix documentés (ADR-0058, « marked AMBIGUOUS … listed for the author (O19) »), pas des défauts.
6. `NotSupportedException` volontaires : confirmés aux lignes données, `WavDecoder.cs:100, 110, 274, 300`, `WavStreamReader.cs:222, 228, 234, 241`, `OggDecoder.cs:47`, `BoundedReadStream.cs:126, 128`, `WindowedReadStream.cs:157, 159`. `OggDecoder` rattrape toute autre exception de NVorbis en `InvalidDataException` avec le nom du fichier (lignes 77-82).
7. `NullAudioBackend` : lu ; tout est sans effet, `IsAvailable` faux, capacité 0.
8. Mentions PSX de la fiche (`AudioService.cs:1562, 1580`, `SoftwareAudioBackend.cs:485`, `SoftwareMixer`, `PsxSpuSource`, `PsxSpu.cs:4, 6-7, 12, 306`, fichiers `Psx/`, `AudioProfilerModel`, tests, démos) : confirmées ; elles nomment toutes le SPU et psx-spx, aucune ne nomme un jeu ni la décompilation dans le code audio. Partie 2, P1 à P8.
9. Soupçons `PsxSpu.cs:388` et `:433` : établis (P3, P4) ; ce sont le compteur de hauteur 4.12 et le registre de bruit de psx-spx. `frameCount` et `LoopStartFrame` sont bien des trames audio.
10. Doublon MonoGame et logiciel : écarté, deux backends voulus (ADR-0055, `AudioBackendSelection`).
11. Doublon `MonoGameAudioClip` et `PcmAudioClip` : écarté ; le premier est l'adaptateur du backend MonoGame autour d'un clip neutre (`MonoGameAudioBackend.cs:383-409`). Il expose un `SoundEffect` public (`MonoGameAudioClip.cs:50`), seul type MonoGame de l'API audio publique.
12. Doublon `OpenAlStream` et `OpenAlRefillLoop` : écarté ; `OpenAlStream` est l'implémentation d'`IOpenAlStream` utilisée par la boucle de file. Les deux modes réels sont `OpenAlRefillLoop` (file de 4 tampons) et `OpenAlCallbackFeeder` (callback), voulus par ADR-0133.
13. Doublon `PsxSpu` et `PsxSpuSource` : écarté ; cœur et hôte. Seule la cubique est en double (X1).
14. Doublon `PsxSpuReverb` et `ReverbEffect` : écarté ; formule matérielle du SPU contre Freeverb (`ReverbEffect.cs:3-8`).
15. Doublon `WavDecoder` et `WavStreamReader` : confirmé en partie (X5).
16. Doublon `AudioClipLoader` et `SoundEffectLoader` : déjà consigné (`retrodoc-review-assets.md` X3). Usage de `SoundEffectLoader` : seulement son test, selon cet audit.
17. Doublon `AudioMixer` et `SoftwareMixer` : écarté pour les rôles (graphe logique du jeu, rendu du thread audio), confirmé pour la détection de cycle (X3).
18. Doublon `AudioProfilerPanel` et `AudioMixerPanel` : écarté ; le profiler est en lecture seule (statistiques et vumètres), le mixeur édite un `.audioMixer`. Ils partagent le modèle de mesure (`AudioMixerPanel.Update` appelle `_meterModel.ReadMeters`, ligne 505).
19. Thread audio et état partagé : l'échange passe par des anneaux SPSC (`SpscRingBuffer`), des valeurs 64 bits étiquetées par génération et une seqlock pour les mesures ; le rappel OpenAL est gardé par un CAS (`OpenAlCallbackFeeder`). Pas d'état partagé sans protection trouvé, sauf la publication non atomique du triplet de modulation (D7). Le thread de streaming (`StreamingWorker`) a ses propres compteurs volatils, un verrou seulement pour agrandir le tableau (`StreamingWorker.cs:64`).
20. Allocations dans le rendu audio : aucune trouvée dans `Render`, `RenderBlock`, le mixage des bus, les effets, `PsxSpuSource.MixInto`, `PsxSpu.Render`, `PsxSpuReverb.Process` (« no allocation after construction », ligne 11-12). Journalisation hors du thread du jeu : oui, par le thread audio (`OpenAlAudioOutput.cs:153, 178, 373, 406, 471`) et le thread de streaming (`StreamingWorker.cs:284`) ; cela répond à l'hypothèse de `retrodoc-review-application-and-game-loop.md` D20, non réécrite. Le rappel temps réel lui-même ne journalise pas.
21. Frontière de backend : aucun type MonoGame dans `AudioService`, `MusicPlayer`, `StereoVoiceMixer`, les composants ni l'API de gameplay ; exceptions : `MonoGameAudioClip.SoundEffect` public (point 11) et les tests de types concrets (D8). `AudioDemo.Stress.cs:51, 59` lit par réflexion le contrôleur OpenAL de MonoGame (démo, non audité).
22. Sérialisation et validation : `.sound` (D2), `.audioMixer` (sérialiseur, migration par version, validateur et applicateur qui journalisent sans lever ; D9), `SoundEmitterComponent` (D2). Les chargeurs `SoundAssetLoader`, `AudioMixerAssetLoader`, `AudioClipLoader` attrapent tout et journalisent avec le nom du fichier : pas d'erreur avalée en silence. Un bus créé par un mixeur d'asset reste après `Release` (`AudioMixerAssetApplier.cs:126`), car `AudioMixer` n'a pas de retrait de bus : voulu et écrit.
23. Éditeur, `Update` et `Draw` : le profiler reconstruit ses textes au plus quatre fois par seconde et seulement si une valeur a changé (`AudioProfilerModel.cs:386-404, 473-502`) ; le mixeur ne formate une valeur que quand elle change (`AudioMixerPanel.cs:1261-1264, 1306-1312`) ; `AudioMeterControl.DrawSelf` n'alloue pas. Les chaînes interpolées relevées par `rg` dans `AudioMixerPanel` et `AudioMixerBusDetailView` sont dans des reconstructions sur événement ou des messages d'état. `AudioEnvelopeControl` et `SoundAssetInspectorPanel` ne sont pas lus.
24. Commandes `sound.*` : lues ; bornes par clé, enum par nom, fichiers audio du catalogue, bus listés par l'inspecteur, refus en mode Play. Défauts D10, D11.

## 5. Rattachements (P21)

- `AudioSystemComponent` (`CasaEngine/Framework/Application/Components/`) : il ne porte que la vie du backend et d'`AudioService` ; déjà proposé pour S20 par `retrodoc-review-application-and-game-loop.md` (partie 5). Confirmé ici : tout son code appelle `Framework/Audio`.
- `AudioListenerComponent`, `SoundEmitterComponent`, `AudioScenePose` : déjà rangés en S20 par `retrodoc-review-world-and-entities.md:49`. Rien à ajouter.
- `SoundEffectLoader`, `AudioClipLoader` : déjà proposés pour S20 par `retrodoc-review-assets.md` (partie 5).
- `BoundedReadStream` (`Audio/Streaming/`) : ses seuls appelants de production sont la vidéo MDEC (`MdecVideoAsset.cs:245`, `MdecVideoPlayer.cs:313`) ; il peut rester en S20 avec un lien vers S21, ou aller en S21. À trancher avec X4.

## 6. Limites de lecture

- Éditeur lu en partie : `AudioMixerPanel.cs`, `AudioMixerBusDetailView.cs`, `AudioProfilerModel.cs` (plages ci-dessus) ; non lus : `SoundAssetInspectorPanel.cs`, `AudioEnvelopeControl.cs`, `AudioLevelHistory.cs`, `AudioMixerGestureTracker.cs`, `SoundBusValueEditor.cs`, `CasaEngine.EditorServices/Audio/*` (dont `EditorAudioMixerAssetJsonWriter` et `AudioMixerDocument`), les parties audio de `GameEditor`. L'undo/redo du mixeur et la sauvegarde des sons ne sont donc pas revus.
- Runtime lu en partie : `CompressorEffect.cs` (lignes 1-139), `ReverbEffect.cs` (lignes 105-285), `OpenAlNative.cs` (corps des liaisons), `MixerVoice.cs`.
- Documents existants non lus, sauf `psx-spu.md` en partie ; les défauts de la partie 1 ne sont pas confrontés à `audio-system.md` (dans `docs/engine/`).
- Rien n'a été exécuté : D3, D6, D7, D12 restent sans mesure. `AssetContentManager` (D4), le chargement du monde (D2) et le protocole distant (D11) ne sont pas lus.
- Absence d'appelant cherchée par `rg` seulement (pas Serena ni CodeGraph) : `WindowedReadStream` (X4).

## 7. Décompte

- Défauts (D) : 12 (0 bloquant, 0 majeur, 9 mineurs, 3 questions)
- Imitations PSX établies (P) : 8
- Hypothèses PSX (H) : 0
- Doublons constatés (X) : 6
- Doublons candidats (C) : 1
- Défauts ajoutés le 2026-12-23, partie 8 (D13 à D17) : 5 (4 mineurs, 1 question)

## 8. Défauts ajoutés pendant la vérification des documents

- Origine : défauts de code trouvés pendant la rédaction et la vérification des documents du système (tâche 4.38), absents des parties 1 à 3. Ils sont consignés ici sur décision de l'auteur (`design.md`, D26).
- Méthode : chaque entrée vient du rapport d'un agent `doc-verifier` en opus, en lecture seule, qui en a relu la preuve dans le code à `4696b8f74`. Le coordinateur l'a recopiée sans en changer le fond. Aucun build ni test n'a été lancé pour cet ajout.

### D13 — `SoundEmitterComponent.Load` : trois autres clés lues sans contrôle de type
- Gravité : mineur (AGENTS.md §9.7, validation au chargement inégale, même famille que D2)
- Fichier : `CasaEngine/Framework/Scene/Entities/Components/SoundEmitterComponent.cs:273-274, 278-279`
- Symbole : `SoundEmitterComponent.Load`
- Preuve :
  - l.273 : `PlayOnStart = element["play_on_start"]?.GetBoolean() ?? PlayOnStart;` ;
  - l.274 : `BusName = element["bus_name"]?.GetString() ?? string.Empty;` ;
  - l.278-279 : `element["is_looped_override"].GetBoolean()`. Les trois passent par `JsonHelper` (`Value<T>()`), sans test de type.
- Faits : en plus des trois clés nommées par D2 (`sound_asset_id`, `volume_override`, `pitch_override`), `play_on_start`, `bus_name` et `is_looped_override` sont lues sans contrôle de type. Aucune ne passe par une lecture tolérante avec avertissement.
- Hypothèses : quelles valeurs mal typées font lever Newtonsoft n'est établi par aucun test ; l'effet d'une exception sur le chargement du monde n'est pas lu (S01 ou S04), comme pour D2.

### D14 — `sound.set_property` se dit non annulable alors que le changement entre dans l'historique, que `history.undo` n'atteint pas
- Gravité : mineur (la description et la réponse du protocole distant contredisent le comportement réel)
- Fichier : `CasaEngine.Editor/Remote/EditorRemoteSoundCommands.cs:13-15, 143, 167` ; `CasaEngine.Editor/Controls/SoundAssetInspectorPanel.cs:410-425` ; `CasaEngine.Editor/GameEditor.Remote.cs:628-638` ; `CasaEngine.Editor/Remote/EditorRemoteEditCommands.cs:316, 376-380`
- Symbole : `EditorRemoteSoundCommands` (`sound.set_property`), `SoundAssetInspectorPanel.ApplyChange`, `EditorRemoteEditCommands.StepHistory`
- Preuve :
  - commentaire de classe : « A sound has no undo history » ; description : « NOT undoable (sounds have no history) » ; réponse : `undoable = false` ;
  - `TrySetSoundProperty` appelle `panel.ApplyChange(change)`, qui passe par `Edit` puis `_history.Apply` : « one entry of the editor history » ;
  - `history.undo` ne connaît que les panneaux de matériau, de particule, d'écran UI et d'entité, et lève sinon `NotFound` « No open material, particle, UI screen or entity asset panel ».
- Faits : le changement distant est une entrée de l'historique de l'onglet. Au rejeu, Edit > « Undo Set Sound property » l'a annulé. Côté distant, `history.undo` avec l'id du son répond `not_found`.
- Hypothèses : le commentaire date d'avant ADR-0315, qui a donné un historique aux documents de l'Inspector ; non confirmé.

### D15 — La ligne d'état de l'Inspector du son garde son texte de départ après le chargement
- Gravité : mineur (texte trompeur, sans effet sur les données)
- Fichier : `CasaEngine.Editor/Controls/SoundAssetInspectorPanel.cs:70, 227, 265-280`
- Symbole : `SoundAssetInspectorPanel.LoadAsset`, `CreateInspectorContent`
- Preuve : `_statusMessage = "Open a .sound asset from the Content Browser."` ; `_statusText = new MGTextBlock(_window, _statusMessage)` ; `LoadAsset` n'appelle pas `SetStatus`.
- Faits : un son chargé affiche « Open a .sound asset from the Content Browser. » jusqu'au premier Save, Reload ou Play (capture `audio-sound-document.png`).
- Hypothèses : aucune.

### D16 — Les faders du mixer s'abonnent à l'événement de `MGSlider` qui alloue
- Gravité : mineur (AGENTS.md §9.3 : allocation à chaque changement pendant un drag, alors que l'équivalent sans allocation existe)
- Fichier : `CasaEngine.Editor/Controls/AudioMixerPanel.cs:1098` ; `MGUI/MGUI.Core/UI/MGSlider.cs:116-129` ; `docs/decisions/0061-author-decisions-for-the-audio-game-layer-mixer-asset-and-psx-module.md:41`
- Symbole : `AudioMixerPanel` (construction des strips), `MGSlider.ValueChanged`, `MGSlider.ValueChangedNonAlloc`
- Preuve :
  - `fader.ValueChanged += (_, e) => OnFaderChanged(strip, e.NewValue);` ;
  - MGSlider : « Allocates one EventArgs per change while it has subscribers: a subscriber that runs every frame … should use ValueChangedNonAlloc » ;
  - ADR-0061 : « The per-change allocation of MGSlider is fixed in a separate session, in the MGUI submodule ».
- Faits : MGUI fournit `ValueChangedNonAlloc`, mais le panneau du mixer garde l'abonnement qui alloue.
- Hypothèses : aucune.

### D17 — Reload d'un son abandonne sans demander les modifications non sauvées et l'historique
- Gravité : question (perte des modifications non sauvées sur un clic explicite ; incohérent avec les autres documents)
- Fichier : `CasaEngine.Editor/Controls/SoundAssetInspectorPanel.cs:305-324` ; comparé à `AudioMixerPanel.cs:271-275` et `ParticleAssetInspectorPanel.cs:242-246`
- Symbole : `SoundAssetInspectorPanel.ReloadFromDisk`
- Preuve :
  - son : `_history.Clear(); LoadAsset(soundAsset, fullPath);`, sans test de l'état modifié ;
  - mixer : `if (_document.IsDirty) { SetStatus("Unsaved changes kept: save or undo them before reloading."); return false; }` ;
  - particule : `if (IsDirty) { SetStatus($"Unsaved changes kept for …"); return false; }`.
- Faits : le son recharge sans confirmation et vide l'historique de l'onglet. Le mixer et la particule refusent tant qu'il reste des modifications.
- Hypothèses : à trancher par l'auteur, choix voulu ou oubli.
