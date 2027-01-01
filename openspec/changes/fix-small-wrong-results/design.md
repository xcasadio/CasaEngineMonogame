## Context

Voir `proposal.md`. Les points sont indépendants ; ils sont regroupés par système pour limiter le nombre de commits.

## Goals / Non-Goals

**Goals:** chaque résultat cité est juste, avec un test qui échouait avant.

**Non-Goals:** revoir les systèmes touchés ; corriger les points proposés à l'abandon.

## Decisions

- **D1. Vider un monde.** Toutes les entités sont retirées ; la première erreur est relancée à la fin, les suivantes sont écrites au journal. Aucune erreur n'est avalée.
- **D2. Composants de liste.** `GetComponent` regarde d'abord comme aujourd'hui, puis dans la liste : un appel qui trouvait déjà un composant rend le même.
- **D3. Caméra de départ.** Les enfants sont parcourus dans l'ordre de la hiérarchie, et seule une caméra active est prise. Une caméra racine active garde la priorité.
- **D4. Contraintes.** La pause garde la dernière pose affichée. La tâche commence par une mesure : si dix pauses ne déplacent aucun os, le point est retiré.
- **D5. Grille.** L'estimation est multipliée par le plus petit coût possible de la grille, calculé quand la grille change, pas à chaque recherche.
- **D6. Clavier de l'éditeur.** Essai d'abord : deux fenêtres, frappe dans l'autre. Sans effet dans l'éditeur, le point est retiré. Sinon, la cause du réglage actuel (`6c9d067ae`) est relue avant de le changer, et la tâche passe en ⚠️ si les deux s'opposent.
- **D7. Rapport de plantage.** L'erreur d'origine est toujours écrite. Si le dossier courant est refusé, le rapport va dans le dossier de données de l'éditeur.

## Risks / Trade-offs

- [Un jeu dépend de l'ancienne caméra de départ] → seulement si sa seule caméra est inactive ; le journal le dit.
- [La boîte d'un modèle devient plus petite et le modèle disparaît trop tôt] → test avec un modèle décalé de l'origine, et capture en bord d'écran.
