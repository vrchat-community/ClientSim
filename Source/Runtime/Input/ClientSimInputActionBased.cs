
using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using System.Text.RegularExpressions;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using VRC.SDKBase;
#endif

using VRC.Udon.Common;

namespace VRC.SDK3.ClientSim
{
    // TODO refactor Input system to queue events from Unity's input system instead of firing events right away.
    // Unity's input events are processed and sent before ALL monobehaviours. In test environment, this will happen
    // right after modifying the input device, which will happen at the end of the frame instead. In order to properly
    // process input events the same in runtime and tests, the events will need to be queued and processed in mono behaviours.
    // This would also allow for other event types to be included that does not use the Input System (eg vr controls).
    
    /// <summary>
    /// An implementation of ClientSimInput that receives input events from Unity's Input System using InputActions.
    /// Events from the action system are then sent to systems listening to input events.
    /// </summary>
    public class ClientSimInputActionBased : ClientSimInputBase
    {
        private readonly ClientSimSettings _settings;
        private Func<bool> _desktopPickupMouseRotationEligibility;
        private Func<bool> _desktopPointerInputAllowed;
        private bool _physicalGrabReleaseInProgress;

        internal void SetDesktopPickupMouseRotationEligibility(Func<bool> eligibility)
        {
            ResetDesktopPickupGesture();
            _desktopPickupMouseRotationEligibility = eligibility;
        }

        internal void ClearDesktopPickupMouseRotationEligibility(Func<bool> eligibility)
        {
            if (_desktopPickupMouseRotationEligibility != eligibility) return;
            _desktopPickupMouseRotationEligibility = null;
            ResetDesktopPickupGesture();
        }

        internal void ResetDesktopPickupGesture()
        {
#if ENABLE_INPUT_SYSTEM
            _pickupMouseDegrees = Vector2.zero;
            _pickupMouseDevice = null;
            // Preserve the source of an outstanding drop until its cancel/release
            // event is sent; reset charge but never fall back to legacy timing.
            _throwModifierDevice = null;
            _mouseThrow.Cancel();
#endif
        }

        internal Vector2 GetDesktopPickupMouseRotationBeforeGrabRelease()
        {
            if (!_physicalGrabReleaseInProgress) return Vector2.zero;
            _physicalGrabReleaseInProgress = false;
            return GetDesktopPickupMouseRotation();
        }

        internal Vector2 GetDesktopPickupMouseRotation()
        {
#if ENABLE_INPUT_SYSTEM
            // A button release in the same input update must not erase rotation
            // accumulated while it was down. Consume exactly once, and discard
            // if the holding/permission/focus context has since gone away.
            Vector2 degrees = _pickupMouseDegrees;
            var mouse = _pickupMouseDevice;
            _pickupMouseDegrees = Vector2.zero;
            _pickupMouseDevice = null;
            if (degrees.sqrMagnitude > 0 && IsPickupMouseBound(mouse) && CanRotatePickup())
                return degrees;
#endif
            return Vector2.zero;
        }
        
/* Items need to be wrapped in this define to prevent compiler errors on initial import
 when the Input System has not yet been imported or enabled.*/
#if ENABLE_INPUT_SYSTEM
        private readonly InputAction _movementHorizontal;
        private readonly InputAction _movementVertical;
        private readonly InputAction _lookHorizontal;
        private readonly InputAction _lookVertical;
        private readonly InputAction _lookMouseHorizontal;
        private readonly InputAction _lookMouseVertical;
        private readonly InputAction _pickupMouseRotateButton;
        private readonly InputAction _pickupMouseRotateModifier;
        private bool _missingPickupRotateModifierWarned;
        private readonly InputAction _pickupThrowModifier;
        private readonly PlayerInput _playerInput;
        private readonly ClientSimDesktopMouseThrow _mouseThrow = new();
        private ButtonControl _mouseDropControl;
        private InputDevice _throwModifierDevice;
        private Mouse _pickupMouseDevice;
        private Vector2 _pickupMouseDegrees;
        private Vector2 _cameraMouseRaw;
        private InputControl _cameraMouseXControl;
        private InputControl _cameraMouseYControl;
        private bool _mouseHorizontalPartitioned;
        private bool _mouseVerticalPartitioned;
        
