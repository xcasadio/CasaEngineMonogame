# Design

## Règle

« Toute décision suit cette règle : le moteur implémente les features comme un moteur de jeu moderne (Unity, Unreal, Godot). On ne reproduit pas le fonctionnement interne d'une plateforme d'origine ; on n'ajoute pas d'exception de feature qui ne soit pas moderne ; un jeu ne doit pas avoir à contourner les features du moteur dans son code de gameplay. »

## Context

Ce qui existe et sert tel quel :

- **Le balisage de remplacement** (`DialogueScreenAsset`, ADR-0038) : un `.uiscreen` du projet remplace celui de la boîte. La boîte y cherche ses éléments par leur nom ; un élément absent n'est pas montré, avec un avertissement.
- **La marque** est le focus de l'interface : un cadre sur le bouton (MGUI ADR-0062). `FocusedBackground` la change. Une souris qui survole n'est pas une marque.
- **Le focus des réponses** (ADR-0569) : la boîte le demande à chaque mise à jour jusqu'à l'avoir, le rend à la fermeture, et retrouve la même réponse après un écran passé devant elle.
- **Les modèles de MGUI** : `ListBox.ItemTemplate` et `ComboBox.DropdownItemTemplate` copient un élément déclaré dans le balisage pour chaque donnée (`ContentTemplate.GetContent`), avec les styles du balisage et la donnée comme source des liaisons.

## Sources

