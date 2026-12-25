using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using MovementMode = MyUnityPackage.Controller.MovementModeSwitcher2D.MovementMode;

namespace MyUnityPackage.Controller.EditorTests
{
    /// <summary>
    /// Edit-mode tests for the 2D players around their lifecycle: calls made before Awake or Start, component or
    /// object disabled while moving.
    /// </summary>
    public class Player2DLifecycleTests : ControllerTestBase
    {
        // ---- PlayerController2D ----

        [Test]
        public void DirectPlayer_Disabled_StopsAndForgetsTheHeldKey()
        {
            GameObject go = Create("direct");
            var input = go.AddComponent<FakePlayerInput>();
            var player = go.AddComponent<PlayerController2D>();
            var body = go.GetComponent<Rigidbody2D>();
            Send(player, "Awake");
            Send(player, "OnEnable");

            input.Move(Vector2.right);
            input.StartSprint();
            Send(player, "FixedUpdate");
            Assert.Greater(body.linearVelocity.x, 0f);

            Send(player, "OnDisable");
            Assert.AreEqual(Vector2.zero, body.linearVelocity);

            // The key was released while nobody listened: the player must not leave on its own.
            Send(player, "OnEnable");
            Send(player, "FixedUpdate");
            Assert.AreEqual(Vector2.zero, body.linearVelocity);
            Assert.IsFalse(player.IsSprintingPublic);
        }

        // ---- ClickToMoveController2D ----

        [Test]
        public void ClickToMove_FrozenBeforeAwake_StaysFrozen()
        {
            var player = Create("click").AddComponent<ClickToMoveController2D>();

            player.SetMovementEnabled(false);
            Send(player, "Awake");

            Assert.IsFalse(player.MovementEnabled);
        }

        [Test]
        public void ClickToMove_ObjectDeactivatedOnItsWay_NoLongerWaitsForAnArrival()
        {
            GameObject go = Create("click");
            var player = go.AddComponent<ClickToMoveController2D>();
            Send(player, "Awake");
            Set(player, "hasActiveDestination", true);

            go.SetActive(false);
            Send(player, "OnDisable");

            Assert.IsFalse(Get<bool>(player, "hasActiveDestination"));
        }

        [Test]
        public void ClickToMove_ComponentDisabledOnItsWay_StillReportsTheArrival()
        {
            var player = Create("click").AddComponent<ClickToMoveController2D>();
            Send(player, "Awake");
            Set(player, "hasActiveDestination", true);

            // Only the component: the agent keeps walking to its destination.
            Send(player, "OnDisable");

            Assert.IsTrue(Get<bool>(player, "hasActiveDestination"));
        }

        // ---- MovementModeSwitcher2D ----

        [Test]
        public void Switcher_StartWithMovementDisabled_IsKeptAtStart()
        {
            MovementModeSwitcher2D switcher = CreateHybrid(MovementMode.Direct, startFrozen: true);
            AwakeAll(switcher);

            Send(switcher, "Start");

            Assert.IsFalse(switcher.MovementEnabled);
        }

        [Test]
        public void Switcher_FrozenBeforeStart_StaysFrozen_ThenCanBeReleased()
        {
            MovementModeSwitcher2D switcher = CreateHybrid(MovementMode.Direct);
            AwakeAll(switcher);

            switcher.SetMovementEnabled(false);
            Send(switcher, "Start");
            Assert.IsFalse(switcher.MovementEnabled);

            switcher.SetMovementEnabled(true);
            Assert.IsTrue(switcher.MovementEnabled);
        }

        [Test]
        public void Switcher_ModeSetBeforeStart_IsNotReplacedByTheInitialMode()
        {
            MovementModeSwitcher2D switcher = CreateHybrid(MovementMode.ClickToMove);
            AwakeAll(switcher);
            var refused = new List<MovementMode>();
            switcher.OnModeRefused += refused.Add;

            switcher.SetMode(MovementMode.Direct);
            Send(switcher, "Start");

            Assert.AreEqual(MovementMode.Direct, switcher.CurrentMode);
            Assert.IsEmpty(refused, "Start must not try the initial mode anymore");
        }

        [Test]
        public void Switcher_ModeSetBeforeAwake_IsAppliedOnceTheReferencesExist()
        {
            MovementModeSwitcher2D switcher = CreateHybrid(MovementMode.ClickToMove);
            var refused = new List<MovementMode>();
            var changed = new List<MovementMode>();
            switcher.OnModeRefused += refused.Add;
            switcher.OnModeChanged += changed.Add;

            switcher.SetMode(MovementMode.Direct);
            AwakeAll(switcher);
            Send(switcher, "Start");

            Assert.AreEqual(MovementMode.Direct, switcher.CurrentMode);
            Assert.IsEmpty(refused, "Start must not try the initial mode anymore");
            Assert.AreEqual(1, changed.Count, "one switch, one event");
            Assert.IsFalse(switcher.GetComponent<NavMeshAgent>().enabled, "a live agent would fight the Rigidbody2D");
        }

        [Test]
        public void Switcher_ClickToMoveSetBeforeAwake_ReplacesTheInitialMode()
        {
            MovementModeSwitcher2D switcher = CreateHybrid(MovementMode.Direct);
            var refused = new List<MovementMode>();

            switcher.SetMode(MovementMode.ClickToMove);
            AwakeAll(switcher);
            switcher.OnModeRefused += refused.Add;
            Send(switcher, "Start");

            // No NavMesh in this scene: the refusal shows that Start tried the requested mode.
            CollectionAssert.AreEqual(new[] { MovementMode.ClickToMove }, refused);
        }

        [Test]
        public void Switcher_FrozenBeforeAwake_StaysFrozen()
        {
            // The controller fields are empty: resolved on the GameObject, as their tooltip says.
            MovementModeSwitcher2D switcher = CreateHybrid(MovementMode.Direct);

            switcher.SetMovementEnabled(false);
            AwakeAll(switcher);
            Send(switcher, "Start");

            Assert.IsFalse(switcher.MovementEnabled);
        }

        private MovementModeSwitcher2D CreateHybrid(MovementMode initialMode, bool startFrozen = false)
        {
            GameObject go = Create("hybrid");
            go.AddComponent<FakePlayerInput>();
            var click = go.AddComponent<ClickToMoveController2D>();
            go.AddComponent<PlayerController2D>();
            var switcher = go.AddComponent<MovementModeSwitcher2D>();
            Set(click, "startWithMovementDisabled", startFrozen);
            Set(switcher, "initialMode", initialMode);
            return switcher;
        }

        private static void AwakeAll(MovementModeSwitcher2D switcher)
        {
            Send(switcher.GetComponent<ClickToMoveController2D>(), "Awake");
            Send(switcher.GetComponent<PlayerController2D>(), "Awake");
            Send(switcher, "Awake");
        }
    }
}
