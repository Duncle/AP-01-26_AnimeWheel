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

// Each stage owns its range. Totals can exceed the 32-bit per-spin representation.
var independent = new SpinTimings();
independent.Elimination[0] = new(50, 10001, 12000);
independent.Tournament[0] = new(0, 10002, 13000);
independent.Tournament[3] = new(3, 1, 1);
Check(independent.Valid(), "Independent stage times were rejected");
var longRun = WheelSession.Estimate(WheelMode.Elimination, 1000, 2, 1, int.MaxValue);
Check(longRun == (999, 999L, 999L * int.MaxValue), "Duration sum overflowed");
independent.Elimination[0].Min = 13000;
Check(!independent.Valid(), "Inverted range accepted");
independent.Elimination[0].Min = 0;
Check(!independent.Valid(), "Zero seconds accepted");
var participants = Enumerable.Range(1, 12).Select(i => new WheelCandidate { Id = i.ToString(), Name = i.ToString() });
foreach (var mode in Enum.GetValues<WheelMode>())
{
    var session = WheelSession.Create(participants, "long", mode, 2, 10001, int.MaxValue);
    Check(session.Duration() == (10001, int.MaxValue), "Long range changed");
    Check(session.Prepare(() => 0).Seconds == 10001, "Long range was not used");
}
Console.WriteLine("Independent stages and long durations OK");

// A uniform range overrides the stages. A zero range selects the saved timing rules.
foreach (var mode in Enum.GetValues<WheelMode>())
foreach (int uniform in new[] { 0, 7 })
{
    var entries = Enumerable.Range(1, 5).Select(i => new WheelCandidate
        { Id = i.ToString(), Name = i.ToString(), Weight = 1 });
    var spin = WheelSession.Create(entries, "audit", mode, 2, uniform, uniform, new SpinTimings(), true);
    spin.ManifestHash = WheelAudit.ManifestHash(spin);
    spin.FriendCode = "challenge";
    spin.InitializeDraw(() => 4);
    while (spin.Active)
    {
        var duration = spin.Duration();
        if (uniform > 0)
            Check(duration == (7, 7), "Uniform range was ignored");
        else if (mode == WheelMode.Elimination)
            Check(duration == (spin.Remaining >= 5 ? (8, 15) : spin.Remaining >= 3 ? (15, 25) : (45, 60)),
                "Wrong threshold for remaining participants");
        else if (mode == WheelMode.Tournament)
        {
            var rule = spin.Timings.Tournament[(int)spin.Matches[spin.NextMatch].Stage];
            Check(duration == (rule.Min, rule.Max), "Wrong tournament stage");
        }
        else
            Check(duration == (8, 8), "Existing ordinary presets must retain their default duration");
        Check(spin.Apply(spin.Prepare(() => 4).Number), "Failed to apply draw");
    }
    Check(WheelAudit.ManifestMatches(spin) && WheelAudit.Replays(spin), "Replay failed");
    var block = WheelAudit.BatchId(spin, 0);
    spin.FriendCode = "changed";
    Check(WheelAudit.ManifestMatches(spin) && WheelAudit.BatchId(spin, 0) != block, "Friend code binding failed");
    spin.Candidates[0].Weight++;
    Check(!WheelAudit.ManifestMatches(spin), "Modified odds were accepted");
    Console.WriteLine($"{mode} timing and audit OK ({uniform})");
}
