using NUnit.Framework;
using SmartMediaPlatform.World.UdonModel;

namespace SmartMediaPlatform.World.UdonModel.Tests
{
    /// <summary><see cref="LanguagePickModel"/> —— VRChat の表示言語からパネルの言語を決める。</summary>
    public class LanguagePickModelTests
    {
        static readonly LanguagePickModel Model = new LanguagePickModel();

        [Test]
        public void 対応している言語はそのまま()
        {
            Assert.AreEqual(LanguagePickModel.Ja, Model.LanguageOfVRChatCode("ja"));
            Assert.AreEqual(LanguagePickModel.En, Model.LanguageOfVRChatCode("en"));
            Assert.AreEqual(LanguagePickModel.Ko, Model.LanguageOfVRChatCode("ko"));
            Assert.AreEqual(LanguagePickModel.Ja, Model.LanguageOfVRChatCode("ja-JP"));
        }

        [Test]
        public void 中国語は簡体字も繁体字も中国語の表()
        {
            Assert.AreEqual(LanguagePickModel.Zh, Model.LanguageOfVRChatCode("zh-CN"));
            Assert.AreEqual(LanguagePickModel.Zh, Model.LanguageOfVRChatCode("zh-TW"));
            Assert.AreEqual(LanguagePickModel.Zh, Model.LanguageOfVRChatCode("ZH-hk"));
        }

        [Test]
        public void 対応していない言語は英語()
        {
            Assert.AreEqual(LanguagePickModel.En, Model.LanguageOfVRChatCode("es"));
            Assert.AreEqual(LanguagePickModel.En, Model.LanguageOfVRChatCode("fr-FR"));
            Assert.AreEqual(LanguagePickModel.En, Model.LanguageOfVRChatCode("pt-BR"));
        }

        [Test]
        public void 空や短すぎるコードでは決めない()
        {
            Assert.AreEqual(-1, Model.LanguageOfVRChatCode(null));
            Assert.AreEqual(-1, Model.LanguageOfVRChatCode(""));
            Assert.AreEqual(-1, Model.LanguageOfVRChatCode(" j "));
        }
    }
}
