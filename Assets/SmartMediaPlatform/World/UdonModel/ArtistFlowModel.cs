namespace SmartMediaPlatform.World.UdonModel
{
    /// <summary>
    /// <b>おすすめで次を選ぶとき、「元のアーティスト」へどれくらい戻るか。</b>2026-12-13。
    /// <c>UdonPlayerSession</c> が 1:1 で写しています。<b>変えるときは両方を直してください。</b>
    ///
    /// 人が曲を選ぶと、その曲のアーティストが「元のアーティスト」になります。
    /// <list type="bullet">
    /// <item>ほかのアーティストへ寄り道したら、次は元のアーティストへ戻る</item>
    /// <item>戻ったら、最低 <see cref="MinHomeRun"/> 曲は続ける(すぐ寄り道すると交互に聞こえる)</item>
    /// <item>そのあとは、ときどき寄り道する</item>
    /// <item>続きすぎたら(<see cref="MaxHomeRun"/> 曲)、いったん寄り道する</item>
    /// </list>
    /// 元のアーティストの曲を聴き尽くしたときに、ほかへ移るのは呼び出し側の仕事です。
    /// </summary>
    public sealed class ArtistFlowModel
    {
        /// <summary>元のアーティストに戻ったら、この曲数までは寄り道しない。</summary>
        public const int MinHomeRun = 2;

        /// <summary>元のアーティストが、この曲数続いたら寄り道する。</summary>
        public const int MaxHomeRun = 4;

        /// <summary>
        /// 次は元のアーティストの曲を狙うか。
        /// </summary>
        /// <param name="homeRun">いまの曲までで、元のアーティストが続いている曲数(いまの曲が違えば 0)。</param>
        /// <param name="roll">0〜99 のさいころ。</param>
        /// <param name="homePercent">元のアーティストが続いているとき、もう 1 曲続ける割合(0〜100)。</param>
        public bool WantHomeArtist(int homeRun, int roll, int homePercent)
        {
            // 寄り道した(いまの曲が元のアーティストではない)なら、戻る。
            // 戻ったばかりなら、もう少し続ける(2026-12-13 実機で「交互になる」と報告)。
            if (homeRun < MinHomeRun) return true;

            // 続きすぎたら、いったんほかへ。同じアーティストばかりにしないため。
            if (homeRun >= MaxHomeRun) return false;

            return roll < homePercent;
        }
    }
}
