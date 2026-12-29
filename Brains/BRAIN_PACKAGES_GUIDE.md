# Guide: building brain packages and deploying them to another SmartTanks project

## 1. How it fits together

| Piece | What it is | Where it lives |
|---|---|---|
| **Core** (`com.smarttanks.core`) | Game runtime (`GameManager`, `Tank`, `Arena`, `Bullet`), the tank nodes for Unity Behavior, `BrainLibrary`, the export wizard | `Brains/com.smarttanks.core` |
| **Brain pack** (e.g. `com.smarttanks.brains.standard`) | A UPM package holding Behavior graph assets in `Resources/Brains` | `Brains/com.smarttanks.brains.standard` |

- A **brain** is a Unity Behavior graph asset (`BehaviorGraph`) in a folder named `Resources/Brains`.
- `BrainLibrary.LoadAll()` calls `Resources.LoadAll<BehaviorGraph>("Brains")`. Unity merges every `Resources/Brains` folder in the project and in installed packages, so any installed pack shows up in the Game Manager dropdowns (and in play with keys `1` / `2`).
- A graph stores each node by class name, namespace and assembly (e.g. `{class: AvoidWallsAction, ns: SmartTanks.Nodes, asm: SmartTanks}`). A pack therefore only needs `com.smarttanks.core` as a dependency **as long as its graphs use only core nodes**. If you write new nodes, see section 5.
- Brain names must be unique across all installed packs and the project. On a duplicate, the first found wins and the other is not selectable (`BrainLibrary` warns when asked to).
- Graphs inside a package are read-only. To edit one, duplicate it into `Assets/Resources/Brains`.

## 2. Create a new brain

Work in a project that has core installed (this one does: see `Packages/manifest.json`).

1. **Duplicate** an existing graph (e.g. `Hunter`) into `Assets/Resources/Brains` and rename it. Use a unique name such as `Ambusher`. Or use *Create > Behavior > Behavior Graph* in that folder.
2. Double-click it to open the Behavior editor. Build the tree from nodes in the **SmartTanks** category.
   - Typical shape: a **Try In Order** (priority) node whose branches are checked from the top every frame, so higher branches interrupt lower ones.
   - Core nodes: Enemy Is Visible, Shell Incoming, Aim At Enemy, Fire If Aligned, Keep Distance, Dodge Shell, Avoid Walls, Wander, Search For Enemy, Sweep, Read Keyboard.
   - Node fields (tolerances, distances, lead) are editable on the node.
3. Test it: open the scene with the `SmartTanks` Game Manager, pick the brain in a tank's dropdown, press Play. `1` / `2` cycles that tank's brain to the next one live, `R` restarts.
4. Check the Console for errors and duplicate-name warnings.

Optional: to author graphs from code, import the **Brain Authoring Menu** sample (Package Manager > SmartTanks Core > Samples). It adds `SmartTanks > Create Brain Graphs`, which regenerates the five standard graphs and is a template for building graphs with Behavior's authoring API. It must be a sample (default editor assembly) because Behavior only exposes that API to `Assembly-CSharp-Editor`.

## 3. Package the brains

**Easy way: the export wizard**

1. In the Project window select the brain graphs (or a folder of them).
2. **SmartTanks > Export Brains As Package...**
3. Fill in:
   - **Display Name**: shown in Package Manager.
   - **Package Name**: lowercase reverse-domain, e.g. `com.yourname.smarttanks.brains.ambushers`. It must match `^[a-z0-9][a-z0-9\-_]*(\.[a-z0-9][a-z0-9\-_]*)+$`.
   - **Version**: semver, e.g. `1.0.0`.
   - **Core Version**: the `com.smarttanks.core` version the pack depends on (default `1.0.0`).
   - **Also Create Tarball**: leave on to get a `.tgz`.
4. Choose an output folder. The wizard writes:

```
com.yourname.smarttanks.brains.ambushers/
  package.json            (depends on com.smarttanks.core)
  README.md
  Resources/Brains/Ambusher.asset (+ .meta with a NEW guid)
```
   plus `com.yourname.smarttanks.brains.ambushers-1.0.0.tgz` next to it.

