# Design

## Context

Voir `proposal.md` (Why, et la règle « moteur moderne » qui gouverne chaque décision ci-dessous) et les deltas `specs/ui-screen-animations`, `specs/ui-screen-commands` et `specs/screen-editor` (exigences).

État actuel relevé dans le code :

- **Écran piloté par les données.** `DataDrivenScreen` vérifie l'enveloppe au chargement (`OnWindowLoaded`, vérifications à partir de `DataDrivenScreen.cs:347`), puis exécute une seule commande à la fois (`RunCommand` et `RunUntilWait`, `DataDrivenScreen.cs:960-1008`). `Remember` (`:952`) ignore toute commande qui arrive pendant qu'une autre tourne ou quand l'écran n'est pas en haut de la pile. C'est le cas d'un clic, et ce sera la règle des nouvelles commandes. Les actions s'exécutent dans `Execute` (`:1011`).
- **Enveloppe.** `UIScreenAsset.Load` lit `ui_commands` et range les erreurs de format dans `CommandFormatErrors` (`UIScreenAsset.cs:82-148`). `EditorAssetJsonSerializer` réécrit ces champs (`EditorAssetJsonSerializer.cs:569`, `:627`). Une action de type inconnu est conservée telle quelle (`UIScreenActionData.UnknownData`).
- **Entrées.** `UINavigationInput` lit la navigation dans le `ButtonsMapping` UI du projet (`game.UIInputMapping`, `UIRoot.cs:96-98`, ADR-0080). Il ne regarde que les entrées qui portent le nom d'une `InputAction` de l'interface : « other entries are not looked at, so a mapping can serve gameplay as well » (`UINavigationInput.cs:14-15`). Une entrée enfoncée à sa construction ne déclenche rien avant d'avoir été relâchée (`:111-115`).
- **Animations MGUI.**
  - `UIAnimationSerializer.Deserialize(json, resolveElement)` relit un arbre entier : storyboard, séquence, délai, propriété, keyframes, répétition (`RepeatCount`, `RepeatForever`), `element` par nom (`UIAnimationSerializer.cs:97`, DTO `:510-524`).
  - Un nœud sans élément tourne sur l'élément de son groupe parent (`UIAnimationGroup.cs:193`).
  - `UIAnimation` expose les événements `Completed` et `Cancelled` (`UIAnimation.cs:139-141`). Ils sont exclusifs, et relancer la même instance ne lève pas `Cancelled` (ADR-0011 de MGUI, Context).
  - Le registre des chemins animables est fermé (`UIAnimationTargets`). Il compte `Opacity` et `RenderTransform.Translation`, `.Scale`, `.Rotation`, mais aucune visibilité ni teinte d'image.
- **Horloge.** `UIAnimationClock` avance une fois par image avec `FrameElapsed`, jamais avec `GameTime`, et a sa propre `TimeScale` (`UIAnimationClock.cs:3-20`). CasaEngine ne la relie ni à l'échelle de temps ni à la pause du monde : aucune référence dans `CasaEngine/Framework/UI` ni `Application`.
- **Fermeture.** `ScreenStack` retire la fenêtre par `Desktop.Windows.Remove` (`ScreenStack.cs:107`, `:122`). L'ADR-0011 de MGUI note qu'une écriture directe dans cette liste court-circuite l'entrée et la sortie. Rien ne garantit donc que MGUI annule les animations de la fenêtre retirée.
- **Aperçu de l'éditeur.** `UIScreenPreviewPanel` construit sa fenêtre par `UIScreenPreviewBuilder.BuildWithMapping` sur le desktop de l'éditeur (`UIScreenPreviewPanel.cs:495`), sans `DataDrivenScreen`. Sa barre a déjà des boutons (résolutions, grille, zoom, export, `:194-244`).

## Goals / Non-Goals

**Goals**

