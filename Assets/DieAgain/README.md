# Die Again: Unity Implementation

EC-334 Game Design and Development final project.
Group: Samama Zaid (BCSF23M017), Syed Ali Ahmed Bukhari (BCSF23M026), Rana Abdurehman (BCSF23M032)

A 2D puzzle-platformer where every death leaves an echo of your last life. Echoes replay what you did,
hold switches down, block lasers, distract security units and become platforms. Some deaths also give
the next life an ability.

## Setup (5 minutes)

1. Create a new **2D** project in Unity 2022.3 LTS or Unity 6 (Built-in or URP 2D both work).
2. Copy the `DieAgain` folder into the project's `Assets` folder.
3. Wait for Unity to compile, then use the menu **Die Again > Build Prefabs and Demo Scenes**.
4. Open `Assets/DieAgain/Scenes/MainMenu` and press Play.

The builder creates a placeholder sprite, prefabs for every level object, five scenes
(MainMenu, Chamber_01, Chamber_02, Chamber_03, Ending) and adds them to Build Settings in play order.
Running it again overwrites them.

Input works with either the old Input Manager or the new Input System package, whichever the project uses.

## Controls

| Action | Keyboard | Gamepad |
| --- | --- | --- |
| Move | A / D or arrows | Left stick / d-pad |
| Jump (hold for higher) | Space / W / Up | South button |
| Interact (buttons, terminals) | E | West button |
| Pause | P | |
| Restart chamber | R | Start |
| Main menu | Esc | Select |
| Continue on summary screen | Enter / Space | South button |
| Skip chamber (demo safety) | F2 | |

## CRC card to script map

Every class on the CRC cards is a script with the same name.

| CRC class | Pattern | Script |
| --- | --- | --- |
| GameManager | Singleton | `Scripts/Core/GameManager.cs` |
| AudioManager | Singleton | `Scripts/Core/AudioManager.cs` |
| EventBus | Observer | `Scripts/Core/EventBus.cs` (event structs in `GameEvents.cs`) |
| PlayerController | Component | `Scripts/Player/PlayerController.cs` |
| PlayerStateMachine | State | `Scripts/Player/PlayerStateMachine.cs` |
| DeathHandler | Component | `Scripts/Player/DeathHandler.cs` |
| ActionRecorder | Command | `Scripts/Player/ActionRecorder.cs` |
| PlayerCommand | Command | `Scripts/Player/PlayerCommand.cs` (Move, Jump, JumpRelease, Interact) |
| Echo | Component | `Scripts/Echo/Echo.cs` |
| DeathAbility | Component | `Scripts/Echo/DeathAbility.cs` |
| Checkpoint | Component | `Scripts/Level/Checkpoint.cs` |
| Hazard | Component | `Scripts/Level/Hazard.cs` |
| Switch | Component | `Scripts/Level/Switch.cs` |
| Door | Component | `Scripts/Level/Door.cs` |
| LevelExit | Component | `Scripts/Level/LevelExit.cs` |
| SecurityEnemy | State | `Scripts/Level/SecurityEnemy.cs` |
| HUDController | Component | `Scripts/UI/HUDController.cs` |
| CorruptionEffects | Component | `Scripts/UI/CorruptionEffects.cs` |
| LevelStats | Component | `Scripts/UI/LevelStats.cs` |

Supporting scripts that are not on the cards: `LevelConfig` (per-chamber rules), `InputReader`,
`CameraFollow`, `Compat` (Unity 2022/6 API differences), `DeathBurst`, `Secret`, `TerminalSign`,
`MovingPlatform`, `SecuritySensor`, `MainMenu`, `EndingScreen`, `UIFactory`, and the editor-only
`DieAgainSceneBuilder`.

## Proposal coverage

| Proposal item | Where it is |
| --- | --- |
| Title/menu flow, clear ending | MainMenu scene, Ending scene ("You Escaped" with run totals) |
| Death echo: repeats a sequence or stays at a useful position | `EchoMode.Replay` (Chambers 1, 2) and `EchoMode.Static` (Chamber 3) |
| Echo holds switches, distracts enemies, blocks sensors, helps reach areas | Pressure plates, SecurityEnemy, SecuritySensor and lasers, solid resting echoes |
| Cause-of-death ability: electric powers a terminal, fire gives heat resistance | DeathAbility, Chamber 2 |
| Limited death budget | LevelConfig.deathBudget, HUD counter, chamber fails and restarts |
| World corruption: flickering lights, distorted warnings, damaged environment, audio | CorruptionEffects, HUD glitch text, AudioManager distortion |
| Performance summary: time, deaths, intentional deaths, secrets | LevelStats summary screen and run totals on the Ending screen |
| Locked doors, pressure plates, lasers, moving platforms, electrical hazards, security units | Door, Switch, Hazard, MovingPlatform, SecuritySensor, SecurityEnemy |
| Timed devices | Timed hazards, Button with auto-release (Chamber 3 lift) |
| Terminal logs and environmental story | TerminalSign messages in every chamber |
| Lose: death budget used, unrecoverable state | Budget fail; R restarts the chamber at any time |
| Singleton, Observer, State, Command, Component patterns | See the CRC table above |

