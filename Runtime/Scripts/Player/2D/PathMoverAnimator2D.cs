using MyUnityPackage.Toolkit;
using UnityEngine;

namespace MyUnityPackage.Controller
{
    /// <summary>
    /// Drives a directional 2D Animator (MoveX/MoveY/Speed, see <see cref="DirectionalAnimator2D"/>) from
    /// a NavMesh-free <see cref="PathMover2D"/> (<see cref="WaypointMover2D"/>, <see cref="SplineMover2D"/>):
    /// a character with 4/8-direction clips walking a path. Same role as <see cref="IAAnimator2D"/> for a
    /// NavMeshAgent. Can sit on the prefab root next to the mover. For single-clip art use
    /// <see cref="SpriteFacing2D"/> instead.
    /// </summary>
    [AddComponentMenu("Controller/2D/Path Mover Animator 2D")]
    // After the movers (default order 0): Update must read the Velocity of the current frame.
    [DefaultExecutionOrder(1)]
    public sealed class PathMoverAnimator2D : DirectionalAnimator2D
    {
        private PathMover2D _mover;

        protected override void Awake()
        {
            base.Awake();

            // Parents first (mover on the prefab root), then children (this component above the mover).
            _mover = GetComponentInParent<PathMover2D>();
            if (_mover == null)
                _mover = GetComponentInChildren<PathMover2D>();
            if (_mover == null)
                MUPLogger.Warning($"PathMoverAnimator2D on {name} found no PathMover2D on itself, its parents or children; the Animator stays idle.", this);
        }

        // Zero while the mover waits or is frozen: the base keeps the last facing, Speed drops to 0 (Idle).
        protected override Vector2 ReadVelocity() => _mover ? _mover.Velocity : Vector2.zero;
    }
}
