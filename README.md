# UnityPackage-PlayerMovement

## About
UnityPackage-PlayerMovement is a Unity package that provides ready-to-use controller prefabs:
- First-person controller prefab
- Third-person controller prefab
- Switch prefab (first-person ↔ third-person)
- 2D controller prefabs (direct, click-to-move, AI agents, path movers)

> The vehicle scripts are obsolete: they still compile, with a warning, but have no sample anymore and will be
> removed from this package.

The package is designed to be modular: input is split into action maps and handled by dedicated scripts so you can swap/extend behaviors easily.

## What's New
To see the last update of the package check [here](CHANGELOG.md) !

## Controlling movers at runtime
All controllers expose a public control contract so game code can freeze/restore them —
e.g. block movement during a dialogue — without knowing the concrete controller or
reaching into its `Rigidbody2D` / `NavMeshAgent`.

- **`IMovementControl`** (base, on the 3D `PlayerController`, `ClickToMoveController2D`, `PlayerController2D`,
  `IAController2D`, `IAController3D`, `WaypointMover2D`, `SplineMover2D`): `SetMovementEnabled(bool)`, `Stop()`,
  `MovementEnabled`, `IsMoving`. On the 3D `PlayerController`, a frozen player ignores movement and jump
  (gravity still applies, the camera look stays active) and its `PlayerAnimation` stops walking in place.
- **`IPlayerController2D : IMovementControl`** (on `ClickToMoveController2D`) adds the
  NavMesh commands `MoveTo`, `Warp`, `Pause`/`Resume`, and the `OnDestinationReached` event.

```csharp
using MyUnityPackage.Controller;

// Generic freeze/restore — works for the click-to-move player, the Rigidbody player,
// and the NavMesh AI agents (NPCs) alike:
var mover = someGameObject.GetComponent<IMovementControl>();
mover.SetMovementEnabled(false); // cuts input/AI AND stops immediately (no glide)
mover.SetMovementEnabled(true);  // restores piloting
bool moving = mover.IsMoving;

// Full click-to-move control:
var player = playerGameObject.GetComponent<IPlayerController2D>();
player.MoveTo(targetWorldPosition); // snap to NavMesh + go (ignores MovementEnabled)
player.Warp(spawnWorldPosition);    // teleport onto the NavMesh
player.Stop();                      // stop and clear the path now
player.Pause();                     // stop but KEEP the destination...
player.Resume();                    // ...then continue toward it
player.OnDestinationReached += () => { /* arrived */ };
```

`SetMovementEnabled(false)` makes input inert and freezes the mover in place (no glide to
the last clicked point); `SetMovementEnabled(true)` restores it. All calls are idempotent.
`Stop()` clears the destination, whereas `Pause()`/`Resume()` keep it for resumption.
Prefer it to `enabled = false`, which cuts the input too but leaves a click-to-move player walking to its last
click (`PlayerController2D` stops). If the main camera is created/replaced at runtime, call
`ClickToMoveController2D.SetCamera(cam)` so clicks keep resolving.

## 3D players
Prefabs `FirstPersonController`, `ThirdPersonController` and `SwitchFiristToThirdPersonController` (sample scene
`Samples~/Scenes/3D/ControllerScene`, where the switch prefab is the active one). Each one ships with its camera and
needs one `PlayerInputManager` in the scene. The character is a placeholder capsule (`Body` + `Nose`) and the states of
`Animations/3D/APlayer.controller` have no clip: the package ships no 3D character art. To use yours:
1. Replace the `Body` and `Nose` children with your model.
2. Set your model's `Avatar` on the root `Animator`. If the `Animator` sits on the model instead, remove the root one and
   assign the model's to `PlayerAnimation.animator`.
3. Duplicate `APlayer.controller` and fill its clips: `Run` (8 directions + idle at the center), `Sprint`, `Jump_Up` and
   `FallingLoop`. `PlayerAnimation` drives `InputX`, `InputY`, `InputMagnitude`, `isGrounded`, `isJumping`, `isFalling`.
