# Design

## Context

Voir la proposition.

## Decisions

### 1. Le binding suit la valeur

`SetValue` fait `Binding = binding` dans tous les cas. Les commandes annulables (`SetPropertyCommand`, `ApplyConstraintCommand`) gardent le texte **et** le binding d'avant et les reposent tels quels, sans repasser par l'analyse. Écarté : garder seulement la valeur effective comme valeur précédente, qui réécrirait `{Binding   A}` en `{Binding A}` après une annulation. L'inspecteur lit la valeur effective, sinon il montre un champ vide pour une propriété liée et annule une saisie qui remplace un binding par un autre.

### 2. Le panneau signale tout remplacement du document

`UIScreenPreviewPanel.LoadAsset` déclenche `ReloadedFromDisk` quand il remplace un document déjà chargé. `GameEditor` y branche déjà `ForgetScreenHistory` : la réouverture et le rechargement externe passent par le même point, testable sans `GameEditor`.

### 4. Le chemin d'un asset ouvert vient de son identifiant

Le panneau garde l'identifiant du catalogue relevé au chargement et relit le chemin avant d'écrire ou de relire (`OpenAssetFile`). Identifiant absent du catalogue (asset à la corbeille), ou asset hors catalogue dont le chemin appartient maintenant à un autre : refus. Écarté : abonner chaque panneau aux évènements de fichiers, que personne n'émet aujourd'hui.

### 3. Changer de racine déplace l'élément XML

Quand l'élément de la racine du document n'est plus celui de l'arbre source, le sérialiseur met le nouvel élément à la racine (déclarations de namespace comprises) et y place l'ancien tel quel, ou l'inverse à la désenveloppe. Les commentaires, avant, après et dans l'ancienne racine, restent. Les lignes de l'ancienne racine ne sont pas réindentées.
