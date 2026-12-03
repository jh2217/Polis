using NUnit.Framework;
using Polis.Unity.Clock;
using UnityEngine;

namespace Polis.Unity.Tests.Clock
{
    public class GameClockTests
    {
        private GameObject _go;
        private GameClock _clock;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("GameClock");
            _clock = _go.AddComponent<GameClock>();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_go);

        [Test]
        public void Hold_StopsTheClock_AndReleaseStartsItAgain()
        {
            Assert.IsFalse(_clock.Paused);

            _clock.Hold();
            Assert.IsTrue(_clock.Paused);

            _clock.Release();
            Assert.IsFalse(_clock.Paused);
        }

        [Test]
        public void Release_LeavesAClockThePlayerPausedPaused()
        {
            _clock.Paused = true;

            _clock.Hold();
            _clock.Release();

            Assert.IsTrue(_clock.Paused);
        }

        [Test]
        public void Holds_AddUp_SoTwoToolsNeedBothToRelease()
        {
            _clock.Hold();
            _clock.Hold();

            _clock.Release();
            Assert.IsTrue(_clock.Paused, "one tool still holds it");
            _clock.Release();
            Assert.IsFalse(_clock.Paused);
        }

        [Test]
        public void Release_WithNoHold_DoesNotLetALaterHoldBeUndoneEarly()
        {
            _clock.Release();

            _clock.Hold();
            Assert.IsTrue(_clock.Paused);
        }
    }
}
