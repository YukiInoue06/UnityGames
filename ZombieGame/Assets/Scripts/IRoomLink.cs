namespace ZombieGame
{
    /// <summary>部屋の人どうしで、データを送り合う道。</summary>
    public interface IRoomLink
    {
        /// <summary>toの人に送る。reliableがfalseなら、届かなくてもよい代わりに、後のデータを待たせない。</summary>
        void Send(ulong to, Packet packet, bool reliable);

        /// <summary>つながりを切る。</summary>
        void Close();
    }
}