        private readonly InputAction _jumpLeft;
        private readonly InputAction _jumpRight;
        private readonly InputAction _useLeft;
        private readonly InputAction _useRight;
        private readonly InputAction _grabLeft;
        private readonly InputAction _grabRight;
        private readonly InputAction _dropLeft;
        private readonly InputAction _dropRight;
        private readonly InputAction _toggleMenuLeft;
        private readonly InputAction _toggleMenuRight;
        
        #region NonVR Only

        private readonly InputAction _run;
        private readonly InputAction _toggleCrouch;
        private readonly InputAction _toggleProne;
        private readonly InputAction _releaseMouse;

        private readonly InputAction _pickupRotateUpDown;
        private readonly InputAction _pickupRotateLeftRight;
        private readonly InputAction _pickupRotateCwCcw;
        private readonly InputAction _pickupManipulateForwardBack;

        #endregion

        private InputActionAsset InputActions;
        
        public ClientSimInputActionBased(InputActionAsset actionAsset, ClientSimSettings settings)
            : this(actionAsset, settings, null, DefaultDesktopPointerInputAllowed)
        {
        }

        internal ClientSimInputActionBased(InputActionAsset actionAsset, ClientSimSettings settings,
            PlayerInput playerInput, Func<bool> desktopPointerInputAllowed)
        {
            InputActions = actionAsset;
            _playerInput = playerInput;
            _desktopPointerInputAllowed = desktopPointerInputAllowed;
            
            _settings = settings;
            
            _lookHorizontal = actionAsset["LookHorizontal"];
            _lookVertical = actionAsset["LookVertical"];
            _lookMouseHorizontal = actionAsset["LookMouseHorizontal"];
            _lookMouseVertical = actionAsset["LookMouseVertical"];
            _pickupMouseRotateButton = actionAsset["PickupMouseRotateButton"];
            _pickupMouseRotateModifier = actionAsset.FindAction("PickupMouseRotateModifier");
            _pickupThrowModifier = actionAsset["PickupThrowModifier"];
            _movementHorizontal = actionAsset["MovementHorizontal"];
            _movementVertical = actionAsset["MovementVertical"];
            
            _jumpLeft = actionAsset["JumpLeft"];
            _jumpRight = actionAsset["JumpRight"];
            _useLeft = actionAsset["UseLeft"];
            _useRight = actionAsset["UseRight"];
            _grabLeft = actionAsset["GrabLeft"];
            _grabRight = actionAsset["GrabRight"];
            _dropLeft = actionAsset["DropLeft"];
            _dropRight = actionAsset["DropRight"];
            _toggleMenuLeft = actionAsset["ToggleMenuLeft"];
            _toggleMenuRight = actionAsset["ToggleMenuRight"];
            
            // Desktop only input options.
            _run = actionAsset["Run"];
            _toggleCrouch = actionAsset["ToggleCrouch"];
            _toggleProne = actionAsset["ToggleProne"];
            _releaseMouse = actionAsset["ReleaseMouse"];

            _pickupRotateUpDown = actionAsset["PickupRotateUpDown"];
            _pickupRotateLeftRight = actionAsset["PickupRotateLeftRight"];
            _pickupRotateCwCcw = actionAsset["PickupRotateCwCcw"];
            _pickupManipulateForwardBack = actionAsset["PickupManipulateForwardBack"];


            _jumpLeft.performed += HandleJumpLeft;
            _jumpLeft.canceled += HandleJumpLeft;
            _jumpRight.performed += HandleJumpRight;
            _jumpRight.canceled += HandleJumpRight;
            
            _useLeft.performed += HandleUseLeft;
            _useLeft.canceled += HandleUseLeft;
            _useRight.performed += HandleUseRight;
            _useRight.canceled += HandleUseRight;
            
            _grabLeft.performed += HandleGrabLeft;
            _grabLeft.canceled += HandleGrabLeft;
            _grabRight.performed += HandleGrabRight;
            _grabRight.canceled += HandleGrabRight;
            
            _dropLeft.performed += HandleDropLeft;
            _dropLeft.canceled += HandleDropLeft;
            _dropRight.performed += HandleDropRight;
            _dropRight.canceled += HandleDropRight;
            
            _toggleMenuLeft.performed += HandleToggleMenuLeft;
            _toggleMenuLeft.canceled += HandleToggleMenuLeft;
            _toggleMenuRight.performed += HandleToggleMenuRight;
            _toggleMenuRight.canceled += HandleToggleMenuRight;

            _run.performed += HandleRun;
            _run.canceled += HandleRun;
            _toggleCrouch.performed += HandleToggleCrouch;
            _toggleCrouch.canceled += HandleToggleCrouch;
            _toggleProne.performed += HandleToggleProne;
            _toggleProne.canceled += HandleToggleProne;
            _releaseMouse.performed += HandleReleaseMouse;
            _releaseMouse.canceled += HandleReleaseMouse;
            
            _pickupThrowModifier.performed += HandleThrowModifier;
            _pickupThrowModifier.canceled += HandleThrowModifier;
            InputSystem.onBeforeUpdate += BeginMouseInputUpdate;
            InputSystem.onEvent += PartitionMouseEvent;
            InputSystem.onDeviceChange += OnPickupDeviceChange;
            if (_playerInput != null)
                _playerInput.onControlsChanged += OnPickupControlsChanged;
            foreach (InputAction action in actionAsset)
            {
                action.performed += SetInputDevice;
            }
        }

