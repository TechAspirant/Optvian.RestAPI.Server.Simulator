namespace Optvian.RestAPI.Server.Simulator.Simulation;

/// <summary>A resolved time range for a request.</summary>
public sealed record TimeWindow(string Label, DateTime Start, DateTime End, TimeSpan Interval)
{
    public double Minutes => (End - Start).TotalMinutes;
}

/// <summary>
/// Produces logically-consistent, always-fresh Industrial / Shop-floor telemetry.
/// Every call re-randomises around a stable per-machine baseline plus a diurnal
/// (time-of-day) shape, so results look realistic but differ on every hit.
/// </summary>
public sealed partial class Simulator
{
    private static double Rand(double min, double max) =>
        min + Random.Shared.NextDouble() * (max - min);

    /// <summary>Stable value in [0,1) derived from a string (FNV-1a), constant per process run.</summary>
    private static double Stable(string s)
    {
        uint h = 2166136261;
        foreach (char c in s) { h ^= c; h *= 16777619; }
        return (h % 100000) / 100000.0;
    }

    /// <summary>Day-shift runs a little hotter than nights: factor ~[0.94, 1.04].</summary>
    private static double Diurnal(DateTime t)
    {
        double phase = (t.Hour + t.Minute / 60.0 - 6.0) / 24.0 * 2 * Math.PI;
        return 1.0 + 0.05 * Math.Sin(phase);
    }

    private static double Pct(double frac) => Math.Round(frac * 100.0, 1);

    private static string Status(double oee) =>
        oee >= 0.65 ? "GOOD" : oee >= 0.50 ? "FAIR" : "POOR";

    /// <summary>Coherent Availability / Performance / Quality fractions for a machine at time t.</summary>
    private static (double a, double p, double q) Factors(Machine m, DateTime t)
    {
        double baseline = 0.88 + Stable(m.Id) * 0.10;          // machine "personality" 0.88–0.98
        double d = Diurnal(t);
        double a = Math.Clamp(baseline * d + Rand(-0.06, 0.03), 0.72, 0.985);
        double p = Math.Clamp((0.86 + Stable(m.Id + "p") * 0.10) * d + Rand(-0.08, 0.04), 0.70, 0.985);
        double q = Math.Clamp(0.965 + Stable(m.Id + "q") * 0.03 + Rand(-0.02, 0.01), 0.93, 0.999);
        return (a, p, q);
    }

    /// <summary>Nominal cans/min throughput for a machine.</summary>
    private static double RatePerMin(Machine m) => 18 + Stable(m.Id + "r") * 22; // 18–40

    // ---- Range parsing --------------------------------------------------

    public TimeWindow ResolveWindow(string? range)
    {
        DateTime now = DateTime.Now;
        string r = (range ?? "live").Trim().ToLowerInvariant();

        return r switch
        {
            "live" or "" => new("live", now.AddHours(-8), now, TimeSpan.FromMinutes(30)),
            "1h" => new("1h", now.AddHours(-1), now, TimeSpan.FromMinutes(5)),
            "8h" => new("8h", now.AddHours(-8), now, TimeSpan.FromMinutes(30)),
            "24h" or "1d" => new("24h", now.AddHours(-24), now, TimeSpan.FromHours(1)),
            "7d" or "1w" => new("7d", now.AddDays(-7), now, TimeSpan.FromHours(6)),
            _ => ParseCustom(r, now),
        };
    }

    private static TimeWindow ParseCustom(string r, DateTime now)
    {
        // Accept forms like "48h" or "3d"; otherwise fall back to 24h.
        if (r.Length >= 2 && int.TryParse(r[..^1], out int n) && n > 0)
        {
            if (r.EndsWith('h'))
                return new($"{n}h", now.AddHours(-n), now, TimeSpan.FromHours(Math.Max(1, n / 24.0)));
            if (r.EndsWith('d'))
                return new($"{n}d", now.AddDays(-n), now, TimeSpan.FromHours(Math.Max(6, n * 24 / 28.0)));
        }
        return new("24h", now.AddHours(-24), now, TimeSpan.FromHours(1));
    }

    // ---- OEE ------------------------------------------------------------

    public OeeSummary GetOeeSummary(TimeWindow w)
    {
        var machines = Plant.CanningMachines;
        int planned = (int)Math.Round(w.Minutes);
        int availSum = 0, opSum = 0, downSum = 0;
        double aSum = 0, pSum = 0, qSum = 0;

        foreach (var m in machines)
        {
            var (a, p, q) = Factors(m, w.End);
            int down = (int)Math.Round(planned * (1 - a));
            int op = planned - down;
            availSum += planned; opSum += op; downSum += down;
            aSum += a; pSum += p; qSum += q;
        }

        int n = machines.Length;
        double avA = aSum / n, avP = pSum / n, avQ = qSum / n;
        double oee = avA * avP * avQ;

        return new OeeSummary(
            w.Start, w.End, Pct(oee), Pct(avA), Pct(avP), Pct(avQ),
            Status(oee), new TimeSummary(availSum, opSum, downSum));
    }

    public IReadOnlyList<MachineOee> GetMachineOee(TimeWindow w) =>
        Plant.CanningMachines.Select(m =>
        {
            var (a, p, q) = Factors(m, w.End);
            double oee = a * p * q;
            return new MachineOee(m.Id, m.Name, m.Line, Pct(oee), Pct(a), Pct(p), Pct(q), Status(oee));
        }).ToList();

