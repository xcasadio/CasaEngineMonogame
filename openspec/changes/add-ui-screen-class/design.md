# Design

## Context

Faits et périmètre : `proposal.md`.

## Decisions

### 1. Le champ `screen_class_name`

Texte facultatif de l'enveloppe, sur le modèle de `script_class_name` et `mode_class_name`. Absent ou vide : l'écran reste un `DataDrivenScreen`. Une valeur qui n'est pas un texte est une erreur de format, signalée avec les autres. L'asset garde le nom, jamais le `Type`.

### 2. Constructeur vide, puis enveloppe donnée par le moteur

La classe a un constructeur public sans paramètre, comme toute classe de jeu trouvée par nom. `DataDrivenScreen` gagne un constructeur `protected` sans paramètre. Le moteur donne ensuite, une seule fois, l'enveloppe, le contexte et les paramètres par une méthode interne. Construire la fenêtre avant cela est une erreur explicite.

```csharp
public sealed class ModeSelectScreen : DataDrivenScreen
{
    protected override void OnLoaded()
    {
        if (GetParameter("arrival") == "back") SetDefaultFocus("rowVersus");
    }

    protected override void OnCommand(string name) { /* prévenir le jeu */ }
}
```

*Écarté* : un constructeur avec paramètres. Il faudrait un second mécanisme de recherche, et chaque classe recopierait ces paramètres.

### 3. Une seule création, dans `GameManager`

`CreateDataDrivenScreen` prend l'enveloppe, lit la classe, crée l'écran et lui cède la réservation de l'asset. Un échec la rend. Les quatre chemins d'ouverture en profitent. Si la recherche rend `null` (tolérance de l'aperçu du monde), l'ouverture échoue aussi : jamais de repli silencieux sur l'écran sans classe.

Un écran appelant ne contrôle pas la classe de l'écran visé à son propre chargement : il faudrait lire l'enveloppe de chaque cible.

Code C# qui appelle `new DataDrivenScreen(...)` : il choisit lui-même sa classe, et `screen_class_name` n'est pas lu.

### 4. Ce que la classe reçoit

| Membre `protected` | Rôle |
|---|---|
| `OnLoaded()` | Appelé une fois, fenêtre et enveloppe contrôlées, avant `on_open_command` et la première image |
| `GetParameter(name)` | Valeur d'ouverture ou valeur par défaut ; un nom non déclaré est une erreur |
| `SetDefaultFocus(elementName)` | Dans `OnLoaded` seulement ; passe avant `default_focus` et `remember_state` |
| `OnCommand(name)` | Appelé quand une commande de l'écran commence, avant ses actions. Une commande sans action sert de signal |
| `TryRunCommand(name)` | Lance une commande de l'enveloppe, avec la règle d'un clic ; rend `false` si l'écran n'accepte pas d'entrée |
| `PlayAnimation(name)` | Joue une animation de `ui_animations`, sans commande et sans bloquer l'entrée. Si elle joue déjà, elle repart du début |
| `StopAnimation(name)` | L'arrête ; ses propriétés reprennent leur valeur d'avant |
| `Game` | Le `CasaEngineGame`, pour ses services et ses entrées. `null` avec un contexte de test qui ne le donne pas |

`FindControl<T>`, `Window` et `Asset` existent déjà. La classe peut aussi étendre `Update`, `Hide` et `Dispose`, en appelant la base. `OnWindowLoaded` et `LoadWindow` deviennent `sealed` ici : l'ordre du chargement reste celui du moteur, et `OnLoaded` est le point d'extension.

Plusieurs animations jouent ensemble : MGUI n'en remplace une que si une autre vise la même propriété du même élément. Le `completed_command` suit la règle de `play_animation` : il part à la fin, comme un clic, donc il est perdu si l'écran attend. Si deux animations finissent dans la même image, seule la première commande part. Une règle de jeu ne doit pas en dépendre.

Aucune allocation par image n'est ajoutée : `OnCommand` ne part qu'au début d'une commande, avec un texte existant.

### 5. Éditeur

L'aperçu ne crée pas de `DataDrivenScreen`. Il n'y a donc rien à écarter ; un test le garantit avec une classe dont le constructeur échoue.

### 6. Rechargement des scripts

L'éditeur décharge la DLL du jeu et vérifie qu'elle est libérée. Un objet, un `Type` ou un abonnement gardé l'en empêcherait.

- L'éditeur ne crée aucune instance, même en Play (voir les faits). L'enveloppe et `ScreenMemory` ne gardent que des textes et des identifiants. L'index des types est vidé quand la DLL est retirée.
- Le changement n'ajoute aucun cache de type ni champ statique.
- Un test crée un écran d'une DLL compilée, l'ouvre, le ferme, puis demande le déchargement : la DLL doit être libérée. Il couvre aussi les registres statiques de MGUI.
- **Dépendance (2026-12-23).** Ce test demande le commit MGUI `4ec6616d` (branche `fix/collectible-assembly-retention`) : sans lui, MGUI garde la DLL (cache des schémas XAML, abonnements des éléments à leur fenêtre). Il échoue avec le sous-module actuel et réussit avec ce commit. Il est donc ignoré, avec cette raison, jusqu'à la mise à jour du sous-module.

La branche `xcasadio/editor-script-unload` corrige d'autres références (monde, physique, assembly dans une variable temporaire). Son travail est en cours et non commité. Ce changement ne touche aucun de ses fichiers et n'en dépend pas. Si l'éditeur ouvre un jour les écrans pendant le Play, l'arrêt de la session devra les fermer avant un rechargement.

## Risks / Trade-offs

- **[Une classe oublie d'appeler la base dans `Update`]** → l'écran ne réagit plus. Documenté ; `OnLoaded` et `OnCommand` sont vides et n'ont pas ce piège.
- **[Conflit avec `xcasadio/bound-screen-scale`]** → les méthodes d'échelle ne sont pas touchées. Un conflit reste possible sur les lignes voisines.
- **[`Game` donne un accès large]** → même accès que les autres classes de jeu, par `World.Game`.
