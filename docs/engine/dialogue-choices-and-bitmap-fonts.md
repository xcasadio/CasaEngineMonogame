# Dialogue : choix et police bitmap (moteur)

> **Status:** Implemented
> **Verified against:** `088fd33f0`
> **Summary:** Generic choice state of the dialogue pipeline (`DialogueService`, `IDialoguePresenter`, `DialogueScreen`), registration of fixed-size bitmap fonts in the MGUI text engine, replacement of the dialogue box markup by a project asset, the typed reveal of a line (`CharactersPerSecond`, `[speed]`, `[pause]`, `[space]`), a box anchored on a world point with a tail (`Anchor`, `TailSide`), and its opening and closing animations (`OpenAnimation`, `CloseAnimation`).
> **Code:** `CasaEngine/Framework/Dialogue/` (`DialogueService`, `IDialoguePresenter`, `DialogueScreen`, `DialogueRevealSchedule`, `DialogueAnchor`, `DialogueWindowAnimation`), `CasaEngine/Framework/UI/UIWorldProjection.cs`, `MGUI/MGUI.FontStashSharp/FontStashSharpTextEngine.cs`, `ProjectSettings.DialogueScreenAsset`

Mécanisme générique du pipeline de dialogue (`DialogueService` / `IDialoguePresenter` /
`DialogueScreen`, cf. [yarn_spinner_integration.md](yarn_spinner_integration.md) pour le contexte
architectural). Décision de conception : **le moteur ne porte aucune
sémantique Alundra** (pas de masque de fermeture, pas de `Result`, pas de codes de contrôle `\` —
tout cela reste côté DLL). Le moteur expose uniquement le **mécanisme** : un état de choix générique
et un chemin d'enregistrement de police bitmap.

---

## 1. État de choix sur `DialogueService` / `IDialoguePresenter`

`DialogueRuntimeState` a trois membres :

```text
Closed            aucun dialogue ouvert
Open              dialogue ouvert, une ligne affichée
AwaitingChoice     dialogue ouvert, une liste de choix affichée, en attente de sélection
```

`IsOpen` vaut `true` pour `Open` **et** `AwaitingChoice` — la boîte de dialogue reste ouverte
pendant qu'un choix est affiché.

`IDialoguePresenter` expose :

```csharp
IReadOnlyList<string> Choices { get; }   // vide hors AwaitingChoice
bool HasChoices { get; }                 // Choices.Count > 0

event EventHandler<DialogueChoiceSelectedEventArgs> ChoiceSelected;

bool ShowChoices(IReadOnlyList<string> labels);  // labels non vide, sinon ArgumentException
bool SelectChoice(int index);                    // l'UI rapporte l'index sélectionné
```

`DialogueChoiceSelectedEventArgs` porte `SelectedIndex` et les `Labels` affichés au moment de la
sélection.

### Cycle de vie

```text
ShowLine(...)              → Open
ShowChoices(["Oui","Non"]) → AwaitingChoice, Choices = ["Oui","Non"]
SelectChoice(1)            → Open, Choices vide, puis ChoiceSelected(SelectedIndex=1, Labels=["Oui","Non"])
Close()                    → Closed, Choices vide
```

- `ShowChoices` remplace toujours la liste précédente (copie défensive) : un second appel — avec
  ou sans sélection entre les deux — ne laisse jamais de libellés de l'appel précédent dans
  `Choices`.
- `SelectChoice` hors `AwaitingChoice` retourne `false` sans effet. Un index hors bornes lève
  `ArgumentOutOfRangeException`.
- `Close()` efface `Choices` quel que soit l'état courant.

Toute la logique « qu'est-ce que représente le choix » (OUI/NON, texte système, etc.) est décidée
par l'appelant (DLL) : le moteur ne fait que porter des `string` et un index.

### UI : `DialogueScreen`

`DialogueScreen` affiche la liste de choix sous la ligne de texte, sous forme de `MGButton`
empilés dans un `MGStackPanel` dédié (masqué — `Visibility.Collapsed` — quand
`presenter.HasChoices` est faux). La navigation utilise la mécanique de focus **existante** de
MGUI (`UIFocusNavigationService` : Haut/Bas/manette naviguent entre les boutons focusables par
position, comme n'importe quel autre écran MGUI) ; valider (`Submit`, clavier Entrée/Espace ou
bouton A manette) déclenche le clic du bouton focalisé, qui appelle `presenter.SelectChoice(index)`
avec l'index capturé à la construction du bouton. Aucun `MGListBox` n'est utilisé : la
sélection ET la validation d'un `MGListBox` sont couplées à la navigation (déplacer le focus
sélectionne déjà l'item), ce qui aurait rendu ambigu le moment où « sélection = validation » côté
`SelectChoice` ; des boutons indépendants gardent Submit comme seul déclencheur explicite.

```csharp
var screen = new DialogueScreen(dialogueService, closeRequestAction);
// ... plus tard, côté DLL/appelant :
dialogueService.ShowChoices(new[] { "Oui", "Non" });
// le joueur navigue et valide dans l'UI → dialogueService.SelectChoice(index) est appelé par DialogueScreen
```

---

## 2. Enregistrement d'une police bitmap (BMFont)

`FontStashSharpTextEngine` (MGUI.FontStashSharp) consomme des polices TTF via
`FontSystem` (rasterisation à la taille demandée) et, par `AddStaticFont`, une police à
taille fixe :

```csharp
public void AddStaticFont(string family, CustomFontStyles style, SpriteFontBase font);
```

`font` est n'importe quel `FontStashSharp.SpriteFontBase` déjà construit — typiquement un
`StaticSpriteFont` obtenu via `StaticSpriteFont.FromBMFont(...)` à partir d'un `.fnt` + sa
texture. La méthode ne connaît rien du contenu de la police (pas de nom `font3`, pas de
supposition Alundra) : elle se contente de câbler l'objet dans la table `(famille, style)` déjà
utilisée par `AddFontSystem`.

`ResolveFont` consulte cette table **avant** les `FontSystem` TTF : une police statique
enregistrée pour `(famille, style)` — ou à défaut `(famille, Normal)`, même règle de repli que
pour les `FontSystem` — est renvoyée telle quelle, **sans re-rasterisation** à la taille demandée
par le `FontSpec` : c'est tout l'intérêt d'une police « statique ».

```csharp
StaticSpriteFont font3 = StaticSpriteFont.FromBMFont(fntFileContents, pageName => LoadTexture(pageName));
engine.AddStaticFont("font3", CustomFontStyles.Normal, font3);
```

> **ADR-0036** : un jeu n'enregistre plus sa police bitmap sur un moteur de texte, qui est
> reconstruit à chaque monde. Il la tient par `CasaEngineGame.UIFonts.Acquire(idDuFnt)`, et le registre la
> donne à chaque moteur de texte. Voir [asset-handles-and-bitmap-fonts.md](asset-handles-and-bitmap-fonts.md).

### `DialogueScreen` sur une police enregistrée

`DialogueScreen` a un constructeur `(presenter, requestClose, fontFamily)` : si `fontFamily` est
renseigné, la ligne de texte et les libellés de choix reçoivent `FontFamily = fontFamily` ; sinon
(constructeurs à 1 ou 2 arguments, inchangés), l'écran garde le TTF par défaut du thème. Aucune
police n'est câblée en dur : c'est l'appelant qui choisit d'utiliser `"font3"` (ou tout autre nom
enregistré via `AddStaticFont`) ou de laisser le comportement par défaut.

### Remplacer le balisage de la boîte par un asset du projet

Le balisage par défaut (`DialogueScreen.xaml`, ressource embarquée du moteur) peut être remplacé par un écran du
projet (programme bound-screens, D12, ADR-0038). Le réglage optionnel `DialogueScreenAsset` du fichier de projet
nomme l'asset `.uiscreen`, par identifiant ou par nom ; vide ou absent, rien ne change.

```json
{ "DialogueScreenAsset": "<id de l'asset .uiscreen>" }
```

L'écran lit ce réglage par le gestionnaire d'assets qu'on lui donne : seul le constructeur
`(presenter, requestClose, fontFamily, assetContentManager)` le consulte, les autres gardent le balisage embarqué.
L'enveloppe est tenue de la construction à `Dispose`.

Le balisage de remplacement déclare les éléments que l'écran pilote :

| Nom | Type XAML | Rôle |
|---|---|---|
| `pnlContent` | `StackPanel` | conteneur de la boîte ; sa largeur préférée suit celle de la fenêtre |
| `lblLine` | `TextBlock` | la ligne (orateur en gras, puis le texte) ; reçoit `fontFamily` |
| `pnlChoices` | `StackPanel` | reçoit un `Button` par choix ; masqué sans choix |
| `btnClose` | `Button` | requis seulement si `ShowCloseButton` est vrai ; enfant direct de `pnlContent` dans le balisage embarqué, mais sa place n'est pas imposée |
| `imgTailLeft`, `imgTailRight` | tout élément | optionnels, sans avertissement : la queue montrée selon `TailSide` (§6) |

Le reste du balisage est libre (fond, marges, éléments décoratifs). La position et la taille de la fenêtre sont
calculées par l'écran : `Left`, `Top`, la largeur et la hauteur déclarés ne sont que des valeurs de départ. La
fenêtre prend ensuite la hauteur de son contenu, 150 px au minimum, quelle que soit la hauteur déclarée.

Une fois le remplacement chargé, il est **toujours utilisé** (D14) : un élément absent ou mal typé n'est pas un
motif de rejet, seulement une partie qui ne s'affiche pas (la ligne, les choix, le bouton de fermeture, ou la
largeur préférée du contenu, selon l'élément qui manque). `btnClose` ne compte que si `ShowCloseButton` est vrai ;
sinon, sans avertissement, un `btnClose` enfant direct de `pnlContent` en est retiré, et un `btnClose` déclaré
ailleurs (ou d'un autre type) est masqué (`Visibility="Collapsed"`). À chaque construction de fenêtre, l'écran écrit
**un seul** avertissement qui nomme le réglage et liste tous les problèmes trouvés. Seul un échec de
chargement (identifiant ou nom inconnu, fichier absent, enveloppe illisible, XAML invalide) fait retomber l'écran
sur le balisage embarqué, avec un avertissement qui nomme le réglage et la raison.

---

## 3. Ce qui reste hors moteur

Toute sémantique Alundra — masques de fermeture (`g_etcAnimationMode`), `Result` du choix,
résolution des libellés OUI/NON via `etc-index.json`, découpage en pages, codes de contrôle `\`
— est portée par la DLL (`AlundraDialogueDirector`, tranches E12.a-DLL et
E12.c). Le moteur ne fournit que : un état de choix générique, et un chemin d'enregistrement de
police bitmap générique, et une frappe progressive générique (§5) qu'une DLL peut utiliser ou non.

---

## 4. Tests

- `CasaEngine.Tests/Dialogue/DialogueServiceChoiceTests.cs` : forme miroir de
  `DialogueServiceTests` — `ShowChoices` expose les libellés, `SelectChoice` complète avec
  l'index exact, `Close` efface l'état de choix, un second `ShowChoices` (après complétion ou en
  cours d'attente) repart à neuf, et un test de contrat pilote `DialogueService` uniquement via
  `IDialoguePresenter` pour vérifier l'ordre des notifications
  (`ShowLine` → `ShowChoices` → `SelectChoice` → `Close`).
- `CasaEngine.Tests/UI/FontStashSharpBitmapFontRegistrationTests.cs` : `AddStaticFont` puis
  `ResolveFont` renvoie la police enregistrée quelle que soit la taille demandée dans le
  `FontSpec` (pas de re-rasterisation) ; repli sur `Normal` si le style demandé n'est pas
  enregistré ; sans enregistrement, `ResolveFont` retombe sur le placeholder existant. Ces tests
  n'utilisent pas `StaticSpriteFont.FromBMFont` directement : décompiler FontStashSharp.MonoGame
  1.5.6 a confirmé que même sa variante « chargement de texture injectable »
  (`FromBMFont(string, Func<string, TextureWithOffset>)`) exige un `Texture2D` non nul — donc un
  `GraphicsDevice` vivant — et que `SpriteFontBase` ne peut pas être sous-classée hors de son
  assembly (`PreDraw`/`GetKerning` sont `internal abstract`). Les tests utilisent donc un
  `SpriteFontBase` bien réel obtenu de façon 100 % headless via `FontSystem.GetFont(...)` (TTF,
  rasterisation CPU StbTrueType, déjà exploité sans périphérique par
  `MGUI.Tests.Text.FSSMeasureDrawConsistencyTests`) pour vérifier le seul point qui nous
  intéresse ici : `AddStaticFont` + `ResolveFont` câblent correctement une police *fixe* par nom,
  sans jamais la re-rasteriser.
- `CasaEngine.Tests/Dialogue/DialogueScreenReplacementTests.cs` : sans réglage, le balisage embarqué, sans
  avertissement ; un remplacement valide est utilisé, pilote la ligne et rend son enveloppe à `Dispose` ; un
  `btnClose` de remplacement est gardé quand la boîte en montre un ; un asset inconnu ou un XAML invalide retombent
  sur le balisage embarqué avec un avertissement qui dit pourquoi. Un remplacement qui manque `pnlChoices` est
  utilisé, la ligne s'affiche, et `ShowChoices` ne crée aucun bouton ; un qui manque `lblLine` est utilisé et
  `ShowChoices` garnit toujours `pnlChoices` ; un `lblLine` déclaré comme `Button` est utilisé, l'avertissement
  nommant le type trouvé et celui attendu ; un `btnClose` hors de `pnlContent` (ou l'absence de `pnlContent`
  lui-même) avec `ShowCloseButton` à faux est utilisé sans avertissement pour `btnClose`, le bouton étant
  simplement masqué ; un remplacement sans `btnClose` alors que la boîte en montre un est utilisé, avec un
  avertissement qui le nomme. Dans tous ces cas le remplacement reste utilisé : seul un échec de chargement
  retombe sur le balisage embarqué. Le retrait des bindings d'une fenêtre en fin de vie (Dispose) est couvert de
  façon générique par `CasaEngine.Tests/UI/XamlUIScreenBaseBindingReleaseTests.cs`.
- `CasaEngine.Tests/Configuration/ProjectSettingsDialogueScreenTests.cs` : `DialogueScreenAsset` n'est écrit que
  s'il est renseigné et se relit tel quel ; un fichier sans le champ le laisse vide.

---

## 5. Frappe progressive

Décision : [ADR-0345](../decisions/0345-the-dialogue-box-reveals-its-line-in-characters-per-second.md).
`DialogueScreen` tape la ligne à `CharactersPerSecond` caractères par seconde de temps écoulé. La valeur par défaut, 0,
montre la ligne entière d'un coup, comme avant. Le nom de l'orateur est visible dès le départ.

```csharp
var screen = new DialogueScreen(dialogueService, closeRequestAction) { CharactersPerSecond = 40f };
screen.RevealCompleted += (_, _) => ShowNextPrompt();
// une touche du jeu pendant la frappe :
if (screen.IsRevealing) screen.CompleteReveal(); else runner.Continue();
```

- **Mise en page du texte complet.** Le texte entier est posé et mis en page ; `MGTextBlock.MaxVisibleCharacters`
  (MGUI ADR-0047) n'en dessine que les premiers caractères. Un mot ne saute donc jamais à la ligne suivante pendant la
  frappe, et la boîte a dès le départ la taille de la ligne complète.
- **Caractères comptés.** Ceux que le texte formaté de MGUI compte pour `DialogueLine.Text` et pour l'orateur
  (`DialogueRevealSchedule.CountCharacters`) : un retour à la ligne ne compte rien et ne coûte pas de temps, une
  tabulation compte les quatre espaces que MGUI dessine (`TabCharacters`), une barre oblique inverse qui échappe un `[` ne
  compte rien. Une balise MGUI écrite dans le texte de la ligne reste comptée (voir Limites). Le caractère k (à partir de 0) apparaît à la fin de son intervalle : à 60 caractères par
  seconde, 15 caractères sont visibles à 0,25 s.
- **Balisage de la ligne** (syntaxe Yarn, déjà analysée en `DialogueLine.Attributes`) :
  - `[speed=c]…[/speed]` tape les caractères couverts à c caractères par seconde (c > 0) ; l'attribut le plus intérieur
    l'emporte ;
  - `[pause=s/]` suspend la frappe s secondes (s >= 0) avant le caractère à sa position ; en fin de ligne, elle retarde la
    fin de la frappe (`IsRevealing` reste vrai, `RevealCompleted` vient s secondes après le dernier caractère) ;
  - une valeur invalide (pas un nombre, `speed` <= 0, `pause` < 0, `space` hors des entiers 1 à 9999) refuse la ligne, quelle que soit la vitesse de la boîte :
    `DialogueService.ShowLine` et `TryOpen` lèvent une `FormatException` qui nomme l'attribut et sa valeur
    (`DialogueRevealSchedule.Validate`) avant de changer l'état, la ligne courante ou de lever un événement ; l'erreur
    atteint donc l'appelant, jamais un abonné. `YarnDialogueRunner` arrête alors le dialogue, comme pour un gestionnaire
    de commande qui lève. Une boîte servie par un autre présentateur qui ne vérifie pas avertit une fois et montre la ligne
    entière ;
  - `[space=n/]` (n entier de 1 à 9999) devient à sa position la balise `[space=n]` du texte formaté de MGUI (MGUI
    ADR-0047) : un espace horizontal de n pixels de mise en page, qui ne compte aucun caractère et ne change donc pas la
    frappe (`DialogueTextBlockMarkup.WithSpaceTags`). Une balise qui suivrait une barre oblique inverse est posée avant
    la suite de barres, qui l'échapperait sinon. Une autre valeur refuse la ligne comme une vitesse invalide ;
  - tout autre attribut est ignoré par la frappe.
- **Fin et saut.** `IsRevealing` dit si des caractères restent cachés ; `CompleteReveal()` les montre tous d'un coup ;
  `RevealCompleted` est levé une fois par ligne, fin atteinte, sautée, ou ligne montrée d'un coup (pas pour une ligne
  vide). Une nouvelle ligne recommence au premier caractère ; un changement des choix sur la même ligne ne la relance pas.
  Une boîte montrée de nouveau (`Show()`, par exemple poussée de nouveau sur la pile) recommence sa ligne, même si le
  présentateur garde le même objet ligne, à la vitesse `CharactersPerSecond` du moment.
- **Temps.** `Update` ajoute le temps écoulé de l'image (en ticks, somme exacte) ; le nombre visible se calcule depuis les
  bornes des segments de vitesse constante (`DialogueRevealSchedule`), sans cumul : il ne dépend que du temps écoulé, pas
  de la cadence. Ni `Update` ni la lecture du programme n'allouent.
- **Limites.** La boîte n'a pas d'entrée propre : le jeu décide quand sauter la frappe. Les choix apparaissent avec la
  ligne, sans attendre la fin de la frappe. Le texte de la ligne passe par le texte formaté de MGUI : un `[` de la ligne
  qui forme une balise MGUI est interprété, comme avant, mais la frappe compte ses caractères : elle finit alors plus tard
  que le dernier caractère dessiné.

Tests : `CasaEngine.Tests/Dialogue/DialogueRevealScheduleTests.cs` (vitesse, `speed`, `pause`, valeurs invalides, retours
à la ligne, aucune allocation) et `CasaEngine.Tests/Dialogue/DialogueScreenRevealTests.cs` (défaut, orateur, cadences 1/60
et 1/144, taille de la boîte, saut, fin unique, nouvelle ligne, ligne refusée, aucune allocation).

---

## 6. Boîte ancrée sur un point du monde

Décisions : [ADR-0346](../decisions/0346-a-world-point-is-projected-onto-the-desktop-of-its-view.md) (projection) et
[ADR-0347](../decisions/0347-the-dialogue-box-can-follow-a-world-point-with-a-tail.md) (ancrage, largeur, queue).
Sans ancrage, rien ne change : la boîte reste centrée en bas de l'écran.

```csharp
screen.Anchor = DialogueAnchor.OnEntity(speaker, new Vector3(0f, 2f, 0f)); // 2 unités au-dessus de l'origine de l'entité
screen.TailSide = DialogueTailSide.Left;
screen.Pivot = new Vector2(0.1f, 1f);   // le point de la boîte posé sur le point projeté
// retour à la place habituelle :
screen.Anchor = null;
```

- **Point suivi.** `DialogueAnchor.OnEntity(entité, décalage, caméra)` suit la position monde du composant racine de
  l'entité plus un décalage en unités du monde ; `DialogueAnchor.AtPoint(point, caméra)` reste sur un point fixe. Sans
  caméra, la boîte prend celle de la vue qui l'affiche (`UIRoot.View`). Le point est projeté par `UIWorldProjection`
  sur le bureau de la vue (rectangle local de la vue, en pixels) à chaque `Update`, sans allocation.
- **Pivot.** `Pivot` (fraction de la largeur et de la hauteur de la boîte, (0,5 ; 1) par défaut : milieu du bord bas)
  est posé sur le point projeté.
- **Dans l'écran.** La boîte reste à `ScreenMargin` pixels (8 par défaut) des bords ; une boîte plus grande que la place
  garde son bord gauche ou haut dans l'écran. Un point derrière la caméra ou hors des plans proche et lointain laisse le
  pivot de la boîte à sa dernière place, même quand la boîte change de taille (nouvelle ligne, ancrage posé pendant que
  le point est derrière la caméra). Le placement et les bords utilisent la taille dessinée de la boîte : sa taille de mise
  en page multipliée par le `Scale` de son balisage (un `.uiscreen` de remplacement peut en déclarer un).
- **Largeur.** Ancrée, la boîte prend la largeur de sa ligne entière (et de ses choix), entre `MinWidth` (320) et
  `MaxWidth` (720, jamais plus que l'écran moins deux marges, divisé par le `Scale` du balisage), et la hauteur de son
  contenu ; ces bornes sont en pixels de la boîte avant ce `Scale`. Elle est recalculée à chaque
  nouvelle ligne, pas pendant la frappe.
- **Queue.** `TailSide` (`None` par défaut, `Left`, `Right`) montre l'élément `imgTailLeft` ou `imgTailRight` du balisage
  et masque l'autre. Le balisage embarqué déclare deux triangles sous le contenu ; un balisage de remplacement peut les
  omettre, sans avertissement : la queue n'est alors pas montrée. Tant que la boîte est ancrée et que son point se
  projette, la queue montrée glisse le long de sa rangée (sa marge gauche, alignée à gauche) pour que sa pointe tombe
  sous le point projeté, y compris quand la boîte est retenue au bord de l'écran ; au-delà de la boîte, elle s'arrête au
  bout de sa rangée. La pointe est le point le plus bas d'un `Polygon` ou d'une `Polyline`, le milieu de tout autre
  élément. Sans ancrage, ou pour la queue cachée, la marge et l'alignement du balisage sont rendus. `Pivot` ne choisit
  plus que la place de la boîte autour du point.
- **Limites.** Seule la position horizontale de la queue suit le point ; sa hauteur est celle du balisage. La boîte reste
  modale.
- **Échelle de conception** ([ADR-0365](../decisions/0365-every-screen-can-follow-the-design-scale-of-its-view.md)).
  Dans un projet `ScaleUI`, la boîte suit le facteur entier `k` de la vue (`DesignScale`) : elle est dessinée à `k` fois
  le `Scale` de son balisage, et ses largeurs (`MinWidth`, `MaxWidth`, 320 à 720 sans ancrage), ses marges de placement
  et `ScreenMargin` sont en pixels de la boîte, donc en pixels de conception pour un balisage sans `Scale`. La pointe de
  la queue reste sous le point projeté quel que soit `k`. Sans ancrage, la boîte n'est jamais plus large que la place de
  l'écran ; elle est replacée quand la vue change de taille ou de facteur. À `k` = 1 et sans `Scale` de balisage, elle
  est où elle était. Tests : `DialogueScreenDesignScaleTests` et
  `DialogueScreenReplacementTests.AScaledReplacement_AtTheDesignScale_IsDrawnAtBothScales`.

Tests : `CasaEngine.Tests/UI/UIWorldProjectionTests.cs` (centre, bords, derrière la caméra, hors plans, rectangle de
vue) et `CasaEngine.Tests/Dialogue/DialogueScreenAnchorTests.cs` (sans ancrage inchangé, pivot, suivi d'une entité, bord
de l'écran, point derrière la caméra, largeur bornée, retrait de l'ancrage, queue de chaque côté, pointe sous le point,
bulle retenue au bord, queue au bout de sa rangée, queue rendue au balisage, aucune allocation) ;
`DialogueScreenReplacementTests` vérifie qu'un remplacement sans queues est utilisé sans avertissement.

---

## 7. Ouverture et fermeture animées

Décisions : [ADR-0348](../decisions/0348-the-dialogue-box-opens-and-closes-with-an-animation-in-seconds.md) (animations) et
[ADR-0349](../decisions/0349-any-screen-can-suspend-the-navigation-and-choose-its-directions.md) (navigation suspendue).
Sans animation réglée (défaut), la boîte s'ouvre et se ferme d'un coup, comme avant.

```csharp
screen.OpenAnimation = new DialogueWindowAnimation { DurationSeconds = 0.25, Scale = 0.6f, Opacity = 0f, Easing = "BackOut" };
screen.CloseAnimation = new DialogueWindowAnimation { DurationSeconds = 0.15, Scale = 0.8f, Opacity = 0f, Easing = "CubicIn" };
// fermer la boîte en jouant l'animation, puis demander la fermeture :
screen.Close();
```

- **Valeurs.** `DialogueWindowAnimation` : `DurationSeconds` (secondes de temps écoulé, >= 0), `Scale` (>= 0), `Opacity`
  (0 à 1), `Easing` (nom connu de `UIEasing.TryGet` : `Linear`, `QuadOut`, `CubicOut`, un littéral de Bézier…). Par défaut :
  0,2 s, échelle 0,9, opacité 0, `CubicOut`, comme l'effet d'entrée de MGUI (`UIEnterExitSettings`). Un nom de courbe
  inconnu est refusé à l'affectation (`ArgumentException`) ; une durée, une échelle ou une opacité hors bornes aussi
  (`ArgumentOutOfRangeException`). L'écran lit les valeurs au départ de l'animation.
- **Ouverture.** `Show()` lance `OpenAnimation` : la boîte va de l'échelle et de l'opacité de l'animation aux pleines, autour
  de son pivot (`Pivot` si elle est ancrée, sinon le milieu du bord bas). La frappe commence à la fin de l'ouverture, avec
  le seul temps écoulé au-delà ; une ligne montrée d'un coup (vitesse 0) est visible pendant l'ouverture.
- **Fermeture.** `Close()` joue `CloseAnimation` depuis l'échelle et l'opacité du moment, puis appelle l'action de
  fermeture donnée au constructeur ; sans animation de fermeture, il l'appelle tout de suite. Un `Close()` pendant la
  fermeture ne fait rien. Le bouton « Close » de la boîte passe par `Close()`. `IsOpening` et `IsClosing` disent la phase.
- **Navigation.** Pendant l'ouverture et la fermeture, l'écran déclare la navigation suspendue (`IsNavigationSuspended`,
  ADR-0349) : un appui ne déplace pas le focus et ne valide aucun choix, la souris n'atteint rien.
  `SuspendNavigationWhileAnimating = false` lève cette suspension.
- **Temps.** L'animation avance dans `Update`, en ticks de temps écoulé, sans allocation, quelle que soit la cadence.
- **Limites.** MGUI met à l'échelle une fenêtre depuis son coin haut gauche (`MGWindow.Scale`) : l'écran décale `Left` et
  `Top` pour que le pivot reste fixe, à un demi-pixel près (positions entières). L'échelle est bornée à 0,001 en bas, pour
  que la matrice inverse de la fenêtre reste définie. Les clés de l'enveloppe `.uiscreen` pour ces animations sont
  différées (Q4 (b)).

Tests : `CasaEngine.Tests/Dialogue/DialogueScreenAnimationTests.cs` (sans animation, mi-chemin et fin selon la courbe,
pivot fixe, frappe après l'ouverture, fermeture différée, navigation suspendue et réglage, appui ignoré pendant l'ouverture
par `UIRoot.RunFrame`, courbe inconnue, aucune allocation).

---

## 8. Démo

`CasaEngine.Demos`, thème UI, « World-Anchored Dialogue Demo » (`CasaEngine.Demos/Demos/WorldDialogueDemo.cs`) : un
personnage marche dans un monde de 320 × 224 en `LayeredIntegerFit` (ADR-0333), avec `ScaleUI` ; la fenêtre s'ouvre à
960 × 672 (k = 3). La bulle est ancrée au-dessus de sa tête avec une queue à gauche, dessinée à k (§6, ADR-0365), dans la
police bitmap `dialogue-pixel` (`Content/Fonts/`, générée par `make-dialogue-block.ps1 -Scale 1 -FontName dialogue-pixel`
depuis les glyphes du sample pixel, une cellule par pixel de conception), tapée à 24 caractères par seconde avec `[speed]`
et `[pause]`, ouverte et fermée avec une animation. Entrée, Espace ou A (`Submit` du mapping d'entrée de l'UI des démos,
`Content/demos-ui-input.buttonsMapping`) montre toute la ligne, continue ou ferme la bulle (§9) : la démo ne lit aucun
périphérique pour elle, elle répond à `ContinueRequested`. Bulle fermée, l'action de jeu `WorldDialogue.Advance` (Espace)
la rouvre. Agrandir la fenêtre change k, décor et bulle ensemble (1280 × 896 : k = 4). Tab ouvre un menu écrit en code
(`WorldDialogueMenuScreen`, qui ne suit pas l'échelle) ; il déclare une navigation verticale, suspendue pendant son fondu
d'entrée, active maintenant que l'app des démos a un mapping d'entrée de l'UI.

---

## 9. Avancer la boîte par l'action d'UI « continuer »

Décision : [ADR-0364](../decisions/0364-the-dialogue-box-continues-on-the-ui-submit-action.md). La boîte est modale : tant
qu'elle est ouverte, le jeu ne reçoit aucune touche (la vue modale devient la cible de l'entrée, sans entrée propre). Elle
lit donc elle-même l'action `Submit` du mapping d'entrée de l'UI du projet (`ProjectSettings.UIInputMapping`, ADR-0080).

```csharp
screen.ContinueRequested += (_, _) => ShowNextLineOrClose(); // ligne suivante, ou screen.Close()
screen.Closed += (_, _) => uiView.RemoveScreen(screen);
// ou, pour un dialogue Yarn :
IDisposable binding = DialogueScreenYarnBinding.ContinueWith(screen, runner);
```

- **Règle.** Quand la boîte est l'écran du dessus (le dernier poussé de la couche la plus haute : un HUD poussé après
  elle ne la masque pas), n'affiche pas de choix et ne s'ouvre ni ne se ferme, un appui sur
  `Submit` (jamais une répétition) est consommé par elle : pendant la frappe, il montre toute la ligne ; sur une ligne
  entière, il lève `ContinueRequested`, ou ferme la boîte (`Close()`, avec son animation) si personne n'y est abonné. Un
  appui fait une seule chose. Avec des choix, l'appui va au choix qui a le focus, comme avant ; pendant l'ouverture et la
  fermeture, la navigation suspendue ne l'envoie pas (§7).
- **Réglage.** `ContinueOnSubmit` (vrai par défaut) ; faux, la boîte laisse passer l'appui comme avant.
- **Fermeture.** `Closed` est levé chaque fois que la boîte demande à se fermer, juste après l'action donnée au
  constructeur : à la fin de l'animation de fermeture, pendant `Close()` sans animation, ou à la fermeture de sa fenêtre.
- **Yarn.** `DialogueScreenYarnBinding.ContinueWith(screen, runner)` continue le runner à chaque demande et ferme la boîte
  quand le dialogue est fini ; libérer le résultat retire l'abonnement. `DialogueScreen` ne dépend pas de Yarn.
- **Chemin.** `UINavigationInput.SubmitOrCancelActionPressed` (variante du crochet qui reçoit l'action, l'ancien
  `SubmitOrCancelPressed` reste) est réglé par `UIRoot` : vidéos de l'écran du dessus d'abord, puis l'écran du dessus
  s'il implémente `IUIScreenSubmitHandler`. Tout écran écrit en code peut l'implémenter.
- **Limites.** Sans mapping d'entrée de l'UI, MGUI lit ses propres tables (Entrée, Espace, bouton A) pour sa navigation,
  sans crochet pour le moteur : la boîte n'avance pas d'elle-même et le jeu la pilote comme avant (`CompleteReveal`,
  `Close`). Le jeu doit lier dans le mapping d'UI les touches qui continuent. La boîte reste modale ; une boîte non modale
  est hors périmètre.

Tests : `CasaEngine.Tests/Dialogue/DialogueScreenContinueTests.cs` (par `UIRoot.RunFrame` : frappe, ligne entière avec et
sans abonné, un appui une action, appui tenu, choix, ouverture, écran qui n'est pas au-dessus, réglage, sans mapping,
fermeture animée et immédiate, aucune allocation) et `DialogueScreenYarnBindingTests.cs` ;
`CasaEngine.Tests/Input/InputRouterTests.cs` montre qu'une vue modale ne donne aucune touche au jeu.
