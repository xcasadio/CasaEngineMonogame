# Spec Delta

## Purpose

Fixer la recherche d'un asset par son nom quand plusieurs assets portent le même nom.

## ADDED Requirements

### Requirement: Homonyme conservé

Supprimer ou renommer un asset SHALL laisser les autres assets de même nom trouvables par ce nom. Source : `AssetCatalog`.

#### Scenario: Suppression d'un homonyme

- **WHEN** deux assets portent le même nom et l'un est supprimé
- **THEN** la recherche par ce nom rend l'autre

#### Scenario: Renommage d'un homonyme

- **WHEN** deux assets portent le même nom et l'un est renommé
- **THEN** l'ancien nom rend l'autre et le nouveau nom rend l'asset renommé
