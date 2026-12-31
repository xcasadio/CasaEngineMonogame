# bone-attachment Specification

## Purpose

Définir ce que donnent les écritures sur une attache d'os : la position écrite est atteinte dans la pose courante, os compris, sans toucher l'orientation ni l'échelle locales.

## Requirements

### Requirement: Écriture de la position d'une attache

Écrire `Position` d'une attache SHALL donner la position locale qui la place à la valeur écrite dans la pose courante, os compris, avec ou sans règle du monde. L'orientation et l'échelle locales SHALL rester inchangées. L'écriture SHALL être sans effet quand le repère formé par l'os et le modèle ne peut pas être inversé, et SHALL ne rien allouer.

Source : `CasaEngine/Framework/Scene/Entities/Components/BoneAttachmentComponent.cs`

#### Scenario: Os déplacé et tourné

- **WHEN** on écrit `Position` d'une attache dont l'os est déplacé et tourné sous un modèle tourné
- **THEN** `Position` relit la valeur écrite à la précision des flottants

#### Scenario: Règle du monde

- **WHEN** la même écriture est faite avec la rotation et l'échelle de l'attache dans le repère du monde
- **THEN** `Position` relit la valeur écrite

#### Scenario: Os d'échelle nulle

- **WHEN** l'os suivi a une échelle nulle
- **THEN** la position locale ne change pas