4. Fit the `CharacterController` height, radius and center to your model.

## 3D AI patrol
`IAController3D` is the 3D counterpart of `IAController2D`: same patrol logic (shared base `IAController`:
`Random` or `Path` with `Loop`/`PingPong`, waits, `startAtFirstPoint`, anti-stuck watchdog, `IMovementControl`),
but the agent turns toward where it goes, random points are drawn on the ground (XZ plane) and the optional
`patrolZone` is a 3D `Collider` (Box, Sphere, Capsule or convex Mesh, typically a trigger).

Setup: bake a `NavMeshSurface` (on an **unscaled** GameObject) for the same agent type as the `NavMeshAgent`, then
add `IAController3D` (it brings the `NavMeshAgent`). Sample `Samples~/Scenes/3D/Controller3DIAScene`: two walls, an
orange agent looping through 4 waypoints (green discs) and a blue one wandering inside a trigger zone; prefabs
`Prefabs/3D/Sbire3D - Path` and `Sbire3D - Random` (assign `points` / `patrolZone` on the scene instance).

## 2D movement samples
One prefab per 2D movement type (under `Samples~/Prefabs/`):

| Prefab | Movement | Notes |
|---|---|---|
| `Player - ZQSD` | WASD/ZQSD (`PlayerController2D`, Rigidbody2D) | Sprint/crouch Hold or Toggle |
| `Player - ClickToMove` | Click / tap to move (`ClickToMoveController2D`, NavMeshAgent) | Mouse, touch and pen; now animated |
| `Sbire1 - Path` | AI patrol along waypoints (`IAController2D`) | `Loop` or `PingPong` |
| `Sbire2 - RandomRadius` | AI random points around itself | No zone constraint |
| `Sbire3 - RandomZone` | AI random points inside a zone | **Assign `patrolZone` on the scene instance** (a prefab asset cannot reference a scene collider) |
| `Sbire4 - VisionCone` | AI random patrol + a `VisionCone2D` child | Detects `targetMask` layers; raises `OnTargetSpotted`/`OnTargetLost` |
| `Player - Hybrid` | Runtime switch between click-to-move and WASD/ZQSD (`MovementModeSwitcher2D`) | Press **Space** to toggle; see below |

Helper prefabs (drop into a scene):
- **`PlayerInputManager`** — required **once per scene**; the singleton that owns `PlayerControls`.
  Without it, the input scripts log an error and receive no input.
- **`NavMeshSurface2D`** — a preconfigured NavMeshPlus surface (rotated to the XY plane, agent
  type aligned with the prefabs). Drop it in, add your ground/wall colliders, then press **Bake**
  (the baked data is scene-scoped, so bake per scene).

### Prefab structure — the root is the feet
NavMesh prefabs (`Player - ClickToMove`, the three sbires) put the **NavMeshAgent on the root**
(= the NavMesh contact point, at the **feet**) and all visuals (`SpriteRenderer`, `Animator`,
`IAAnimator2D`) on a **`Visual` child** offset upward by the sprite's half height. When you swap
in your own art on an instance, set the instance's `Visual` local Y to *your* sprite's half
height so its bottom sits back on the root.

> 💡 **Best practice for your own art**: set the sprite **Pivot to Bottom** in the import
> settings — then `Visual` local Y is simply **0** and the sprite naturally stands on the root.
> The half-height offset is only needed for center-pivot sprites (like the placeholder capsule).

### Y-sorting (top-down depth)
For characters to pass in front of / behind obstacles based on their Y position, configure the
project once (this is a project setting, not something the package can ship):
- **Edit > Project Settings > Graphics** (or your URP 2D Renderer asset): set **Transparency
  Sort Mode = Custom Axis**, with axis **(0, 1, 0)**.
- The package prefabs already use **SpriteRenderer Sort Point = Pivot**, which combined with
  bottom pivots (or the `Visual` offset) sorts characters by their feet, as recommended by the
  official Unity docs.

