using NUnit.Framework;
using SmartMediaPlatform.World.UdonModel;

namespace SmartMediaPlatform.World.UdonModel.Tests
{
    /// <summary><see cref="ArtistFlowModel"/> —— 元のアーティストへ戻る割合。</summary>
    public class ArtistFlowModelTests
    {
        static readonly ArtistFlowModel Model = new ArtistFlowModel();

        [Test]
        public void 寄り道したら必ず戻る()
        {
            Assert.IsTrue(Model.WantHomeArtist(0, 99, 0));
            Assert.IsTrue(Model.WantHomeArtist(0, 0, 100));
        }

        [Test]
        public void 続きすぎたら寄り道する()
        {
            Assert.IsFalse(Model.WantHomeArtist(ArtistFlowModel.MaxHomeRun, 0, 100));
            Assert.IsFalse(Model.WantHomeArtist(ArtistFlowModel.MaxHomeRun + 2, 0, 100));
        }

        [Test]
        public void 戻ったばかりなら寄り道しない()
        {
            // 1 曲だけで寄り道すると、アーティストが 2 組のジャンルでは交互に聞こえる。
            Assert.IsTrue(Model.WantHomeArtist(1, 99, 0));
            Assert.IsTrue(Model.WantHomeArtist(ArtistFlowModel.MinHomeRun - 1, 99, 0));
        }

        [Test]
        public void 続いている途中はさいころで決める()
        {
            int run = ArtistFlowModel.MinHomeRun;
            Assert.IsTrue(Model.WantHomeArtist(run, 59, 60));
            Assert.IsFalse(Model.WantHomeArtist(run, 60, 60));
            Assert.IsTrue(Model.WantHomeArtist(run, 0, 60));
        }

        [Test]
        public void 割合0なら最低限だけ続け100なら上限まで続ける()
        {
            Assert.IsFalse(Model.WantHomeArtist(ArtistFlowModel.MinHomeRun, 0, 0));
            Assert.IsTrue(Model.WantHomeArtist(1, 99, 100));
            Assert.IsTrue(Model.WantHomeArtist(ArtistFlowModel.MaxHomeRun - 1, 99, 100));
        }

        [Test]
        public void 長く流すと元のアーティストが多めでほかも混ざる()
        {
            // いつも同じさいころの目(50)・割合 60 なら、元 → 元 → 元 → 寄り道 → 元 …… になる。
            int run = 0;
            int home = 0;
            int other = 0;
            for (int i = 0; i < 40; i++)
            {
                if (Model.WantHomeArtist(run, 50, 60)) { home++; run++; }
                else { other++; run = 0; }
            }

            Assert.Greater(home, other);
            Assert.Greater(other, 0);
        }
    }
}
