using NUnit.Framework;
using UnityEngine;

namespace MyUnityPackage.Controller.EditorTests
{
    /// <summary>Edit-mode tests for the 3D <see cref="PlayerController"/>: sprint, jump, look.</summary>
    public class PlayerController3DTests : ControllerTestBase
    {
        private const int DefaultLayerMask = 1;
        private const int SettleFrames = 60;

        private PlayerController _player;
        private FakePlayerInput _input;
        private PlayerState _state;

        [Test]
        public void Sprint_HeldWhileRunning_ReachesTheSprintState_AndEndsOnRelease()
        {
            CreatePlayer(Quaternion.identity);
            CreateGround();
            _player.movingThreshold = -1f; // the CharacterController does not advance in edit mode: count it as moving

            _input.Move(Vector2.up);
            _input.StartSprint();
            Send(_player, "Update");
            Assert.AreEqual(EPlayerState.Sprint, _state.GetPlayerState());

            _input.CancelSprint();
            Send(_player, "Update");
            Assert.AreEqual(EPlayerState.Run, _state.GetPlayerState());
        }

        [Test]
        public void Jump_TakesOffInTheJumpState_NotInFall()
        {
            CreatePlayer(Quaternion.identity);
            CreateGround();
            for (int i = 0; i < SettleFrames; i++) Send(_player, "Update"); // at rest on the ground, no vertical speed left

            _input.Jump();
            Send(_player, "Update");

            Assert.AreEqual(EPlayerState.Jump, _state.GetPlayerState());
            Assert.IsFalse(Get<bool>(_player, "isGrounded"), "ground drag and run speed would cut a sprint at takeoff");
        }

        [Test]
        public void Jump_PressedWhileDisabled_IsIgnored()
        {
            CreatePlayer(Quaternion.identity);

            _player.enabled = false;
            _input.Jump();

            Assert.AreEqual(0f, Get<float>(_player, "verticalVelocity"));
        }

        [Test]
        public void Jump_PressedTwiceBeforeTheNextFrame_DoesNotStack()
        {
            CreatePlayer(Quaternion.identity);

            _input.Jump();
            float single = Get<float>(_player, "verticalVelocity");
            _input.Jump();

            Assert.AreEqual(single, Get<float>(_player, "verticalVelocity"));
        }

        [Test]
        public void Look_StartsFromThePlacedRotation()
        {
            CreatePlayer(Quaternion.Euler(0f, 90f, 0f));

            _input.Look(new Vector2(10f, 0f)); // default sensitivity 0.1: one degree

            Assert.AreEqual(91f, _player.transform.eulerAngles.y, 0.01f);
        }

        [Test]
        public void Animation_KeepsTheAnimatorAssignedInTheInspector()
        {
            CreatePlayer(Quaternion.identity);
            GameObject visual = Create("Visual");
            visual.transform.SetParent(_player.transform);
            Animator assigned = visual.AddComponent<Animator>();

            PlayerAnimation animation = _player.GetComponent<PlayerAnimation>();
            Set(animation, "animator", assigned);
            Send(animation, "Awake");

            Assert.AreSame(assigned, Get<Animator>(animation, "animator"));
        }

        private void CreatePlayer(Quaternion rotation)
        {
            GameObject go = Create("player");
            go.transform.rotation = rotation;
            go.AddComponent<CharacterController>().center = Vector3.up;
            _input = go.AddComponent<FakePlayerInput>();
            _player = go.AddComponent<PlayerController>();
            _state = go.GetComponent<PlayerState>();

            Camera camera = Create("camera").AddComponent<Camera>();
            camera.enabled = false;
            Set(_player, "playerCamera", camera);
            Set(_player, "groundLayer", (LayerMask)DefaultLayerMask);
            Send(_player, "Awake");
        }

        private void CreateGround()
        {
            BoxCollider ground = Create("ground").AddComponent<BoxCollider>();
            ground.transform.position = Vector3.down * 0.5f;
            ground.size = new Vector3(200f, 1f, 200f);
            Physics.SyncTransforms();
        }
    }
}
