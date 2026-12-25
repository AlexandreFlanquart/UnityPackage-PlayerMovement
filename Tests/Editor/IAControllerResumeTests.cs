using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

namespace MyUnityPackage.Controller.EditorTests
{
    /// <summary>Edit-mode tests for the patrol when it is re-enabled, the random hop length, and the cone's facing.</summary>
    public class IAControllerResumeTests : ControllerTestBase
    {
        private IAController2D _patrol;

        [SetUp]
        public void CreatePatrol()
        {
            _patrol = Create("patrol").AddComponent<IAController2D>();
            Set(_patrol, "nextPointMode", IAController.NextPointMode.Path);
            Set(_patrol, "points", new[] { Create("a").transform, Create("b").transform, Create("c").transform });
            Send(_patrol, "Awake");
            Send(_patrol, "OnEnable");
            Assert.AreEqual(0, NextWaypoint());
        }

        [Test]
        public void ReenabledOnItsWay_HeadsToTheSameWaypoint_ThenGoesOn()
        {
            Send(_patrol, "OnEnable");

            Assert.AreEqual(0, NextWaypoint());
            Assert.AreEqual(1, NextWaypoint());
        }

        [Test]
        public void ReenabledWhileWaitingAtAWaypoint_HeadsToTheNextOne()
        {
            Set(_patrol, "_waiting", true);

            Send(_patrol, "OnEnable");

            Assert.AreEqual(1, NextWaypoint());
        }

        [Test]
        public void RandomHop_IsNeverShorterThanTheMinimum()
        {
            Vector2 tooShort = new Vector2(0f, 0.2f);
            Vector2 longEnough = new Vector2(3f, 0f);

            Assert.AreEqual(1f, IAController.AtLeast(tooShort, 1f).magnitude, 1e-5f);
            Assert.AreEqual(longEnough, IAController.AtLeast(longEnough, 1f));
        }

        [Test]
        public void VisionCone_GazeReleased_FacesTheAgentHeadingAgain()
        {
            GameObject go = Create("cone");
            go.AddComponent<MeshFilter>();
            var cone = go.AddComponent<VisionCone2D>();
            Set(cone, "agent", _patrol.GetComponent<NavMeshAgent>());
            Send(cone, "UpdateFacing");
            Vector2 heading = Get<Vector2>(cone, "_facing");

            Set(cone, "gaze", Vector2.up);
            Send(cone, "UpdateFacing");
            Assert.AreEqual(Vector2.up, Get<Vector2>(cone, "_facing"));

            Set(cone, "gaze", Vector2.zero);
            Send(cone, "UpdateFacing");
            Assert.AreEqual(heading, Get<Vector2>(cone, "_facing"));
        }

        private int NextWaypoint()
        {
            // No NavMesh in edit mode: only the chosen waypoint is under test, not the move.
            LogAssert.Expect(LogType.Error, new Regex("SetDestination"));
            Send(_patrol, "PickPathPoint");
            return Get<int>(_patrol, "_index");
        }
    }
}
