using UnityEngine;
using UnityEngine.AI;

namespace MyUnityPackage.Controller
{
    /// <summary>
    /// 3D patrol AI on a <see cref="NavMeshAgent"/>: walks to random NavMesh points on the ground (XZ plane) or through
    /// a waypoint path, turning toward where it goes, waits at each target, and unsticks itself when avoidance
    /// deadlocks it (shared logic in <see cref="IAController"/>). Bake a NavMeshSurface for the agent's type first.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class IAController3D : IAController
    {
        // Distance under which the closest point of the zone counts as the point itself (inside the collider).
        private const float ZoneInsideEpsilonSqr = 0.0001f;

        [Tooltip("Optional collider restricting random patrol points (a Box, Sphere, Capsule or convex Mesh collider, " +
                 "typically a trigger). Assign a scene collider on the placed instance — a prefab asset cannot reference " +
                 "scene objects. Candidates are rejected if outside this volume.")]
        [SerializeField] private Collider patrolZone;

        /// <inheritdoc />
        protected override void ConfigureAgent(NavMeshAgent agent)
        {
            // The agent steers its own rotation toward its velocity (the 2D variant turns this off).
            agent.updateRotation = true;
            agent.updateUpAxis = true;
        }

        /// <inheritdoc />
        protected override Vector3 RandomCandidate(Vector3 origin, Vector2 offset) =>
            new Vector3(origin.x + offset.x, origin.y, origin.z + offset.y);

        /// <inheritdoc />
        protected override bool IsInPatrolZone(Vector3 point) =>
            patrolZone == null || (patrolZone.ClosestPoint(point) - point).sqrMagnitude <= ZoneInsideEpsilonSqr;
    }
}