        internal static bool DefaultDesktopPointerInputAllowed()
        {
            return DesktopPointerInputAllowed(Application.isFocused, Cursor.lockState);
        }

        internal static bool DesktopPointerInputAllowed(bool applicationFocused, CursorLockMode cursorLockMode)
        {
            if (!applicationFocused || cursorLockMode != CursorLockMode.Locked) return false;
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            return selected == null || selected.GetComponent<IUpdateSelectedHandler>() == null;
        }

        private bool CanRotatePickup()
        {
            return _desktopPickupMouseRotationEligibility?.Invoke() == true && _desktopPointerInputAllowed();
        }

        private bool IsPaired(InputDevice device)
        {
            if (_playerInput == null) return true; // Asset bindings still filter these events.
            foreach (var paired in _playerInput.devices)
                if (paired == device) return true;
            return false;
        }

        private bool IsBound(InputAction action, InputControl control)
        {
            if (control == null || !action.enabled || !IsPaired(control.device)) return false;
            foreach (var bound in action.controls)
                if (bound == control) return true;
            return false;
        }

        private void ClearMouseFrame()
        {
            _cameraMouseRaw = Vector2.zero;
            _cameraMouseXControl = null;
            _cameraMouseYControl = null;
            _mouseHorizontalPartitioned = false;
            _mouseVerticalPartitioned = false;
        }

        private void BeginMouseInputUpdate()
        {
            ClearMouseFrame();
            if (_pickupMouseDegrees.sqrMagnitude > 0 && (!IsPickupMouseBound(_pickupMouseDevice) || !CanRotatePickup()))
            {
                _pickupMouseDegrees = Vector2.zero;
                _pickupMouseDevice = null;
            }
            if (_mouseThrow.Active && (!_desktopPointerInputAllowed() ||
                !IsBound(_dropRight, _mouseDropControl) || !_pickupThrowModifier.enabled))
                _mouseThrow.Cancel();
        }