The wizard gives each copied asset a fresh GUID, so the pack never clashes with the original when both are in the same project. Re-exporting to the same folder asks before replacing it.

**Manual way**: copy the structure above by hand. Every file and folder needs a `.meta` (a folder `.meta` has `folderAsset: yes`; `package.json.meta` uses `PackageManifestImporter`). Easiest is to copy the standard pack (`Brains/com.smarttanks.brains.standard`) and edit `package.json`.

`package.json` template:

```json
{
  "name": "com.yourname.smarttanks.brains.ambushers",
  "version": "1.0.0",
  "displayName": "Ambusher Brains",
  "description": "SmartTanks brain graphs.",
  "unity": "6000.0",
  "dependencies": { "com.smarttanks.core": "1.0.0" }
}
```

**Versioning**: bump `version` for every release. Bump `coreVersion` only when the pack needs newer core nodes.

## 4. Deploy to another SmartTanks project

### Target project prerequisites
- Unity 6000.0 or newer.
- `com.unity.behavior` 1.0.14 and `com.unity.inputsystem` (core's own dependencies; Package Manager resolves them from the registry).
- `com.smarttanks.core` installed (see below), and a scene containing the `SmartTanks` Game Manager. If the project has none, import the Brain Authoring sample and use **SmartTanks > Add Game Manager To Scene**.

### Pick one install method

**A. Local folder (best while iterating)**
Package Manager > **+ > Add package from disk...** > select the pack's `package.json`. Or edit `Packages/manifest.json`:

```json
"com.smarttanks.core": "file:/absolute/path/to/Brains/com.smarttanks.core",
"com.yourname.smarttanks.brains.ambushers": "file:/absolute/path/to/com.yourname.smarttanks.brains.ambushers"
```
Relative `file:` paths resolve against the project's `Packages` folder (this project uses `file:../Brains/...`). Edits to the pack are picked up live.

**B. Tarball (best for handing someone a build)**
Package Manager > **+ > Add package from tarball...** > pick the `.tgz`. The tarball is copied/referenced as `file:` in the manifest, so keep it in a stable location (many people keep a `LocalPackages/` folder next to `Assets`).
Install **core first**, then packs (the repo has `com.smarttanks.core-1.0.0.tgz` and `com.smarttanks.brains.standard-1.0.0.tgz`).

**C. Git (best for teams)**
Put each package in a repo (package at the repo root, or in a subfolder) and add:

```json
"com.yourname.smarttanks.brains.ambushers": "https://github.com/you/smarttanks-brains.git?path=/com.yourname.smarttanks.brains.ambushers#1.0.0"
```
`#1.0.0` is a tag or branch. Note that a git dependency on `com.smarttanks.core` must be declared in the *target project's* manifest too, because Unity does not resolve non-registry dependencies for you.

**D. Scoped registry** (Verdaccio / OpenUPM-style)
Publish with `npm publish --registry <url>` from the pack folder; add the registry under `scopedRegistries` in the target manifest with the scope `com.yourname`.

### Verify in the target project
1. Package Manager (In Project) lists the pack with no red errors.
2. Select the Game Manager, open a tank's brain dropdown: your brains are listed.
3. Press Play and confirm the brain plays. Watch the Console for "more than one brain is named ..." warnings.
4. Press `1` / `2` in play to cycle each tank through the installed brains.

### Updating or removing
- **Update**: bump `version`, re-export (or edit in place), then re-add the tarball or change the git tag / registry version.
- **Remove**: Package Manager > Remove, or delete the line in `manifest.json`. The Game Manager stores each tank's brain by name; if that name is no longer installed, the tank falls back to the first brain in the list (alphabetical), so re-pick it in the dropdown.

## 5. Brains that need new nodes

If your brain needs behaviour the core nodes don't offer, ship the node scripts in a package too.

1. Create a runtime assembly in the pack, e.g. `Runtime/Ambusher.Runtime.asmdef`:
```json
{
  "name": "Ambusher.Runtime",
  "rootNamespace": "Ambusher",
  "references": [ "SmartTanks", "Unity.Behavior", "Unity.Properties" ]
}
```
2. Add `Runtime/AssemblyInfo.cs` (needed for Behavior's property bags):
```csharp
using Unity.Properties;
[assembly: GeneratePropertyBagsForAssembly]
```
3. Write nodes by deriving from `SmartTanks.Nodes.TankAction`. Each runs in one frame: write to `Command` (`Turn` -1..1, `Throttle` -1..1, `Fire`) and return `Success` or `Failure`. Read sensors from `Sensors` (`EnemyVisible`, `DistanceToEnemy`, `AngleToEnemy`, `AngleToLeadTarget(lead)`, `Clearance(angle, max)`, `TryGetThreat(range, out bullet)`, `Position`, `Forward`).

```csharp
using System;
using Unity.Behavior;
using Unity.Properties;
using UnityEngine;
using SmartTanks.Nodes;

namespace Ambusher
{
    [Serializable, GeneratePropertyBag]
    [NodeDescription(name: "Hold And Fire", description: "Stands still and fires when lined up.",
        story: "Hold still and fire within [Tolerance]", category: "SmartTanks",
        id: "PASTE-A-NEW-32-HEX-GUID-HERE")]
    public partial class HoldAndFireAction : TankAction
    {
        [SerializeReference] public BlackboardVariable<float> Tolerance = new BlackboardVariable<float>(5f);

        protected override Status Run()
        {
            if (!Sensors.EnemyVisible) return Status.Failure;
            Command.Throttle = 0f;
            Command.Fire = Mathf.Abs(Sensors.AngleToEnemy) < Tolerance.Value;
            return Status.Success;
        }
    }
}
```
   Give every node a unique `id` (a new GUID without dashes).
4. In the pack's `package.json` keep the `com.smarttanks.core` dependency. The pack's graphs now reference `asm: Ambusher.Runtime`, so the pack **must ship the scripts together with the graphs**.
5. The export wizard only copies graph assets. For a pack with nodes: export once, then copy the `Runtime` folder (with `.meta` files) into the generated package and commit it. Keep the asmdef's `.meta` GUID stable across releases, or graphs referencing the assembly can break.
6. Do not rename or move a node class or namespace after release: saved graphs reference them by name.

## 6. Test before shipping

- **In the authoring project**: install the pack into a scratch copy of a SmartTanks project, not the one it came from. This catches a missing dependency or an assembly that only compiled thanks to project-local code.
- **Automated** (see `com.smarttanks.brains.standard/Tests`): the standard pack lists itself in `testables` in the project manifest and has EditMode (graphs present) and PlayMode tests (brains stay in the arena for 10 s, etc.). Copy that layout for your pack and add `"testables": ["your.package.name"]` to the manifest of the project that runs them.
- **Checklist**: unique names; version bumped; `package.json` valid; `.meta` files included; no compile errors; brain appears in dropdown; plays in a clean project.

## 7. Troubleshooting

| Symptom | Likely cause / fix |
|---|---|
| Brain not in dropdown | Folder is not exactly `Resources/Brains`, or the asset is not a `BehaviorGraph`; or the package failed to import (check Console / Package Manager). |
| Only one of two same-named brains appears | Names collide; rename one. |
| Graph shows "Missing" nodes | The node's assembly isn't installed: add the package that holds the scripts (core, or your node package) to the target project. |
| `Package ... cannot be found` for `com.smarttanks.core` | Core isn't installed in the target project, or it's a non-registry package that must be added to the target manifest explicitly. |
| Wizard says name invalid | Use lowercase letters, digits, `-`, `_` and at least one dot. |
| Export wizard menu does nothing | No brain graph is selected in the Project window. |
| Pack edits don't stick | Package contents are read-only when installed from a tarball or git; edit the source folder, or duplicate the graph into `Assets/Resources/Brains`. |
| Behavior authoring API errors in your editor script | The code must be in the default editor assembly (no asmdef); use the Brain Authoring sample as the template. |
