using System;
using System.Collections.Generic;
using System.Linq;

namespace AnimeWheel.Domain
{
    [Serializable]
    internal sealed class TimingRule
    {
        public int From;
        public int Min;
        public int Max;

        public TimingRule(int from, int min, int max)
        {
            From = from;
            Min = min;
            Max = max;
        }
    }

    [Serializable]
    internal sealed class SpinTimings
    {
        public static int Limit(WheelMode mode) => mode == WheelMode.Tournament ? 9999 : 300;

        public List<TimingRule> Elimination = new()
        {
            new(50, 3, 5), new(17, 5, 8), new(5, 8, 15), new(3, 15, 25), new(2, 45, 60)
        };
        public List<TimingRule> Tournament = new()
        {
            new(0, 3, 5), new(1, 10, 15), new(2, 20, 30), new(3, 45, 60)
        };

        public SpinTimings Copy() => new()
        {
            Elimination = Elimination.Select(rule => new TimingRule(rule.From, rule.Min, rule.Max)).ToList(),
            Tournament = Tournament.Select(rule => new TimingRule(rule.From, rule.Min, rule.Max)).ToList()
        };

        public bool Valid()
        {
            if (Elimination == null || Tournament == null || Elimination.Count is 0 or > 999 ||
                Tournament.Count != 4 || Elimination.Any(rule => !ValidRange(rule, WheelMode.Elimination)) ||
                Tournament.Any(rule => !ValidRange(rule, WheelMode.Tournament)))
                return false;
            if (Elimination[^1].From != 2 || Elimination[0].From > 1000)
                return false;
            for (int i = 1; i < Elimination.Count; i++)
            {
                var previous = Elimination[i - 1];
                var current = Elimination[i];
                if (current.From >= previous.From || current.Min < previous.Min || current.Max < previous.Max)
                    return false;
            }
            return Enumerable.Range(0, 4).All(i => Tournament[i].From == i);
        }

        private static bool ValidRange(TimingRule rule, WheelMode mode) =>
            rule != null && rule.Min >= 1 && rule.Max >= rule.Min && rule.Max <= Limit(mode);
    }
}