        private void OnPickupControlsChanged(PlayerInput _)
        {
            ResetDesktopPickupGesture();
            ClearMouseFrame();
        }

        private void OnPickupDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (change != InputDeviceChange.Removed && change != InputDeviceChange.Disconnected
                && change != InputDeviceChange.Disabled && change != InputDeviceChange.SoftReset
                && change != InputDeviceChange.HardReset) return;
            if (device == _pickupMouseDevice || device == _mouseDropControl?.device || device == _throwModifierDevice)
            {
                ResetDesktopPickupGesture();
                ClearMouseFrame();
            }
        }

        private bool IsPickupMouseBound(Mouse mouse)
        {
            if (mouse == null || !IsPaired(mouse) || !_pickupMouseRotateButton.enabled) return false;
            foreach (var bound in _pickupMouseRotateButton.controls)
                if (bound.device == mouse && bound is ButtonControl)
                    return IsBound(_lookMouseHorizontal, mouse.delta.x) || IsBound(_lookMouseVertical, mouse.delta.y);
            return false;
        }

        private bool MouseRotateButtonHeld(Mouse mouse, InputEventPtr inputEvent)
        {
            if (!_pickupMouseRotateButton.enabled) return false;
            foreach (var bound in _pickupMouseRotateButton.controls)
            {
                if (bound.device != mouse || !(bound is ButtonControl button)) continue;
                // State events precede action callbacks. The event's own button
                // value describes simultaneous button+motion transitions; a
                // partial delta event uses the existing device state.
                if (button.ReadValueFromEvent(inputEvent, out float value))
                    return value >= button.pressPointOrDefault;
                return button.isPressed;
            }
            return false;
        }

        private bool PickupRotateModifierHeld()
        {
            if (_pickupMouseRotateModifier == null)
            {
                // Warn once per input instance, only when an eligible current-
                // layout middle drag actually needs the absent action.
                if (!_missingPickupRotateModifierWarned)
                {
                    _missingPickupRotateModifierWarned = true;
                    Debug.LogWarning("ClientSim: PickupMouseRotateModifier action is missing. Alt + middle drag pickup rotation is unavailable. Update the input action asset or select the legacy layout.");
                }
                return false;
            }
            if (!_pickupMouseRotateModifier.enabled) return false;
            // Input events are chronological. At this mouse event, keyboard
            // state already reflects earlier key events, not later events in
            // the same update. Check both bound Alt keys independently.
            foreach (var bound in _pickupMouseRotateModifier.controls)
                if (bound is ButtonControl button && IsBound(_pickupMouseRotateModifier, button) && button.isPressed)
                    return true;
            return false;
        }

        private static float MouseBindingScale(InputAction action, InputControl control)
        {
            int index = action.GetBindingIndexForControl(control);
            if (index < 0) return 1f;
            // The stock mouse look bindings use the linear Scale processor.
            // Read its actual parameter (including overrides), not a second constant.
            var parameter = action.GetParameterValue("Scale:factor", index);
            return parameter.HasValue ? parameter.Value.ToSingle() : 1f;
        }

