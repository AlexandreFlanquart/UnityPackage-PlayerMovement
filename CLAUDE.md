# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

A Unity 6 (`6000.0`) UPM package — `com.myunitypackage.controller` (displayName "UnityPackage - Controller") — that ships ready-to-use character/vehicle controllers: 3D first/third-person, first↔third switch, vehicle, 2D player, 2D click-to-move, and 2D NavMesh AI agents. Distributed via git URL through Unity Package Manager (see README).

## Build / test / run

There is no standalone build system or linter. Compilation and validation happen inside the Unity Editor. This repo is one package under a larger Unity project (`d:\Workspace_Unity\UnityPackages`).

- Drive the open Editor with the **Unity CLI** (host project has `com.unity.pipeline`): `unity status` first (state `ready`), then `unity command` to list what the Editor exposes, and `unity command eval --caller plugin --skill unity-cli --code '<C#>'` (or `eval_file --file <path>`) to run C#. Pass `--project-path D:/Workspace_Unity/UnityPackages` when several Editors are open. See the `unity-cli` skill for the command reference. If the Editor cannot be reached, check for Safe Mode (compile errors) with `unity pipeline list`.
- CLI pitfalls: the Pipeline server only starts once the Unity window gets focus (after install or a domain reload). Play mode does not tick while Unity is in the background: run `UnityEngine.Application.runInBackground = true` via `eval` after `editor_play` (runtime only, not saved to Player Settings). `capture_game_view --save_path` refuses paths outside the project; `screenshot --output` accepts them.
- Never hand-edit `.unity` / `.prefab` / `.asset` YAML while an Editor is reachable: build scenes and prefabs through the Editor.
- Edit-mode tests live in `Tests/Editor/` (asmdef `MyUnityPackage.Controller.EditorTests`, internals exposed via `Runtime/AssemblyInfo.cs`). Pure logic (`PathStepper`, `DirectionQuantizer`, `IAController2D` steppers) is tested there; movement itself is validated in Play mode.

## Assemblies

Three asmdefs, and the split matters:

- **`MyUnityPackage.Controller`** (`Runtime/`) — namespace `MyUnityPackage.Controller`. All reusable controller logic. References the Toolkit, Cinemachine, Input System, Splines and Mathematics by GUID.
- **`MyUnityPackage.ControllerSample`** (`Samples~/`) — namespace `MyUnityPackage.ControllerSample`. Example scenes, prefabs, the `PlayerControls.inputactions` asset, and — importantly — the **concrete input implementations**.
- **`MyUnityPackage.Controller.EditorTests`** (`Tests/Editor/`) — Editor-only NUnit tests.

## Core architecture: input is decoupled from movement via interfaces

This is the single most important pattern to understand before editing.

Runtime controllers never read the Input System directly. They depend on **interfaces** in `Runtime/Scripts/Player/`, resolved with `GetComponent<TInterface>()` on the same GameObject:

- `IPlayerMovement` — the main one: `OnMoveEvent`, `OnLookEvent`, `OnJumpPressed/Released`, `OnSprintStarted/Canceled`, `OnCrouchStarted/Canceled`, `OnClickPressed` (all C# `event Action`), plus `OnClickHeld` (hold-to-move) declared with an **empty default implementation** (`add { } remove { }`) so custom inputs keep compiling. Add new optional input events the same way: a plain interface member breaks every consumer's implementation.
- `IThirdPersoninput` — camera zoom/scroll properties for the third-person camera.
- `IVehicleInput` (`Runtime/Scripts/Vehicle/`) — `MovementInput`, `IsDrifting`, etc.
- `IPlayerClickMovement` — screen-space click for click-to-move.

The **concrete implementations live in `Samples~/Scripts/Input/`** (e.g. `PlayerMovementInput`, `ThirdPersonInput`, `VehicleInput`), not in Runtime. Each one implements the runtime interface *and* the generated `PlayerControls.I*Actions` callback interface, translating Input System callbacks into the interface's `event Action`s. Consequence: **the Runtime package alone has no working input** — a consumer must import the Sample or supply their own `IPlayerMovement` implementation on the controller GameObject.

Input plumbing:
- `PlayerInputManager` (Sample, singleton, `[DefaultExecutionOrder(-3)]`) owns the generated `PlayerControls` asset. Input scripts read `PlayerInputManager.Instance.PlayerControls`, enable their action map, and `SetCallbacks(this)` in `OnEnable`.
- Controllers subscribe to the interface events in `Awake`/`OnEnable` and unsubscribe in `OnDisable`.

Execution order is deliberate: `PlayerInputManager` (-3) → input scripts → `PlayerController` (`[DefaultExecutionOrder(-1)]`).

## Component pieces

- **`PlayerController`** (3D) — `CharacterController`-based, custom gravity/drag/anti-bump, slope handling via `CharacterControllerUtils.GetNormalWithSphereCast`. Requires `PlayerState` + `PlayerAnimation`. Camera-relative movement. Implements `IMovementControl` like every mover: while disabled the move input is masked (raw input kept buffered), jump ignored, lateral speed zeroed, gravity and look kept; `PlayerAnimation` reads the same gate so a frozen player does not walk in place. No sample scene uses it yet (validated in a throwaway scene).
- **`PlayerState`** — tiny state machine over `EPlayerState` (Idle/Walk/Run/Sprint/Jump/Fall/Climb) with an `OnStateChanged` event; `IsGrounded()` is derived from the state. Animation and movement both read from it.
- **`PlayerController2D`** — `Rigidbody2D`, `FixedUpdate` velocity. Sprint/crouch each support `InputToggleMode.Hold` or `Toggle`.
- **Vehicle** (`Runtime/Scripts/Vehicle/`) — `VehicleController` drives an array of `WheelController`s (`Rigidbody` + `WheelCollider`). Tuning data is in **ScriptableObjects** (`MotorSO`, `WheelSO`) applied via `ApplyMotorSO`/`ApplyWheelSo`. `HeadlightHandler`, `VehicleEffects`, `VehiculeAudio` handle presentation.
- **AI patrol** — the abstract `IAController` (`Runtime/Scripts/Player/`) holds the whole patrol logic (Random/Path, Loop/PingPong, waits, `startAtFirstPoint`, stuck watchdog, `IMovementControl`, the tested static steppers). Two thin sealed subclasses only implement the plane-specific hooks (`ConfigureAgent`, `RandomCandidate`, `IsInPatrolZone`): `IAController3D` (`3D/`, agent rotates, XZ candidates, 3D `Collider` zone) and the 2D one below. Shared serialized fields live in the base (moving them kept prefab data: same names, same script GUIDs). A `NavMeshSurface` under a scaled parent bakes wrongly, and the agent type must match the surface's (sample prefabs: Humanoid).
- **2D AI** (`Runtime/Scripts/Player/2D/`) — `IAController2D` (sealed, derives from `IAController`) drives a `NavMeshAgent` configured for 2D (`updateRotation/updateUpAxis = false`), with `Random` or `Path` patrol (Loop/PingPong). Paired with `IAAnimator2D`, `VisionCone2D`. `ClickToMoveController2D` handles click-to-move (options: destination marker prefab instantiated unparented, hold-to-move throttled by `holdRepathInterval`, start frozen; every exit — arrival, `Stop`, `Warp`, `MoveTo` by code, `OnDisable` — hides the marker and ends the hold); its `ignoreClicksOverUI` drops clicks caught by UI through the Toolkit's `UIPointer.IsOverUI` (that is what lets a Toolkit tutorial's dim layer freeze the player — sample: `Controller2DTutorialScene`, which shares the isometric NavMesh asset of `Controller2DIAScene` — rebaking from either scene affects both).
- **2D NavMesh-free movers** (`Runtime/Scripts/Player/2D/`) — `PathMover2D` (abstract) moves its `Body` transform directly (`body` field, empty = itself): `WaypointMover2D` (straight lines) and `SplineMover2D` (Unity Splines, arc-length). Pure stepping rules in `PathStepper` (tested). `SpriteFacing2D` (FlipX hysteresis / RotateToHeading, orients its `spriteRenderer`, optional `randomizeAnimationStart`) reads `PathMover2D.Velocity`, or the renderer's smoothed displacement without a mover, so it also serves NavMesh agents and `Rigidbody2D` players. Direction-clip characters on a path use `PathMoverAnimator2D` (a `DirectionalAnimator2D`; its `animator` field lets it sit on the root). `IAController2D` shares `PathStepper` for its waypoint stepping. Prefab convention: settings components on the root, `root > Body > Visual` + `root > Path`; the path must sit outside the Body hierarchy. Sample: `Samples~/Scenes/2D/Controller2DMoversScene`.
- **`SwitchPOV`** — toggles first/third cameras and enables/disables the third-person input component.

## Conventions specific to this repo

- **Logging uses `MUPLogger`** (`using MyUnityPackage.Toolkit;`), not `Debug.Log`. It is a static class with `Info/Warning/Error/Log(level, msg, context, editorOnly)`. This is a **hard dependency on the sibling `UnityPackage-Toolkit` package** (`com.myunitypackage.toolkit`), declared in `package.json` but distributed by git URL, so UPM cannot resolve it: consumers install it manually. The Runtime and Sample asmdefs reference the Toolkit; keep new code using `MUPLogger`.- Follow the existing style: `[SerializeField] private` fields, `_camelCase` for private fields where already used, camera-relative movement, physics in `FixedUpdate`.
- Sample content sits in `Samples~` (the UPM convention: hidden from the host project, imported on demand through the Package Manager; `package.json`'s `samples[].path` points there). The Editor does not import `Samples~`, so its scenes and prefabs cannot be built or edited in place: to work on them through the Editor, temporarily rename the folder to `Samples/` (the `.meta` GUIDs survive the rename), then rename it back to `Samples~` before committing.

## Global instructions reminder

User-level instructions (see `~/.claude/CLAUDE.md`) apply: respond in the user's language, propose architecture before large changes, add a short "⚠ Points d'attention" after significant code blocks, only commit when explicitly asked, and follow the Unity naming/performance conventions there.