- Réutiliser tel quel le format d'arbre d'animation de MGUI, sans format parallèle. Le format ne change pas ; seule une correction de durée des groupes imbriqués a été faite dans MGUI (tâche 6.1).
- Des animations qui avancent avec le temps, en secondes. Le résultat ne dépend pas de la cadence.
- Aucune allocation par image pendant une animation ou à la lecture des entrées : chaque arbre est désérialisé et ses événements abonnés une fois, au chargement.
- Conservation sans perte des deux champs par l'éditeur.

**Non-Goals**

- Édition des animations dans l'éditeur (timeline, keyframes) : un changement suivant (décision de l'auteur).
- Nouveaux chemins animables, comme la teinte d'une image ou la visibilité. Un fondu passe par `Opacity` ou par `fade_screen`, un clignotement par `Opacity`.
- Minuteur d'inactivité distinct des animations (décision de l'auteur).
- Lien de l'horloge d'animation de l'interface avec l'échelle de temps ou la pause du monde. C'est l'état actuel, voir Risks.
- Déclencheurs XAML (EventTrigger) : MGUI les exclut lui-même (ADR-0011 de MGUI).

## Decisions

1. **`ui_animations` porte le document MGUI dans l'enveloppe** (décision de l'auteur).
   - Forme : un tableau d'objets `{ "name", "animation", "completed_command"? }`. `animation` est l'objet JSON que lit `UIAnimationSerializer` (`version`, `root`).
   - `UIScreenAsset` garde `animation` comme JSON brut. Il ne le désérialise pas : les éléments n'existent qu'après le chargement du XAML. L'éditeur le réécrit donc à l'identique, comme une action inconnue.
   - *Alternative :* un asset `.uianimation` catalogué. Rejetée par l'auteur : un type d'asset de plus, pour un besoin propre à l'écran.
