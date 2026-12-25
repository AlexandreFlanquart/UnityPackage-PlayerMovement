## [1.0.9] - 2026-12-25
### Added
- `VisionCone2D.groundYScale` (1 by default): on an isometric ground (0.5 for 2:1) distance and angle are measured on the ground plane, so the cone is drawn as an ellipse.
- `VisionCone2D.gaze` (zero by default): look direction that wins over the agent, meant to be keyed in animation clips so the cone follows a head turn. Back to zero, the cone looks where the agent last walked.
- Edit-mode tests for the 3D player input, the life cycle of the 2D players and the patrol resume.
### Changed
- A disabled `VisionCone2D` clears its mesh instead of leaving its last shape on screen.
- Freezing, stopping or pausing a NavMesh agent (`ClickToMoveController2D`, `IAController2D`, `IAController3D`) stops it on the spot, as documented. It used to brake over its last speed (0.8 unit at 3.5 u/s).
- A disabled `PlayerController2D` stops and forgets the held keys. It used to keep its last velocity, and to walk alone once enabled again if the key was released meanwhile. A key still held counts again at its next change: to freeze a player, prefer `SetMovementEnabled(false)`, which keeps it.
- 3D samples: the character is a placeholder capsule and `APlayer.controller` keeps its states and parameters without clips. See "3D players" in the README to plug your own model and animations.
- 2D samples: the character, the bird and the three rectangular tiles are redrawn for the package, with the same sprite names, slicing and GUIDs. `CREDITS.md` lists the origin of the sample art.
### Deprecated
- ⚠️ The vehicle types (`VehicleController`, `WheelController`, `MotorSO`, `WheelSO`, ...) are `[Obsolete]`: they still work, using them raises a CS0618 warning, and they will be removed from this package.
### Removed
- Samples: the third-party character ("FREE Low Poly Human", Asset Store license) and the 3D animation clips, which this public repository may not redistribute. The samples go from 108 MB to 9 MB.
- Samples: the vehicle scene, prefabs, sounds and scripts. A sample already imported in a project is not touched.
- Samples: the `3frame_character_hair`, `_legs` and `_torso` sprites, used by no sample.
### Fixed
- Patrol agents: a freeze keeps the path instead of dropping it, so a dialogue no longer changes the route. An agent deactivated then reactivated goes on to the same waypoint instead of skipping it. In `Random` mode, `randomRadiusMin` is respected (hops could be much shorter), unless the patrol zone is too small for it.
- `MovementModeSwitcher2D`: a `SetMode`, a `SetMovementEnabled(false)` or a `startWithMovementDisabled` that comes before its `Start`, or even its `Awake`, is no longer lost.
- `ClickToMoveController2D`: a freeze asked before `Awake` is kept, deactivating the player on its way no longer raises `OnDestinationReached` on reactivation, and the marker comes back after a scene change destroyed it.
- `VisionCone2D`: its mesh is destroyed with it (one mesh leaked per cone).
- 3D `PlayerController`: sprint works (the input was ignored; hold the key), a jump pressed while the component is disabled is ignored (presses added up into one huge jump), the takeoff goes straight to the `Jump` state, and the first look keeps the heading given by the scene or by code.
- 3D `PlayerAnimation`: an `animator` assigned in the inspector is no longer replaced by the one on the GameObject.
- Sample `PlayerMovementInput`: sprint was raised twice per press, which cancelled the `Toggle` mode. A copy of this script in a project needs the same fix (`OnSprint`: react to `started` only).
- Sample `FirstPersonController`: it had no camera assigned and threw at every frame.
### Why
- Game code that froze, disabled or teleported a mover at the wrong moment got a glide, a lost freeze or a false arrival, and the package shipped content it may not redistribute.