        private void PartitionMouseEvent(InputEventPtr inputEvent, InputDevice device)
        {
            if (!(device is Mouse mouse) || inputEvent.handled ||
                !(inputEvent.IsA<StateEvent>() || inputEvent.IsA<DeltaStateEvent>())) return;

            bool xBound = IsBound(_lookMouseHorizontal, mouse.delta.x);
            bool yBound = IsBound(_lookMouseVertical, mouse.delta.y);
            if (!xBound && !yBound) return;
            float dx = xBound && mouse.delta.x.ReadValueFromEvent(inputEvent, out float x) ? x : 0f;
            float dy = yBound && mouse.delta.y.ReadValueFromEvent(inputEvent, out float y) ? y : 0f;
            if (float.IsNaN(dx) || float.IsInfinity(dx)) dx = 0;
            if (float.IsNaN(dy) || float.IsInfinity(dy)) dy = 0;
            if (dx == 0 && dy == 0) return;

            // The current desktop layout reserves unmodified middle drag for
            // Direct Arm Control. ClientSim does not implement avatar arm IK:
            // consume this route without rotating the pickup or camera.
            bool middle = MouseRotateButtonHeld(mouse, inputEvent);
            bool currentLayout = _settings.desktopDirectArmControlLayout;
            if (middle && CanRotatePickup() && (!currentLayout || PickupRotateModifierHeld()))
            {
                // A different paired mouse starts a distinct gesture. Never
                // deliver a stale delta after a device/scheme transition.
                if (_pickupMouseDevice != null && _pickupMouseDevice != mouse)
                    _pickupMouseDegrees = Vector2.zero;
                _pickupMouseDevice = mouse;
                _pickupMouseDegrees += new Vector2(-dy, -dx) * ClientSimDesktopPickupMouseDrag.DegreesPerPixel;
                _mouseHorizontalPartitioned |= dx != 0;
                _mouseVerticalPartitioned |= dy != 0;
            }
            else if (middle && currentLayout && _desktopPointerInputAllowed())
            {
                // No arm pose simulation is implied. This is deliberately
                // a reserved route until Direct Arm Control is implemented.
                _mouseHorizontalPartitioned |= dx != 0;
                _mouseVerticalPartitioned |= dy != 0;
            }
            else
            {
                _cameraMouseRaw += new Vector2(dx, dy);
                if (dx != 0) _cameraMouseXControl = mouse.delta.x;
                if (dy != 0) _cameraMouseYControl = mouse.delta.y;
            }
        }

        private float GetLookAxis(InputAction other, InputAction mouse, InputAction pickupKey,
            bool partitioned, float cameraRaw, InputControl cameraControl)
        {
            // Only a mixed drag frame needs an explicit scale lookup. Normal
            // mouse look goes through the actual InputAction unchanged.
            float mouseLook = partitioned
                ? (cameraControl != null && IsBound(mouse, cameraControl) ? cameraRaw * MouseBindingScale(mouse, cameraControl) : 0f)
                : mouse.ReadValue<float>();
            float otherLook = other.ReadValue<float>();
            // Preserve existing keyboard/gamepad rotation gating without
            // suppressing an unrelated device's look when a mouse drag is active.
            if (pickupKey.ReadValue<float>() != 0)
            {
                if (pickupKey.activeControl?.device is Keyboard) mouseLook = 0;
                else otherLook = 0;
            }
            if (mouseLook == 0) return otherLook;
            if (otherLook == 0) return mouseLook;
            float mouseMagnitude = partitioned ? Mathf.Abs(cameraRaw) : mouse.activeControl?.EvaluateMagnitude() ?? Mathf.Abs(mouseLook);
            float otherMagnitude = other.activeControl?.EvaluateMagnitude() ?? Mathf.Abs(otherLook);
            return mouseMagnitude >= otherMagnitude ? mouseLook : otherLook;
        }
        
        private VRCInputMethod _lastInputMethod = VRCInputMethod.Count;

        public VRCInputMethod LastInputMethod
        {
            get => _lastInputMethod;
            set
            {
                // Only send events for changes
                if(_lastInputMethod == value) return;
                
                _lastInputMethod = value;
                SendInputMethodChangedEvent(_lastInputMethod);
            }
        }

