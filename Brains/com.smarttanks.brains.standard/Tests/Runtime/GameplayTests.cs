using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Behavior;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmartTanks.Tests
{
    public class GameplayTests
    {
        private GameManager _game;
        private BehaviorGraph _idle; // null graph: the tank sits still

        [SetUp]
        public void SetUp()
        {
            foreach (GameManager existing in Object.FindObjectsByType<GameManager>(FindObjectsSortMode.None)) Object.DestroyImmediate(existing.gameObject);
            _idle = null;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            Bullet.ClearAll();
            if (_game != null) Object.Destroy(_game.gameObject);
        }

        private IEnumerator StartGame()
        {
            _game = new GameObject("TestGame").AddComponent<GameManager>();
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Start_CreatesTwoTanksWithDefaultBrains()
        {
            yield return StartGame();
            Assert.IsNotNull(_game.Tanks[0]);
            Assert.IsNotNull(_game.Tanks[1]);
            Assert.AreEqual("Human", _game.Tanks[0].Brain.name);
            Assert.AreEqual("Hunter", _game.Tanks[1].Brain.name);
            Assert.GreaterOrEqual(_game.AvailableBrains.Count, 5);
        }

        [UnityTest]
        public IEnumerator CycleBrain_SwapsDriverAndRebuildsTree()
        {
            yield return StartGame();
            BehaviorGraph before = _game.Tanks[1].Brain;
            _game.CycleBrain(1);
            Assert.AreNotSame(before, _game.Tanks[1].Brain);
        }

        [UnityTest]
        public IEnumerator Shell_TravelsDownTheLaneAndHitsTheEnemy()
        {
            yield return StartGame();
            Tank a = _game.Tanks[0], b = _game.Tanks[1];
            a.SetBrain(_idle); b.SetBrain(_idle);
            a.ResetTo(new Vector2(-8f, 4.5f), -90f);
            b.ResetTo(new Vector2(8f, 4.5f), 90f);
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(a.TryFire());
            yield return new WaitForSeconds(2.5f);
            Assert.AreEqual(1, a.Score);
            Assert.IsTrue(b.IsSpinning || b.Score == 0);
        }

        [UnityTest]
        public IEnumerator Shell_RicochetsOffTheWall()
        {
            yield return StartGame();
            Tank a = _game.Tanks[0];
            a.SetBrain(_idle); _game.Tanks[1].SetBrain(_idle);
            a.ResetTo(new Vector2(-8f, 4.5f), -30f); // up and to the right: the shell ricochets away from its own tank
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(a.TryFire());
            yield return new WaitForSeconds(0.2f);
            Assert.AreEqual(1, Bullet.Active.Count);
            Assert.AreEqual(1, Bullet.Active[0].Bounces);
            Assert.Less(Bullet.Active[0].Direction.y, 0f);
        }

        [UnityTest]
        public IEnumerator Tank_CannotDriveThroughWalls()
        {
            yield return StartGame();
            Tank a = _game.Tanks[0];
            a.SetBrain(null);
            a.ResetTo(new Vector2(-8f, 0f), 90f); // facing the left wall
            for (float t = 0f; t < 2f; t += Time.deltaTime)
            {
                a.Command.Throttle = 1f; // held by the test, standing in for a brain
                yield return null;
            }
            Assert.Greater(a.Position.x, -Arena.HalfWidth - 0.05f);
        }

        [UnityTest]
        public IEnumerator Hunter_FindsAndShootsAnIdleTank()
        {
            yield return StartGame();
            Tank hunter = _game.Tanks[0], target = _game.Tanks[1];
            hunter.SetBrain(_game.AvailableBrains.First(b => b.name == "Hunter"));
            target.SetBrain(_idle);
            Time.timeScale = 5f;
            float deadline = Time.time + 60f;
            while (hunter.Score < 1 && Time.time < deadline) yield return null;
            Assert.GreaterOrEqual(hunter.Score, 1, "hunter never hit a stationary tank within 60 simulated seconds");
        }

        [UnityTest]
        public IEnumerator EveryAiBrain_StaysInsideTheArena_AndNothingThrows()
        {
            yield return StartGame();
            var ai = _game.AvailableBrains.Where(b => b.name != "Human").ToList();
            Time.timeScale = 5f;
            foreach (BehaviorGraph left in ai)
            {
                foreach (BehaviorGraph right in ai)
                {
                    _game.ResetMatch();
                    _game.SetBrain(0, left);
                    _game.SetBrain(1, right);
                    float end = Time.time + 10f;
                    while (Time.time < end)
                    {
                        yield return null;
                        foreach (Tank t in _game.Tanks)
                            Assert.Less(Mathf.Max(Mathf.Abs(t.Position.x), Mathf.Abs(t.Position.y)), Arena.HalfWidth + 0.5f,
                                left.name + " vs " + right.name + ": tank left the arena");
                    }
                }
            }
        }

    }
}
