SHARPENGINE PLAYER + CAMERA + C# 15 UNION SOCIAL INTEGRATION

Install:
1. Extract all files in this ZIP into the INNER project folder that contains the `samples` folder.
   In your repository this is the `Ny mappe (49)` folder, not the outer Git repository folder.
2. Run Install_Player_Integration.cmd.
3. Open SharpEngine and press Ctrl+S in the in-game script editor to compile the Scripts folder.
4. Press F5 to play.

The installer:
- Adds PlayerController.cs under samples/Game3D/Scripts/Player.
- Adds the player to the existing WorldScript `_1.cs`.
- Makes the player use the existing C# 15 `Interaction`, `Bond`, and `KingdomRelation` unions.
- Reuses the existing scene CameraComponent when possible and disables its FlyCamera component.
- Creates a timestamped backup of `_1.cs` before changing it.
- Does not replace or delete the existing `_1.cs` or any existing PlayerController.cs.
- Stops without changing the source if expected integration points do not match your `_1.cs` revision.

Controls:
W A S D: Move
Left Shift: Sprint
Space: Jump
Hold right mouse: Rotate third-person camera
F: Chat
J: Joke
G: Gift
H: Hug
R: Flirt
K: Kiss
P: Propose marriage
Q: Argue
T: Challenge to duel
Y: Offer alliance
U: Declare war

The social keys only trigger an action when an NPC whose name starts with `NPC` is within InteractionRange.
The player is created automatically if a GameObject named `Player` does not already exist.
The player model is a simple blue cylinder placeholder; replace its MeshRenderer model in the Inspector with your own character model.
