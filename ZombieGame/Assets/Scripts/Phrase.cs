namespace ZombieGame
{
    /// <summary>画面に出す言葉1つ。英語と日本語の両方を持っていて、文字として使うと、今選ばれている言語のほうになる。</summary>
    public sealed class Phrase
    {
        private readonly string japanese;

        public Phrase(string english, string japanese)
        {
            English = english;
            this.japanese = japanese;
        }

        /// <summary>英語の文字。言語の違う端末どうしでも同じなので、ほかの端末に送る目印にも使える。</summary>
        public string English { get; }

        /// <summary>{0}や{1}の所に、valuesを順に入れた文字。</summary>
        public string With(params object[] values)
        {
            return string.Format(ToString(), values);
        }

        public override string ToString()
        {
            return GameOptions.Language == Language.Japanese ? japanese : English;
        }

        public static implicit operator string(Phrase phrase)
        {
            return phrase?.ToString();
        }
    }
}