## Game rules as implemented

These settle the open questions from the proposal review.

- **Death budget.** `LevelConfig.deathBudget` is the number of deaths allowed. The HUD shows deaths left.
  Dying with 0 left fails the chamber, which restarts with the full budget. Intentional deaths count.
- **Restart.** R restarts the chamber at any time: deaths, echoes, switches and enemies reset.
- **Echo limit.** `LevelConfig.echoLimit` echoes at once. A new death removes the oldest echo.
- **Echo replay.** Each echo replays its whole life from the start every time you respawn, so all echoes
  stay in sync with your current life. When its replay ends it rests where it died.
- **Replay accuracy.** Movement is replayed from position snapshots taken every FixedUpdate, so echoes do
  not drift. Discrete actions (interact) are stored as commands and executed again at the same time.
- **Solid echoes.** While replaying an echo is a ghost. Once resting it becomes solid (if
  `echoesAreSolid` is on) and you can stand on it. It waits until you are not overlapping it first.
- **Static mode.** Set `echoMode = Static` on a chamber and echoes appear where you died and stay still.
- **Abilities.** Electric death gives Charged (8 s, powers terminals, immune to electricity).
  Fire death gives Heat Resistance (6 s, walk through fire). An echo carries the ability its life had.
- **Falls** count against the budget but leave no echo (the body is off the map).
- **Intentional deaths** on the summary screen counts deaths whose echo was then used: it held a switch,
  blocked a laser or sensor, distracted an enemy or was stood on. The game cannot read intent, so a death
  that went on to help solve the chamber is what counts as intentional.

## Demo chambers

**Chamber 01: First Death** is the tutorial, built to be explained live. Echoes stay exactly where you
die, there are no timers, abilities are off and every step is written on the wall. Step on the electrified
plate: you die, your echo stays on the plate and the door opens instantly. Then fall into the spike pit,
stand on your echo and jump across.

**Chamber 02: Residual Charge** adds abilities and enemies. Dropping off the ledge lands you in a laser; your echo
blocks the beam for the next life. An electric strip gives Charged so you can power the terminal past a
security unit (it chases echoes instead of you). A fire wall needs Heat Resistance, earned by dying in it.

**Chamber 03: Exit Protocol** uses static echoes. A floor sensor seals the door for the rest of the life
if it sees you. Die on the electric pad over it and your echo stands there forever, blinding the sensor.
Then press the lift button and ride across the spike pit before its six seconds run out.

After Chamber 03 the Ending scene shows totals for the run.

## Demo route (fastest clean playthrough)

1. Chamber 1: walk onto the plate (it kills you at once). The door opens. Walk through, walk off into the
   spike pit. Next life, drop onto your echo and jump to the right side. Exit.
2. Chamber 2: walk off the ledge into the laser. Next life, drop onto your echo and walk right. Die on the
   blinking electric strip. Respawn charged, jump over the red unit, stand at the terminal, press E. Walk
   into the fire, respawn heat resistant, walk through. Exit.
3. Chamber 3: stand on the sensor pad until the electricity kills you. Next life, jump over your echo and
   go through the door. Press E at the button, run onto the lift, ride across. Exit.

F2 skips a chamber if something goes wrong live.

## Building a new chamber

1. Duplicate `Chamber_02` (it already has the camera, player, LevelConfig and LevelSystems).
2. Delete the `Level` contents and build with the prefabs in `Assets/DieAgain/Prefabs`.
   Stretch `Block`, hazards, plates and doors with the Scale tool; they are 1x1 units.
3. Link things by id: a Switch's `switchId` must match an entry in a Door's `requiredSwitchIds`
   (or a Hazard's `disabledBySwitchId`).
4. Set the rules on `LevelConfig` (budget, echo limit, echo mode, kill height, camera bounds).
5. Add the scene to File > Build Settings. Chambers load in Build Settings order unless
   `LevelConfig.nextSceneName` is set. After the last chamber the game returns to the menu.

If a scene has no HUD, stats or corruption object, the GameManager adds them at runtime.

## Art

All sprites are original pixel art at 16 pixels per unit in `Assets/DieAgain/Art`: the test subject
(idle, run, jump, fall), pale echo frames, the security robot, metal floor and wall tiles, spikes,
animated electric floor and fire, laser emitter, door, plate, button, terminal, checkpoint, exit,
moving platform, sensor, data chip and two parallax background layers. The builder sets their import
settings (point filter, no compression). Edit any PNG and run the builder again to rebuild the prefabs.

## Replacing placeholder art and sound

- Swap the sprite on any prefab's SpriteRenderer. Collider sizes are set separately on the root.
- Drag clips into an `AudioManager` prefab saved at `Resources/DieAgain/AudioManager` and it will be used
  instead of the auto-created one. Any empty slot keeps its generated placeholder sound.
- `CorruptionEffects.spriteSwaps` swaps in damaged sprites once corruption passes a threshold.

## Known limits

- Echoes follow their recorded path exactly, so a replaying echo passes through a door that was open
  when that life was recorded even if it is closed now.
- SecurityEnemy moves horizontally only. Place it on flat ground; `chaseLimit` keeps it off ledges.
