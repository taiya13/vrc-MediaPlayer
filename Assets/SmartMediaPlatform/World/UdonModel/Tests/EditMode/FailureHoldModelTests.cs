using NUnit.Framework;
using SmartMediaPlatform.World.UdonModel;

namespace SmartMediaPlatform.World.UdonModel.Tests
{
    /// <summary><see cref="FailureHoldModel"/> —— 失敗した曲を飛ばさずに待つ。</summary>
    public class FailureHoldModelTests
    {
        static readonly FailureHoldModel Model = new FailureHoldModel();

        [Test]
        public void 長さが分かるカタログの曲だけ待つ()
        {
            Assert.IsTrue(Model.ShouldHold(true, false, 3, 200));
            Assert.IsFalse(Model.ShouldHold(false, false, 3, 200));
            Assert.IsFalse(Model.ShouldHold(true, true, -1, 200));
            Assert.IsFalse(Model.ShouldHold(true, false, -1, 200));
            Assert.IsFalse(Model.ShouldHold(true, false, 3, 0));
        }

        [Test]
        public void 一時停止の間は数えない()
        {
            float elapsed = Model.Advance(0f, 1f, true);
            Assert.AreEqual(1f, elapsed, 0.0001f);
            elapsed = Model.Advance(elapsed, 5f, false);
            Assert.AreEqual(1f, elapsed, 0.0001f);
            elapsed = Model.Advance(elapsed, -3f, true);
            Assert.AreEqual(1f, elapsed, 0.0001f);
        }

        [Test]
        public void 曲の長さに届いたら終わり()
        {
            Assert.IsFalse(Model.IsOver(199.9f, 200));
            Assert.IsTrue(Model.IsOver(200f, 200));
        }
    }
}