## [1.0.8] - 2026-11-30
### Added
- `ClickToMoveController2D.ignoreClicksOverUI` (on by default): a click caught by UI (button, panel, the tutorial's dim layer) no longer moves the player. Uses the Toolkit's `UIPointer.IsOverUI`; world objects reached through a `Physics2DRaycaster` do not block.
- `ClickToMoveController2D` options, all off by default: `destinationMarkerPrefab` (marker at the clicked destination, hidden on arrival, stop, freeze, warp or code-driven `MoveTo`), `followPointerWhileHeld` + `holdRepathInterval` (hold to move: the destination follows the held pointer; only a press that was a valid move starts it) and `startWithMovementDisabled` (starts frozen until `SetMovementEnabled(true)`).
- `IPlayerMovement.OnClickHeld(Vector2)`: raised every frame while the click stays down. Default empty implementation, so existing inputs keep compiling. The sample `PlayerMovementInput` raises it.
- The 3D `PlayerController` implements `IMovementControl`, like every 2D mover: while disabled, movement and jump input are ignored and the lateral speed drops to zero; gravity still applies, the camera look stays active, and a key held through the freeze works again once re-enabled. `PlayerAnimation` follows the same gate, so a frozen player no longer walks in place.
- `IAController3D`: 3D patrol AI (random points on the ground or a waypoint path, waits, anti-stuck, `IMovementControl`); the agent turns toward where it goes and the optional `patrolZone` is a 3D `Collider`.
- Edit-mode tests for the 3D `PlayerController` and `IAController3D` control gates (`MovementControlTests`).
- Sample `Controller2DTutorialScene`: the isometric map and the click-to-move player with a one-step movement tutorial (Toolkit `TutorialCanvas`): "tap the map to move", the tapping hand in front of the player, no dim layer. It reuses the isometric NavMesh baked for `Controller2DIAScene` (`Controller2DIAScene/NavMesh-NavMesh 3`).
- Sample `Controller3DIAScene` (was an empty draft): baked NavMesh, two walls, an agent looping through 4 waypoints and one wandering inside a trigger zone; prefabs `Prefabs/3D/Sbire3D - Path` and `Sbire3D - Random`.
- Sample `Prefabs/2D/DestinationMarker` (generated ring sprite, pulse loop); the `Player - ClickToMove` prefab enables the marker and the hold.
### Changed
- ⚠️ Click-to-move now ignores taps over UI by default (`ignoreClicksOverUI`). Untick it if a transparent full-screen UI with Raycast Target must let taps through to the map.
- The patrol logic of `IAController2D` moved, unchanged, into the new abstract base `IAController` shared with `IAController3D`. `IAController2D` keeps its public API, script GUID and serialized data (field names unchanged; `IAController2D.PathMode` / `NextPointMode` still resolve).
- Requires `com.myunitypackage.toolkit` 1.0.11 (`UIPointer`).
- `package.json`: clearer description, trailing space removed from the display name, stale `_fingerprint` field removed.
- Samples: `Controllre3DIAScene` renamed `Controller3DIAScene`, and the NavMesh data folder `Controllre2DIAScene/` renamed `Controller2DIAScene/` (GUIDs kept, the scenes still reference their NavMesh).
### Removed
- Console noise: `PlayerAnimation` no longer logs on every state change, and the sample `PlayerMovementInput` no longer logs every click.
### Fixed
- 3D `PlayerController`: the lateral movement check read the vertical velocity instead of the forward one, so moving straight forward or backward was not detected (it drove the Walk/Run/Idle state and now `IsMoving`).
- 3D samples: the `FirstPersonController`, `ThirdPersonController` and `SwitchFiristToThirdPersonController` prefabs had a missing script since `PlayerController.cs.meta` got a new GUID in the NavMesh / 2D AI update (commit `849283d`). They point to the current `PlayerController` again, with their settings unchanged; `ControllerScene` plays again.
### Why
- The click input reads the Input System directly and ignored the UI, so tapping a button also moved the player and a tutorial's dim layer could not freeze it. The 3D player was the only controller that game code could not freeze generically.

## [1.0.7] - 2026-10-19
### Added
- NavMesh-free path movers deriving from the new `PathMover2D` base: `WaypointMover2D` (straight lines through `Transform` waypoints) and `SplineMover2D` (Unity Splines curve, evaluated by arc length for an even speed). Constant world speed, `Loop`/`PingPong`/`Once` (`PathFollowMode`), random pause at stops, `OnPathCompleted`, `WaypointMover2D.OnWaypointReached`, `Restart()`, `IMovementControl`. The moved transform is the `body` field (empty = the mover itself), so the mover and its settings can sit on the prefab root while the path stays a static sibling of `Body`. Both refuse a path parented under the moved transform.
- `PathMover2D.Velocity`: zero while waiting, the spline tangent × speed for `SplineMover2D`.
- `PathMover2D.minStopPause` (1 s by default): `Stop()` holds the mover for its normal pause, never shorter than this, so it halts even with no wait configured. `OnWaypointReached` handlers may call `Restart()`, `Stop()` or `SetMovementEnabled(false)`: the current step no longer overwrites them.
- `SpriteFacing2D`: orients single-clip art toward its heading — `FlipX` with hysteresis (`flipThreshold`, `artFacesRight`) or `RotateToHeading` (`artForwardAngle`, `turnSpeed`). Keeps the facing while waiting. Reads the `PathMover2D` velocity, or the renderer's smoothed displacement without a mover (NavMesh agents, `Rigidbody2D` players, tweens). Orients its `spriteRenderer` (searched in children too), so it can sit on the prefab root. `randomizeAnimationStart` starts the renderer's Animator at a random point of its clip, so copies of one prefab do not animate in sync.
- `PathMoverAnimator2D`: `DirectionalAnimator2D` fed by `PathMover2D.Velocity`, for characters with 4/8-direction clips on a NavMesh-free path.
- `DirectionalAnimator2D.animator` field (empty = the Animator on this GameObject or its children), so the animators can sit on a prefab root. The base no longer requires an Animator on its own GameObject; `PlayerAnimator2D` and `IAAnimator2D` still do.
- Edit-mode tests for the path stepping rules (`PathStepperTests`) and the flip hysteresis (`SpriteFacingTests`).
- `com.unity.splines` 2.8.4 dependency.
- Setup warnings at start: empty waypoint slots, single waypoint, spline with no or one knot, non-uniform container scale. A waypoint destroyed at runtime is skipped with a warning.
- Sample `Controller2DMoversScene` (no NavMesh) with the `Bird - SplineLoop` and `Bird - WaypointPingPong` prefabs, the `BirdFlap` clip and the top-down bird sheet, plus the `PNJ - WaypointLoop` and `PNJ - SplineLoop` prefabs (4-direction character, `PathMoverAnimator2D`). Waypoints carry a green circle marker for debugging.
### Changed
- `IAController2D` steps its waypoints with the shared `PathStepper` rules: a ping-pong over empty slots no longer targets the same point twice nor gives up early, and an out-of-range index now restarts the path at 0 in both modes (PingPong used to resume at 1). Tooltips and a class summary added.
- `Controllre2DIAScene` renamed `Controller2DIAScene`. Samples stay in `Samples~` (imported on demand through the Package Manager).
- `IAController2D.startAtFirstPoint` warps onto the first valid waypoint (empty slots skipped), like the path stepping.
- `SpriteFacing2D` with an empty `spriteRenderer` looks under the mover's `Body` before the other children (waypoint markers are SpriteRenderers too). Its displacement fallback ignores teleports (warp, respawn) instead of facing them for a few frames.
### Why
- Flying or floating creatures (birds) were set up as NavMesh patrol agents, so their flight was clamped to the walkable area. The new movers follow a path directly, and the facing component gives single-clip art a natural orientation without a direction blend tree.

## [1.0.6] - 2026-10-07
### Added
- `IAController2D.startAtFirstPoint` (Path mode, off by default): the agent is teleported (`NavMeshAgent.Warp`) onto the first waypoint the first time it activates, then heads to the second one. Applied once per lifetime — re-enabling the component or `SetMovementEnabled(true)` never teleports again. Retried each frame until the NavMesh is loaded; gives up with a warning if the first waypoint is off-mesh.
### Why
- In Path mode the first destination is always waypoint 0: an agent placed elsewhere first walked to it before its loop began, a visible detour on scene load. Off by default so existing prefabs and other consumers keep their behaviour.

## [1.0.5] - 2026-08-22
### Changed
- `ClickToMoveController2D` no longer raycasts against a `groundMask` layer to resolve a click. With an orthographic camera and a flat (z=0) world, the click's world position is read directly via `ScreenToWorldPoint` and handed straight to `NavMesh.SamplePosition` — the NavMesh alone decides what's reachable.
### Why
- The raycast depended on a `Ground`-layer collider under every clickable surface, which consuming projects had to build and maintain for no purpose other than resolving clicks. Removing it drops that dependency entirely; a click now resolves the same way whether or not the surface under it has a collider.
### Removed
- `groundMask` and `rayDistance` serialized fields on `ClickToMoveController2D`. Existing prefab overrides for them become inert (Unity silently ignores unknown serialized properties) — no migration needed.

## [1.0.4] - 2026-07-18
### Added
- Generic runtime control contract `IMovementControl` (`SetMovementEnabled`, `Stop`, `MovementEnabled`, `IsMoving`), implemented by `ClickToMoveController2D`, `PlayerController2D` and `IAController2D` — so game code can freeze/restore any mover (player or NPC).
- `IPlayerController2D : IMovementControl` for the click-to-move player, adding NavMesh commands `MoveTo`, `Warp`, resumable `Pause`/`Resume`, and the `OnDestinationReached` event (also exposed as a serialized `UnityEvent`).
- `ClickToMoveController2D.SetCamera(Camera)` and lazy re-resolution of the main camera; `Stop`/`Toggle Movement` context-menu entries and editor gizmos for the current path.
- `DirectionalAnimator2D` base class + `DirectionMode` (Free/Snap4/Snap8) + public `DirectionQuantizer`; cached animator parameter hashes; `FacingDirection` accessor. Ready for 4- and 8-direction blend trees.
- `VisionCone2D.OnTargetSpotted`/`OnTargetLost` edge-triggered events (detection was previously computed but unconsumed).
- Touchscreen tap binding for the click-to-move `Click` action; the click-to-move player prefab is now animated (Animator + `IAAnimator2D`).
- Edit-mode tests: control gate/idempotence, direction quantization (all sectors + boundaries), and patrol path indexing.
- `com.unity.ai.navigation` and `com.unity.inputsystem` dependencies.
- `IAController2D` anti-stuck watchdog: an agent kept motionless by another agent's avoidance (RVO deadlock) now treats itself as arrived (near its destination) or repicks a destination (mid-route) after `stuckTimeout` seconds; per-agent `avoidancePriority` is randomized on `Awake` (opt-out) so two converging agents no longer tie forever. `HasReachedDestination` now also waits on `pathPending`.
- `Sbire4 - VisionCone` prefab: an `IAController2D` patrol with a `VisionCone2D` child pre-wired to the agent, ready to drop in a scene.
- `MovementModeSwitcher2D` and the `Player - Hybrid` prefab: runtime switch between click-to-move and direct (WASD/ZQSD) control on a single GameObject, with a NavMesh-snap/refusal safeguard and a Rigidbody2D body-type swap so the handover never leaves the player off-mesh or falling. Edit-mode tests for the pure stuck/tolerance decision logic (`IAControllerStuckTests`).
- 8-direction animation wired up on the shared `PlayerAnimation2D` controller: each blend tree (`Idle`/`Walk`/`Run`) now has the four diagonal children at the exact `Snap8` positions `(±0.71, ±0.71)`, and `Player - ZQSD` ships with `DirectionMode = Snap8`. The diagonals currently reuse the left/right clips as placeholders — swap in dedicated diagonal art later without touching the positions.
### Why
- Consumers had no way to pilot the movers at runtime and had to reach into the `NavMeshAgent`/`Rigidbody2D` over the package (e.g. to freeze movement during a dialogue). Controllers exposed no public control member; `enabled = false` did not stop the current path. This contract lets game code cut input **and** stop the in-progress trajectory, then restore piloting — with no game-specific dependency.
### Fixed
- Legacy `Input.mousePosition` replaced by `Pointer.current` — click-to-move now works in "Input System only" projects and supports touch/pen.
- Click outside any ground collider no longer sends the click-to-move agent toward the world origin.
- `IAController2D` crash (`IndexOutOfRangeException`) with a single-waypoint path.
- `IAController2D` errors when spawned off the NavMesh (the first destination is now deferred until the agent is valid); agents are no longer left permanently stopped after `Stop()`.
- `PlayerAnimator2D` false error logs when references resolved via the `GetComponent` fallback.
- A movement key held across `PlayerController2D.SetMovementEnabled(false→true)` is no longer ignored.
- Per-iteration `WaitForSeconds` allocation in `VisionCone2D`.
- 2D NavMesh characters dropping by `baseOffset × scale` when entering play mode: `baseOffset` is applied along the surface normal (Z) at runtime, not +Y like the editor gizmo. NavMesh prefabs now keep `baseOffset = 0` with the root at the feet and visuals on an offset `Visual` child.
- `PlayerAnimator2D` no longer leaves a stale sprint/crouch pose when disabled (e.g. by `MovementModeSwitcher2D`): its `IsSprinting`/`IsCrouching` bools are now reset in `OnDisable`.
### Changed
- `ClickToMoveController2D` is no longer `sealed` (extensibility); its click raycast distance is now configurable. Input is ignored while movement is disabled. `enabled` behaviour is unchanged (backward compatible).
- 2D animators (`PlayerAnimator2D`, `IAAnimator2D`) now derive from `DirectionalAnimator2D` (same components/GUIDs — existing prefabs keep their values).
- Declared the `com.myunitypackage.toolkit` dependency in `package.json` (used by the runtime for logging).
- Sbire prefabs renamed (`Sbire1 - Path`, `Sbire2 - RandomRadius`, `Sbire3 - RandomZone`, GUIDs preserved); Sbire3 defaults tuned for zone patrol (wider radius, more sampling attempts).
- NavMesh prefabs restructured: root = NavMesh contact point (feet), visuals moved to a `Visual` child offset by the sprite half height; `IAAnimator2D` now resolves its agent via `GetComponentInParent`. The click-to-move camera child is disabled by default (opt-in for camera-less scenes).
- Aligned with official Unity 2D guidance: blend trees switched from Freeform Directional (which requires a center motion we don't have) to **2D Simple Directional**; `Rigidbody2D` interpolation enabled on `Player2D` (smooth rendering between physics steps); SpriteRenderer **Sort Point = Pivot** unified across character prefabs; README documents top-down Y-sorting setup (Transparency Sort Axis) and bottom-pivot sprites.
- Sample prefabs (`Sbire1/2/3`, `Player - ClickToMove`): `NavMeshAgent.radius` tightened to match the visual scale, `stoppingDistance` raised off 0, and a small post-arrival wait added, so agents no longer perpetually swarm the same spot; a kinematic `Rigidbody2D` added to every NavMesh-driven prefab (was a static collider that moved — a 2D physics anti-pattern). `Player2D` and `Player - ClickToMove` main cameras switched to orthographic. `Controllre2DIAScene` sample: `Player - Hybrid` is now the sole click listener in the active map (was fighting a duplicate `Player - ClickToMove` for the same clicks), the six leftover non-prefab `VisionCone2D` children were removed (superseded by `Sbire4 - VisionCone`), and one `Sbire1 - Path` instance now demonstrates `pathMode = Loop` (every other instance/prefab was `PingPong`).
- Renamed the `Player2D` prefab to `Player - ZQSD` (GUID preserved) and aligned it with the other 2D player prefabs: root scale ×8 and a `CapsuleCollider2D` matching `Player - ClickToMove` (replacing the old `CircleCollider2D`). It stays a pure `Rigidbody2D` WASD/ZQSD mover (no `NavMeshAgent`, no `Visual` child — the feet-on-root split is a NavMesh-only workaround it does not need).
### Removed
- Dead, unused `IPlayerClickMovement` interface (its `OnClickMove` event was never raised).

## [1.0.3] - 2026-01-09
### Added
- IA controller 2D
- NavMesh system with sprites & tilemaps
- Click&Move 2D

## [1.0.2] - 2025-12-15
### Added
- Player controller 2D

## [1.0.1] - 2025-10-07
### Added
- Vehicle Controller

## [1.0.0] - 2025-09-17
### Added
- 1st Person Controller
- 3rd Person Controller
- Switch between Controller



[1.0.0]: https://github.com/AlexandreFlanquart/UnityPackage-PlayerMovement/releases/tag/v1.0.0
[1.0.1]: https://github.com/AlexandreFlanquart/UnityPackage-PlayerMovement/releases/tag/v1.0.1