using AnimeWheel.Domain;

static void Check(bool ok, string detail)
{
    if (!ok)
        throw new Exception(detail);
}

// Enumerate distinct outcomes, weighting each path by its conditional probabilities.
// Recreate the same draw before replaying each path, including any byes.
foreach (var mode in Enum.GetValues<WheelMode>())
foreach (var weights in new[] { new[] { 4, 1, 1 }, new[] { 2, 3, 7, 9, 10 }, new[] { 1, 1, 1, 1, 1, 1, 1 } })
{
    var entries = weights.Select((w, i) => new WheelCandidate { Id = i.ToString(), Name = i.ToString(), Weight = w });
    var wins = new double[weights.Length];
    void Walk(int[] path, double mass)
    {
        var session = WheelSession.Create(entries, "test", mode, 4, 1, 1, null, true);
        if (mode == WheelMode.Tournament)
            session.InitializeDraw(() => 0);
        foreach (int offset in path)
        {
            int k = 0;
            var step = session.Prepare(() => k++ == 0 ? 0 : offset);
            Check(session.Apply(step.Number), "Replay failed");
        }
        if (!session.Active)
        {
            wins[session.Winner] += mass;
            return;
        }
        var options = session.Options();
        int units = options.Sum(o => o.Units);
        int start = 0;
        foreach (var option in options)
        {
            Check(option.Weight == session.LiveWeights[option.Index], "Wrong branch weight");
            double chance = (double)option.Units / units;
            Check(Math.Abs(chance - option.SpinChance) < 1e-12, "Displayed odds differ from draw");
            Walk(path.Append(start).ToArray(), mass * chance);
            start += option.Units;
        }
    }

    Walk(Array.Empty<int>(), 1);
    for (int i = 0; i < wins.Length; i++)
        Check(Math.Abs(wins[i] - (double)weights[i] / weights.Sum()) < 1e-10, $"{mode}: candidate {i}");
    Console.WriteLine($"{mode} {string.Join(",", weights)} OK");
}

foreach (int n in new[] { 9, 17, 32, 63, 400, 1000 })
{
    var entries = Enumerable.Range(0, n).Select(i => new WheelCandidate { Name = i.ToString(), Weight = i + 1 });
    var session = WheelSession.Create(entries, "test", WheelMode.Tournament, 4, 1, 1, null, true);
    var random = new Random(n);
    int Word() => random.Next(65536);
    session.InitializeDraw(Word);
    int[] Weights(int i) => session.MatchOptions(i).Select(o => o.Weight).ToArray();
    var initial = Enumerable.Range(0, session.Matches.Count).Select(Weights).ToArray();
    while (session.Active)
    {
        Check(session.Options().All(o => o.Weight == session.LiveWeights[o.Index]), "Wrong match weights");
        Check(session.Apply(session.Prepare(Word).Number), "Step failed");
        Check(session.LiveWeights.Sum() == n * (n + 1) / 2, "Total weight changed");
    }
    for (int i = 0; i < session.Matches.Count; i++)
        Check(Weights(i).SequenceEqual(initial[i]), $"Historical odds changed for match {i + 1}");
    Console.WriteLine($"{n} participants OK");
}
