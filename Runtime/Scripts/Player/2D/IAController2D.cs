using UnityEngine;
using UnityEngine.AI;

namespace MyUnityPackage.Controller
{
    /// <summary>
    /// 2D patrol AI on a <see cref="NavMeshAgent"/> (configured for 2D: no rotation, no up-axis update):
    /// walks to random NavMesh points in the XY plane or through a waypoint path, waits at each target, and unsticks
    /// itself when avoidance deadlocks it (shared logic in <see cref="IAController"/>). For creatures that must ignore
    /// the NavMesh (flying, floating), use <see cref="WaypointMover2D"/> or <see cref="SplineMover2D"/> instead.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class IAController2D : IAController
    {
        [Tooltip("Optional collider restricting random patrol points. Assign a scene collider on the placed instance — a prefab asset cannot reference scene objects. Candidates are generated within the random radius around the agent, then rejected if outside this zone.")]
        [SerializeField] private Collider2D patrolZone;

        /// <inheritdoc />
        protected override void ConfigureAgent(NavMeshAgent agent)
        {
            // 2D-friendly agent setup (often not exposed in Inspector)
            agent.updateRotation = false;
            agent.updateUpAxis = false;
            agent.angularSpeed = 0f;
        }

        /// <inheritdoc />
        protected override Vector3 RandomCandidate(Vector3 origin, Vector2 offset) =>
            new Vector3(origin.x + offset.x, origin.y + offset.y, origin.z);

        /// <inheritdoc />
        protected override bool IsInPatrolZone(Vector3 point) =>
            patrolZone == null || patrolZone.OverlapPoint((Vector2)point);
    }
}