        private const string MOUSE_LOOK_PATTERN = @"Player/Look.*Mouse/delta";
        bool isTouchActive = false;
        private void SetInputDevice(InputAction.CallbackContext ctx)
        {
            if(Regex.IsMatch(ctx.action.ToString(), MOUSE_LOOK_PATTERN)) return; // This is to avoid changing the tooltip icon when looking with a mouse
            isTouchActive = (ctx.control.device.description.empty || Touchscreen.current != null && ctx.control.device.GetType().Equals(Touchscreen.current.GetType())); // On screen controls
            if (!isTouchActive)
            {
                if (Keyboard.current != null && ctx.control.device.GetType().Equals(Keyboard.current.GetType()))
                {
#if VRC_MOBILE && UNITY_ANDROID
                //This prevents the android back button from switching to keyboard and disabling touch UI
                if (ctx.control.device.description.interfaceName == "Android")
                    return;
#endif
                    LastInputMethod = VRCInputMethod.Keyboard;
                    return;
                }
                if (Mouse.current != null && ctx.control.device.GetType().Equals(Mouse.current.GetType()))
                {
                    LastInputMethod = VRCInputMethod.Mouse;
                    return;
                }

                if (Gamepad.current != null && ctx.control.device.GetType().Equals(Gamepad.current.GetType()))
                {
                    LastInputMethod = VRCInputMethod.Controller;
                    return;
                }
            }
            else
            {
                LastInputMethod = VRCInputMethod.Touch;
            }
        }

        public override void Dispose()
        {
            base.Dispose();
            _desktopPickupMouseRotationEligibility = null;
            ResetDesktopPickupGesture();
            _mouseDropControl = null;
            ClearMouseFrame();
            _pickupThrowModifier.performed -= HandleThrowModifier;
            _pickupThrowModifier.canceled -= HandleThrowModifier;
            InputSystem.onBeforeUpdate -= BeginMouseInputUpdate;
            InputSystem.onEvent -= PartitionMouseEvent;
            InputSystem.onDeviceChange -= OnPickupDeviceChange;
            if (_playerInput != null)
                _playerInput.onControlsChanged -= OnPickupControlsChanged;
            foreach (InputAction action in InputActions)
                action.performed -= SetInputDevice;
            
            // Go through and unsubscribe from all input actions
            _jumpLeft.performed -= HandleJumpLeft;
            _jumpLeft.canceled -= HandleJumpLeft;
            _jumpRight.performed -= HandleJumpRight;
            _jumpRight.canceled -= HandleJumpRight;
            
            _useLeft.performed -= HandleUseLeft;
            _useLeft.canceled -= HandleUseLeft;
            _useRight.performed -= HandleUseRight;
            _useRight.canceled -= HandleUseRight;
            
            _grabLeft.performed -= HandleGrabLeft;
            _grabLeft.canceled -= HandleGrabLeft;
            _grabRight.performed -= HandleGrabRight;
            _grabRight.canceled -= HandleGrabRight;
            
            _dropLeft.performed -= HandleDropLeft;
            _dropLeft.canceled -= HandleDropLeft;
            _dropRight.performed -= HandleDropRight;
            _dropRight.canceled -= HandleDropRight;
            
            _toggleMenuLeft.performed -= HandleToggleMenuLeft;
            _toggleMenuLeft.canceled -= HandleToggleMenuLeft;
            _toggleMenuRight.performed -= HandleToggleMenuRight;
            _toggleMenuRight.canceled -= HandleToggleMenuRight;

            _run.performed -= HandleRun;
            _run.canceled -= HandleRun;
            _toggleCrouch.performed -= HandleToggleCrouch;
            _toggleCrouch.canceled -= HandleToggleCrouch;
            _toggleProne.performed -= HandleToggleProne;
            _toggleProne.canceled -= HandleToggleProne;
            _releaseMouse.performed -= HandleReleaseMouse;
            _releaseMouse.canceled -= HandleReleaseMouse;
        }


        private void HandleJumpLeft(InputAction.CallbackContext context)
        {
            SendJumpEvent(context.ReadValueAsButton(), HandType.LEFT);
        }
        
        private void HandleJumpRight(InputAction.CallbackContext context)
        {
            SendJumpEvent(context.ReadValueAsButton(), HandType.RIGHT);
        }
        
