namespace ProDomino.Shared
{
    public enum GameMode
    {
        none,
        french,
        block,
        draw,
        five,
        concentrate,
        replay
    }

    public static class GameModeLeaderboards
    {
        /// <summary>
        /// Every UGS leaderboard ID a player can hold a score in: {GameMode}{players}, e.g. "Block1v1".
        /// Same set LeaderboardManager builds (none/concentrate/replay have no leaderboard).
        /// </summary>
        public static string[] GetAllLeaderboardIds()
        {
            var numberOfPlayers = new[] { "1v1", "1v3" };
            var ids = new System.Collections.Generic.List<string>();

            foreach (var number in numberOfPlayers)
                foreach (GameMode gameMode in System.Enum.GetValues(typeof(GameMode)))
                {
                    if (gameMode is GameMode.none or GameMode.concentrate or GameMode.replay)
                        continue;

                    var name = gameMode.ToString();
                    ids.Add($"{char.ToUpperInvariant(name[0])}{name.Substring(1)}{number}");
                }

            return ids.ToArray();
        }
    }
}
