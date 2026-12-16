namespace SmartMediaPlatform.World.UdonModel
{
    /// <summary>
    /// <b>VRChat の表示言語から、パネルの言語を決める。</b>2026-12-15。
    /// <c>UdonLocalizer</c> が 1:1 で写しています。<b>変えるときは両方を直してください。</b>
    ///
    /// <c>VRCPlayerApi.GetCurrentLanguage()</c> は RFC 5646 の言語コード
    /// (<c>en</c>、<c>ja</c>、<c>zh-CN</c> など)を返します。頭の 2 文字で見分けます。
    /// 日本語・中国語・韓国語以外は English にします(スペイン語やフランス語の人にも読めるように)。
    /// 中国語は簡体字の人(zh-CN)も繁体字の表にします(表が 1 つしか無いため)。
    /// </summary>
    public sealed class LanguagePickModel
    {
        public const int Ja = 0;
        public const int En = 1;
        public const int Zh = 2;
        public const int Ko = 3;

        /// <summary>言語コードからパネルの言語。コードが空なら -1(決めない)。</summary>
        public int LanguageOfVRChatCode(string code)
        {
            if (code == null) return -1;

            string trimmed = code.Trim();
            if (trimmed.Length < 2) return -1;

            string head = trimmed.Substring(0, 2).ToLower();
            if (head == "ja") return Ja;
            if (head == "zh") return Zh;
            if (head == "ko") return Ko;
            return En;
        }
    }
}
