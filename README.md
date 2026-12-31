# Hivemind

A 2D co-op game about running a beehive. Build your hive one hexagon at a time, look after your bees, and join a friend to merge your hives into one. Up to 4 players, on desktop or in the browser.

> Hivemind is still in development. See [what is missing](#what-is-missing).

## Features

- **Build your hive** from hexagonal cells, then add workbenches and furniture. Furniture improves the workbenches near it.
- **Raise bees** of 10 species, each with its own stats. They work, eat, sleep and grow old.
- **Keep the colony going:** the queen lays larvae in the nurseries, and your bees fertilise them to pass on their genes.
- **Play together:** share a room code, and your friend's hive joins yours. You can help build each other's hive.
- **Survive the seasons:** a giant hornet attacks in summer, and you send your bees to fight it.

## Playing with friends

1. Everyone creates and opens their own hive.
2. The host opens the connection tab and shares the room code.
3. The guest types the code in the same tab and sends a request.
4. The host accepts it, and the two hives are merged.

The host must keep the game open, and in the browser the tab must stay visible. If the host leaves, everyone goes back to the menu.

## Controls

| Action | Input |
|---|---|
| Move the camera | W A S D |
| Zoom | Mouse wheel |
| Select a bee, the queen or a larva | Left click |
| Send the selected bee to fight the hornet, or call it back | F |
| Open or close edit mode | E |
| Open the chat | T |
| Send a message | Enter |
| Previous or next message | Up / Down |
| Cancel or go back | Esc |

**In edit mode**

| Action | Input |
|---|---|
| Add a cell, or place an object | Left click |
| Delete a cell | Right click |
| Confirm the cell changes | Space |
| Choose which player's hive to build | 1 to 4 |
| Rotate an object | R |
| Mirror an object | M |

Type `/help` in the chat to list the commands.

## Running the project

You need **Unity 6000.3.31f1** (with the Web module for browser builds) and **Git**, because one package is downloaded from GitHub.

1. Clone the repository and open the folder from Unity Hub:

   ```
   git clone https://github.com/SteveOrDan/Hivemind.git
   ```

2. Open `Assets/Scenes/MainMenu.unity`. It loads the game scene by itself.
3. Press Play.

Starting a hive needs an internet connection, because every hive opens an online room. To test without one, use `Assets/Scenes/SandboxUIScene.unity`.

To test co-op on one computer, add a second Editor player in **Window > Play Mode > Scenarios**.

If you fork the project, link it to your own Unity Cloud project in **Project Settings > Services**.

## Building for itch.io

1. In **File > Build Profiles**, select the itch.io profile.
2. In its player settings, under **Resolution and Presentation**, select the **Hivemind** template.
3. For a public version, untick **Development Build**.
4. Build, then zip the contents of the build folder. `index.html` must be at the top level of the zip.
5. On itch.io, set the project to **HTML**, the viewport to 960 × 540, and turn the fullscreen button on.

Browser saves live in a fixed folder set in `SaveAndLoadSystem.cs`. Don't rename it, or players will lose their saves.

## Project structure

| Folder | Contents |
|---|---|
| `Assets/Scripts/Bee` | Bees, the queen, larvae, movement and combat |
| `Assets/Scripts/EditSystem` | Building cells, furniture, workbenches and nurseries |
| `Assets/Scripts/Network` | Rooms, join requests and sharing hives |
| `Assets/Scripts/SaveAndLoad` | Hive save files |
| `Assets/Scripts/UI` | Menus, loading screen and time bar |
| `Assets/Scripts/Chat`, `Console` | Chat and commands |
| `Assets/ScriptableObjects` | Furniture, workbench and nursery data |
| `Assets/StreamingAssets/BeeModifiers.json` | Stats of each bee species |
| `Assets/WebGLTemplates` | Web page used for browser builds |

**Built with** Unity 6, Netcode for GameObjects, Unity Lobby and Relay, the Input System, Cinemachine and [NavMeshPlus](https://github.com/h8man/NavMeshPlus).

## What is missing

- Workbenches don't produce resources yet, and building is free.
- Bees and the date are not saved. The hive is saved, and so are the host's resources.
- Guests can't see larvae.
- Placed furniture and workbenches can't be removed.
- The settings screen doesn't change anything yet.

## License

[MIT](LICENSE)
