using System;
using System.Collections.Generic;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon.Common;

namespace VRC.SDK3.ClientSim
{
    /// <summary>
    /// Base method for handling subscribing to and sending input events.
    /// Class is abstract to allow for Test versions to mock sending input events.
    /// </summary>
    public abstract class ClientSimInputBase : IClientSimInput, IDisposable
    {
        private Action<bool, HandType> _jumpEvent;
        private Action<bool, HandType> _useEvent;
        private Action<bool, HandType> _grabEvent;
        private readonly List<Delegate> _dropListeners = new();
        private Action<bool, HandType> _toggleMenuEvent;
        
        private Action<bool> _runEvent;
        private Action<bool> _toggleCrouchEvent;
        private Action<bool> _toggleProneEvent;
        private Action<bool> _releaseMouseEvent;
        
        private Action<VRCInputMethod> _inputMethodChangedEvent;

        public virtual void Dispose()
        {
            // Clear all subscriptions
            _jumpEvent = null;
            _useEvent = null;
            _grabEvent = null;
            _dropListeners.Clear();
            _toggleMenuEvent = null;
            _inputMethodChangedEvent = null;
            
            _runEvent = null;
            _toggleCrouchEvent = null;
            _toggleProneEvent = null;
            _releaseMouseEvent = null;
        }

        #region Event Subscriptions

        public void SubscribeJump(Action<bool, HandType> handler)
        {
            _jumpEvent += handler;
        }
        
        public void UnsubscribeJump(Action<bool, HandType> handler)
        {
            _jumpEvent -= handler;
        }


        public void SubscribeUse(Action<bool, HandType> handler)
        {
            _useEvent += handler;
        }
        
        public void UnsubscribeUse(Action<bool, HandType> handler)
        {
            _useEvent -= handler;
        }

        
        public void SubscribeGrab(Action<bool, HandType> handler)
        {
            _grabEvent += handler;
        }

        public void UnsubscribeGrab(Action<bool, HandType> handler)
        {
            _grabEvent -= handler;
        }

        
        public void SubscribeDrop(Action<bool, HandType> handler)
        {
            AddDropListener(handler);
        }

        public void UnsubscribeDrop(Action<bool, HandType> handler)
        {
            RemoveDropListener(handler);
        }

        private void AddDropListener(Delegate handler)
        {
            if (handler != null) _dropListeners.AddRange(handler.GetInvocationList());
        }

        private void RemoveDropListener(Delegate handler)
        {
            if (handler == null) return;
            var sequence = handler.GetInvocationList();
            // As with Delegate.Remove, remove only the last matching contiguous
            // sequence of invocation entries of the same delegate type. The
            // internal gesture listeners do not change public multicast semantics.
            var indices = new List<int>();
            for (int i = 0; i < _dropListeners.Count; i++)
                if (_dropListeners[i].GetType() == handler.GetType()) indices.Add(i);

            for (int start = indices.Count - sequence.Length; start >= 0; start--)
            {
                bool matches = true;
                for (int j = 0; j < sequence.Length; j++)
                    if (!_dropListeners[indices[start + j]].Equals(sequence[j]))
                    {
                        matches = false;
                        break;
                    }
                if (!matches) continue;
                for (int j = sequence.Length - 1; j >= 0; j--)
                    _dropListeners.RemoveAt(indices[start + j]);
                return;
            }
        }

        public void SubscribeToggleMenu(Action<bool, HandType> handler)
        {
            _toggleMenuEvent += handler;
        }

        public void UnsubscribeToggleMenu(Action<bool, HandType> handler)
        {
            _toggleMenuEvent -= handler;
        }
        

        public void SubscribeRun(Action<bool> handler)
        {
            _runEvent += handler;
        }

        public void UnsubscribeRun(Action<bool> handler)
        {
            _runEvent -= handler;
        }

        
        public void SubscribeToggleCrouch(Action<bool> handler)
        {
            _toggleCrouchEvent += handler;
        }

        public void UnsubscribeToggleCrouch(Action<bool> handler)
        {
            _toggleCrouchEvent -= handler;
        }

        
        public void SubscribeToggleProne(Action<bool> handler)
        {
            _toggleProneEvent += handler;
        }

