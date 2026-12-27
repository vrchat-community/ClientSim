# Desktop pickup regression examples

These opt-in review examples are **not** the removed upstream test suite, a
Unity test package, or runtime content. The files under `FixtureSources~` use
the `.cs.txt` suffix so importing this source repository does not compile
them or execute their editor startup/exit code.

## Reproduce in an isolated SDK project

Tested environment: Unity 2022.3.22f1, VRChat Worlds/Base SDK 3.10.7,
Unity Input System 1.7.0. Create a disposable world project; use embedded
copies of the SDK packages, not shared caches or an existing world project.

1. Copy these changed source files from the reviewed ClientSim tree to
   `Packages/com.vrchat.worlds/Integrations/ClientSim/Runtime`:

   - Input/ClientSimInputActionBased.cs
   - Input/ClientSimInputBase.cs
   - Input/ClientSimInputManager.cs
   - Input/ClientSimInputMapping.inputactions
   - Player/ClientSimPlayerHand.cs

2. Apply the changes to `Source/Runtime/Settings/ClientSimSettings.cs` and
   `Source/Editor/Windows/ClientSimSettingsWindow.cs` to the corresponding
   files in the embedded ClientSim package. SDK 3.10.7 includes additional
   settings fields not present in the public source; apply only the relevant
   diff hunks rather than replacing either settings file wholesale.
