namespace SmartMediaPlatform.World.UdonModel
{
    /// <summary>
    /// <b>動画が再生できない人の手元だけ、ワールドに入れた BGM を流す。</b>2026-12-15。
    /// <c>UdonFallbackAudio</c> が 1:1 で写しています。<b>変えるときは両方を直してください。</b>
    ///
    /// <list type="bullet">
    /// <item>いまの曲の動画が失敗したら、BGM に切り替える</item>
    /// <item>次の曲を読み込んでいる間も BGM を続ける(途切れさせない)</item>
    /// <item>動画が実際に鳴り始めたら、BGM をやめる</item>
    /// <item>止めたら BGM もやめる。一時停止の間は BGM も止める</item>
    /// </list>
    /// 同期しません。ほかの人の手元には何も起きません。
    /// </summary>
    public sealed class FallbackAudioModel
    {
        /// <summary>BGM の状態にいるべきか。</summary>
        /// <param name="active">いま BGM の状態か。</param>
        /// <param name="hasClips">BGM の音源が 1 つ以上あるか。</param>
        /// <param name="hasCurrent">「いまの曲」があるか(止めると無くなる)。</param>
        /// <param name="sessionPlaying">再生中か(一時停止なら false)。</param>
        /// <param name="failedNow">いまの曲の動画が失敗しているか。</param>
        /// <param name="videoPlayingNow">いまの曲の動画が実際に鳴っているか。</param>
        public bool ShouldBeActive(bool active, bool hasClips, bool hasCurrent,
                                   bool sessionPlaying, bool failedNow, bool videoPlayingNow)
        {
            if (!hasClips) return false;
            if (!hasCurrent) return false;
            if (videoPlayingNow) return false;

            // 一度 BGM になったら、動画が鳴るまで続ける(次の曲の読み込み中に途切れないように)。
            if (active) return true;

            return sessionPlaying && failedNow;
        }

        /// <summary>BGM の音を出すか(BGM の状態でも、一時停止中は出さない)。</summary>
        public bool ShouldSound(bool active, bool sessionPlaying)
        {
            return active && sessionPlaying;
        }

        /// <summary>音量の倍率(0〜1)を、目標へ向けて少し動かす。</summary>
        public float StepLevel(float level, bool up, float deltaSeconds, float fadeSeconds)
        {
            float target = up ? 1f : 0f;
            if (fadeSeconds <= 0f) return target;

            float step = deltaSeconds / fadeSeconds;
            if (step <= 0f) return level;

            if (level < target)
            {
                level += step;
                return level > target ? target : level;
            }

            level -= step;
            return level < target ? target : level;
        }

        /// <summary>
        /// 次に流す音源の番号。<paramref name="shuffle"/> なら、いまと同じ音源は選ばない。
        /// <paramref name="roll"/> は 0 以上のさいころの目。
        /// </summary>
        public int NextClip(int current, int count, bool shuffle, int roll)
        {
            if (count <= 0) return -1;
            if (count == 1) return 0;

            if (!shuffle) return current < 0 ? 0 : (current + 1) % count;

            if (roll < 0) roll = -roll;
            if (current < 0 || current >= count) return roll % count;

            int pick = roll % (count - 1);
            return pick >= current ? pick + 1 : pick;
        }
    }
}