        public void UnsubscribeToggleProne(Action<bool> handler)
        {
            _toggleProneEvent -= handler;
        }

        
        public void SubscribeReleaseMouse(Action<bool> handler)
        {
            _releaseMouseEvent += handler;
        }

        public void UnsubscribeReleaseMouse(Action<bool> handler)
        {
            _releaseMouseEvent -= handler;
        }

        public void SubscribeInputChangedEvent(Action<VRCInputMethod> handler)
        {
            _inputMethodChangedEvent += handler;
        }
        
        public void UnsubscribeInputChangedEvent(Action<VRCInputMethod> handler)
        {
            _inputMethodChangedEvent -= handler;
        }
        
        #endregion

        #region GetAxisData
        
        public Vector2 GetMovementAxes()
        {
            float x = GetMovementHorizontal();
            float y = GetMovementVertical();

            return new Vector2(x, y);
        }

        public Vector2 GetLookAxes()
        {
            float x = GetLookHorizontal();
            float y = GetLookVertical();

            return new Vector2(x, y);
        }

        public abstract float GetMovementHorizontal();

        public abstract float GetMovementVertical();

        public abstract float GetLookHorizontal();

        public abstract float GetLookVertical();

        public abstract float GetPickupRotateUpDown();

        public abstract float GetPickupRotateLeftRight();

        public abstract float GetPickupRotateCwCcw();

        public abstract float GetPickupManipulateDistance();

        #endregion
        
        
        public void SendJumpEvent(bool value, HandType handType)
        {
            _jumpEvent?.Invoke(value, handType);
        }
        
        public void SendUseEvent(bool value, HandType handType)
        {
            _useEvent?.Invoke(value, handType);
        }
        
        public void SendGrabEvent(bool value, HandType handType)
        {
            _grabEvent?.Invoke(value, handType);
        }
        
        internal void SubscribeDropGesture(Action<bool, HandType, ClientSimDropGesture> handler)
        {
            AddDropListener(handler);
        }

        internal void UnsubscribeDropGesture(Action<bool, HandType, ClientSimDropGesture> handler)
        {
            RemoveDropListener(handler);
        }

        public void SendDropEvent(bool value, HandType handType)
        {
            SendDropEvent(value, handType, default);
        }

        internal void SendDropEvent(bool value, HandType handType, ClientSimDropGesture gesture)
        {
            // Multicast invocation snapshots listeners before dispatch so
            // subscribing or removing within a callback affects only later sends.
            foreach (var listener in _dropListeners.ToArray())
            {
                if (listener is Action<bool, HandType> legacy) legacy(value, handType);
                else ((Action<bool, HandType, ClientSimDropGesture>)listener)(value, handType, gesture);
            }
        }
        
        public void SendToggleMenuEvent(bool value, HandType handType)
        {
            _toggleMenuEvent?.Invoke(value, handType);
        }
        
        public void SendRunEvent(bool value)
        {
            _runEvent?.Invoke(value);
        }
        
        public void SendToggleCrouchEvent(bool value)
        {
            _toggleCrouchEvent?.Invoke(value);
        }
        
        public void SendToggleProneEvent(bool value)
        {
            _toggleProneEvent?.Invoke(value);
        }
        
        public void SendReleaseMouseEvent(bool value)
        {
            _releaseMouseEvent?.Invoke(value);
        }
        
        public void SendInputMethodChangedEvent(VRCInputMethod value)
        {
            _inputMethodChangedEvent?.Invoke(value);
        }
    }

    // Explicit source/charge metadata travels with the drop event; synthetic and
    // non-mouse inputs retain their existing elapsed-hold calculation.
    internal readonly struct ClientSimDropGesture
    {
        internal readonly bool IsDesktopMouse;
        internal readonly float ChargeSeconds;
        internal readonly bool IsPhysicalMouseRelease;

        internal ClientSimDropGesture(float chargeSeconds, bool physicalMouseRelease = false)
        {
            IsDesktopMouse = true;
            ChargeSeconds = chargeSeconds;
            IsPhysicalMouseRelease = physicalMouseRelease;
        }
    }

}