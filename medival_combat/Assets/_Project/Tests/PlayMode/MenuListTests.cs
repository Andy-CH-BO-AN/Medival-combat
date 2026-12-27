using System.Collections;
using System.Collections.Generic;
using MedievalCombat.App;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace MedievalCombat.Tests
{
    /// <summary>The menus' lists: moving, choosing, switching and holding a key down.</summary>
    public class MenuListTests
    {
        private static readonly Vector2Int Up = new Vector2Int(0, -1), Down = new Vector2Int(0, 1), Left = new Vector2Int(-1, 0), Right = new Vector2Int(1, 0);

        [Test]
        public void UpAndDown_GoRoundTheEnds_AndEnterDoesTheRow()
        {
            var did = new List<string>();
            MenuList list = new MenuList().Add(MenuRow.Do("a", () => did.Add("a"))).Add(MenuRow.Do("b", () => did.Add("b"))).Add(MenuRow.Do("c", () => did.Add("c")));
            list.Move(Up);
            Assert.That(list.Selected, Is.EqualTo(2));
            list.Confirm();
            list.Move(Down);
            list.Confirm();
            list.Move(Right); // nothing to choose
            Assert.That(list.Selected, Is.Zero);
            Assert.That(did, Is.EqualTo(new[] { "c", "a" }));
        }

        [Test]
        public void LeftAndRight_ChangeTheChoice_AndEnterTakesTheNext()
        {
            int choice = 5;
            bool on = true;
            MenuList list = new MenuList()
                .Add(MenuRow.Choose("x", () => choice.ToString(), way => choice += way))
                .Add(MenuRow.Switch("y", () => on, value => on = value));
            list.Move(Right);
            list.Move(Right);
            list.Move(Left);
            Assert.That(choice, Is.EqualTo(6));
            list.Confirm();
            Assert.That(list.Rows[0].Value(), Is.EqualTo("7"));

            list.Move(Down);
            list.Move(Left);
            Assert.That(on, Is.False);
            Assert.That(list.Rows[1].Value(), Is.EqualTo("關"));
            list.Move(Left);
            Assert.That(on, Is.False, "left is off, however often");
            list.Confirm();
            Assert.That(on, Is.True);
            Assert.That(choice, Is.EqualTo(7), "the other row is left alone");
        }

        [Test]
        public void TheFightsCues_AreChosenRoundAndRound()
        {
            CueStyle was = CueSettings.Style;
            try
            {
                CueSettings.Style = CueStyle.Body;
                CueSettings.Step(-1);
                Assert.That(CueSettings.Style, Is.EqualTo(CueStyle.Words), "back from the first is the last");
                CueSettings.Step(1);
                Assert.That(CueSettings.Style, Is.EqualTo(CueStyle.Body));
            }
            finally
            {
                CueSettings.Style = was;
            }
        }

        [Test]
        public void AGrid_IsWalkedInBothWays()
        {
            var grid = new MenuList(3);
            for (int i = 0; i < 8; i++) // two full lines and one of two
            {
                grid.Add(MenuRow.Do(i.ToString(), () => { }));
            }

            grid.Move(Right);
            grid.Move(Down);
            Assert.That(grid.Selected, Is.EqualTo(4));
            grid.Move(Right);
            grid.Move(Down);
            Assert.That(grid.Selected, Is.EqualTo(7), "the last line is short: its end");
            grid.Move(Down);
            Assert.That(grid.Selected, Is.EqualTo(1), "round to the top");
            grid.Move(Up);
            Assert.That(grid.Selected, Is.EqualTo(7), "and round to the bottom");
            grid.Move(Right);
            Assert.That(grid.Selected, Is.Zero);
        }

        [UnityTest]
        public IEnumerator LeavingWithAPrice_IsAskedOnceMore()
        {
            var menu = new GameObject("Menu").AddComponent<PauseMenu>();
            try
            {
                int left = 0;
                menu.LeaveBy("leave", () => left++, studio: false, () => "a price");
                GamePause.Pause();
                yield return null; // it builds its list
                menu.List.Move(Up); // the last row leaves
                menu.List.Confirm();
                Assert.That(left, Is.Zero, "he is told first");
                menu.List.Move(Up);
                menu.List.Confirm();
                Assert.That(left, Is.EqualTo(1), "and goes if he still wants to");
            }
            finally
            {
                GamePause.Reset();
                Object.Destroy(menu.gameObject);
            }
        }

        [Test]
        public void AHeldDirection_StepsAtOnce_ThenRepeats()
        {
            var input = new MenuInput();
            int steps = 0;
            for (int frame = 0; frame <= 60; frame++) // one second
            {
                input.Repeat(Down, frame / 60f);
                steps += input.Step.y;
                if (frame == 0)
                {
                    Assert.That(input.Step, Is.EqualTo(Down));
                }
                else if (frame < 20)
                {
                    Assert.That(input.Step, Is.EqualTo(Vector2Int.zero), "a tap is one step");
                }
            }

            Assert.That(steps, Is.InRange(5, 9));
            Assert.That(input.IsRepeat || input.Step == Vector2Int.zero, Is.True);
            input.Repeat(Vector2Int.zero, 1.1f);
            input.Repeat(Down, 1.12f);
            Assert.That((input.Step, input.IsRepeat), Is.EqualTo((Down, false)), "pressed again");
        }

        [Test]
        public void ADirectionHeldAsTheMenuOpens_DoesNothing_UntilLetGo()
        {
            var input = new MenuInput();
            input.Reset(); // he was walking
            for (int frame = 0; frame < 120; frame++)
            {
                input.Repeat(Up, frame / 60f);
                Assert.That(input.Step, Is.EqualTo(Vector2Int.zero));
            }

            input.Repeat(Vector2Int.zero, 2f);
            input.Repeat(Up, 2.1f);
            Assert.That(input.Step, Is.EqualTo(Up));
        }
    }
}
