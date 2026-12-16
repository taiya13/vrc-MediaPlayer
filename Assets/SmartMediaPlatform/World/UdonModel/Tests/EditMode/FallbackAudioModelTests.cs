using NUnit.Framework;
using SmartMediaPlatform.World.UdonModel;

namespace SmartMediaPlatform.World.UdonModel.Tests
{
    /// <summary><see cref="FallbackAudioModel"/> —— 動画が再生できない人の手元だけ BGM。</summary>
    public class FallbackAudioModelTests
    {
        static readonly FallbackAudioModel Model = new FallbackAudioModel();

        [Test]
        public void 再生中に失敗したらBGMになる()
        {
            Assert.IsTrue(Model.ShouldBeActive(false, true, true, true, true, false));
        }

        [Test]
        public void 音源が無ければ何もしない()
        {
            Assert.IsFalse(Model.ShouldBeActive(false, false, true, true, true, false));
            Assert.IsFalse(Model.ShouldBeActive(true, false, true, true, true, false));
        }

        [Test]
        public void 一時停止中の失敗ではBGMにしない()
        {
            Assert.IsFalse(Model.ShouldBeActive(false, true, true, false, true, false));
        }

        [Test]
        public void 次の曲を読み込んでいる間もBGMを続ける()
        {
            // 読み込み中は「失敗」でも「鳴っている」でもない。
            Assert.IsTrue(Model.ShouldBeActive(true, true, true, true, false, false));
        }

        [Test]
        public void 動画が鳴ったら止めたらBGMをやめる()
        {
            Assert.IsFalse(Model.ShouldBeActive(true, true, true, true, false, true));
            Assert.IsFalse(Model.ShouldBeActive(true, true, false, false, false, false));
        }

        [Test]
        public void 一時停止中は音を出さない()
        {
            Assert.IsTrue(Model.ShouldBeActive(true, true, true, false, false, false));
            Assert.IsFalse(Model.ShouldSound(true, false));
            Assert.IsTrue(Model.ShouldSound(true, true));
            Assert.IsFalse(Model.ShouldSound(false, true));
        }

        [Test]
        public void 音量はフェードで目標へ近づき行き過ぎない()
        {
            float level = Model.StepLevel(0f, true, 0.5f, 2f);
            Assert.AreEqual(0.25f, level, 0.0001f);
            level = Model.StepLevel(level, true, 10f, 2f);
            Assert.AreEqual(1f, level, 0.0001f);
            level = Model.StepLevel(level, false, 1f, 2f);
            Assert.AreEqual(0.5f, level, 0.0001f);
            level = Model.StepLevel(level, false, 10f, 2f);
            Assert.AreEqual(0f, level, 0.0001f);
            Assert.AreEqual(1f, Model.StepLevel(0f, true, 0.1f, 0f), 0.0001f);
        }

        [Test]
        public void シャッフルでも同じ音源を続けない()
        {
            for (int roll = 0; roll < 20; roll++)
            {
                int next = Model.NextClip(2, 5, true, roll);
                Assert.IsTrue(next >= 0 && next < 5);
                Assert.IsFalse(next == 2);
            }
            Assert.AreEqual(0, Model.NextClip(0, 1, true, 7));
            Assert.AreEqual(-1, Model.NextClip(0, 0, true, 7));
        }

        [Test]
        public void 順番ならひとつずつ進んで一周する()
        {
            Assert.AreEqual(0, Model.NextClip(-1, 3, false, 0));
            Assert.AreEqual(1, Model.NextClip(0, 3, false, 0));
            Assert.AreEqual(0, Model.NextClip(2, 3, false, 0));
        }
    }
}
