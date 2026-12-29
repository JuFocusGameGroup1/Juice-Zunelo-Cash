using System;
using System.Collections.Generic;
using JuiceZuneloCash.Core.Configuration;
using JuiceZuneloCash.Core.Random;

namespace JuiceZuneloCash.Core.Economy
{
    /// <summary>
    /// Rolls the rewarded-video value of every popup reward (升级结算, 幸运加成, 身份验证) and
    /// derives the skipped-ad value from it.
    /// </summary>
    public sealed class RewardCalculator
    {
        private readonly GameConfig _config;
        private readonly IRandom _random;
        private readonly List<LevelRewardRule> _rules;

        public RewardCalculator(GameConfig config, IRandom random)
        {
            _config = config;
            _random = random;
            _rules = new List<LevelRewardRule>(config.Level.RewardRules);
            _rules.Sort((a, b) => a.MinLevel.CompareTo(b.MinLevel));
        }

        /// <summary>表4: amount shown on the 升级结算界面 for reaching <paramref name="level"/>.</summary>
        public double RollLevelUpAmount(int level)
        {
            return _random.NextNormalInt(ResolveLevelRule(level).Range);
        }

        /// <summary>幸运加成 reward (均值 23).</summary>
        public double RollLuckyBonusAmount()
        {
            return _random.NextNormalInt(_config.LuckyBonus.Reward);
        }

        /// <summary>表9: single reward while verifying identity, for the given stage progress (0..1).</summary>
        public double RollIdentityAmount(double progress)
        {
            return _random.NextNormalInt(ResolveIdentityRange(progress));
        }

        /// <summary>"Only Claim" value: 激励奖励的十分之一.</summary>
        public double GetNoAdAmount(double adAmount)
        {
            return Round(adAmount * _config.Economy.NoAdRewardMultiplier);
        }

        public double Round(double value)
        {
            return Math.Round(value, _config.Economy.CashDecimals, MidpointRounding.AwayFromZero);
        }

        private LevelRewardRule ResolveLevelRule(int level)
        {
            // The last rule with MinLevel <= level wins; blank rules (level 2) fall through to the
            // previous one so the popup still has an amount to show.
            LevelRewardRule resolved = null;
            for (int i = 0; i < _rules.Count; i++)
            {
                LevelRewardRule rule = _rules[i];
                if (rule.MinLevel > level)
                {
                    break;
                }

                if (rule.Range.Configured)
                {
                    resolved = rule;
                }
            }

            if (resolved == null)
            {
                throw new InvalidOperationException(
                    "No configured upgrade reward for level " + level + "; check GameConfig.Level.RewardRules.");
            }

            return resolved;
        }

        private NormalRange ResolveIdentityRange(double progress)
        {
            List<IdentityBand> bands = _config.Withdraw.Identity.Bands;
            NormalRange resolved = null;
            for (int i = 0; i < bands.Count; i++)
            {
                if (bands[i].ProgressFrom <= progress)
                {
                    resolved = bands[i].Amount;
                }
            }

            if (resolved == null)
            {
                throw new InvalidOperationException(
                    "Withdraw.Identity.Bands needs at least one band starting at progress 0.");
            }

            return resolved;
        }
    }
}
