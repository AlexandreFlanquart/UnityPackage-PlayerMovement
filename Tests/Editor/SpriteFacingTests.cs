using NUnit.Framework;
using UnityEngine;

namespace MyUnityPackage.Controller.EditorTests
{
    /// <summary>Edit-mode tests for the FlipX hysteresis and teleport rules of <see cref="SpriteFacing2D"/>.</summary>
    public class SpriteFacingTests
    {
        private const float Threshold = 0.25f;

        [Test]
        public void ClearHorizontalHeading_SetsFacing()
        {
            Assert.IsTrue(SpriteFacing2D.ResolveFacingRight(false, 0.9f, Threshold));
            Assert.IsFalse(SpriteFacing2D.ResolveFacingRight(true, -0.9f, Threshold));
        }

        [Test]
        public void NearVerticalHeading_KeepsCurrentFacing()
        {
            Assert.IsTrue(SpriteFacing2D.ResolveFacingRight(true, -0.2f, Threshold));
            Assert.IsFalse(SpriteFacing2D.ResolveFacingRight(false, 0.2f, Threshold));
            Assert.IsTrue(SpriteFacing2D.ResolveFacingRight(true, 0f, Threshold));
        }

        [Test]
        public void ExactThreshold_DoesNotFlip()
        {
            Assert.IsFalse(SpriteFacing2D.ResolveFacingRight(false, Threshold, Threshold));
            Assert.IsTrue(SpriteFacing2D.ResolveFacingRight(true, -Threshold, Threshold));
        }

        [Test]
        public void Teleport_OnlyAboveDistance()
        {
            Assert.IsFalse(SpriteFacing2D.IsTeleport(new Vector2(0.06f, 0f), 1f));
            Assert.IsFalse(SpriteFacing2D.IsTeleport(new Vector2(1f, 0f), 1f));
            Assert.IsTrue(SpriteFacing2D.IsTeleport(new Vector2(3f, 4f), 1f));
        }
    }
}
