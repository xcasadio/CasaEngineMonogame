# shipped-fonts Specification

## Purpose

Garantir que toute police livrée avec le moteur ou avec un jeu publié peut être distribuée, et que sa licence l'accompagne.

## Requirements

### Requirement: Polices libres seulement

Le moteur, MGUI et un jeu publié MUST ne contenir que des polices dont la licence permet la distribution. Aucun fichier Tahoma ou Arial, d'origine ou converti, ne SHALL y figurer.

#### Scenario: Contenu d'une publication

- **WHEN** le launcher est publié
- **THEN** son dossier `Content` ne contient aucun fichier Tahoma ni Arial, ni aucune police convertie à partir de l'une d'elles

### Requirement: Licence à côté de la police

Chaque police livrée SHALL être accompagnée, dans la même publication, du texte complet de sa licence. Un contrôle automatique SHALL échouer quand ce texte manque.

#### Scenario: Police sans licence

- **WHEN** un fichier de police est ajouté au contenu livré sans texte de licence
- **THEN** le contrôle échoue et nomme ce fichier

### Requirement: Construction identique sur toutes les machines

Les polices converties SHALL être construites à partir de fichiers du dépôt, jamais d'une police installée sur la machine.

#### Scenario: Machine sans Arial

- **WHEN** MGUI est compilé sur une machine où Arial n'est pas installée
- **THEN** la compilation réussit et donne les mêmes polices

### Requirement: Police par défaut des textes

Un texte qui ne nomme aucune police SHALL utiliser la famille intégrée `Sans`. Un écran qui nomme une famille inconnue SHALL utiliser cette même famille, sans erreur.

Source : `FontManager.GetFontFamilyOrDefault` (MGUI) pour le repli existant.

#### Scenario: Écran qui nommait Arial

- **WHEN** un écran XAML demande la famille « Arial »
- **THEN** son texte est dessiné avec la famille `Sans`
