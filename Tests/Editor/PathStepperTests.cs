using NUnit.Framework;

namespace MyUnityPackage.Controller.EditorTests
{
    /// <summary>
    /// Edit-mode tests for <see cref="PathStepper"/>, the pure stepping rules of the NavMesh-free
    /// movers (waypoint index for <see cref="WaypointMover2D"/>, arc distance for <see cref="SplineMover2D"/>).
    /// </summary>
    public class PathStepperTests
    {
        private static void AssertIndexSequence(int pointCount, PathFollowMode mode, params int[] expected)
        {
            int dir = 1;
            int index = -1;
            foreach (int e in expected)
            {
                index = PathStepper.NextIndex(index, pointCount, mode, ref dir);
                Assert.AreEqual(e, index);
            }
        }

        [Test]
        public void EmptyPath_ReturnsMinusOne()
        {
            int dir = 1;
            Assert.AreEqual(-1, PathStepper.NextIndex(-1, 0, PathFollowMode.Loop, ref dir));
            Assert.AreEqual(-1, PathStepper.NextIndex(0, 0, PathFollowMode.Once, ref dir));
        }

        [Test]
        public void Loop_WrapsAround() => AssertIndexSequence(3, PathFollowMode.Loop, 0, 1, 2, 0, 1);

        [Test]
        public void PingPong_BouncesOnBothEnds() => AssertIndexSequence(3, PathFollowMode.PingPong, 0, 1, 2, 1, 0, 1, 2);

        [Test]
        public void Once_EndsAfterLastPoint() => AssertIndexSequence(3, PathFollowMode.Once, 0, 1, 2, -1);

        [Test]
        public void SinglePoint_StaysOrCompletes()
        {
            AssertIndexSequence(1, PathFollowMode.Loop, 0, 0, 0);
            AssertIndexSequence(1, PathFollowMode.PingPong, 0, 0, 0);
            AssertIndexSequence(1, PathFollowMode.Once, 0, -1);
        }

        [Test]
        public void OutOfRangeIndex_RestartsAtZero()
        {
            int dir = 1;
            Assert.AreEqual(0, PathStepper.NextIndex(7, 3, PathFollowMode.Loop, ref dir));
        }

        private static int NextValid(bool[] valid, int from, PathFollowMode mode, ref int dir) =>
            PathStepper.NextValidIndex(from, valid.Length, mode, ref dir, i => valid[i]);

        [Test]
        public void Valid_PingPong_TrailingNull_DoesNotStopTwice()
        {
            bool[] valid = { true, true, false };
            int dir = 1;
            Assert.AreEqual(0, NextValid(valid, 1, PathFollowMode.PingPong, ref dir));
            Assert.AreEqual(-1, dir);
        }

        [Test]
        public void Valid_PingPong_LeadingNull_DoesNotStopTwice()
        {
            bool[] valid = { false, true, true };
            int dir = -1;
            Assert.AreEqual(2, NextValid(valid, 1, PathFollowMode.PingPong, ref dir));
        }

        [Test]
        public void Valid_PingPong_ManyTrailingNulls_DoesNotEndThePath()
        {
            bool[] valid = { true, true, false, false, false };
            int dir = 1;
            Assert.AreEqual(0, NextValid(valid, 1, PathFollowMode.PingPong, ref dir));
        }

        [Test]
        public void Valid_PingPong_Sequence_SkipsNulls()
        {
            bool[] valid = { true, false, true, false };
            int dir = 1;
            int index = -1;
            foreach (int expected in new[] { 0, 2, 0, 2 })
            {
                index = NextValid(valid, index, PathFollowMode.PingPong, ref dir);
                Assert.AreEqual(expected, index);
            }
        }

        [Test]
        public void Valid_SingleValidPoint_StaysOnIt()
        {
            bool[] valid = { true, false };
            int dir = 1;
            Assert.AreEqual(0, NextValid(valid, 0, PathFollowMode.Loop, ref dir));
            dir = 1;
            Assert.AreEqual(0, NextValid(valid, 0, PathFollowMode.PingPong, ref dir));
        }

        [Test]
        public void Valid_Once_TrailingNull_Ends()
        {
            bool[] valid = { true, true, false };
            int dir = 1;
            Assert.AreEqual(-1, NextValid(valid, 1, PathFollowMode.Once, ref dir));
        }

        [Test]
        public void Valid_NoValidPoint_ReturnsMinusOne()
        {
            bool[] valid = { false, false };
            int dir = 1;
            Assert.AreEqual(-1, NextValid(valid, -1, PathFollowMode.Loop, ref dir));
        }

        [Test]
        public void Distance_ClosedLoop_WrapsSeamlessly()
        {
            float distance = 9f;
            int dir = 1;
            var evt = PathStepper.AdvanceDistance(ref distance, ref dir, 3f, 10f, PathFollowMode.Loop, closed: true);
            Assert.AreEqual(PathStepper.DistanceEvent.Wrapped, evt);
            Assert.AreEqual(2f, distance, 1e-4f);
        }

        [Test]
        public void Distance_OpenLoop_ClampsOnEnd()
        {
            float distance = 9f;
            int dir = 1;
            var evt = PathStepper.AdvanceDistance(ref distance, ref dir, 3f, 10f, PathFollowMode.Loop, closed: false);
            Assert.AreEqual(PathStepper.DistanceEvent.ReachedEnd, evt);
            Assert.AreEqual(10f, distance);
        }

        [Test]
        public void Distance_PingPong_ReversesOnBothEnds()
        {
            float distance = 9f;
            int dir = 1;
            Assert.AreEqual(PathStepper.DistanceEvent.ReachedEnd, PathStepper.AdvanceDistance(ref distance, ref dir, 3f, 10f, PathFollowMode.PingPong, false));
            Assert.AreEqual(10f, distance);
            Assert.AreEqual(-1, dir);

            Assert.AreEqual(PathStepper.DistanceEvent.None, PathStepper.AdvanceDistance(ref distance, ref dir, 4f, 10f, PathFollowMode.PingPong, false));
            Assert.AreEqual(6f, distance, 1e-4f);

            Assert.AreEqual(PathStepper.DistanceEvent.ReachedEnd, PathStepper.AdvanceDistance(ref distance, ref dir, 7f, 10f, PathFollowMode.PingPong, false));
            Assert.AreEqual(0f, distance);
            Assert.AreEqual(1, dir);
        }

        [Test]
        public void Distance_Once_CompletesOnEnd()
        {
            float distance = 8f;
            int dir = 1;
            Assert.AreEqual(PathStepper.DistanceEvent.Completed, PathStepper.AdvanceDistance(ref distance, ref dir, 5f, 10f, PathFollowMode.Once, closed: true));
            Assert.AreEqual(10f, distance);
        }

        [Test]
        public void Distance_ZeroLength_DoesNotDivide()
        {
            float distance = 0f;
            int dir = 1;
            Assert.AreEqual(PathStepper.DistanceEvent.ReachedEnd, PathStepper.AdvanceDistance(ref distance, ref dir, 1f, 0f, PathFollowMode.Loop, false));
            Assert.AreEqual(PathStepper.DistanceEvent.Completed, PathStepper.AdvanceDistance(ref distance, ref dir, 1f, 0f, PathFollowMode.Once, false));
        }
    }
}
