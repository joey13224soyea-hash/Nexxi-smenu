# Gorilla Menu (Steam / SteamVR)

**Status: compiles against stand-in definitions and its logic tests pass. It has not been built against
the real game or run in a headset.** Expect a round of fixes.

## Install
1. Install **BepInEx 5 (x64)** into the Gorilla Tag folder, and run the game once.
2. In `BepInEx\config\BepInEx.cfg`, set `HideManagerGameObject = true` (Gorilla Tag mods usually need this).
3. Install **Utilla**, which adds the modded gamemodes. The original repo was archived in March 2026;
   github.com/sirkingbinx/Utilla is a fork with later releases. Avoid forks that advertise running mods
   in non-modded lobbies.
4. Install the **.NET 8 SDK** (dotnet.microsoft.com).
5. Close the game and double-click `build.bat`. It builds the DLL and copies it into `BepInEx\plugins`.
   If your game is elsewhere, edit the `GAME=` line first.

## Controls (all but pointing are rebindable)
| Action | Default |
|---|---|
| Open / close menu | Left Y (B on Index left) |
| Press a button | Point with the other hand, pull trigger |
| Emote wheel | Hold left X (A on Index left), tilt left stick, release |
| Cancel wheel | Click the left stick |
| Stop emote | STOP EMOTE button, or squeeze both grips |
| Fly | Hold right A |

Binding the wheel to the right hand uses the right stick, which also turns you.

## Where features work
| Feature | Private + modded room | Not in a room | Public or vanilla room |
|---|---|---|---|
| Movement, name tags, distance, outlines | Yes | No | No |
| Emotes | Yes | Yes | No (preview only) |
| Local halo and trails, settings | Yes | Yes | Yes |

The check reads the room itself every frame: it must be hidden (private) and its gamemode must contain
`MODDED`. If it cannot be read, features stay off. There is no anti-cheat bypass.

## Test in this order
1. Menu opens, text and buttons show in **both eyes**.
2. Status line turns green in a private modded room and orange elsewhere.
3. Fly, then the other movement options, one at a time.
4. Visuals with a friend in the room.
5. Emotes, with a friend confirming what they see.

Problems are logged as warnings in `BepInEx\LogOutput.log`. Send me that file and what you saw.

## New in 1.5
- `<` `>` arrows at the top switch tabs.
- Joystick: up/down picks a row, left/right adjusts it or switches tab, trigger selects. Right stick click also opens the menu.
  The sticks still turn you while you use the menu.
- Keyboard: Q menu, arrows + Enter, WASD/Space/Ctrl while Fly is on, J to type a room code (then Enter).
- Emotes: in a private modded room your body stays and loops the emote to its own beat while you walk around.
  STOP EMOTE or both grips brings you back. This relies on unverified game internals.
- Not included: the wrist watch, boom animation, tracker gun and ender pearl (shown or requested, not built).

## Limits
- Outlines are a capsule-shaped ring around each player, not a silhouette of the model.
- Long arms scales your whole player rig, so the world also looks slightly smaller.
- Cosmetics are two mod-made effects only you can see. It does not unlock shop items.
- Teleport locations are ones you save yourself, and they last until you close the game.
- Emotes move your head and hands; the gorilla rig has no legs to animate.

## Adding a feature
Make a class deriving from `Feature`, then add it to the list in `src/Plugin.cs`. It is gated by default.
`src/Core/Game.cs` is the only file that names Gorilla Tag internals, so start there after a game update.
