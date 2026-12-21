using FlyZone.Hangar.Cameras;
using NUnit.Framework;

namespace FlyZone.Tests.EditMode
{
    public class HangarStateTests
    {
        [Test]
        public void Select_Switch_And_Back()
        {
            var state = new HangarState(3, true);
            Assert.That(state.Stand, Is.Null);
            Assert.That(state.Back(false), Is.False);
            Assert.That(state.Select(1, false), Is.True);
            Assert.That(state.Stand, Is.EqualTo(1));
            Assert.That(state.Select(1, false), Is.False);
            Assert.That(state.Select(2, false), Is.True);
            Assert.That(state.Stand, Is.EqualTo(2));
            Assert.That(state.Back(false), Is.True);
            Assert.That(state.Stand, Is.Null);
        }

        [Test]
        public void Arrows_EnterFromEitherEnd_AndWrap()
        {
            var state = new HangarState(3, true);
            state.Next(false);
            Assert.That(state.Stand, Is.Zero);
            state.Previous(false);
            Assert.That(state.Stand, Is.EqualTo(2));
            state.Next(false);
            Assert.That(state.Stand, Is.Zero);
            state.Back(false);
            state.Previous(false);
            Assert.That(state.Stand, Is.EqualTo(2));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void BlendPolicy_AppliesToAllCommands(bool ignore)
        {
            var state = new HangarState(4, ignore);
            state.Select(1, false);
            Assert.That(state.Select(2, true), Is.EqualTo(!ignore));
            Assert.That(state.Stand, Is.EqualTo(ignore ? 1 : 2));
            Assert.That(state.Next(true), Is.EqualTo(!ignore));
            Assert.That(state.Stand, Is.EqualTo(ignore ? 1 : 3));
            Assert.That(state.Previous(true), Is.EqualTo(!ignore));
            Assert.That(state.Stand, Is.EqualTo(ignore ? 1 : 2));
            Assert.That(state.Back(true), Is.EqualTo(!ignore));
            Assert.That(state.Stand, Is.EqualTo(ignore ? (int?)1 : null));
            Assert.That(state.Select(0, false), Is.True);
        }
    }
}
