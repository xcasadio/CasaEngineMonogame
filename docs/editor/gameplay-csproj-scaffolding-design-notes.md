# Scaffolding du projet C# gameplay : notes de conception

> **Status:** Design only
> **Verified against:** `6d3557a9`
> **Summary:** Phase 2 (NuGet reference instead of the machine-local props), positioning against other engines, and open risks of the gameplay project scaffolding. None of it is built; phase 1 is in the main document.
> **Code:** none (design). See [gameplay-csproj-scaffolding.md](gameplay-csproj-scaffolding.md) for what exists.

## Positionnement par rapport aux moteurs modernes

> **Unverified:** the table describes other engines; the repository cannot confirm it.

| Moteur | csproj | Source de vérité | Référence moteur |
| --- | --- | --- | --- |
| Unity | régénéré en permanence, jetable | pipeline interne (asmdef) | DLL de l'installation |
| Godot 4 (C#) | généré une fois, **possédé par l'utilisateur** | le csproj | SDK NuGet `Godot.NET.Sdk` |
| Stride | solution .NET ordinaire | le csproj | packages NuGet |
| Flax | généré par Flax.Build | modules Flax | DLL + build tool |

Choix CasaEngine : le modèle Godot/Stride — le csproj appartient à l'utilisateur et n'est jamais régénéré ni
écrasé ; la compilation reste un `dotnet build` standard. Seule la localisation du moteur est un fichier
machine-local géré par l'éditeur (phase 1), destiné à disparaître au profit de NuGet (phase 2).

## Phase 2 : migration NuGet (direction)

Objectif : remplacer le props machine-local par une référence versionnée, comme Godot (`Godot.NET.Sdk`) et
Stride. Le déploiement en deux phases était conçu pour que seule la référence moteur change.

Ce qui changerait dans le projet généré, et uniquement cela :

```xml
<ItemGroup>
  <PackageReference Include="CasaEngine" Version="x.y.z" />
</ItemGroup>
```

(l'`Import` du props, la cible `EnsureCasaEnginePath` et les trois `Reference` disparaissent ;
`MonoGame.Framework` et `Newtonsoft.Json` arrivent transitivement). À terme, un vrai SDK MSBuild
`CasaEngine.Sdk` peut masquer le boilerplate restant.

Prérequis à instruire avant de lancer la phase :

1. **Packaging** : publier `CasaEngine` + les projets MGUI référencés (`MGUI.Core`, `MGUI.Shared`,
   `MGUI.FontStashSharp`) en packages, avec leurs dépendances (`MonoGame.Framework.DesktopGL`, `BepuPhysics`,
   `Newtonsoft.Json`, `SharpGLTF`, `YarnSpinner`) déclarées.
2. **Natifs** : aucun — le backend physique (`BepuPhysics`) est entièrement managé.
3. **Content moteur** (shaders `CasaEngine.Shaders`) : décider comment il est livré — il accompagne
   l'éditeur/runtime, pas la compilation du gameplay, donc vraisemblablement hors package gameplay.
4. **Alignement de versions éditeur / package** : l'éditeur charge la DLL gameplay dans son propre process ;
   `ScriptLoadContext` résout les assemblies partagées par nom simple vers le contexte par défaut. Une DLL
   compilée contre CasaEngine `x.y+1` chargée dans un éditeur `x.y` casserait tard (`MissingMethodException`).
   Prévoir un contrôle de version au chargement (attribut de version moteur stampé dans la DLL, vérifié par
   `AssemblyManager` / `EditorScriptAssemblyService`).
5. **Feed** : nuget.org ou feed local/GitHub Packages pour commencer.

## Risques et points ouverts

- **Identité de types** : en phase 1, DLL gameplay et éditeur proviennent de la même installation — risque
  faible. Le contrôle de version (point 4 ci-dessus) peut être anticipé si des installations multiples cohabitent.
- **Dépendances NuGet propres au gameplay** : présentes dans le dossier de build
  `.casaeditor/script-build/<timestamp>/`, mais `RefreshCanonicalGameplayDll` ne copie que `dll` + `pdb` : le
  runtime standalone ne les verrait pas à la racine du projet. À traiter quand le besoin apparaîtra (copier les
  dépendances non-moteur à côté de la DLL canonique).
- **Templates texte vs API MSBuild** : la génération par templates string est volontaire (contenu fixe généré
  une fois, déterministe, zéro dépendance — `Microsoft.Build.Construction.SolutionFile` ne sait que lire les
  `.sln`). Critères de bascule : si l'éditeur doit un jour modifier le csproj de l'utilisateur, passer à
  `Microsoft.Build.Construction.ProjectRootElement` (+ `Microsoft.Build.Locator`), jamais de manipulation de
  texte sur un fichier possédé par l'utilisateur ; si le `.sln` doit accueillir plusieurs projets, utiliser
  `Microsoft.VisualStudio.SolutionPersistence`.
- **Premier build non couvert par un test** : les tests de `CreateProject` passent `buildGameplayProject: false`
  (la compilation prend ~10-30 s). Un test dédié (source invalide volontaire, assertion d'absence d'exception)
  reste à écrire si le besoin se présente.
- **Multi-plateforme** : hors périmètre tant que le moteur est DesktopGL/Windows.
- **Validation de bout en bout manuelle** : projet hors du repo moteur, ouverture du `.sln` dans Visual Studio,
  Play dans l'éditeur, runtime standalone sur le projet ; le scénario d'automation `--play-smoke` sert de filet.
