namespace SmartMediaPlatform.World.UdonModel
{
    /// <summary>
    /// <b>「このアーティストだけ流す」の、アーティストの見分け方。</b>2026-12-07。
    /// <c>UdonPlayerSession</c> が 1:1 で写しています。<b>変えるときは両方を直してください。</b>
    ///
    /// カタログのアーティスト名は YouTube のチャンネル名から来るので、
    /// 前後の空白や大文字・小文字が揃っていないことがあります。
    /// 同じ人を別人と見なさないよう、比べる前にそろえます。
    /// </summary>
    public sealed class ArtistScopeModel
    {
        /// <summary>比べるための形にそろえる(前後の空白を取り、小文字にする)。</summary>
        public string NormalizeArtist(string artist)
        {
            if (artist == null) return "";
            return artist.Trim().ToLower();
        }

        /// <summary>アーティストを限定しているか(空なら限定していない)。</summary>
        public bool IsScoped(string scope)
        {
            return NormalizeArtist(scope).Length > 0;
        }

        /// <summary>
        /// <paramref name="artist"/> の曲を流してよいか。限定していなければ、どの曲でもよい。
        /// </summary>
        public bool InArtistScope(string artist, string scope)
        {
            string wanted = NormalizeArtist(scope);
            if (wanted.Length == 0) return true;

            return NormalizeArtist(artist) == wanted;
        }
    }
}
