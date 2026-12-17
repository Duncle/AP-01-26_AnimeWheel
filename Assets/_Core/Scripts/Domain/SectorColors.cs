using System;
using System.Collections.Generic;
using System.Linq;

namespace AnimeWheel.Domain
{
    // An RGB snapshot indexed by the original candidate, independent of weights and draw words.
    internal static class SectorColors
    {
        public const int Count = 32;

        public static int[] Assign(WheelSession session, int[] palette)
        {
            if (palette.Length != Count)
                throw new ArgumentException("Ожидается палитра из 32 цветов.", nameof(palette));

            int n = session.Candidates.Count;
            var order = new List<int>(n);
            var next = new int[n];
            var previous = new int[n];
            void CloseRing(int start)
            {
                for (int i = start; i < order.Count; i++)
                {
                    int j = i + 1 == order.Count ? start : i + 1;
                    next[i] = j;
                    previous[j] = i;
                }
            }

            // The first round contains each candidate exactly once, including byes.
            if (session.Mode == WheelMode.Tournament && session.Matches.Count > 0)
            {
                foreach (var match in session.Matches)
                {
                    if (match.Round != 0)
                        break;
                    int start = order.Count;
                    foreach (var slot in match.Slots)
                        order.Add(slot.Candidate);
                    CloseRing(start);
                }
            }
            else
            {
                order.AddRange(Enumerable.Range(0, n));
                CloseRing(0);
            }

            // Stable across old saves. This generator never consumes a draw or a spin.
            uint seed = 2166136261;
            foreach (char c in session.Id ?? "")
                seed = unchecked((seed ^ c) * 16777619);
            var indices = new int[n];
            int[] bag = Enumerable.Range(0, Count).ToArray();
            for (int i = 0; i < n; i++)
            {
                int start = i % Count;
                seed = unchecked(seed * 1664525 + 1013904223);
                int pick = start + (int)((seed >> 8) % (Count - start));
                (bag[start], bag[pick]) = (bag[pick], bag[start]);
                indices[i] = bag[start];
            }

            // Close shades cost more than distant ones. Include the seam and the next
            // neighbour so eliminating a single title usually keeps a readable pair.
            var cost = new int[Count, Count];
            for (int a = 0; a < Count; a++)
            for (int b = 0; b < Count; b++)
            {
                int r = (palette[a] >> 16) - (palette[b] >> 16);
                int g = (palette[a] >> 8 & 255) - (palette[b] >> 8 & 255);
                int blue = (palette[a] & 255) - (palette[b] & 255);
                cost[a, b] = 100000000 / (1000 + 3 * r * r + 4 * g * g + 2 * blue * blue);
            }

            int Penalty(int i)
            {
                int p = previous[i], q = next[i], color = indices[i];
                if (p == i)
                    return 0;
                int adjacent = cost[color, indices[p]] + cost[color, indices[q]];
                if (p == q)
                    return adjacent * 5;
                return adjacent * 5 + cost[color, indices[previous[p]]] + cost[color, indices[next[q]]];
            }

            // In a small tournament any two players, including byes, can meet later.
            // Avoid spending the partial bag on almost identical complementary pairs.
            int ShadePenalty(int i)
            {
                int score = Penalty(i);
                if (n < Count)
                    for (int j = 0; j < n; j++)
                        if (j != i)
                            score += cost[indices[i], indices[j]];
                return score;
            }

            // Exchange only colours, never participants. Keep every complete bag balanced.
            for (int pass = 0; pass < 4; pass++)
            {
                bool changed = false;
                for (int i = 0; i < n; i++)
                {
                    int end = Math.Min(n, i - i % Count + Count);
                    for (int j = i + 1; j < end; j++)
                    {
                        int before = Penalty(i) + Penalty(j);
                        (indices[i], indices[j]) = (indices[j], indices[i]);
                        if (Penalty(i) + Penalty(j) < before)
                            changed = true;
                        else
                            (indices[i], indices[j]) = (indices[j], indices[i]);
                    }

                    // The last bag may contain only a pair of finalists. Also try its unused shades.
                    if (end != n || n % Count == 0)
                        continue;
                    for (int j = n % Count; j < Count; j++)
                    {
                        int before = ShadePenalty(i);
                        (indices[i], bag[j]) = (bag[j], indices[i]);
                        if (ShadePenalty(i) < before)
                            changed = true;
                        else
                            (indices[i], bag[j]) = (bag[j], indices[i]);
                    }
                }
                if (!changed)
                    break;
            }

            var result = new int[n];
            for (int i = 0; i < n; i++)
                result[order[i]] = palette[indices[i]];
            return result;
        }
    }
}
