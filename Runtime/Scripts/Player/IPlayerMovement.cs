using System;
using UnityEngine;

namespace MyUnityPackage.Controller
{
    public interface IPlayerMovement
    {
        // Jump events
        public event Action OnJumpPressed;
        public event Action OnJumpReleased;

        // Movement input (WASD / left stick)
        public event Action<Vector2> OnMoveEvent;

        // Look input (mouse delta / right stick)
        public event Action<Vector2> OnLookEvent;

        // Crouch events
        public event Action OnCrouchStarted;
        public event Action OnCrouchCanceled;

        // Sprint events
        public event Action OnSprintStarted;
        public event Action OnSprintCanceled;

        // Click event (for click-to-move systems)
        public event Action<Vector2> OnClickPressed;

        /// <summary>
        /// Raised every frame while the click/touch that raised <see cref="OnClickPressed"/> stays down, with the
        /// current screen position (hold-to-move). Optional: the default implementation never raises it, so
        /// existing inputs keep compiling and simply do not support holding.
        /// </summary>
        public event Action<Vector2> OnClickHeld { add { } remove { } }
    }

}
