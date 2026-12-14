# XAML Support Matrix

> **Status:** Partial
> **Verified against:** `531d3c42`
> **Summary:** What the UI screen editor's XAML parser and serializer support, preserve and do not model, including the lossless open/save guarantees. Post-V1 candidates are in the design notes.
> **Code:** `CasaEngine.EditorServices/ScreenEditor/Xaml/`, `UIScreenDocumentFileWriter`, `UIScreenDocument`

Candidats post-V1 : [xaml-support-matrix-design-notes.md](xaml-support-matrix-design-notes.md).

## Objectif

Cette matrice décrit le périmètre du parser (`UIScreenXamlParser`) et du serializer (`UIScreenXamlSerializer`) XAML du screen editor : un sous-ensemble stable et déterministe, dont les limites sont explicites.

Garantie centrale : **ouvrir puis sauvegarder un écran ne perd rien**, y compris ce que le document model ne représente pas lui-même (commentaires, déclarations de namespace, préfixes, ordre des attributs, ordre des éléments de propriété). Mécanisme : le parser garde le `XDocument` d'origine (`UIScreenDocument.SourceXDocument`, `UIScreenNode.SourceElement`, `UIScreenPropertyValue.SourceElement` / `ElementQualifiedName`, internes à `CasaEngine.EditorServices`) ; le serializer, quand ce document existe, corrige cet arbre en place au lieu d'en reconstruire un : il ne touche que les attributs et les éléments qui ont réellement changé. Un document créé dans l'éditeur sans texte source (pas de `SourceXDocument`) est synthétisé (`SerializeSynthetic`).

## Les garanties de sauvegarde

| Garantie | Comportement | Comment |
|---|---|---|
| Sauvegarde sans modification | Réécrit le fichier source **identique octet pour octet** (mêmes fins de ligne, même encodage, même présence de BOM). | `UIScreenDocumentFileWriter.Write` compare un instantané sémantique du document courant (`UIScreenSemanticSnapshot`, qui ignore la mise en forme) à celui pris après le parsing (`BaselineSemanticSnapshot`) ; s'ils sont égaux, les octets d'origine (`UIScreenDocument.OriginalBytes`) sont réécrits tels quels, sans repasser par le serializer. |
| Sauvegarde modifiée | Conserve tout ce que le modèle abstrait ne représente pas : commentaires, déclarations de namespace et préfixes (éléments et attributs), ordre des attributs (un attribut ajouté va après les autres), éléments de propriété avec leur nom qualifié complet (`Canvas.Left`, `Window.Resources`) à leur position d'origine, valeurs de markup extension verbatim, texte d'origine de chaque balise ouvrante non modifiée (attributs sur plusieurs lignes, guillemets simples, références de caractères) et de chaque nœud texte non modifié, déclaration XML d'origine ou son absence, style de fin de ligne et BOM de la source. Seule la mise en forme des régions réellement éditées peut changer. | `UIScreenXamlSerializer.SerializeWithFidelity` corrige en place l'arbre `XDocument` gardé, puis `UIScreenXamlSourceWriter.Write` l'écrit : il réutilise le texte relevé au parsing pour chaque balise ouvrante dont les attributs n'ont pas changé et pour chaque nœud texte dont la valeur n'a pas changé. Fins de ligne : `NormalizeLineEndings` ; BOM : `UIScreenDocumentFileWriter`. |
| Suppression d'un nœud | Supprime ses lignes : l'élément, son indentation et les commentaires attachés juste avant lui. | `UIScreenXamlSerializer.RemoveWithLeadingComments` retire le bloc de tête de l'élément (commentaires et espacements purs qui le précèdent, jusqu'à l'élément précédent) avec lui. |
| Ajout et réordonnancement | Un nœud ajouté s'insère après son frère précédent, avec la même indentation ; un enfant réordonné se déplace avec son indentation et ses commentaires de tête. Les autres enfants ne bougent pas. | `ReconcileChildren`, `ReorderKeptChildren` (déplacent des blocs entiers) et `InsertCreatedChild`. |