        private void HandleUseLeft(InputAction.CallbackContext context)
        {
            SendUseEvent(context.ReadValueAsButton(), HandType.LEFT);
        }
        
        private void HandleUseRight(InputAction.CallbackContext context)
        {
            SendUseEvent(context.ReadValueAsButton(), HandType.RIGHT);
        }
        
        private void HandleGrabLeft(InputAction.CallbackContext context)
        {
            SendGrabEvent(context.ReadValueAsButton(), HandType.LEFT);
        }
        
        private void HandleGrabRight(InputAction.CallbackContext context)
        {
            bool down = context.ReadValueAsButton();
            // Scope the physical release flag to this dispatch. A canceled
            // action on disable/unpair must not commit a pending rotation.
            bool previous = _physicalGrabReleaseInProgress;
            _physicalGrabReleaseInProgress = !down && context.control is ButtonControl button
                && button.device is Mouse && !button.isPressed && IsBound(_grabRight, button)
                && _desktopPointerInputAllowed();
            try { SendGrabEvent(down, HandType.RIGHT); }
            finally { _physicalGrabReleaseInProgress = previous; }
        }
        
        private void HandleDropLeft(InputAction.CallbackContext context)
        {
            SendDropEvent(context.ReadValueAsButton(), HandType.LEFT);
        }
        
        private void HandleDropRight(InputAction.CallbackContext context)
        {
            bool down = context.ReadValueAsButton();
            if (!(context.control is ButtonControl button) || !(button.device is Mouse))
            {
                bool cancelingMouse = !down && _mouseDropControl != null;
                _mouseThrow.Cancel();
                _mouseDropControl = null;
                _throwModifierDevice = null;
                SendDropEvent(down, HandType.RIGHT, cancelingMouse ? new ClientSimDropGesture(0) : default);
                return;
            }

            if (down)
            {
                _mouseDropControl = button;
                _throwModifierDevice = _pickupThrowModifier.IsPressed() ? _pickupThrowModifier.activeControl?.device : null;
                _mouseThrow.Begin(context.time, _pickupThrowModifier.IsPressed(),
                    IsBound(_dropRight, button) && _desktopPointerInputAllowed());
                SendDropEvent(true, HandType.RIGHT, new ClientSimDropGesture(0));
            }
            else
            {
                // A canceled action can also arise from disabling/unpairing a
                // device rather than a physical release. Never charge on cancel.
                bool physicalRelease = _mouseDropControl == button && !button.isPressed
                    && IsBound(_dropRight, button) && _desktopPointerInputAllowed();
                float charge = _mouseThrow.End(context.time, physicalRelease);
                _mouseDropControl = null;
                _throwModifierDevice = null;
                SendDropEvent(false, HandType.RIGHT, new ClientSimDropGesture(charge, physicalRelease));
            }
        }

        private void HandleThrowModifier(InputAction.CallbackContext context)
        {
            if (!_mouseThrow.Active) return;
            bool down = context.ReadValueAsButton();
            bool physical = context.control is ButtonControl button && IsBound(_pickupThrowModifier, button)
                && (down || !button.isPressed) && _desktopPointerInputAllowed();
            if (physical)
            {
                _throwModifierDevice = down ? context.control.device : null;
                _mouseThrow.Modifier(context.time, down);
            }
            else
            {
                _throwModifierDevice = null;
                _mouseThrow.Cancel();
            }
        }

        private void HandleToggleMenuLeft(InputAction.CallbackContext context)
        {
            SendToggleMenuEvent(context.ReadValueAsButton(), HandType.LEFT);
        }
        
        private void HandleToggleMenuRight(InputAction.CallbackContext context)
        {
            SendToggleMenuEvent(context.ReadValueAsButton(), HandType.RIGHT);
        }
        