> ⚠ **Never use `NavMeshAgent.baseOffset` to push the contact point to the feet in 2D.** The
> editor gizmo applies it along +Y, but at runtime it is applied along the **NavMesh surface
> normal (Z with NavMeshPlus XY surfaces)** — everything visually drops by `baseOffset × scale`
> the moment you press Play. Keep `baseOffset = 0` and offset the `Visual` child instead.

### Building a scene — manual wiring
Component-complete prefabs still need scene-level setup:
1. Add the **`PlayerInputManager`** prefab (once).
2. **`Player - ZQSD`** brings its own camera. **`Player - ClickToMove`** also ships one but **disabled by
   default** (to avoid fighting an existing scene camera / duplicate AudioListener) — enable its
   `Main Camera` child only in scenes that have no camera; otherwise keep your scene camera
   tagged **MainCamera** (the controller reads `Camera.main`).
3. For click-to-move / sbires: add the **`NavMeshSurface2D`** prefab and **Bake**. Put the walkable
   ground under 2D colliders. No ground collider layer needs to be set up for clicks themselves —
   `ClickToMoveController2D` reads the click's world position directly (orthographic camera, flat
   world) and hands it to `NavMesh.SamplePosition`; the baked NavMesh alone decides what's reachable.
   With **`ignoreClicksOverUI`** (on by default), a click caught by UI — a button, a panel, a tutorial's
   dim layer — does not move the player (needs an `EventSystem` in the scene; world objects reached
   through a `Physics2DRaycaster` do not block). Untick it only if your UI must let clicks through to the map.
   **Sample**: `Samples~/Scenes/2D/Controller2DTutorialScene` adds a Toolkit movement tutorial ("tap the
   map to move", tapping hand in front of the player) on top of the click-to-move player.

   `ClickToMoveController2D` options (all off by default; the sample `Player - ClickToMove` enables the
   marker and the hold):

   | Field | Effect |
   |---|---|
   | `destinationMarkerPrefab` | Shown at the destination of each player click, hidden on arrival, `Stop`, freeze, `Warp` or a `MoveTo` by code. One instance, outside the player's hierarchy, created again if a scene change destroyed it. Sample: `Prefabs/2D/DestinationMarker` (pulsing ring). |
   | `followPointerWhileHeld` | Hold to move: while the click/touch stays down, the destination follows the pointer every `holdRepathInterval` seconds. Only a press that was a valid move starts it (not one on UI or off the NavMesh). Needs an input that raises `IPlayerMovement.OnClickHeld`. |
   | `startWithMovementDisabled` | Starts frozen: clicks are ignored until `SetMovementEnabled(true)` (e.g. once an intro or a tutorial shows). |

   `IPlayerMovement.OnClickHeld` has an empty default implementation: a custom input that does not raise
   it still compiles, it just does not support holding.
4. **Sbire1 - Path**: place waypoint Transforms and assign them to its `points` array.
   Tick `startAtFirstPoint` to teleport the agent onto the first waypoint at start instead of walking there.
   **Sbire3 - RandomZone**: assign a `patrolZone` collider on the instance.

### Switching movement mode at runtime (`Player - Hybrid`)
`MovementModeSwitcher2D` lets a single GameObject carry both movement stacks
(`ClickToMoveController2D` + `NavMeshAgent` and `PlayerController2D` + a dynamic `Rigidbody2D`)
and switch between them without collision glitches or the player falling off the NavMesh:

```csharp
var switcher = playerGameObject.GetComponent<MovementModeSwitcher2D>();
switcher.ToggleMode();                                             // or SetMode(...)
bool ok = switcher.SetMode(MovementModeSwitcher2D.MovementMode.ClickToMove);
switcher.OnModeChanged += mode => { /* ... */ };
switcher.OnModeRefused += mode => { /* no NavMesh under the player */ };
```

- Entering **Direct** mode stops the NavMesh path, disables the agent, and switches the
  `Rigidbody2D` to **Dynamic** (gravity/rotation are forced off regardless of the prefab).
- Entering **ClickToMove** mode samples the NavMesh around the player first — if nothing is
  found within `maxSnapRadius`, the switch is **refused** (`OnModeRefused`, current mode kept);
  otherwise the `Rigidbody2D` goes **Kinematic** and `NavMeshAgent.Warp` places the agent back
  on the mesh in the same frame.
- Also swaps which `DirectionalAnimator2D` (`PlayerAnimator2D` / `IAAnimator2D`) drives the
  shared `Animator`, and implements `IMovementControl` itself (delegating to the active
  controller) so a freeze (`SetMovementEnabled(false)`) survives a mode switch.
- Bound to **Space** by default (`toggleOnJump`) — that input is otherwise unused by both 2D
  controllers.

### Moving without a NavMesh (flying creatures, ambient movers)
Something that flies or floats must not be constrained by the NavMesh. Pick **one** mover per
GameObject (all three implement `IMovementControl`):

| Need | Component | Path | Requires |
|---|---|---|---|
| Walk on the ground, around obstacles | `IAController2D` | Transforms or random points, on the NavMesh | `NavMeshAgent` + baked NavMesh |
| Straight lines, sharp corners | `WaypointMover2D` | `Transform[] points` | nothing |
| Smooth curve (birds, fish, fly-bys) | `SplineMover2D` | a `SplineContainer` | Splines package |

`WaypointMover2D` and `SplineMover2D` derive from **`PathMover2D`**: they move the transform
directly at a constant **world speed** (`Speed`, units/s), ignore colliders, and share:
- `FollowMode`: `Loop`, `PingPong`, or `Once` (stops on the end and raises `OnPathCompleted`).
  On a spline, `Loop` is seamless only if the spline is **Closed**; an open path jumps back to its start.
- `waitMin`/`waitMax`: random pause at every waypoint (`WaypointMover2D`) or at the path ends
  (`SplineMover2D`).
- `Velocity` (zero while waiting; the spline tangent × speed on a spline), `Restart()`, `IsWaiting`, `IsCompleted`;
  `WaypointMover2D.OnWaypointReached(int)`.
- `SetMovementEnabled(false)` freezes the mover in place, `true` resumes the current leg;
  `Stop()` pauses it for its normal wait, like `IAController2D.Stop()`.

Specific settings:
- `WaypointMover2D.startAtFirstPoint` (on by default): teleport onto the first point at start
  instead of travelling to it from the placed position.
- `SplineMover2D.startOffset` (0..1 of the length) or `randomStartOffset` — the latter
  desynchronizes several movers sharing one path. The position is evaluated **by arc length**, so
  the speed stays even whatever the knot spacing. Unlike Unity's `SplineAnimate`, it never rotates
  the moved transform.

**Hierarchy** — the path must not move with the mover. The settings sit on the static root, which
moves its `Body` child (the mover's `body` field; empty = the mover's own transform):
```
Bird (root, placed in the scene) ← SplineMover2D / WaypointMover2D (Body = Body)
│                                  + SpriteFacing2D
├── Body       ← the moved transform
│   └── Visual ← SpriteRenderer + Animator
└── Path       ← SplineContainer, or the waypoint Transforms (green circle markers)
```
Both movers log an error and stay still if their path is on the moved `Body` or below it.
They also warn at start about a suspicious setup: empty waypoint slots (skipped), a single waypoint,
a spline with no knot or a single knot, or a container with a non-uniform scale.

**Sample**: `Samples~/Scenes/2D/Controller2DMoversScene` (no NavMesh) shows four prefabs:
- Single-clip art — `Prefabs/2D/Bird - SplineLoop` (closed spline, `Loop`) and
  `Prefabs/2D/Bird - WaypointPingPong` (4 waypoints, `PingPong`, random pauses). Their top-down bird
  uses one flapping clip (`Animations/2D/BirdFlap`) and `SpriteFacing2D` in `RotateToHeading`
  (`artForwardAngle` 220) with `randomizeAnimationStart` ticked.
- 4-direction clips — `Prefabs/2D/PNJ - WaypointLoop` (rectangle patrol, `Loop`, pauses at the
  corners) and `Prefabs/2D/PNJ - SplineLoop` (closed spline). They reuse the sbires' visual and
  `PlayerAnimation2D` controller, driven by `PathMoverAnimator2D` (`Snap4`) on the root.

The waypoint markers use the 2D Sprite package's *Circle*, an Editor asset: they show while
debugging in the Editor and are dropped from builds.

**Drawing a spline path**: on `Path`, *Add Component > Spline Container*, then edit the knots
with the Spline tool in the Scene view (knots in **Auto** tangent mode give a smooth curve with
no handle to tune). Tick **Closed** for a seamless loop. Avoid a non-uniform scale on the
container. Assign it to `SplineMover2D.spline` (exposed in code as `SplineMover2D.Container`).

#### Natural animation on a path
- **Heading from the curve, not from frame deltas** — `SplineMover2D.Velocity` is the spline
  tangent × speed: the heading turns smoothly along the curve, with no jitter from frame-time
  variations.
- **`SpriteFacing2D`** (on the root, or on the `Visual`) orients its `spriteRenderer` (empty = first
  one on itself or its children). It suits art that has a **single looping clip** and no direction
  blend tree:
  - `FlipX` for side-view art (bird in profile, single-clip walker). Untick `artFacesRight` if the
    source art faces left. The sprite only flips once the heading's horizontal share exceeds
    `flipThreshold` (hysteresis): no flicker on near-vertical legs or at the top of a curve.
  - `RotateToHeading` for top-down art (bird seen from above, fish, vehicle): turns the renderer's
    transform toward the heading, capped by `turnSpeed` (°/s); `artForwardAngle` is the angle the art
    points to (0 = right, 180 = left).
  - The facing is kept while the mover waits. It runs in `LateUpdate`, after the movers.
  - `randomizeAnimationStart`: starts the renderer's Animator at a random point of its clip (once,
    at Start), so copies of one prefab do not flap in sync.
  - It reads the `PathMover2D` on its GameObject, a parent or a child, and otherwise falls back to
    the renderer's smoothed displacement: it also orients a single-clip NavMesh agent, a
    `Rigidbody2D` player, or a sprite moved by `SplineAnimate`, a tween or a Timeline.