Limites connues du mécanisme :
- une balise fermante est toujours réécrite `</nom>` (un espace avant le `>` d'origine est perdu) ;
- un nœud ou un élément de propriété ajouté dans l'éditeur (donc sans `SourceElement`) est synthétisé : attributs triés par nom (`SerializeNode`), espace de noms par défaut `clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core`, sans mise en forme d'origine ; un élément synthétisé dans un espace de noms que rien ne déclare en portée reçoit un `xmlns` par défaut (`UIScreenXamlSourceWriter.AppendSynthesizedStartTag`) ;
- le contenu d'un élément de propriété modifié est reconstruit à partir du XML brut que garde le modèle (`UIScreenPropertyValue.SerializedValue`) ;
- remplacer la racine du document par un nœud entièrement nouveau (`UIScreenDocument.SetRoot`) ne renomme pas la balise XML racine d'origine (`ReconcileElement` n'agit que sur les attributs, les éléments de propriété et les enfants) ;
- déplacer un nœud vers un **autre parent** le ressynthétise (`ReconcileChildren` : son `SourceElement` n'est plus enfant de l'élément courant, donc `SerializeNode`) : il est réécrit sans la mise en forme d'origine, et les commentaires qu'il contenait sont perdus. Le réordonnancement dans le même parent garde tout.

## Sauvegarde et fermeture dans l'éditeur

- La commande « Save » de l'éditeur (`GameEditor.SaveCurrentProject`, via `SaveDirtyScreenDocuments`) écrit chaque document d'écran modifié avec `UIScreenDocumentFileWriter` ; `UIScreenEditorSession.Save` et `UIScreenPreviewPanel.TrySaveDocument` appellent le même writer.
- Fermer l'onglet d'un document modifié (`MGDockHost.PanelClosing`, traité par `GameEditor.OnDockHostPanelClosing`) et quitter l'éditeur (`GameEditor.OnExiting`) demandent d'enregistrer (Yes/No/Cancel) ; un échec d'enregistrement annule la fermeture ou la sortie. Sous automatisation, rien n'est demandé et les documents abandonnés sont journalisés (`[Automation]`). La décision pure est `CasaEngine.Editor.History.ModifiedScreenCloseDecision`. Ce comportement vaut pour tous les types de documents modifiables de l'éditeur (`TryGetSavableDocument`), pas seulement les screens.

## Support (base)

| Élément | Statut | Notes |
|---|---|---|
| Type racine unique | Supporté | `UIScreenXamlParser.Parse` lève si le XAML est vide ou sans élément racine. |
| Attributs simples | Supporté | Stockés comme `UIScreenPropertyValue` (type `string`), par nom local. |
| `Name` | Supporté | Mappé vers `UIScreenNode.Name`. |
| Hiérarchie d'enfants | Supporté | Les éléments enfants non qualifiés (sans `.`) deviennent des `UIScreenNode` dans `Children`, quel que soit le conteneur. |
| Éléments de propriété (`Owner.Prop`) | Supporté | Contenu conservé comme XAML brut dans une propriété de type `xaml`, avec son nom qualifié complet (`ElementQualifiedName`, y compris pour une propriété attachée dont le propriétaire diffère du type du nœud) et sa position d'origine. |
| Sortie déterministe (document sans source) | Supporté | `SerializeSynthetic` écrit les attributs triés par nom, puis les éléments de propriété triés, puis les enfants. |
| Round-trip structurel | Supporté | Tests `CasaEngine.Tests/ScreenEditor/UIScreenXamlRoundTripTests.cs`. |
| Round-trip sans perte | Supporté | Tests `UIScreenXamlLosslessRoundTripTests.cs` : octets identiques sans modification (fins de ligne LF, guillemets simples, BOM, namespace `dataBinding` et propriété attachée), conservation après modification (commentaires, namespaces, préfixes, ordre, éléments de propriété, guillemets et références de caractères des balises non touchées), suppression et réordonnancement d'enfants, document neuf sans source. |
| Commentaires XML | Supporté | Préservés à leur place tant que le document a une source ; supprimés avec un nœud quand celui-ci est supprimé. |
| Déclarations de namespace et préfixes | Supporté | Le serializer ne touche pas aux `xmlns:*` ni au préfixe d'un élément ou d'un attribut existant. |
| Ordre des attributs | Supporté | Un attribut modifié garde sa position ; un attribut ajouté va après les autres ; un attribut supprimé du modèle disparaît. |
| Valeurs de markup extension | Supporté | Conservées verbatim tant que l'attribut n'est pas modifié (le serializer ne réécrit une valeur que si elle a changé). |
| Déclaration XML et fin de ligne | Supporté | Présence ou absence de la déclaration et style de fin de ligne (`\r\n` ou `\n`) de la source conservés. |
| Fidélité d'un écran authored à la main | Supporté | Un test lit un écran Alundra réel (`UnmodifiedSave_OfAlundraInventoryScreen_IsByteIdentical`). |