        private void HandleRun(InputAction.CallbackContext context)
        {
            SendRunEvent(context.ReadValueAsButton());
        }
        
        private void HandleToggleCrouch(InputAction.CallbackContext context)
        {
            SendToggleCrouchEvent(context.ReadValueAsButton());
        }
        
        private void HandleToggleProne(InputAction.CallbackContext context)
        {
            SendToggleProneEvent(context.ReadValueAsButton());
        }
        
        private void HandleReleaseMouse(InputAction.CallbackContext context)
        {
            SendReleaseMouseEvent(context.ReadValueAsButton());
        }
#endif
        
        public override float GetMovementHorizontal()
        {
#if ENABLE_INPUT_SYSTEM
            return _movementHorizontal.ReadValue<float>();
#else
            return 0;
#endif
        }
        
        public override float GetMovementVertical()
        {
#if ENABLE_INPUT_SYSTEM
            return _movementVertical.ReadValue<float>();
#else
            return 0;
#endif
        }
        
        public override float GetLookHorizontal()
        {
#if ENABLE_INPUT_SYSTEM
            return GetLookAxis(_lookHorizontal, _lookMouseHorizontal, _pickupRotateLeftRight,
                _mouseHorizontalPartitioned, _cameraMouseRaw.x, _cameraMouseXControl);
#else
            return 0;
#endif
        }
        
        public override float GetLookVertical()
        {
#if ENABLE_INPUT_SYSTEM
            return GetLookAxis(_lookVertical, _lookMouseVertical, _pickupRotateUpDown,
                _mouseVerticalPartitioned, _cameraMouseRaw.y, _cameraMouseYControl) *
                (_settings.invertMouseLook ? -1 : 1);
#else
            return 0;
#endif
        }

        public override float GetPickupRotateUpDown()
        {
#if ENABLE_INPUT_SYSTEM
            return _pickupRotateUpDown.ReadValue<float>();
#else
            return 0;
#endif
        }

        public override float GetPickupRotateLeftRight()
        {
#if ENABLE_INPUT_SYSTEM
            return _pickupRotateLeftRight.ReadValue<float>();
#else
            return 0;
#endif
        }
        
        public override float GetPickupRotateCwCcw()
        {
#if ENABLE_INPUT_SYSTEM
            return _pickupRotateCwCcw.ReadValue<float>();
#else
            return 0;
#endif
        }
        
        public override float GetPickupManipulateDistance()
        {
#if ENABLE_INPUT_SYSTEM
            return _pickupManipulateForwardBack.ReadValue<float>();
#else
            return 0;
#endif
        }
    }

    internal static class ClientSimDesktopPickupMouseDrag
    {
        // Simulator sensitivity, not a measured VRChat implementation constant.
        internal const float DegreesPerPixel = 0.2f;
    }

    // Charge measures only overlapping intervals within one RMB gesture.
    // Keep the existing ClientSim boost threshold/scale (not documented VRChat timing).
    internal sealed class ClientSimDesktopMouseThrow
    {
        internal bool Active { get; private set; }
        private bool _modifier;
        private double _lastTime;
        private double _seconds;

        internal void Begin(double time, bool modifier, bool allowed)
        {
            Cancel();
            Active = allowed;
            _lastTime = time;
            _modifier = modifier;
        }

        private void Accumulate(double time)
        {
            if (_modifier) _seconds += Math.Max(0, time - _lastTime);
            _lastTime = Math.Max(time, _lastTime);
        }

        internal void Modifier(double time, bool pressed)
        {
            if (!Active) return;
            Accumulate(time);
            _modifier = pressed;
        }

        internal float End(double time, bool physicalRelease)
        {
            if (Active) Accumulate(time);
            float seconds = Active && physicalRelease ? (float)_seconds : 0;
            Cancel();
            return seconds;
        }

        internal void Cancel()
        {
            Active = false;
            _modifier = false;
            _seconds = 0;
        }
    }
}
