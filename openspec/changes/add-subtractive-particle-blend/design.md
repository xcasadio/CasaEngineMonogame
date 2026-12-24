# Design

## Context

Voir `proposal.md` et `specs/particle-rendering/spec.md`. Décision enregistrée dans l'ADR-0406.

- `ParticleRendererComponent` coupe les paquets triés en segments de même texture, même mélange et même profondeur, puis pose `GetBlendState` (`ParticleRendererComponent.cs:385`).
- Le shader des panneaux sort une couleur **non** prémultipliée ; `Additive` est `SourceAlpha / One`. Celui des modèles sort une couleur prémultipliée ; son soustractif est `One / One` (`SkinnedMaterialCoverage.cs:30-39`).
- L'intensité HDR d'une particule multiplie la lumière avant le mélange, quel que soit le mélange (ADR-0397).

## Goals / Non-Goals

**Goals** : la même valeur à l'écran pour un panneau et pour un maillage ; aucun pixel ni octet changé pour les émetteurs existants ; un réglage visible dans l'aperçu.

**Non-Goals** : borner la cible HDR à zéro, soustraire en multiplicatif, changer l'ordre de tri.

## Decisions

1. **Loi.** `dst' = dst − rgb × a`, alpha de la cible gardé. État de mélange des panneaux : `ReverseSubtract`, `SourceAlpha / One` ; alpha `Add`, `Zero / One`. L'état est une constante statique du moteur de rendu, créée une fois.
   - *Alternative :* réutiliser `SkinnedMaterialCoverage.SubtractiveBlendState`. *Rejetée :* il attend une sortie prémultipliée, l'alpha de la texture serait ignoré.
2. **Maillage.** `ParticleBlendMode.Subtractive` devient `RiggedMaterialBlendMode.Subtractive` dans l'appel de dessin ; le garde-fou de `GetMeshConfigurationError` accepte la troisième valeur, `Multiply` reste refusé.
3. **HDR.** Le facteur d'intensité s'applique comme pour les autres mélanges : 2,0 retire deux fois plus de lumière.
4. **Version 8**, commune aux changements du chantier (mélange, forces, rotation, rubans) : ils sont livrés ensemble, un fichier ne passe donc qu'une fois de version. Le chargeur refuse `Subtractive` dans une version inférieure et nomme le chemin de la clé ; l'écriture choisit 8 seulement si nécessaire. Aucune migration : rien n'est transformé dans les fichiers 1 à 7.
5. **Aperçu.** Le choix du fond est un état de l'aperçu (pas de l'asset, pas de l'historique d'annulation, comme `Loop` et `Sim Speed`). Trois couleurs vivent dans `EditorThemePalette`. La valeur par défaut reste celle d'aujourd'hui.

## Risks / Trade-offs

- **Valeurs négatives** : sur une cible flottante, le résultat peut descendre sous zéro. Le tone mapping ramène à zéro, mais le bloom lit la cible avant lui (`Bloom.fx`, `BrightPart`) : un canal négatif à côté d'un canal très lumineux peut se diffuser. C'est la limite déjà acceptée par l'ADR-0292 ; elle est documentée et mesurée, pas corrigée.
- **Tri** : une soustraction et une addition superposées donnent le même résultat dans les deux ordres sur une cible flottante, mais pas sur une cible 8 bits, qui borne à chaque dessin.

## Migration Plan

Additif. Un retour en arrière ne concerne que les fichiers écrits en version 8, refusés par un lecteur plus ancien avec un message clair.
