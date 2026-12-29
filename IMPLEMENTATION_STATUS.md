# SmartTanks status

2D tank duel in the spirit of Atari Combat (Unity 6000.3, URP 2D, Input System). No art assets: sprites and sounds are generated in code.

## Play
Open `Assets/Scenes/SampleScene` and press Play. The scene contains the `SmartTanks` prefab (`Assets/Prefabs/SmartTanks.prefab`, a `GameManager`); there is no runtime auto-create, so any other scene needs SmartTanks > Add Game Manager To Scene (a warning is logged if it is missing). Select the object to change brains, score to win, colours, mute and the `GameTuning` numbers (tank speed/turn, hit spin, shell speed/lifetime/bounces, fire cooldown, max live shells). Arena size and layout are still fixed in code.
P1: WASD + F/Space. P2: arrows + Right Shift/Enter. `1`/`2` swap that tank's brain live, `R` restart, `M` mute. First to 10 wins. Shells ricochet (4 bounces) and can hit their own tank.

## Brains = Unity Behavior graphs (com.unity.behavior 1.0.14)
- Each tank has a `BehaviorGraphAgent`; its graph is the brain. Swapping = assigning another `BehaviorGraph` (`Tank.SetBrain`).
- Brain graphs live in `Assets/Resources/Brains` (Human, Hunter, Skirmisher, Sentry, Wanderer); every graph there is selectable in game. Open one in the Behavior editor to inspect/edit, or duplicate it for a variant. Node fields (tolerances, distances) are editable on the nodes.
- Custom nodes: `Assets/Scripts/Nodes` (Action subclasses, category SmartTanks). Each runs in one frame and succeeds or fails; Start repeats every frame and a Try In Order node re-decides from the top, so higher priority branches interrupt lower ones at once. Nodes write a `TankCommand` on the `Tank`; sensors are in `TankContext`.
- `SmartTanks > Create Brain Graphs` (`Assets/Editor/SmartTanksMenu.cs`) regenerates the five graphs from code using Behavior's authoring API. It must stay in the default editor assembly (no asmdef) because Behavior only exposes that API to `Assembly-CSharp-Editor`. Re-run it after changing node stories/fields; it overwrites the five assets (manual edits to them are lost).

## Tests (run in a scratch copy of the project, batchmode)
EditMode 1/1 (brain graphs present). PlayMode 7/7: hits, ricochet, walls, Hunter kills an idle tank, every AI pair stays in the arena for 10 s.

## Not verified
Real keyboard play, on-screen look, and opening the graphs in the Behavior editor (the Unity MCP was attached to another project; the SmartTanks editor was not driven). First open of the project will import the Behavior package and the generated assets.
