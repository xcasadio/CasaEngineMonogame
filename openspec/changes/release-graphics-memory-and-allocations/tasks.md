Branche `perf/graphics-memory`, depuis `main`, worktree séparé. **Plan à approuver par l'auteur avant tout code.** ▶ : faisable tout de suite, seule, sans décision.

Statuts : ⏳ Todo · 🚧 In progress · 🧪 Needs testing · ✅ Done · ⚠️ Blocked

Pour chaque tâche : relire le point sur le `main` du jour ; test rouge d'abord ; les deux solutions compilent ; tests graphiques en série, sous le chien de garde ; documents cités, ligne de couverture et ce fichier dans le commit.

## 1. Mémoire

- [x] ✅ 1.1 Libérer les surfaces des anciennes tailles (S03-D6, D1, D2).
  Fichiers : `RenderTargetPool.cs`, `RenderTargetSurface.cs`. Mesure avant et après écrite ici. Test rouge : cent tailles ; surface temporaire réutilisée. Docs : les deux `render-pipeline.md`, ADR et index. Commit : `fix(rendering): release the render targets of old sizes`.
  Mesure (test `RenderTargetPoolIdleGpuTests`, surface de 300×200 à 399×200) : avant, 100 surfaces vivantes (~60,9 Mo de couleur et profondeur calculés) ; après, 1 (~0,6 Mo). Le gain annoncé existe. Délai retenu : 5 s.
- [x] ✅ 1.2 Borner les ciels générés (S11-D4, D3, Q1).
  Fichiers : `GeneratedAssetHandleCache` et ses appelants. Test rouge : deux cents réglages ; ciel affiché gardé. Docs : les deux `environment-and-sky.md`, même ADR. Commit : `fix(sky): bound the generated skies kept in memory`.
  Mesure (test `GeneratedSkyLimitGpuTests`, cube de 16) : avant, 200 réglages = 200 cubes vivants (~300 Mo à la taille par défaut de 128) ; après, 4 (~6 Mo à 128). Limite retenue : 4, plus tout ciel affiché au dernier dessin.
  Après relecture (G1) : les cubes des panoramas, sondes comprises, ne comptent plus (test `APanoramaOfAProbe_IsReadOnce_AndDoesNotCountInTheLimit`, rouge puis vert) ; les 200 réglages procéduraux en gardent toujours 4.
- [x] ✅ 1.3 ▶ Rendre la place d'un son en erreur (S20-D3, D4).
  Fichiers : `MonoGameAudioBackend.cs`. Commit : `fix(audio): give the voice back after any playback error`.
  Fait : test `MonoGameAudioBackendPlayErrorTests` rouge (les deux places perdues) puis vert ; tests audio 1486/1486. Seul `Play` oubliait la place, le chemin en flux la rendait déjà. Point d'injection interne `StartInstance` pour le test.
