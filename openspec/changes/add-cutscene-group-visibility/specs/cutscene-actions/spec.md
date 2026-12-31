## ADDED Requirements

### Requirement: Action SetVisible

Le moteur SHALL fournir l'action instantanée SetVisible avec `visible` et une cible, `entity` ou `group`, l'une et pas l'autre. Sur une entité, elle SHALL écrire `Entity.IsVisible`. Sur un groupe, elle SHALL cacher le groupe pour cette lecture ou retirer ce masquage. Le changement SHALL se dessiner au pas, sur l'horloge de rendu du directeur quand il en a une.

#### Scenario: Entité déplacée par le jeu

- **WHEN** le jeu déplace une entité à chaque image et que l'action la montre ou la cache
- **THEN** sa place dessinée est la même qu'en l'absence de l'action, pendant la lecture, à sa fin et après

#### Scenario: Cible vidée dans l'éditeur

- **WHEN** l'auteur remplace `entity` par `group`, ou l'inverse, et que la première cible reste un texte vide
- **THEN** l'action est valide, et le fichier enregistré ne contient que la cible remplie

#### Scenario: Sol sans horloge

- **WHEN** un directeur à 15 pas par seconde cache au même pas un corps qui bouge et un sol qu'il n'a jamais posé, dessinés à 60 images par seconde
- **THEN** les deux disparaissent sur la même image, avec une teinte de groupe changée à ce pas

#### Scenario: Deux cibles

- **WHEN** l'action a `entity` et `group`
- **THEN** la validation produit une erreur

#### Scenario: Aucune cible

- **WHEN** l'action n'a ni `entity` ni `group`
- **THEN** la validation produit une erreur

#### Scenario: Groupe absent

- **WHEN** aucune entité du monde n'est dans le groupe caché
- **THEN** un avertissement nomme le groupe et la lecture continue

### Requirement: Même règle pour les sprites et les fondus

ShowSprite, HideSprite et FadeEntity SHALL attacher à l'horloge de rendu du directeur ce qu'elles changent, avant leur premier changement, et rien d'autre. La visibilité d'un sprite et l'opacité d'un maillage à squelette SHALL se dessiner au pas. Un sprite placé par ShowSprite ne SHALL pas glisser vers sa place.

#### Scenario: Sprite montré et entité cachée au même pas

- **WHEN** un directeur à 15 pas par seconde montre un sprite et cache une entité au même pas, dessinés à 60 images par seconde
- **THEN** le sprite apparaît sur l'image où l'entité disparaît

#### Scenario: Fondu instantané

- **WHEN** FadeEntity sans durée change l'opacité d'un corps sans horloge
- **THEN** la nouvelle opacité est dessinée avec son pas, pas avant

#### Scenario: Corps animé et déplacé par le jeu pendant un fondu

- **WHEN** le jeu déplace, anime ou teinte à chaque image un corps que FadeEntity fond
- **THEN** sa place, sa pose et sa teinte sont dessinées sans retard, et son opacité au pas

### Requirement: Fin d'un masquage de groupe

Le masquage tenu par une lecture SHALL prendre fin avec elle. Après une fin normale sur une horloge de rendu, le dernier pas SHALL être dessiné avant le retour du groupe. Un arrêt, un échec, une lecture de remplacement ou un monde vidé SHALL le retirer aussitôt.

#### Scenario: Cutscene arrêtée

- **WHEN** la lecture est arrêtée pendant que le groupe est caché
- **THEN** le groupe est dessiné à l'image suivante, sans ses membres que le jeu cache

#### Scenario: Deux masquages de suite

- **WHEN** une lecture cache deux fois le même groupe puis le montre une fois
- **THEN** le groupe est dessiné
