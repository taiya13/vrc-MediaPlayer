using UdonSharp;
using UnityEngine;

namespace SmartMediaPlatform.World.Udon
{
    /// <summary>
    /// <b>動画が再生できない人の手元だけ、ワールドに入れた BGM を流す。</b>2026-12-15。
    ///
    /// YouTube に止められるかどうかは人によって違います(VRCVideoCacher の有無など)。
    /// 再生できない人だけが無音になるのを避けるため、その人の手元でだけ、
    /// ワールドに入れておいた音源(パブリックドメインのクラシックなど)を流します。
    ///
    /// <list type="bullet">
    /// <item><b>同期しません。</b>ほかの人の手元には何も起きません</item>
    /// <item>曲が変わるたびに、動画はふつうに読み込まれます。鳴り始めたら BGM は消えます</item>
    /// <item>音源は <c>Assets/SmartMediaPlatform_Data/FallbackAudio</c> に入れ、
    ///       <c>Tools > Smart Media Platform > BGM(予備の音源)を読み込み直す</c> で登録します</item>
    /// </list>
    ///
    /// 判断は <see cref="SmartMediaPlatform.World.UdonModel.FallbackAudioModel"/> の写しです。
    /// <b>変えるときは両方を直してください。</b>
    /// VRCUrl は扱いません(ワールドに入れた音声ファイルを鳴らすだけ)。
    /// </summary>
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class UdonFallbackAudio : UdonSharpBehaviour
    {
        [Header("つなぎ先(Prefab が配線済み)")]
        [Tooltip("いまの曲と、再生中かどうかを見る")]
        public UdonPlayerSession Session;

        [Tooltip("音量(Volume)を借りる")]
        public UdonMediaScreen Screen;

        [Tooltip("BGM を鳴らす AudioSource")]
        public AudioSource Source;

        [Tooltip("この BGM を使っているプレイヤー。プレイヤーの Fallback 欄が自分でなければ何もしない"
                 + "(メニューで足したあとに Prefab を作り直して 2 つになっても、二重に鳴らないように)")]
        public UdonSmartMediaPlayer Owner;

        [Header("音源")]
        [Tooltip("流す音源。メニューの「BGM(予備の音源)を読み込み直す」で入る")]
        public AudioClip[] Clips;

        [Tooltip("ランダムな順で流す")]
        public bool Shuffle = true;

        [Tooltip("BGM を出し入れするときのフェードの秒数")]
        [Range(0f, 5f)]
        public float FadeSeconds = 1.5f;

        private bool _active;
        private float _level;
        private int _clipIndex = -1;
        private bool _sounding;
        private float _clipStartedAt;
        private float _lastUpdate = -1f;

        /// <summary>いま BGM の状態か(画面に「BGM を流しています」を出すため)。</summary>
        public bool IsActive
        {
            get { return _active; }
        }

        /// <summary>音源が 1 つ以上入っているか。</summary>
        public bool HasClips
        {
            get { return Clips != null && Clips.Length > 0 && Source != null; }
        }

        void Update()
        {
            if (Session == null) return;

            // 使われていない BGM(作り直しで 2 つになったときの古いほう)は黙っている。
            if (Owner != null && Owner.Fallback != this)
            {
                if (_sounding && Source != null) Source.Stop();
                _sounding = false;
                _active = false;
                return;
            }

            bool wasActive = _active;
            _active = ShouldBeActive(_active, HasClips, Session.HasCurrent,
                                     Session.IsPlaying, FailedNow(), VideoPlayingNow());

            if (_active && !wasActive)
            {
                Debug.Log("[UdonFallbackAudio] 動画を再生できないので、この人の手元だけ BGM を流します。", gameObject);
            }

            // 前のフレームからの秒数。止まっていた後でも、フェードが一気に飛ばないように上限を付ける。
            float now = Time.time;
            float delta = _lastUpdate < 0f ? 0f : now - _lastUpdate;
            if (delta > 0.5f) delta = 0.5f;
            _lastUpdate = now;

            bool sound = ShouldSound(_active, Session.IsPlaying);
            _level = StepLevel(_level, sound, delta, FadeSeconds);

            if (Source == null) return;

            if (sound)
            {
                if (!_sounding) StartSound();
                else if (ClipFinished()) PlayClip(NextClip(_clipIndex, Clips.Length, Shuffle, Random.Range(0, 1000)));
            }
            else if (_sounding && _level <= 0f)
            {
                StopSound(!_active);
            }

            float master = Screen != null ? Mathf.Clamp01(Screen.Volume) : 1f;
            float volume = master * _level;
            if (Source.volume != volume) Source.volume = volume;
        }

        // ───────── 動画の様子 ─────────

        /// <summary>いまの曲の動画が失敗しているか。</summary>
        private bool FailedNow()
        {
            UdonVideoBackend active = Session.ActiveBackend();
            if (active == null) return false;
            if (!active.HasError || active.IsLoading) return false;
            return active.LoadedKey == Session.CurrentKey;
        }

        /// <summary>いまの曲の動画が実際に鳴っているか。</summary>
        private bool VideoPlayingNow()
        {
            UdonVideoBackend active = Session.ActiveBackend();
            if (active == null) return false;
            if (active.HasError || active.IsLoading) return false;
            if (active.LoadedKey != Session.CurrentKey) return false;
            return active.IsPlaying;
        }

        // ───────── 鳴らす ─────────

        private void StartSound()
        {
            _sounding = true;

            // 一時停止から戻ったなら続きから。初めてなら新しく選ぶ。
            if (_clipIndex >= 0 && Source.clip != null)
            {
                Source.UnPause();
                if (!Source.isPlaying) Source.Play();
                return;
            }

            PlayClip(NextClip(_clipIndex, Clips.Length, Shuffle, Random.Range(0, 1000)));
        }

        /// <summary>止める。<paramref name="forget"/> なら次は別の音源から始める。</summary>
        private void StopSound(bool forget)
        {
            _sounding = false;

            if (forget)
            {
                Source.Stop();
                _clipIndex = -1;
                Source.clip = null;
            }
            else
            {
                Source.Pause();
            }
        }

        private void PlayClip(int index)
        {
            if (index < 0 || index >= Clips.Length) return;

            _clipIndex = index;
            Source.clip = Clips[index];
            Source.Play();
            _clipStartedAt = Time.time;
        }

        /// <summary>
        /// 流していた音源が終わったか。
        /// 鳴らした直後は読み込み中で isPlaying が false のことがあるので、少し待ってから見ます。
        /// </summary>
        private bool ClipFinished()
        {
            if (Time.time - _clipStartedAt < 2f) return false;
            return !Source.isPlaying;
        }

        // ───────── 判断(FallbackAudioModel の写し)─────────

        /// <summary><see cref="SmartMediaPlatform.World.UdonModel.FallbackAudioModel.ShouldBeActive"/> の写し。</summary>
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

        /// <summary><see cref="SmartMediaPlatform.World.UdonModel.FallbackAudioModel.ShouldSound"/> の写し。</summary>
        public bool ShouldSound(bool active, bool sessionPlaying)
        {
            return active && sessionPlaying;
        }

        /// <summary><see cref="SmartMediaPlatform.World.UdonModel.FallbackAudioModel.StepLevel"/> の写し。</summary>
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

        /// <summary><see cref="SmartMediaPlatform.World.UdonModel.FallbackAudioModel.NextClip"/> の写し。</summary>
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