- The flapping clip itself keeps its own rate: author it at its natural speed (no need to tie it
  to the travel speed for a bird). Several birds on one path: tick `randomStartOffset`.

### Animation (4 / 8 directions)
2D animators derive from **`DirectionalAnimator2D`**, which writes a facing direction to the
`MoveX`/`MoveY` animator parameters and the raw speed to `Speed`:
- `PlayerAnimator2D` reads the `Rigidbody2D` velocity (and drives `IsSprinting`/`IsCrouching`).
- `IAAnimator2D` reads the `NavMeshAgent` desired velocity (used by the sbires and the click-to-move player).
- `PathMoverAnimator2D` reads `PathMover2D.Velocity` (`WaypointMover2D`, `SplineMover2D`): a
  character with direction clips on a NavMesh-free path. Speed drops to 0 during pauses, the
  facing is kept.

The `animator` field picks the Animator to drive (empty = the one on the component's GameObject,
else the first in its children), so a `DirectionalAnimator2D` can sit on the prefab root.

The `DirectionMode` field controls snapping: `Free` (no snapping), `Snap4` (cardinals) or
`Snap8` (cardinals + diagonals). The sample blend trees use **2D Simple Directional** (the type
Unity's docs prescribe for one motion per direction). For an **8-direction** setup, add diagonal
clips as blend-tree children at `(±0.71, ±0.71)` and set `DirectionMode = Snap8` — the quantizer
already emits those exact unit diagonals. `Speed` stays continuous in every mode.

The shared `PlayerAnimation2D` controller is **already wired for 8 directions**: each blend tree
(`Idle`/`Walk`/`Run`) carries the four diagonal children at `(±0.71, ±0.71)`, and `Player - ZQSD`
ships with `DirectionMode = Snap8`. Those diagonals currently **reuse the left/right clips as
placeholders** — replace the four diagonal motions with dedicated diagonal art when you have it
(the positions are already correct, so nothing else changes). The other prefabs stay on their
current mode; flip their `DirectionMode` to `Snap8` to opt in.

Notes: the `IsCrouching` animator parameter is declared but not used by any transition yet
(reserved — wire it up if you add crouch clips). The sample states run at `Speed 0.1` to slow
the 3-frame placeholder clips; with your own clips, prefer authoring the correct sample rate
and resetting the state speed to 1.

### Updating the dependency in a consumer project
This package is consumed by git URL, so after pushing changes here:
1. Push the new commit/tag to the package repo (bump the semver in `package.json`).
2. In the consumer project, force Unity to re-resolve: either **Packages > In Project >
   this package > Update**, or edit `Packages/packages-lock.json` and bump the pinned
   `hash` (commit SHA) for `com.myunitypackage.controller`, then let Unity re-resolve.
   Pinning a tag (`...git#v1.0.4`) in `manifest.json` also works.


## Input system
The samples use Unity's **Input System** and include an input asset:
- `Samples~/Input/PlayerControls.inputactions`

Click-to-move works with mouse, pen and **touch** (the `Click` action is bound to
`<Mouse>/leftButton` and `<Touchscreen>/primaryTouch/tap`); the pointer position is read from
`Pointer.current`, so it also works in projects set to "Input System Package (New)" only.

> Note: the sample `PlayerInputManager` (namespace `MyUnityPackage.ControllerSample`) shares its
> name with `UnityEngine.InputSystem.PlayerInputManager`. If a script imports both namespaces,
> qualify the type or use an alias (`using PIM = MyUnityPackage.ControllerSample.PlayerInputManager;`).

If you want to customize bindings, duplicate the `.inputactions` file and update the scripts that read from `PlayerControls`.

## ⚙️ Requirements
Resolved automatically from the Unity registry (declared in `dependencies`):
- **Cinemachine** `3.1.4`
- **AI Navigation** (`com.unity.ai.navigation`) `2.0.12` — NavMesh baking for the 2D/3D AI samples.
- **Input System** (`com.unity.inputsystem`) `1.19.0` — used by the sample input scripts.
- **Splines** (`com.unity.splines`) `2.8.4` — paths of `SplineMover2D`.

Must be installed manually (distributed by **git URL**, so UPM cannot resolve them automatically):
- **UnityPackage-Toolkit** (`com.myunitypackage.toolkit`) — the runtime uses `MUPLogger`.
  **Add package from git URL...**: `https://github.com/AlexandreFlanquart/UnityPackage-Toolkit.git`
- **NavMeshPlus** (`com.h8man.2d.navmeshplus`) — only needed to **re-bake** the 2D sample
  NavMeshes (the baked data ships with the samples, so it is optional for just running them):
  `https://github.com/h8man/NavMeshPlus.git`

## 📦 How to install in Unity
This guide explains how to install this Unity package using the **Unity Package Manager**.

### 🔹 1. Open the Package Manager
1. In Unity, go to the **top menu**.
2. Click **Window > Package Manager**.
3. The **Package Manager** window will open, showing the list of installed packages.

### 🔹 2. Add the Git Package
1. In the **Package Manager**, click the **➕** button (top left corner).
2. Select **"Add package from git URL..."**.
3. Enter the following Git repository URL: <br>
   https://github.com/AlexandreFlanquart/UnityPackage-PlayerMovement.git
4. Click **"Add"**, and Unity will download and install the package.

### 🔹 3. Install a Specific Version (Optional)
If you want to install a specific release, **append the tag** at the end of the URL: <br>
https://github.com/AlexandreFlanquart/UnityPackage-PlayerMovement.git#v1.0.0

This ensures you get the exact version you need.

### 🔹 4. That's it!
Your package is now installed and ready to use in your Unity project.

<br>

## 🛠️ Troubleshooting
- If inputs do not work, ensure the **Input System** package is installed and enabled in your project.
- If you modified the `.inputactions`, make sure the generated C# class (if any) and references are up to date.
- If there is an issue, report it to the dev team (include Unity version, package version/tag, and a repro).