- [x] ✅ 1.4 Mesurer les modèles déchargés (S13-D5, D6). Retirer le point ou écrire la mesure dans « Points ouverts ».
  Aucun code. Commit : `docs(openspec): record the memory of unloaded models`.
  Mesuré le 2027-01-01 : la mémoire ne redescend pas seule. Q2 acceptée, correctif `fix(assets)` (ADR-0637).
  Essai sur une copie de `SampleProject` avec quatre modèles de 400 000 sommets et des changements de monde, captures identiques au pixel avant et après : tampons vivants après départ des mondes lourds, 62,0 Mo avant, 0,9 Mo (niveau de départ) après ; mémoire engagée au même point, 296 → 255 Mo. La mémoire engagée ne revient pas aux 135 Mo du départ : non expliqué (les tampons n'y sont plus).
  Après relecture (G3) : les maillages des modèles gardés sont relevés une fois par collecte. `CollectUnreferenced`, tous les assets du cache étant des modèles de 10 maillages (build Debug), avant → après : 3 000 assets et 300 libérés, 515 → 3,3 ms ; 10 000 et 1 000, 3,6 s → 12 ms ; 25 000 et 3 000, 74 s → 33 ms.

## 2. Allocations

- [x] ✅ 2.1 Supprimer les trois allocations par image (S12-D1, S13-D4, S03-D14, D5).
  Fichiers : `LitDiffuseMaterial.cs`, `SkinnedMeshRendererComponent.cs`, `RenderPipeline.cs`. Test rouge : `AllocationWindow`, et état graphique restauré après une erreur. Commit : `perf(rendering): stop three allocations per frame`.
  Mesure (tests rouges puis verts) : noms de technique avec couleur de sommet, 1128 octets pour neuf lectures → 0 ; ombres animées, 40 octets par appel → 0 ; pipeline, 24 octets par vue et par image → 0. Tests de rendu 704/704. Restait hors périmètre et toujours présent : `RenderPipeline.Render` lit la cible liée dans un tableau neuf une fois par appel (ligne `initialTargets`), indépendant du nombre de vues. La relecture indépendante en relève un autre hors périmètre : `ShadowPass` garde l’état graphique avec la garde qui alloue.

## 3. Fin

- [x] ✅ 3.1 Essai joué par l'agent, sur une copie de `Projects/SampleProject` dans `E:/temp-ai` : vue redimensionnée cent fois, puis ciel changé deux cents fois. Mémoire graphique du processus notée avant, pendant et après, et captures.
  Joué le 2027-01-01 par un programme de jeu hors dépôt (l'éditeur ne permet pas de changer le ciel sans souris), sur la copie, avec le moteur de `ee8bbccf1` (avant) puis celui de la branche (après). Mémoire engagée par le processus sur le GPU (`TotalCommitted`), en Mo, avant → après les correctifs :
  - fenêtre redimensionnée cent fois : 147 → 198 puis 148 quinze secondes plus tard, contre 147 → 228 puis 150. **Aucun gain** : la fenêtre seule ne passe pas par le pool.
  - surface de vue (`RenderTargetSurface`, le cas du viewport de l'éditeur) redimensionnée cent fois : 981 → 981 ; quinze secondes plus tard, 981 sans le correctif, 162 avec.
  - deux cents ciels : +401 Mo sans le correctif, +12 Mo avec.
  - quatre captures (départ, après redimensionnement, ciel 100, ciel 200) : identiques au pixel entre les deux moteurs.
- [ ] 🧪 3.2 Relecture indépendante, suite complète par groupes sous le chien de garde, `openspec validate --all`, `check_docs.py --strict`. Commit : `docs(openspec): record the validation of the graphics memory`.
  Fait le 2027-01-01 : relecture indépendante (aucun usage après libération ; surplus du pool, deux tests et des phrases de documentation corrigés) ; tests de rendu 2905/2905 ; les deux solutions compilent ; `openspec validate --all` 113/113 ; `check_docs.py --strict` 0 violation. **Reste** : la suite complète par groupes, écartée de cette session par le coordinateur.

## Points ouverts

- Q1. **Répondue le 2027-01-01 (auteur)** : ne garder que les derniers ciels créés, avec une limite fixée après mesure.
- Q2 (**répondue le 2027-01-01** : oui, libérer ; tâche 1.4). La mémoire des tampons abandonnés **ne redescend pas seule**. Essai : un jeu sur une copie de `Projects/SampleProject` alloue 64 `VertexBuffer` de 4 Mo (256 Mo), les fait vieillir (deux `GC.Collect`, comme un modèle chargé depuis longtemps), puis lâche les références sans `Dispose`, ce que fait un modèle déchargé. Mémoire graphique dédiée du processus : 672 Mo, inchangée 90 s plus tard, sans aucune nouvelle collection de génération 2. Après une collection forcée : 416 Mo. Le même lot libéré par `Dispose` : retour de 672 à 416 Mo. Limite : tampons de synthèse et jeu presque immobile, un jeu qui alloue beaucoup collecte plus souvent. Faut-il un correctif (libérer les tampons à la collecte des assets non référencés) ?
- Branche de travail : `fix/graphics-memory` (et non `perf/graphics-memory`), sur demande du coordinateur.
