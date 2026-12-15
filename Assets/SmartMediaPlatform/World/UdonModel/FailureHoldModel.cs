namespace SmartMediaPlatform.World.UdonModel
{
    /// <summary>
    /// <b>持ち主の手元で再生に失敗した曲を、飛ばさずに曲の長さぶん待つ。</b>2026-12-15。
    /// <c>UdonPlayerSession</c> が 1:1 で写しています。<b>変えるときは両方を直してください。</b>
    ///
    /// YouTube に止められるかどうかは<b>人によって違います</b>(VRCVideoCacher の有無など)。
    /// 以前は持ち主の手元で失敗すると、全員の曲を飛ばしたり止めたりしていたので、
    /// 再生できている人まで曲を聞けませんでした。
    /// 待っている間、持ち主の手元では BGM が流れます(<c>FallbackAudioModel</c>)。
    /// </summary>
    public sealed class FailureHoldModel
    {
        /// <summary>
        /// 失敗した曲を飛ばさずに待つか。
        /// URL は長さが分からないので待たない(今までどおり飛ばす)。
        /// カタログに長さが無い曲も待たない。
        /// </summary>
        public bool ShouldHold(bool enabled, bool isExternal, int currentIndex, int durationSeconds)
        {
            if (!enabled) return false;
            if (isExternal) return false;
            if (currentIndex < 0) return false;
            return durationSeconds > 0;
        }

        /// <summary>待った秒数を進める。一時停止している間は数えない。</summary>
        public float Advance(float elapsed, float deltaSeconds, bool playing)
        {
            if (!playing) return elapsed;
            if (deltaSeconds <= 0f) return elapsed;
            return elapsed + deltaSeconds;
        }

        /// <summary>曲の長さぶん待ったか。</summary>
        public bool IsOver(float elapsed, int durationSeconds)
        {
            return elapsed >= durationSeconds;
        }
    }
}
