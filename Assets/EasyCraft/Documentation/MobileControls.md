# Mobile controls

Configuration: `Assets/StreamingAssets/EasyCraft/controls.json`.

Set `device` and restart Play mode/the game:

| Value | Result |
|---|---|
| `auto` | Detect Android, iPhone and tablets, including iPadOS Safari. |
| `desktop` | Force keyboard and mouse. |
| `phone` | Force touch controls, including in the Editor. |
| `tablet` | Same touch layout as phone. |

In phone test mode the mouse acts as one finger. Use a real touchscreen or Unity's touch simulation for simultaneous fingers. Keyboard/mouse gameplay bindings are disabled in phone mode; ordinary menu buttons still accept mouse clicks.

- Left stick: movement. Hold the running icon above it to sprint.
- Drag across the world: camera. Hold still on a block to mine it. Tap the world or hold the sword button to attack.
- Hand button: use/place the selected item, open containers/doors, interact with crops, mount a horse, fire the hook or bow. Hold it to eat.
- Up: jump; hold to swim up or use wings. Down: dive or descend a ladder/noclip.
- Exit arrow appears while seated/mounted. Using items does not automatically dismount on touch devices.
- Bag: inventory. Camera: first/third person. Settings and horse call retain their original icons.
- Tap slots to move stacks; drag between slots or outside the inventory to drop; hold a slot for 0.4 seconds to split a stack. The top-right arrow closes any game menu or container.

`lookSensitivity`, `holdToMineSeconds` and `joystickDeadZone` tune gestures. JSON is mirrored to Resources by **EasyCraft / Prepare Web Content** and automatically before a WebGL build. Device selection is made once at startup. Android/iOS players use landscape orientation. Web embeds disable browser gestures only on the game canvas.

Run **EasyCraft / Check Mobile Controls In Play Mode** from the main menu for isolated input/UI/interaction checks. No player saves are modified.
