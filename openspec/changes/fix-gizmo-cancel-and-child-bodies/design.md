# Conception

## Geste du gizmo

La session de manipulation devient un `IEditorInteractiveEdit` ouvert par `EditorHistoryService.BeginInteractiveEdit` à l'appui, fermé par `EndInteractiveEdit` avant `Execute` au relâchement. `Cancel` restaure les poses locales initiales et ferme `ViewportLeftButtonGate` jusqu'au relâchement. L'annulation, une autre commande, la suspension (Play), la sauvegarde et le lancement de Play passent déjà par `CancelInteractiveEdit`. Un appui refusé par l'historique suspendu ne déplace rien.

Choix repris des poignées de composants : Échap annule le geste et garde la sélection ; Play annule le geste avant la copie du monde ; la perte du pointeur (fenêtre modale, changement d'onglet, sortie d'une vue 2D, où le bouton gauche n'est pas capturé) annule le geste.

Commandes à distance : `EditorRemoteDispatcher` annule le geste du gizmo, et lui seul, avant toute commande non `ReadOnly`, sauf `history.undo` et `history.redo` qui appliquent la règle de l'historique (annuler le geste, ne rien défaire d'autre).

## Descendants

`SceneComponent` propage un changement de son transform local à ses descendants (composants enfants, puis racines et composants des entités enfants) quand la politique du monde est `UseExternalViewManagement` sans `UpdatePhysicsComponents`, c'est-à-dire l'aperçu d'édition. Chacun est marqué à boîte périmée ; un composant physique replace ses corps. Événementiel : rien par image, aucune allocation.