2. **Désérialisation et vérification dans `DataDrivenScreen`, au chargement.**
   - Après le XAML, chaque animation est relue avec `resolveElement = window.TryGetElementByName`.
   - Les erreurs de MGUI (`InvalidOperationException` : version, type, chemin, valeur, élément) deviennent une `InvalidOperationException` qui nomme l'enveloppe et l'animation, comme les autres erreurs d'enveloppe.
   - Chaque nœud propriété ou keyframes est en plus vérifié avec `UIAnimationTargets.IsApplicable(path, element)` sur son élément effectif (le sien, sinon celui de son parent, sinon la fenêtre). MGUI ne le contrôle qu'au démarrage, trop tard.
   - L'instance désérialisée est gardée pour toute la vie de l'écran : une relance est un nouveau `Start` de la même instance, donc pas de `Cancelled` (exigence « Relance d'une animation en cours »).
3. **`play_animation` ne bloque pas.** L'action démarre l'animation sur la fenêtre de l'écran (`window.Animations.Start(root)`), ou sur l'élément de la racine quand elle en nomme un. La liste continue, comme `fade_screen`.
   - Elle est ajoutée aux actions permises dans `on_open_command` et avant un `wait_fade` : elle ne change ni la pile ni le monde.
   - Le spec ne dit rien d'un `wait_animation`. Un enchaînement se déclare dans l'arbre (séquence, délai), comme une timeline.
4. **Commande de fin par `Completed`.**
   - L'abonnement est pris une fois au chargement. À la fin, la commande passe par `Remember`, donc par les mêmes règles qu'un clic.
   - Le délai d'inactivité devient la durée de l'animation (décision de l'auteur). Une entrée qui lance la sortie fait tourner une commande. Si l'animation se termine pendant ce temps, sa commande de fin est ignorée.
   - `Cancelled` ne lance rien.
5. **Arrêt explicite à la fermeture.** Au moment où l'écran est caché (`Hide`, puis `Dispose`), `DataDrivenScreen` annule chacune de ses animations en cours, sans attendre MGUI, puis se désabonne. C'est indépendant de la façon dont `ScreenStack` retire la fenêtre (Context, « Fermeture »).
6. **`input_commands` lit les entrées du mapping UI, hors navigation.**
   - Forme : `{ "input", "command" }`. `input` est le nom d'une entrée du `ButtonsMapping` UI du projet.
   - Le chargement exige un UIInputMapping, comme `cancel_command` (`DataDrivenScreen.cs:380`). Il exige aussi une entrée existante qui ne porte pas le nom d'une `InputAction` de l'interface. Ces entrées sont déjà lues par `UINavigationInput`, et une même pression ne doit pas faire deux choses.
   - La détection d'appui est confiée à `UINavigationInput`, qui lit déjà ce mapping avec ses états injectables (`Update(TimeSpan, Func<KeyButton, bool>)`). Il gagne la lecture du front d'appui d'une entrée nommée, avec la même règle pour une entrée enfoncée à sa construction.
   - `UIScreenActionContext` gagne deux délégués, « l'entrée existe » et « l'entrée vient d'être appuyée », pour que les tests se passent de périphérique (même raison que le reste du contexte, `UIScreenActionContext.cs:7-9`).
   - Le front d'appui est lu dans `DataDrivenScreen.Update`, que `RunFrame` appelle après la navigation (`UIRoot.cs:175-185`). La commande passe par `Remember`.
   - *Alternative :* relier Submit à Start dans le mapping du projet et poser un bouton focalisé. C'est possible sans moteur, mais rejeté par l'auteur : Start vaudrait Submit dans tous les menus.
7. **Aperçu : lecture sans commandes, remise à zéro par reconstruction.**
   - Le panneau désérialise les animations sur sa fenêtre avec la table de noms du constructeur, et les vérifie comme à la décision 2. Une erreur nomme l'animation, et la lecture de celle-ci n'est pas proposée.
   - Il les joue sur le desktop de l'éditeur, dont l'horloge avance avec le temps. Il ne s'abonne pas à `Completed` : aucune commande ne tourne dans l'éditeur.
   - La remise à zéro reconstruit la fenêtre d'aperçu à partir du document, comme après une modification. Le résultat est exactement les valeurs du document, quels que soient les `FillBehavior` et `CancelBehavior` des nœuds.
8. **ADR.** Un ADR (`docs/decisions/`, numéro suivant de l'index, 0321 au moment de la proposition) consigne :
   - le format de `ui_animations` et `input_commands` ;
   - l'action `play_animation` non bloquante ;
   - la fin d'animation comme seul mécanisme de délai ;
   - l'exclusion des entrées de navigation.

## Risks / Trade-offs

- [Les animations d'interface ignorent l'échelle de temps et la pause du monde] → C'est le comportement actuel de l'horloge d'interface, et celui d'un moteur moderne pour les menus (temps non mis à l'échelle). C'est noté dans la doc. Le relier serait un autre changement.
- [Un arbre long et répété (`RepeatCount` élevé) a un coût de démarrage] → Le démarrage est fait une fois par lecture et non par image. L'allocation par image est mesurée par un test, sur le modèle des tests sans allocation existants.
- [Le front d'appui d'une entrée lue par la navigation et par une commande d'entrée] → C'est exclu au chargement (décision 6).
- [La fin d'une animation arrive dans la même image qu'un appui] → L'ordre de `DataDrivenScreen.Update` est fixé et testé. Les entrées sont lues d'abord, puis les fins d'animation sont traitées. La première commande retenue par `Remember` gagne.
- [L'aperçu reconstruit à chaque remise à zéro] → Il le fait déjà après chaque modification : pas de nouveau chemin.

## Migration Plan

Pas de migration : les deux champs sont optionnels, absents par défaut et non écrits quand ils sont vides. Retour arrière : annuler les commits du changement. Un `.uiscreen` qui utilise les nouveaux champs ne se charge plus alors : le type `play_animation` devient une action inconnue, refusée au chargement.