3. Make Unity.InputSystem.TestFramework available (add
   `"com.unity.inputsystem"` to the `testables` array in the disposable
   project's Packages/manifest.json).
4. Copy DesktopPickupInputRegression.cs.txt and
   DesktopPickupPlaymodeRegression.cs.txt into Assets/Editor, removing the
   .txt suffix. Copy DesktopPickupDropObserver.cs.txt into Assets (not
   Editor), also removing the .txt suffix.
5. Create Assets/ClientSimSmoke.unity, a valid simple VRChat world with
   a VRC Scene Descriptor, spawn and floor. The examples create a cube with
   a VRC Pickup and Rigidbody if needed.
6. Close Unity before each command and run separately:

       Unity.exe -batchmode -nographics -projectPath <isolated-project> -executeMethod DesktopPickupInputRegression.Run -logFile <fixture-log>
       Unity.exe -batchmode -nographics -projectPath <isolated-project> -executeMethod DesktopPickupPlaymodeRegression.Start -logFile <playmode-log>

   Check the final `PICKUP_R2 END` and `PICKUP_PLAY_R2 END` lines for
   `exit=0` and the process exit code. Each preceding assertion is logged.
   The marker names are simply identifiers for these standalone examples.

## Desktop layouts

In ClientSim Settings > Player Controller Settings, the "Alt + Middle
Drag Pickup Rotation" toggle is enabled for new settings. Existing saved
JSON without this field retains legacy behavior; explicit on/off choices
are preserved by the normal serialization. Choose the layout outside play
mode.

- Legacy (Alt toggle off): middle drag rotates a manipulable held pickup,
  with or without Alt. This is the no-Alt layout of this patch, not an
  assertion that the unmodified upstream simulator already has mouse drag.
- Alt layout: either bound Alt key plus middle drag rotates a manipulable held
  pickup at 0.2 degrees/pixel (simulator sensitivity, not a measured client
  constant), using the same desktop-view axes as the existing I/K and J/L
  controls. Other middle drag is reserved when the desktop pointer gate
  allows it. **Avatar Direct Arm Control / IK is not implemented**.
- Direct mouse pickup rotation is limited to a desktop right hand holding a
  manipulable pickup. The input must be bound and enabled, from a paired
  device when PlayerInput is available, and the application must be focused
  with a locked cursor and no selected UI object implementing
  IUpdateSelectedHandler (for example, a text input). When the gate is closed,
  mouse motion follows the ordinary look input path rather than pickup
  manipulation. Menu/Tab cursor release and UnityTest's forced unlocked
  cursor prevent normal desktop rotation; the test-only modeled gate
  described below is an explicit exception.
- Desktop right mouse button (RMB) alone drops a held pickup on release, without
  an additional throw boost; release motion still supplies normal hand-derived
  velocity. For a boosted throw, hold F (the PickupThrowModifier action)
  during the RMB hold. Only overlapping hold time counts. The mouse drop
  action and modifier action must be enabled and the desktop pointer gate
  above must permit the gesture. Cancellation, focus loss or loss of the
  relevant device/action invalidates the boost. In the standard UnityTest
  mode, the forced unlocked cursor also blocks this boost (the standalone
  example uses its explicit modeled gate). For a non-kinematic pickup, the
  existing simulator boost applies above 0.2 seconds, with the duration
  capped at 3 seconds. Gamepad, VR and other non-desktop-mouse drop inputs
  retain the previous elapsed-hold timing.

### Input asset compatibility and camera routing

Use the updated bundled ClientSimInputMapping.inputactions. A project-local
or customized PlayerInput action asset must include the new required actions
LookMouseHorizontal (mouse delta X), LookMouseVertical (mouse delta Y),
PickupMouseRotateButton (middle button) and PickupThrowModifier (F), in
addition to existing actions. Mouse axes move from LookHorizontal and
LookVertical to the dedicated mouse actions, preserving the bundled scale
processor (0.1). Missing required actions may prevent ClientSim initialization;
they are accessed through the throwing action indexer. To enable the Alt
layout, also include the PickupMouseRotateModifier action with both Alt
bindings. Unlike the required actions, this modifier is optional: if absent,
the simulator warns once per input instance on the first eligible Alt-layout
middle drag, reserves the motion and does not rotate the pickup. No missing
action warning is issued for legacy layout, a present but disabled modifier,
or an ineligible drag.

Mouse motion is partitioned per input event to keep camera and pickup
movement separate within a single update, rather than using the final button
state for the entire update. The existing wheel distance and keyboard/gamepad
pickup rotation remain supported; a pickup rotation chord suppresses the
associated look device, not unrelated look input. The mouse and gamepad look
bindings are now separate actions; the input-method detection retains the filter intended to exclude
mouse look from tooltip switching, while exact controller tooltip transitions
were not separately tested.

### Pickup release and velocity

The patch also changes release handling beyond direct mouse rotation:

- Pending, eligible mouse rotation is applied before a physical RMB drop
  or a physical LMB release that drops a non-autohold pickup. For kinematic
  pickups, the final Rigidbody and Transform use the authoritative hand pose
  before OnDrop, even if physics has not synchronized; for non-kinematic
  pickups, the rotation delta is applied to the existing body orientation,
  keeping its current position/physics lag rather than teleporting it.
- On pickup, the previous hand position and rotation samples are initialized
  to the placed hand pose. This avoids using stale samples from a previous
  pickup for the initial release velocity. For pickup paths with positive
  frame delta time, the linear
  release velocity retains the displacement * 0.5 / delta-time calculation
  and angular release velocity now uses the shortest quaternion arc in
  radians per second instead of an Euler-degree difference. These changes
  are not limited to desktop or Alt layout.
- Mouse drop gesture metadata is dispatched internally; the public
  SubscribeDrop/UnsubscribeDrop/SendDropEvent signatures and multicast
  subscription/removal semantics are preserved. Synthetic and non-mouse
  inputs continue to use elapsed-hold timing. The new input subscriptions
  are removed on disposal. Pending gestures are reset on applicable pickup/drop,
  UI release, device, control-scheme and disposal transitions.

Official sources: VRChat [build 1953 / 2026-11-24](https://docs.vrchat.com/docs/vrchat-202642)
introduced experimental Direct Arm Control;
[build 1955 / 2026-12-08](https://docs.vrchat.com/docs/vrchat-202642p2)
announced broader rollout; and
[build 1956 / 2026-12-11](https://docs.vrchat.com/docs/vrchat-202642p3)
fixed remaining access issues and said all users should have access.
The Alt modifier convention is from a
[2026-12-08 user report](https://feedback.vrchat.com/feature-requests/p/1953-hold-down-the-alt-key-to-use-direct-arm-control-with-an-object-held-in-hand)
on VRChat's feedback site, not an official control specification.

## Scope and limitations

The first example uses actual Input System actions and events with controlled
timestamps; it covers input ordering, camera routing, modifier transitions,
left/right Alt, unbound devices, legacy keys, wheel, right-click and F overlap,
missing-action warnings and settings JSON migration/round trips. It uses
in-memory JSON rather than modifying global EditorPrefs.

The second example uses real desktop PlayerInput, PlayerHand, pickup helper
and both nonkinematic and kinematic Rigidbody components. It exercises
rotation, drop/throw, current and legacy layouts, selected InputField,
Tab release behavior and unpaired keyboard/mouse events. The SDK's
ClientSimRuntimeLoader.BeginUnityTesting deliberately leaves the cursor
unlocked even when the menu and release key do not request it; the example
asserts that the production gate rejects this condition. For subsequent
synthetic events, the example models focus and cursor lock while retaining
the actual production EventSystem selection lookup. It explicitly activates
the test hand if startup has not activated it and flushes deferred test
joints for synchronous physics checks.

Same-update release tests record the Rigidbody and Transform observed by
OnDrop. The kinematic test deliberately creates an unsynchronized pose and
asserts angular lag >1 degree and positional lag >1 mm before final release.
A 0.5-second modifier overlap yields about 5 m/s for mass 1 and a .02 s fixed
step with ClientSim's existing throw scale; this does not establish client
force or charge timing. The shortest-arc angular velocity test covers
the 359-to-1-degree calculation, not a direct measurement of
Rigidbody.angularVelocity after release.

Real focused Game View, physical keyboard/mouse, direct UI settings save and
restart, and the actual VRChat client (including DAC arm motion and precise
modifier behavior) remain unverified. The client was not launched or
contacted during this local simulator review.