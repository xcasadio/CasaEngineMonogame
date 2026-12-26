# ADR-0514: A model reimport follows the source and keeps what the author changed

- **Status**: Accepted
- **Date**: 2026-12-25
- **Source**: this chantier: `openspec/changes/add-model-reimport/design.md` (D2), the author's answer Q1 of 2026-12-25, and the coordinator's answers of 2026-12-25 on part numbers and shared assets

## Context

A reimport writes over files of the project that the author may have changed: materials, the material chosen for a part, images. The import only records, per product, the hash of what it wrote (ADR-0513). The material of a part chosen in a world is found by slot name, then by slot number (`StaticModelMaterialSlots.FindMatchingOverride`). The names of embedded images hold their number in the source, which changes when an image is added before them.

## Decision

- "Changed by the author" means: the content of the file differs from the hash of the import. Without a record, every material and image present counts as changed.
- A material or an image left alone follows the source; a changed one is kept whole. A `.texture` is never written over. No file is ever removed: what the source no longer has stays and is reported.
- A part is known by its slot name. It keeps its slot number and the material the author chose; a new part takes a number that was never used. The name holds the material: one part gone and one new with the same name apart from that suffix are the same part when there is one of each, else nothing is guessed. Added and gone parts and every lost choice are named. A material id the catalog does not know is not a choice of the author. A part name that ends with a bracket the author wrote counts as that suffix: a source where `Door [Left]` goes and `Door [Right]` comes, one of each, is read as one renamed part, so `Door [Right]` takes the number and the chosen material of `Door [Left]`; the report says so.
- An id in a material that the catalog does not know (what a stopped reimport wrote) is not a choice either: that link takes what the source gives now, or goes, and the rest of a changed material stays.
- The `.texture` of a texture use is the one the material already uses, never one chosen from the name or the number of the image. When the author made it sample another image than the one the import gave it, it stays on the material, whatever the source now calls its images, and the report says so. Without a record, a material keeps the `.texture` it uses.
- A file the author changed is kept, whether it is shared or not. A `.texture` given another image and a `.model` given another skeleton keep that link; the skeleton must have the bones of the source, else the reimport is refused.
- A material is matched by its name in the source (in order for a name given twice), or without a record by the part that carries it. An image is matched by content, then by name for a file, then by the material and use that sample it, never by its number.
- A file the import did not make (`created` false in the record, ADR-0513) is never written over, and neither is a material, an image, a skeleton, a clip or a geometry that another record also holds: the new version goes to a new file with a free name, and the report says which file and why. For the `.staticModel` and the `.model` themselves only `created` counts; when a new one has to be made, what used the old one keeps using it.
- Without a record nothing says who made a file: the model, its skeleton, clips and geometry are taken for the import's, and the materials and images present are not. The reimport is refused when another record holds the model or another source of the same name in the folder, in any format the import reads, may have made it, and a skeleton or a geometry with another name than the import gives is left alone. The `.glb` the model reads may be such a source: it is left out only when its `asset.generator` starts with `Open Asset Import Library` (the conversion of a `.fbx`, `.dae` or `.obj`) and no record holds it as its source. Otherwise the reimport is refused, names both files and says to import again.
- A converted source that misses an image or a `.mtl` refuses the reimport; the first import does not change. An `.obj` cites its `.mtl` as Assimp reads it: `mtllib` in lower case at the start of a line, the rest of the line as one file name, and the `.mtl` named after the `.obj` when that file cannot be opened.
- The next part number is written to `ImportSources.json` before the files when it rises. A reimport takes back the uncataloged files a stopped one wrote, when they hold exactly what it writes under their id.
- The static model itself (geometry, nodes, morph targets) always follows the source. A source that became rigged is refused, and so is a rigged one that became static.
- A rigged model: geometry, skeleton and clip movement follow the source; clip events, the model's `animation_events`, its default clip and the clips added by hand are kept. A clip gone from the source keeps its file and stays in the model while it loads. An event kept on a clip of the source whose sound uses a gone bone refuses the reimport.
- Only a geometry the import made is written over. When the model was given another file, that file is left and the model uses the imported `.glb` again, and the report says so.
- A source whose extension differs from the one of its copy is refused: the copy takes its bytes under its own name.
- A file that already holds what the reimport computed is up to date, and its recorded hash is renewed: a reimport interrupted before its record was written does not make its files look changed by the author.
- Converting a `.fbx`, `.dae` or `.obj` source again may give other bytes. When the source equals its copy in the project, and no other file of the model is to be written, the converted model is left as it is.
- The copy of the source is written last: until then it tells the next reimport that this one was not finished.

## Consequences

- A material the author changed no longer follows the 3D software, and is named in the report.
- A renamed material or part is seen as one gone and one new.
- The `.glb` packed from an animated `.gltf` (ADR-0517) keeps the generator of the `.gltf` and carries no mark of the import: without a record, such a model is never reimported, it has to be imported again. Accepted because ADR-0517 was only a few hours old when tracking arrived.
- Without a record, a `.glb` the author exported through Assimp is taken for a conversion.
- A product the author deleted is made again under its id.
- The plan of a reimport is computed without writing (`EditorAssetImportService.PlanStaticModelReimport`, `PlanRiggedModelReimport`) and written by `FileReplacement`, all or nothing and undoable.