## Support partiel

| Élément | Statut | Notes |
|---|---|---|
| Espaces de noms additionnels dans le document model | Partiel | Les clés sont des noms locaux (`attribute.Name.LocalName`), sans préfixe ; le serializer garde le préfixe réel dans le XML tant que l'attribut ou l'élément n'est pas modifié, mais le modèle ne distingue pas deux attributs de même nom local et de préfixes différents. |
| Valeurs complexes en attribut | Partiel | Conservées comme texte brut, sans normalisation sémantique. |
| Bindings | Partiel | Le parser garde un attribut `{Binding ...}` comme texte (`UIScreenPropertyValue` créé par son constructeur). `UIScreenBindingValue.TryParse` ne convertit `{Binding Path}` en `UIScreenPropertyValue.Binding` que dans `SetValue`, c'est-à-dire quand une valeur est affectée à une propriété déjà présente (par exemple `SetPropertyCommand`) ; la propriété se resérialise alors en `{Binding Path}`. Toute autre markup extension (par exemple `{dataBinding:MGBinding ...}`) reste du texte brut opaque. Le preview peut lier un contexte de données de design-time (ADR-0038, `UIScreenPreviewBuilder`). |
| `Window.Resources` | Partiel | Lu en `UIScreenDocument.Resources` (entrées avec `x:Key` ou `Key`, les autres sont ignorées par le modèle) ; l'élément d'origine est préservé tant que la signature des ressources (`ComputeResourcesSignature`) égale `BaselineResourcesSignature`, puis reconstruit entièrement (`ReconcileResources`) dès qu'une entrée est ajoutée, retirée ou modifiée : la mise en forme interne du bloc n'est alors plus garantie. Seulement quand la racine est un `Window`. |
| Réordonnancement d'enfants | Supporté | Chaque enfant déplacé emporte son indentation et ses commentaires de tête ; les autres restent en place. |

## Non supporté

| Élément | Statut | Notes |
|---|---|---|
| Styles complexes | Non supporté | Pas de modèle dédié ni d'édition structurée : un style dans `Window.Resources` n'est qu'une entrée de ressource en XAML brut. |
| Templates de contrôle | Non supporté | Pas de structure éditable ; leur XAML brut est conservé comme contenu d'élément de propriété ou de ressource. (`UIScreenTemplateLibrary` est une autre chose : des sous-arbres de nœuds insérables depuis la toolbox.) |
| Validation sémantique complète MGUI | Non supporté | `UIScreenValidator.Validate` contrôle seulement que les valeurs des propriétés du registre `UIPropertyRegistry` sont des entiers, nombres ou booléens valides ; il ignore les propriétés de type `xaml`. Le preview charge le XAML sérialisé avec `XAMLParser.LoadRootWindow` de MGUI, et une erreur de chargement est signalée par la session ou le panneau de preview. |

## Conséquences pratiques

- Le screen editor convient à des écrans simples à modérément structurés ; un écran qui s'appuie sur des styles, templates ou bindings avancés reste ouvrable et sauvegardable sans perte de son texte XAML brut, mais ces parties ne sont pas éditables structurellement.
- Le preview est construit à partir du XAML sérialisé du document par MGUI : tout ce que MGUI sait charger est prévisualisé, même ce que le modèle ne représente pas.
