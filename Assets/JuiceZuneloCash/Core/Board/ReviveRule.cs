using System;
using System.Collections.Generic;
using System.Linq;
using JuiceZuneloCash.Core.Configuration;

namespace JuiceZuneloCash.Core.Board
{
    /// <summary>What the revive rule needs to know about one element on the table.</summary>
    public struct BoardElementInfo
    {
        public int Id;
        public int Tier;

        /// <summary>Vertical position; higher means closer to the 警戒线.</summary>
        public double Height;

        public BoardElementInfo(int id, int tier, double height)
        {
            Id = id;
            Tier = tier;
            Height = height;
        }
    }

    public static class ReviveRule
    {
        /// <summary>
        /// 复活后直接消失 10 个 5 级及以下的合成元素，从警戒线往里依次消除:
        /// the lowest tiers nearest the warning line go first, at most RemoveCount of them.
        /// </summary>
        public static List<BoardElementInfo> SelectElementsToRemove(
            IReadOnlyList<BoardElementInfo> elements,
            ReviveConfig config)
        {
            return elements
                .Where(e => e.Tier >= 1 && e.Tier <= config.MaxTier)
                .OrderByDescending(e => e.Height)
                .ThenBy(e => e.Id)
                .Take(Math.Max(0, config.RemoveCount))
                .ToList();
        }
    }
}
