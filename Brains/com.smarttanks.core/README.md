# SmartTanks Core

Game runtime, tank nodes and the brain dropdown.

## Brains are packages
A brain is a Behavior graph asset in a folder named `Resources/Brains`. Unity merges every such folder in the project and in installed packages, so any brain pack you add shows up in the Game Manager dropdowns (and in play with keys 1 and 2).

Make a pack: select brain graphs in the Project window, then **SmartTanks > Export Brains As Package...**. It writes a package folder and a .tgz. Add either in Package Manager (disk or tarball). Brain names must be unique.

Package-contained graphs are read-only. To edit one, duplicate it into `Assets/Resources/Brains`.

## Authoring menu
Import the *Brain Authoring Menu* sample (Package Manager > SmartTanks Core > Samples) to get the SmartTanks menu that builds the example graphs. It has to be a sample because Unity Behavior's authoring API is only visible to the project's default editor assembly.