| Besoin | Unity | Unreal | Godot |
|---|---|---|---|
| Aspect d'un élément de liste | `ListView`, attribut `item-template` : « A UXML template that constructs each recycled and rebound element within the list » ([manuel, ListView](https://docs.unity3d.com/Manual/UIE-uxml-element-ListView.html)) | `entry_widget_class` : « The type of widget to create for each entry displayed in the list » ([ListViewBase](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/ListViewBase?application_version=5.2)) | pas de modèle de liste trouvé ; une scène s'instancie autant de fois que voulu, `PackedScene.instantiate` ([PackedScene](https://docs.godotengine.org/en/stable/classes/class_packedscene.html)). L'usage pour une liste est notre déduction |
| Élément marqué au départ | `EventSystem`, `First Selected` : « The GameObject that was selected first » ([uGUI, Event System](https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/script-EventSystem.html)) | rien trouvé | `Control.grab_focus()`, donné comme exemple de focus initial ([navigation de l'interface](https://docs.godotengine.org/en/stable/tutorials/ui/gui_navigation.html)) |
| Changement de marque | `ISelectHandler.OnSelect` : « Called when the object becomes the selected object » ; `OnSubmit` est un autre événement ([uGUI, Supported Events](https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/SupportedEvents.html)) | `bp_on_item_selection_changed` ([ListView](https://dev.epicgames.com/documentation/en-us/unreal-engine/python-api/class/ListView?application_version=5.2)) | signal `focus_entered` : « Emitted when the node gains focus » ([Control](https://docs.godotengine.org/en/stable/classes/class_control.html)) |

Pages lues le 2027-01-01. Pour Unreal, ce sont celles de l'API Python, version 5.2.

## Goals / Non-Goals

- But : les trois besoins se règlent sans code propre à l'aspect dans le jeu, et sans changer les boîtes existantes.
- Non-but : une nouvelle sorte de liste, ou un système de sons d'interface.

## Decisions

### D1. Un bouton modèle nommé `btnChoice`

```xml
<StackPanel Name="pnlChoices" Orientation="Vertical" Spacing="2">
  <Button Name="btnChoice" HorizontalAlignment="Stretch" Padding="8,4" Background="Transparent">
    <Button.FocusedBackground>
      <BorderedFillBrush BorderThickness="1" BorderBrush="White" FillBrush="rgba(255,255,255,40)" />
    </Button.FocusedBackground>
    <TextBlock Text="Sample answer" />
  </Button>
</StackPanel>
```

- Le bouton est retiré du balisage lu avant la construction de la fenêtre, puis copié pour chaque réponse. Il ne se voit donc jamais dans le jeu. L'éditeur d'écrans le montre.
- **Le texte.** Sans contenu, ou avec un `TextBlock` pour contenu direct, le moteur y écrit la réponse : « Sample answer » est un texte d'exemple. Avec un autre contenu (une image et un texte, par exemple), les liaisons lisent la réponse, comme dans un `ItemTemplate` : `Text="{dataBinding:MGBinding Path=Text, Mode=OneTime}"`. La donnée porte `Text` et `Index`.
- **Ce que le moteur n'impose plus** quand le modèle existe : l'alignement à gauche et la marge de 3 pixels. Le modèle les donne.
- **La police de la boîte** (`FontFamily`) s'applique au texte que le moteur écrit, comme aujourd'hui.
- **Le nom `btnChoice` est retiré avant la copie** : MGUI refuse deux éléments du même nom dans une fenêtre (MGUI ADR-0013).
- **Sans `btnChoice`**, rien ne change et rien n'est signalé.
- **Modèle inutilisable** : il donne un avertissement qui nomme l'écran et la cause, et les réponses gardent l'aspect d'aujourd'hui. Il est retiré de la boîte dans tous les cas, il n'y reste jamais visible. Il est inutilisable quand :
  - il est déclaré hors de `pnlChoices`, ou d'un autre type que `Button` ;
  - il contient un élément nommé, qui ne peut pas être copié ;
  - une réponse faite avec lui ne peut pas prendre le focus (voir D1 bis).

### D1 bis. Le joueur n'est jamais bloqué par le modèle

Une boîte qui montre des réponses bloque le joueur et attend une validation. Si aucune réponse ne prend le focus, la question reste sans issue. Une copie prend aussi `IsEnabled="False"` ou `Visibility="Collapsed"`, que l'auteur d'un écran peut écrire pour cacher son exemple.

- Une fois les réponses construites, la boîte vérifie que **chacune** est activée, visible, atteinte par la souris et capable de prendre le focus. Le contrôle lit le bouton construit : un attribut et un style sont donc couverts.
- **Le contrôle lit l'état propre du bouton**, pas celui qui dépend de ses parents : `pnlChoices` est encore replié quand la boîte construit les réponses, et MGUI refuse le focus à un bouton pas encore mis à jour. Un bon modèle ne donne donc aucun avertissement à la première ouverture.
- Une copie peut aussi échouer : ses pinceaux ne sont convertis qu'à ce moment, et une texture absente lève une exception. C'est le même cas : avertissement avec la cause, aspect d'aujourd'hui.
- Si une seule ne l'est pas, **toute la liste** est refaite avec l'aspect d'aujourd'hui, avec l'avertissement. Une liste ne mélange jamais deux aspects.
- Une liaison ou une ressource du modèle sur `IsEnabled`, `Visibility` ou `IsHitTestVisible` le rend inutilisable : elle pourrait cacher une réponse après le contrôle. Ce sont les seules propriétés en cause : aucun attribut du balisage ne règle la capacité à prendre le focus. Une réponse désactivée n'existe pas dans le moteur ; c'est une autre feature.
- Limite qui existe déjà et ne change pas : un écran de remplacement qui désactive `pnlChoices`, ou un élément qui le contient, bloque aussi les réponses créées par code.

Écarté :

- **Des réglages d'aspect dans `DialogueBoxOptions`** : il faudrait refaire en C# chaque attribut d'un bouton, et l'aspect ne se verrait pas dans l'éditeur.
- **Un style nommé, appliqué aux boutons créés par code** : il donne les couleurs et les marges, mais pas la composition d'une réponse.
- **Copier les couleurs d'un bouton déjà construit** : MGUI ne copie pas un élément vivant, et il faudrait choisir à la main ce qui se copie.

### D2. Retirer un élément nommé d'un balisage lu, dans MGUI

La recherche dans les éléments lus n'est pas publique aujourd'hui (`Element.GetChildren` est `protected internal`). MGUI gagne une méthode publique qui retire un descendant par son nom et le rend, avec son parent. Deux lectures publiques l'accompagnent, dont le contrôle du modèle a besoin : les descendants d'un élément lu, et si une liaison ou une ressource règle une de ses propriétés. Les styles sont résolus à la lecture, donc avant : l'élément retiré garde ceux du balisage. Le chargeur du moteur garde son mode strict et ses messages d'erreur.

### D3. La réponse marquée au départ vient avec la liste

`ShowChoices(labels, initialIndex)` et `InitialChoiceIndex` sur `IDialoguePresenter`. Un index hors de la liste lève `ArgumentOutOfRangeException`, comme `SelectChoice`, avant de changer l'état.

- C'est une donnée de la question, pas de la boîte : la même boîte pose plusieurs questions.
- Les présentateurs écrits par un jeu se compilent toujours : `InitialChoiceIndex` vaut 0 par défaut dans l'interface, et l'appel avec un autre index que 0 lève `NotSupportedException` s'ils ne l'ont pas écrit.

### D4. L'événement suit la marque visible

- `MarkedChoice` : l'index de la réponse marquée, ou -1 sans réponse.
- `MarkedChoiceChanged` : `PreviousIndex`, `Index` et `Label`. Il part quand la marque **passe d'une réponse à une autre**, au clavier ou à la manette, touche gardée comprise.
- **Aux bords, la marque reste en place** et rien ne part : Haut sur la première réponse et Bas sur la dernière ne font pas le tour de la liste (`MGDesktop.FindDirectionalNavigationTarget` ne cherche que dans le sens de la touche). Tab, lui, revient au début : c'est un changement comme un autre.
- **Un autre élément de la boîte a le focus**, comme `btnClose`, montré par défaut : `MarkedChoice` garde la dernière réponse marquée et rien ne part. Revenir sur cette réponse n'envoie rien ; arriver sur une autre envoie un événement depuis elle. Aujourd'hui, `FocusChoices` retient 0 dans ce cas (`DialogueScreen.cs:571-572`) : la tâche 1.2 le corrige.
- Il ne part pas à l'ouverture de la liste, à une nouvelle liste, à la fermeture, ni quand la boîte retrouve le focus sur la même réponse.
- Un clic valide tout de suite et ne montre aucune marque (MGUI ADR-0062) : il ne l'envoie pas. Le survol non plus.
- **Bouton de souris enfoncé sur une réponse, puis relâché ailleurs** : le focus a changé sans se montrer. La boîte lit `MGDesktop.IsFocusShown` : `MarkedChoice` garde la dernière réponse marquée à l'écran. À la touche suivante, la marque se montre, et l'événement part de cette réponse-là (`PreviousIndex`) vers celle qui est marquée, si elles diffèrent.
- Il part dans la mise à jour de la boîte, une image au plus après la touche, en dernier : un gestionnaire peut valider une réponse, changer la liste ou fermer la boîte. Une boîte gelée sous un menu ne l'envoie pas.
- **Limite** : deux déplacements lus avant une même mise à jour de la boîte ne font qu'un événement. Une validation lue avant cette mise à jour peut le faire manquer ; `ChoiceSelected` donne alors la réponse.
- Aucune allocation tant que la marque ne bouge pas.
- Les cutscenes ne changent pas : aucune de leurs actions ne montre de réponses.

## Risks / Trade-offs

- **Deux chemins pour les réponses**, avec et sans modèle. Le second est court et garde les boîtes existantes à l'identique ; des tests couvrent les deux.
- **Un modèle plus haut** agrandit la boîte. Un `Placement` trop petit grandit vers le bas, avec l'avertissement existant.
- **Un modèle qui ne montre pas sa marque** laisse le joueur sans repère. La documentation dit de donner `FocusedBackground`.

## Migration Plan

Rien à migrer : tout est additif.

## Questions posées à l'auteur

**Réponses du 2027-01-01 : les quatre recommandations sont acceptées.**

1. **Où donner l'aspect des réponses ?** (a) Un bouton modèle dans l'écran de la boîte, visible dans l'éditeur. (b) Des couleurs et des marges données par le code du jeu. **Je recommande (a)** : tout se règle au même endroit, et on voit le résultat.
2. **Un seul aspect pour tout le jeu, ou un par boîte ?** Aujourd'hui, un projet a un seul écran de boîte de dialogue. **Je recommande un seul** pour l'instant. Un écran par boîte pourra s'ajouter plus tard sans rien casser.
3. **À l'ouverture de la question, l'événement doit-il partir pour la première marque ?** **Je recommande non** : sinon le son du curseur se joue à chaque question, avant que le joueur ait touché une touche. Le jeu peut lire la réponse marquée quand il veut.
4. **Passer la souris sur une réponse doit-il déplacer la marque, et donc jouer le son ?** Aujourd'hui, le survol éclaircit la réponse sans la marquer. **Je recommande de ne rien changer** : cette règle est la même pour tous les boutons de l'interface.