    public TrendResponse<OeeTrendPoint> GetOeeTrend(TimeWindow w)
    {
        var pts = new List<OeeTrendPoint>();
        var machines = Plant.CanningMachines;
        for (DateTime t = w.Start; t <= w.End; t += w.Interval)
        {
            double a = 0, p = 0, q = 0;
            foreach (var m in machines) { var (ma, mp, mq) = Factors(m, t); a += ma; p += mp; q += mq; }
            int n = machines.Length; a /= n; p /= n; q /= n;
            pts.Add(new OeeTrendPoint(t, Pct(a * p * q), Pct(a), Pct(p), Pct(q)));
        }
        return new TrendResponse<OeeTrendPoint>(w.Label, DateTime.Now, w.Start, w.End, pts);
    }

    // ---- Production -----------------------------------------------------

    private (int actual, int good, int ng) MachineOutput(Machine m, DateTime t, double minutes)
    {
        var (a, p, q) = Factors(m, t);
        int op = (int)Math.Round(minutes * (1 - (1 - a)));         // operating minutes
        int actual = (int)Math.Round(op * RatePerMin(m) * p);
        int ng = (int)Math.Round(actual * (1 - q));
        return (actual, actual - ng, ng);
    }

    public ProductionSummary GetProductionSummary(TimeWindow w)
    {
        int actual = 0, good = 0, ng = 0;
        foreach (var m in Plant.CanningMachines)
        {
            var o = MachineOutput(m, w.End, w.Minutes);
            actual += o.actual; good += o.good; ng += o.ng;
        }
        string recipe = Plant.Recipes[Random.Shared.Next(Plant.Recipes.Length)];
        string line = $"Line-{Random.Shared.Next(1, 5)}";
        return new ProductionSummary(Plant.Organisation, line, recipe, w.Start, w.End, actual, good, ng);
    }

    public IReadOnlyList<MachineProduction> GetMachineProduction(TimeWindow w) =>
        Plant.AllMachines.Select(m =>
        {
            var o = MachineOutput(m, w.End, w.Minutes);
            double rejPct = o.actual == 0 ? 0 : (double)o.ng / o.actual;
            string remarks = rejPct > 0.04 ? "High reject rate — inspect vision system"
                          : rejPct > 0.02 ? "Reject rate slightly elevated"
                          : "Operating within tolerance";
            return new MachineProduction(m.Id, m.Name, m.Line, o.actual, o.actual, o.good, o.ng, remarks);
        }).ToList();

    public TrendResponse<ProductionTrendPoint> GetProductionTrend(TimeWindow w)
    {
        var pts = new List<ProductionTrendPoint>();
        double bucketMin = w.Interval.TotalMinutes;
        for (DateTime t = w.Start; t <= w.End; t += w.Interval)
        {
            int actual = 0, good = 0, ng = 0;
            foreach (var m in Plant.CanningMachines)
            {
                var o = MachineOutput(m, t, bucketMin);
                actual += o.actual; good += o.good; ng += o.ng;
            }
            pts.Add(new ProductionTrendPoint(t, actual, good, ng));
        }
        return new TrendResponse<ProductionTrendPoint>(w.Label, DateTime.Now, w.Start, w.End, pts);
    }

    // ---- Alarms ---------------------------------------------------------

    private int AlarmCountFor(Machine m, TimeWindow w)
    {
        // Roughly scales with window length and inversely with availability.
        var (a, _, _) = Factors(m, w.End);
        double perDay = (1 - a) * 90 + Rand(0, 6);          // worse availability → more alarms
        return Math.Max(0, (int)Math.Round(perDay * (w.Minutes / 1440.0)));
    }

    public AlarmSummary GetAlarmSummary(TimeWindow w)
    {
        int total = 0; double downMin = 0;
        foreach (var m in Plant.CanningMachines)
        {
            total += AlarmCountFor(m, w);
            var (a, _, _) = Factors(m, w.End);
            downMin += w.Minutes * (1 - a);
        }
        int high = (int)Math.Round(total * Rand(0.45, 0.62));
        int low = (int)Math.Round(total * Rand(0.22, 0.38));
        int med = Math.Max(0, total - high - low);
        return new AlarmSummary(w.Start, w.End, high, med, low, total, high,
            Math.Round(downMin / 60.0, 1));
    }

    public IReadOnlyList<MachineAlarm> GetMachineAlarms(TimeWindow w) =>
        Plant.AllMachines.Select(m =>
        {
            int total = AlarmCountFor(m, w);
            var (a, _, _) = Factors(m, w.End);
            int critical = (int)Math.Round(total * Rand(0.4, 0.6));
            string freq = Plant.AlarmTypes[(int)(Stable(m.Id + "alarm") * Plant.AlarmTypes.Length)];
            double downHrs = Math.Round(w.Minutes * (1 - a) / 60.0, 1);
            string remarks = critical > 8 ? "Frequent critical stops — schedule maintenance"
                           : total == 0 ? "No alarms in window"
                           : "Nominal";
            return new MachineAlarm(m.Id, m.Name, m.Line, total, freq, critical, downHrs, remarks);
        }).ToList();
}
