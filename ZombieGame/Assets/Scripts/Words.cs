namespace ZombieGame
{
    /// <summary>
    /// 画面に出す言葉の一覧。左が英語、右が日本語。キャラクターの名前だけは、ArtSource/unity.pyのCHARACTERSにある。
    /// 日本語の書体には、ここと、キャラクターの名前に出てくる字だけが入っている。
    /// 新しい字を使ったら、ArtSourceで「build.sh font unity」を実行して、書体を作り直す。
    /// </summary>
    public static class Words
    {
        // ---- タイトルとロビー ----

        public static readonly Phrase TapToStart = new Phrase("TAP TO START", "タップしてスタート");
        public static readonly Phrase ClickToStart = new Phrase("CLICK OR PRESS ENTER TO START", "クリックかEnterキーでスタート");
        public static readonly Phrase SinglePlayer = new Phrase("SINGLE PLAYER", "シングルプレイ");
        public static readonly Phrase Multiplayer = new Phrase("MULTIPLAYER", "マルチプレイ");
        public static readonly Phrase Options = new Phrase("OPTIONS", "オプション");
        public static readonly Phrase Back = new Phrase("BACK", "戻る");
        public static readonly Phrase Sound = new Phrase("SOUND", "音量");

        // 読めない言語になっていても見つけられるように、いつも両方の言葉で書く
        public static readonly Phrase Language = new Phrase("LANGUAGE / 言語", "言語 / LANGUAGE");
        public static readonly Phrase English = new Phrase("ENGLISH", "ENGLISH");
        public static readonly Phrase Japanese = new Phrase("日本語", "日本語");

        public static readonly Phrase Health = new Phrase("HEALTH", "体力");
        public static readonly Phrase AttackPower = new Phrase("ATTACK", "攻撃力");
        public static readonly Phrase Speed = new Phrase("SPEED", "速さ");
        public static readonly Phrase Skill = new Phrase("SKILL", "スキル");

        // ---- オンラインの部屋 ----

        public static readonly Phrase UpToFour = new Phrase("UP TO 4 PLAYERS", "最大4人で遊べます");
        public static readonly Phrase CreateRoom = new Phrase("CREATE ROOM", "部屋を作る");
        public static readonly Phrase JoinRoom = new Phrase("JOIN ROOM", "部屋に入る");
        public static readonly Phrase Join = new Phrase("JOIN", "入る");
        public static readonly Phrase StartGame = new Phrase("START GAME", "試合を始める");
        public static readonly Phrase LeaveRoom = new Phrase("LEAVE ROOM", "部屋を出る");
        public static readonly Phrase EnterCode = new Phrase("ENTER THE ROOM CODE", "部屋コードを入力");
        public static readonly Phrase CreatingRoom = new Phrase("CREATING A ROOM...", "部屋を作っています…");
        public static readonly Phrase JoiningRoom = new Phrase("JOINING THE ROOM...", "部屋に入っています…");
        public static readonly Phrase RoomCode = new Phrase("ROOM", "部屋コード");
        public static readonly Phrase WaitingForPlayers = new Phrase("WAITING FOR PLAYERS", "参加者を待っています");
        public static readonly Phrase WaitingForHost = new Phrase("WAITING FOR THE HOST", "ホストの開始を待っています");
        public static readonly Phrase MatchStillOn = new Phrase("A MATCH IS STILL ON", "まだ試合中の人がいます");
        public static readonly Phrase You = new Phrase("YOU", "あなた");
        public static readonly Phrase Playing = new Phrase("PLAYING", "試合中");
        public static readonly Phrase Host = new Phrase("HOST", "ホスト");

        // 部屋に入れなかったり、部屋がなくなったりしたわけ
        public static readonly Phrase OldPage = new Phrase("PLEASE RELOAD THE PAGE", "ページを読み込み直してください");
        public static readonly Phrase RoomIsFull = new Phrase("THE ROOM IS FULL", "部屋が満員です");
        public static readonly Phrase AlreadyStarted = new Phrase("THE MATCH HAS ALREADY STARTED", "もう試合が始まっています");
        public static readonly Phrase CouldNotJoin = new Phrase("COULD NOT JOIN THE ROOM", "部屋に入れませんでした");
        public static readonly Phrase HostHasLeft = new Phrase("THE HOST HAS LEFT", "ホストがいなくなりました");
        public static readonly Phrase ConnectionLost = new Phrase("THE CONNECTION WAS LOST", "接続が切れました");
        public static readonly Phrase NotSetUp = new Phrase("ONLINE PLAY IS NOT SET UP YET", "オンラインの準備ができていません");
        public static readonly Phrase NoServer = new Phrase("COULD NOT REACH THE SERVER", "サーバーにつながりませんでした");
        public static readonly Phrase NoSuchRoom = new Phrase("NO ROOM WITH THAT CODE", "そのコードの部屋はありません");
        public static readonly Phrase TooManyTries = new Phrase("TOO MANY TRIES. WAIT A MOMENT", "少し待ってから、もう一度試してください");

        // ---- 操作 ----

        public static readonly Phrase Move = new Phrase("MOVE", "移動");
        public static readonly Phrase Attack = new Phrase("ATTACK", "攻撃");
        public static readonly Phrase Leap = new Phrase("LEAP", "飛びつき");
        // {0}は飛びつきの残り時間、{1}はスキルの名前、{2}はスキルの残り時間か回数
        public static readonly Phrase KeyGuide = new Phrase(
            "WASD  MOVE     SHIFT  RUN     SPACE / CLICK  ATTACK     E / RIGHT CLICK  LEAP{0}     Q  {1}{2}     WHEEL  ZOOM",
            "WASD  移動     SHIFT  走る     SPACE / クリック  攻撃     E / 右クリック  飛びつき{0}     Q  {1}{2}     ホイール  拡大・縮小");

        // ボタンに書く短い名前と、ロビーに出す名前
        public static readonly Phrase Spit = new Phrase("SPIT", "緑の弾");
        public static readonly Phrase GreenSpit = new Phrase("GREEN SPIT", "緑の弾");
        public static readonly Phrase Axe = new Phrase("AXE", "斧");
        public static readonly Phrase AxeRampage = new Phrase("AXE RAMPAGE", "斧の暴走");
        public static readonly Phrase Pistol = new Phrase("PISTOL", "拳銃");
        public static readonly Phrase Cards = new Phrase("CARDS", "名刺");
        public static readonly Phrase CardThrow = new Phrase("CARD THROW", "名刺投げ");
        public static readonly Phrase Scream = new Phrase("SCREAM", "悲鳴");
        public static readonly Phrase StunScream = new Phrase("STUN SCREAM", "気絶の悲鳴");

        // ---- 試合中 ----

        public static readonly Phrase Goal = new Phrase("ZOMBIE BATTLE ROYALE", "ゾンビバトルロワイヤル");
        public static readonly Phrase GoalDetail = new Phrase("BE THE LAST ZOMBIE STANDING", "最後の1体になるまで生き残れ");
        public static readonly Phrase GoalHint = new Phrase("FOLLOW THE SOUND WAVES TO FIND OTHERS", "音の波をたどって敵を探せ");

        public static readonly Phrase GasMovesIn = new Phrase("GAS MOVES IN", "ガスが動くまで");
        public static readonly Phrase GasIsClosing = new Phrase("GAS IS CLOSING IN", "ガスが接近中");
        public static readonly Phrase NowhereIsSafe = new Phrase("NOWHERE IS SAFE", "安全な場所はない");
        public static readonly Phrase GasWarning = new Phrase("POISON GAS IS CLOSING IN", "毒ガスが迫ってきた");
        public static readonly Phrase GasRun = new Phrase("FOLLOW THE LINE ON THE MAP TO SAFETY", "地図の線をたどって逃げろ");
        public static readonly Phrase GasStay = new Phrase("YOU ARE SAFE HERE FOR NOW", "ここは、まだ安全");

        public static readonly Phrase AbsorbHint = new Phrase("STAND STILL TO ABSORB", "立ち止まると吸収できる");
        public static readonly Phrase HealthIsFull = new Phrase("HP IS FULL", "体力は満タン");
        public static readonly Phrase LevelIsMax = new Phrase("LEVEL IS MAX", "レベルは最大");
        public static readonly Phrase GainHealth = new Phrase("+{0} HP", "体力 +{0}");
        public static readonly Phrase GainExperience = new Phrase("+{0} EXP", "経験値 +{0}");
        public static readonly Phrase AttackUp = new Phrase("ATTACK UP", "攻撃力アップ");
        public static readonly Phrase DefenseUp = new Phrase("DEFENSE UP", "防御力アップ");
        public static readonly Phrase ForSeconds = new Phrase("{0} {1}s", "{0} {1}秒");

        public static readonly Phrase ShortLevel = new Phrase("LV {0}", "LV {0}");
        public static readonly Phrase Max = new Phrase("MAX", "MAX");
        public static readonly Phrase LevelUp = new Phrase("LEVEL {0}", "レベル {0}");
        public static readonly Phrase Evolved = new Phrase("LEVEL {0}   EVOLVED!", "レベル {0}   進化！");
        public static readonly Phrase LevelGain = new Phrase(
            "MAX HP +{0}   ATTACK +{1}   SPEED +{2}%", "最大体力 +{0}   攻撃力 +{1}   速さ +{2}%");

        // ---- 倒れた後と、結果 ----

        public static readonly Phrase Watching = new Phrase("WATCHING {0}", "{0} を観戦中");
        public static readonly Phrase TapToWatch = new Phrase("Tap to watch another zombie", "タップで、ほかのゾンビを見る");
        public static readonly Phrase ClickToWatch = new Phrase(
            "Click or press Enter to watch another zombie", "クリックかEnterキーで、ほかのゾンビを見る");
        public static readonly Phrase KeepPageOpen = new Phrase(
            "Keep this page open. Your device runs the match for everyone.",
            "この端末が全員の試合を動かしています。ページを閉じないでください");
        public static readonly Phrase Leave = new Phrase("LEAVE", "退出");

        public static readonly Phrase YouWin = new Phrase("YOU WIN", "勝利");
        public static readonly Phrase GameOver = new Phrase("GAME OVER", "ゲームオーバー");
        // {0}は順位、{1}はゾンビの数
        public static readonly Phrase Place = new Phrase("#{0} OF {1} ZOMBIES", "{1}体中 {0}位");
        public static readonly Phrase Winner = new Phrase("WINNER: {0}", "優勝: {0}");
        public static readonly Phrase ToLobby = new Phrase("Tap or press Enter to return to the lobby", "タップかEnterキーで、ロビーに戻る");
        public static readonly Phrase ToRoom = new Phrase("Tap or press Enter to return to the room", "タップかEnterキーで、部屋に戻る");
        public static readonly Phrase ToWatch = new Phrase("Tap or press Enter to watch the others", "タップかEnterキーで、残りのゾンビを見る");

        // {0}はキャラクターの名前
        public static readonly Phrase OwnZombie = new Phrase("YOU ({0})", "あなた ({0})");
        public static readonly Phrase ComputerZombie = new Phrase("COMPUTER ({0})", "コンピューター ({0})");
    }
}
