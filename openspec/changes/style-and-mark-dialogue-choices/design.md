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

| Besoin | Unity | Godot |
|---|---|---|
| Aspect d'un élément de liste | `ListView`, attribut `item-template` : « A UXML template that constructs each recycled and rebound element within the list » ([manuel, ListView](https://docs.unity3d.com/Manual/UIE-uxml-element-ListView.html)) | une scène instanciée par élément ([Instancing with signals](https://docs.godotengine.org/en/stable/tutorials/scripting/instancing_with_signals.html)) |
| Élément marqué au départ | `EventSystem`, `First Selected` : « The GameObject that was selected first » ([uGUI, Event System](https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/script-EventSystem.html)) | `Control.grab_focus()`, donné comme exemple de focus initial ([navigation de l'interface](https://docs.godotengine.org/en/stable/tutorials/ui/gui_navigation.html)) |
| Changement de marque | `ISelectHandler.OnSelect` : « Called when the object becomes the selected object » ; `OnSubmit` est un autre événement ([uGUI, Supported Events](https://docs.unity3d.com/Packages/com.unity.ugui@2.0/manual/SupportedEvents.html)) | signal `focus_entered` : « Emitted when the node gains focus » ([Control](https://docs.godotengine.org/en/stable/classes/class_control.html)) |

Pages lues le 2027-01-01. Les pages d'Unreal (`UListView`) ne livrent pas leur texte hors d'un navigateur : rien n'est affirmé sur Unreal.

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
- **Le texte.** Sans contenu, ou avec un `TextBlock` pour contenu direct, le moteur y écrit la réponse : « Sample answer » est un texte d'exemple. Avec un autre contenu (une image et un texte, par exemple), les liaisons lisent la réponse, comme dans un `ItemTemplate` : `Text="{MGBinding Path=Text, Mode=OneTime}"`. La donnée porte `Text` et `Index`.
- **Ce que le moteur n'impose plus** quand le modèle existe : l'alignement à gauche et la marge de 3 pixels. Le modèle les donne.
- **La police de la boîte** (`FontFamily`) s'applique au texte que le moteur écrit, comme aujourd'hui.
- **Modèle inutilisable** : absent, rien ne change et rien n'est signalé. Déclaré hors de `pnlChoices`, d'un autre type que `Button`, ou avec un élément nommé à l'intérieur, il donne un avertissement et les réponses gardent l'aspect d'aujourd'hui. Un nom ne peut pas être copié : MGUI refuse deux éléments du même nom dans une fenêtre (MGUI ADR-0013).

Écarté :

- **Des réglages d'aspect dans `DialogueBoxOptions`** : il faudrait refaire en C# chaque attribut d'un bouton, et l'aspect ne se verrait pas dans l'éditeur.
- **Un style nommé, appliqué aux boutons créés par code** : il donne les couleurs et les marges, mais pas la composition d'une réponse.
- **Copier les couleurs d'un bouton déjà construit** : MGUI ne copie pas un élément vivant, et il faudrait choisir à la main ce qui se copie.

### D2. Retirer un élément nommé d'un balisage lu, dans MGUI

La recherche dans les éléments lus n'est pas publique aujourd'hui (`Element.GetChildren` est `protected internal`). MGUI gagne une méthode publique qui retire un descendant par son nom et le rend. Les styles sont résolus à la lecture, donc avant : l'élément retiré garde ceux du balisage. Le chargeur du moteur garde son mode strict et ses messages d'erreur.

### D3. La réponse marquée au départ vient avec la liste

`ShowChoices(labels, initialIndex)` et `InitialChoiceIndex` sur `IDialoguePresenter`. Un index hors de la liste lève `ArgumentOutOfRangeException`, comme `SelectChoice`, avant de changer l'état.

- C'est une donnée de la question, pas de la boîte : la même boîte pose plusieurs questions.
- Les présentateurs écrits par un jeu se compilent toujours : `InitialChoiceIndex` vaut 0 par défaut dans l'interface, et l'appel avec un autre index que 0 lève `NotSupportedException` s'ils ne l'ont pas écrit.

### D4. L'événement suit la marque visible

- `MarkedChoice` : l'index de la réponse marquée, ou -1 sans réponse.
- `MarkedChoiceChanged` : `PreviousIndex`, `Index` et `Label`. Il part quand la marque **passe d'une réponse à une autre**, au clavier ou à la manette, y compris quand elle fait le tour de la liste.
- Il ne part pas à l'ouverture de la liste, à une nouvelle liste, à la fermeture, ni quand la boîte retrouve le focus sur la même réponse.
- Un clic valide tout de suite et ne montre aucune marque (MGUI ADR-0062) : il ne l'envoie pas. Le survol non plus.
- Il part dans la mise à jour de la boîte, une image au plus après la touche, en dernier : un gestionnaire peut valider une réponse, changer la liste ou fermer la boîte. Une boîte gelée sous un menu ne l'envoie pas.
- Aucune allocation tant que la marque ne bouge pas.

## Risks / Trade-offs

- **Deux chemins pour les réponses**, avec et sans modèle. Le second est court et garde les boîtes existantes à l'identique ; des tests couvrent les deux.
- **Un modèle plus haut** agrandit la boîte. Un `Placement` trop petit grandit vers le bas, avec l'avertissement existant.
- **Un modèle qui ne montre pas sa marque** laisse le joueur sans repère. La documentation dit de donner `FocusedBackground`.

## Migration Plan

Rien à migrer : tout est additif.

## Open Questions

Pour l'auteur :

1. **Où donner l'aspect des réponses ?** (a) Un bouton modèle dans l'écran de la boîte, visible dans l'éditeur. (b) Des couleurs et des marges données par le code du jeu. **Je recommande (a)** : tout se règle au même endroit, et on voit le résultat.
2. **Un seul aspect pour tout le jeu, ou un par boîte ?** Aujourd'hui, un projet a un seul écran de boîte de dialogue. **Je recommande un seul** pour l'instant. Un écran par boîte pourra s'ajouter plus tard sans rien casser.
3. **À l'ouverture de la question, l'événement doit-il partir pour la première marque ?** **Je recommande non** : sinon le son du curseur se joue à chaque question, avant que le joueur ait touché une touche. Le jeu peut lire la réponse marquée quand il veut.
4. **Passer la souris sur une réponse doit-il déplacer la marque, et donc jouer le son ?** Aujourd'hui, le survol éclaircit la réponse sans la marquer. **Je recommande de ne rien changer** : cette règle est la même pour tous les boutons de l'interface.
