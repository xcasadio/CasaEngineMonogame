## Context

Voir `proposal.md`. Contraintes : MGUI ne dépend jamais du moteur, le runtime jamais de l'éditeur ; le dessin d'interface n'alloue pas par image (ADR-0097) ; ce qui est remplacé est supprimé dans la même tâche.

MGUI compile sa transaction de dessin dans `MGUI.MonoGame.LegacyRenderer`, par liens vers les fichiers de `MGUI.MonoGame.Integration`. `CasaEngine.Tests/UI/CasaMguiBackendOwnershipTests.cs` interdit au moteur de référencer ces deux projets et d'utiliser `MainRenderer` ou `DrawTransaction`. L'ADR-0017 a voulu des formes remplaçables par Apos.Shapes ; rien ne l'utilise aujourd'hui.

## Goals / Non-Goals

**Goals:**

- Une seule version de chaque logique, du côté qui la possède.
- Mêmes images, mêmes fichiers écrits, mêmes allocations.

**Non-Goals:**

- Redessiner l'architecture de MGUI, renommer ses projets ou regrouper ses contrôles.
- Réduire du code qui se ressemble sans avoir la même raison de changer.

## Decisions

### D1. Où vit le code gardé

Le côté le plus bas qui le possède déjà : .NET ou MonoGame, puis MGUI pour l'interface, `CasaEngine` pour le jeu, `CasaEngine.EditorServices` pour l'écriture des fichiers, `CasaEngine.Editor` pour les panneaux. Les instantanés du runtime (`CharacterControllerStateSnapshot`) gardent leur écriture : le runtime ne peut pas appeler `EditorServices`.

### D2. Une aide partagée seulement quand elle se paie

Une méthode statique ou une classe interne, pas d'interface. Une seule classe de base générique est prévue, pour les collecteurs : trois parcours identiques d'environ 130 lignes. Une copie de deux ou trois lignes reste.

### D3. Le dessin : garder la transaction de MGUI (Q1)

`CasaDesktopRuntime` reste le point d'entrée du moteur et confie le dessin au `MainRenderer` de MGUI. Différences constatées, et ce qu'on en fait :

| Sujet | MGUI | Moteur | Choix |
|---|---|---|---|
| Découpage | pixels de l'écran | repère de la vue (ADR-0054) | porter la conversion du moteur dans MGUI : l'autre est un défaut |
| État de la carte à la fin | rendu, échantillonneurs 0 à 2 (ADR 0069 de MGUI) | rendu | MGUI |
| Triangles texturés | `BasicEffect` | `TexturedPrimitive.fx` | MGUI si l'image est identique, sinon arrêt et question |
| Images | `MonoGameImageResource` | registre d'adaptateurs, jamais configuré | MGUI, le fournisseur d'images du moteur rend ce type |
| Police absente | `IsAvailable` | `NativeFont == null` | MGUI, avec un test des deux cas |
| Réglages dérivés | cache partagé du rendu, dégradés compris | cache de huit entrées pour les dégradés | MGUI |
| `Order` de `StrokeAndFillPolygon` | ignoré, sens recalculé | transmis au contour | porter le moteur dans MGUI (coordinateur, 2027-01-01) |
| `PreviousSettings` au départ et après réarmement | null | `DrawSettings.Default`, le même objet | porter le moteur dans MGUI ; aucun code de MGUI hors tests ne lisait le null |
| `StrokeCircle`, `StrokeEllipse` en primitives, découpage par masque | allouent | aucune allocation | porter le moteur dans MGUI |
| Vues | liste tenue | aucune liste (ADR-0097) | le moteur n'inscrit pas ses vues dans le `MainRenderer` |
| Texte saisi | par l'hôte | par la source d'entrée | moteur : `CasaDesktopRuntime` garde ses entrées, jamais lues deux fois |

`MainRenderer` s'abonne aujourd'hui à l'hôte et lit les entrées dans son constructeur. La tâche 4.3 sépare donc ses ressources de dessin de ses entrées, sans changer ce que voient ses autres utilisateurs.

Autre voie, écartée : garder les deux et ne partager que les tables d'états (environ 240 lignes). Elle laisse en double le code qui a divergé.

Autre voie, écartée : garder la version du moteur et supprimer celle de MGUI. MGUI ne pourrait plus dessiner seul, ni lancer ses exemples et ses tests.

### D4. Preuve d'images identiques

Avant la première modification du dessin, un test garde les pixels d'un bureau représentatif : textes, formes, découpages imbriqués (rectangle, pochoir, masque), triangles texturés, opacité, vue décalée. Base : `DesktopFrameGpuAllocationTests`, `UiClipViewSpaceGpuTests`, `FillPolygonGpuTests`, `StrokePolygonGpuTests`, `TextSpanGpuTests`, `DrawTransactionRearmGpuTests`. Les empreintes dépendent de la machine : comparer avant et après sur la même. Toute différence de pixel arrête la tâche.

### D5. Fichiers écrits

Pour les écrivains JSON, un test compare le texte complet avant et après. Les couleurs de cutscene sont des tableaux et celles des effets visuels des `Vector4` : ces formats restent à part.

### D6. Ressemblances à garder

- Mise en page du texte simple et du texte mis en forme : l'algorithme principal reste double, le premier est un chemin rapide.
- Propriétés de bord de chaque contrôle MGUI, convertisseurs de types XAML, échantillonneurs d'animation par type.
- Services des calques défilants et cellulaires : le code dit de ne pas les réunir.
- Sauvegarde d'état graphique à la main dans les passes qui n'allouent pas.
- États de mélange soustractifs des particules, non prémultipliés ; `NormalizeNonNegative` d'`EnvironmentLightingSanitizer`, qui laisse passer l'infini.
- `CasaUIAssetProvider` : sprites, vidéo et animation propres au moteur. `CasaGameRenderHost` : sans la saisie de texte de MGUI.
- `NumericField` de l'éditeur et `MGNumericUpDown` : le second arrondit la valeur à un nombre fixe de décimales.
- `UIScreenEditorSession.ResolveSourceXamlPath` : accepte un fichier absent, au contraire des deux autres.
- Démos : chacune se lit seule.

### D7. Aperçu d'un écran : la recherche du runtime, avec ses messages

`UIScreenPreviewPanel` cherche le XAML par `UIScreenLoader.ResolveSourceXamlPath`, comme le runtime. Un écran qui s'ouvrait s'ouvre toujours. Deux différences, acceptées par l'auteur le 2027-01-01 : les messages d'un XAML absent ou non indiqué nomment le fichier, l'asset et les chemins essayés ; un XAML donné par un chemin absolu s'ouvre avec un avertissement dans le journal (`the screen only loads on this machine`).

## Risks / Trade-offs

- [Une image change] → D4, une étape par commit, retour arrière par étape.
- [Le dessin alloue] → test d'allocation du bureau à chaque tâche du groupe 4.
- [Conflits avec les branches ouvertes] → partir du `main` où elles sont fusionnées ; les tests (groupe 5) se font quand aucune autre branche n'est ouverte sur eux.
- [Un type retiré sert hors du dépôt] → aucun usage trouvé dans les projets lus, sauf `CasaDesktopRuntime` et `CasaMonoGameBackendBootstrap`, gardés. Refaire la recherche en 4.5.
- [MGUI avance d'un commit que le moteur n'a pas] → chaque tâche MGUI est un commit du sous-module, suivi du commit qui met la référence à jour ici.
