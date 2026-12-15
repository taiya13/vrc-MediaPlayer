using NUnit.Framework;
using SmartMediaPlatform.World.UdonModel;

namespace SmartMediaPlatform.World.UdonModel.Tests
{
    /// <summary><see cref="ArtistScopeModel"/> —— 「このアーティストだけ流す」の見分け方。</summary>
    public class ArtistScopeModelTests
    {
        static readonly ArtistScopeModel Model = new ArtistScopeModel();

        [Test]
        public void 限定していなければどの曲でもよい()
        {
            Assert.IsTrue(Model.InArtistScope("YOASOBI", ""));
            Assert.IsTrue(Model.InArtistScope("", null));
            Assert.IsFalse(Model.IsScoped(""));
            Assert.IsFalse(Model.IsScoped("   "));
            Assert.IsFalse(Model.IsScoped(null));
        }

        [Test]
        public void 同じアーティストだけ通す()
        {
            Assert.IsTrue(Model.IsScoped("Vaundy"));
            Assert.IsTrue(Model.InArtistScope("Vaundy", "Vaundy"));
            Assert.IsFalse(Model.InArtistScope("YOASOBI", "Vaundy"));
        }

        [Test]
        public void 空白と大文字小文字の違いは同じ人とみなす()
        {
            Assert.IsTrue(Model.InArtistScope("  vaundy ", "Vaundy"));
            Assert.IsTrue(Model.InArtistScope("BACK NUMBER", "back number"));
        }

        [Test]
        public void アーティスト名が無い曲は限定中には流さない()
        {
            Assert.IsFalse(Model.InArtistScope("", "Vaundy"));
            Assert.IsFalse(Model.InArtistScope(null, "Vaundy"));
        }

        [Test]
        public void 名前の一部が同じだけでは別の人()
        {
            Assert.IsFalse(Model.InArtistScope("Vaundy Official", "Vaundy"));
        }
    }
}
