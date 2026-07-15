using System.Globalization;

namespace Optvian.RestAPI.Server.Simulator.Simulation;

/// <summary>
/// Endpoints for the machine-monitoring dashboard (running orders, shift,
/// OEE gauges, machine-performance trend, OK-per hour/day/week).
/// Anchored to a per-machine nominal rate so the cards stay mutually coherent.
/// </summary>
public sealed partial class Simulator
{
    private static readonly string[] OperatorPool =
    {
        "A. Schmidt", "B. Müller", "C. Rossi", "D. Novak",
        "E. Johansson", "F. Weber", "G. Petrov", "H. Silva"
    };

    private static readonly string[] MachineStates =
        { "Normal mode", "Normal mode", "Normal mode", "Normal mode", "Setup", "Idle", "Fault" };

    private static readonly string[] TypeIndexes = { "A317", "A204", "B118", "C502", "D330" };

    /// <summary>Nominal single-machine throughput (pcs/h), ~3400–4000.</summary>
    private static int MachineTargetPerHour(Machine m) => (int)(3400 + Stable(m.Id + "tgt") * 600);

    /// <summary>Nominal line/aggregate throughput (pcs/h) for the output-trend cards.</summary>
    private const int LineTargetPerHour = 7800;

    public Machine ResolveMachine(string? id)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            var found = Plant.AllMachines.FirstOrDefault(
                m => string.Equals(m.Id, id, StringComparison.OrdinalIgnoreCase));
            if (found is not null) return found;
        }
        return Plant.CanningMachines[0];
    }

    private static DateTime ShiftStart(DateTime now) => now.Date; // 00:00 today

    private static string FormatSpan(TimeSpan ts) =>
        $"{(int)ts.TotalHours}h {ts.Minutes}m {ts.Seconds}s";

    private static string GaugeStatus(double value, double target) =>
        value >= target ? "GOOD" : value >= target - 5 ? "WARN" : "POOR";

    // ---- Running orders -------------------------------------------------

    public RunningOrdersResponse GetRunningOrders(Machine m)
    {
        int target = MachineTargetPerHour(m) * 24;                 // one day's worth
        int count = Random.Shared.Next(3, 6);
        var orders = new List<RunningOrder>();

        for (int i = 0; i < count; i++)
        {
            // First order running, one queued, last near-complete, others mixed.
            double frac = i == 0 ? Rand(0.35, 0.80)
                        : i == 1 ? 0.0
                        : i == count - 1 ? Rand(0.90, 0.99)
                        : Rand(0.10, 0.95);
            string status = frac >= 1.0 ? "Completed" : frac <= 0.0 ? "Queued" : "Running";

            int ok = (int)Math.Round(frac * target);
            int typeNo = Random.Shared.Next(1, 9);
            string idx = TypeIndexes[Random.Shared.Next(TypeIndexes.Length)];
            orders.Add(new RunningOrder(
                i + 1,
                $"OrderNumber {Random.Shared.Next(1000, 9999)}",
                $"TestTyp {typeNo}",
                $"TestTyp {typeNo} Description",
                idx,
                ok,
                target,
                Math.Round(frac * 100, 1),
                status));
        }
        return new RunningOrdersResponse(m.Id, m.Name, DateTime.Now, orders);
    }

    // ---- Shift ----------------------------------------------------------

    public ShiftInfo GetShift(Machine m)
    {
        DateTime now = DateTime.Now;
        DateTime start = ShiftStart(now);
        TimeSpan elapsed = now - start;
        double hours = Math.Max(0.05, elapsed.TotalHours);

        var (a, p, q) = Factors(m, now);
        double total = MachineTargetPerHour(m) * hours * a * p;
        int ok = (int)Math.Round(total * q);
        int nok = (int)Math.Round(total * (1 - q));
        int tot = ok + nok;
        double nokPct = tot == 0 ? 0 : Math.Round((double)nok / tot * 100, 2);

        int opCount = Random.Shared.Next(1, 4);
        var operators = Enumerable.Range(0, opCount)
            .Select(_ => OperatorPool[Random.Shared.Next(OperatorPool.Length)])
            .Distinct().ToList();

        return new ShiftInfo(
            m.Id, m.Name, start, now, FormatSpan(elapsed), Math.Round(elapsed.TotalSeconds, 0),
            operators, MachineStates[Random.Shared.Next(MachineStates.Length)], "-",
            ok, nok, tot, nokPct, 5.0, 6.25);
    }

    // ---- Shift characteristics (OEE gauges) -----------------------------

    public ShiftCharacteristics GetShiftCharacteristics(Machine m)
    {
        double ea = Math.Round(Rand(98.0, 99.9), 1);   // Equipment Availability
        double pe = Math.Round(Rand(96.0, 99.6), 1);   // Performance Efficiency
        double qr = Math.Round(Rand(95.5, 99.2), 1);   // Quality Rate
        double oee = Math.Round(ea * pe * qr / 10000.0, 1);

        return new ShiftCharacteristics(
            m.Id, m.Name,
            new MetricGauge("OEE", "OEE [%]", oee, 95.0, 0, 100, GaugeStatus(oee, 95.0)),
            new MetricGauge("EA", "EA [%]", ea, 100.0, 0, 100, GaugeStatus(ea, 100.0)),
            new MetricGauge("PE", "PE [%]", pe, 100.0, 0, 100, GaugeStatus(pe, 100.0)),
            new MetricGauge("QR", "QR [%]", qr, 95.0, 0, 100, GaugeStatus(qr, 95.0)));
    }

    // ---- Machine performance (time series) ------------------------------

    public PerformanceResponse GetMachinePerformance(Machine m, TimeWindow w)
    {
        int target = MachineTargetPerHour(m);
        var pts = new List<PerformancePoint>();
        for (DateTime t = w.Start; t <= w.End; t += w.Interval)
        {
            var (a, p, q) = Factors(m, t);
            int totalPh = (int)Math.Round(target * a * p * Rand(0.96, 1.03));
            int okPh = (int)Math.Round(totalPh * q);
            pts.Add(new PerformancePoint(t, target, totalPh, okPh, totalPh - okPh));
        }
        return new PerformanceResponse(m.Id, m.Name, w.Label, w.Start, w.End, target, pts);
    }

    // ---- OK per hour ----------------------------------------------------

    public SeriesResponse<HourlyOutput> GetHourlyOutput(Machine m, int count)
    {
        DateTime now = DateTime.Now;
        DateTime hour0 = new(now.Year, now.Month, now.Day, now.Hour, 0, 0);
        var pts = new List<HourlyOutput>();

        for (int i = count - 1; i >= 0; i--)
        {
            DateTime h = hour0.AddHours(-i);
            var (a, p, q) = Factors(m, h);
            int total = (int)Math.Round(LineTargetPerHour * a * p * Diurnal(h) * Rand(0.9, 1.05));
            int ok = (int)Math.Round(total * q);
            pts.Add(new HourlyOutput(h, h.ToString("h tt", CultureInfo.InvariantCulture),
                ok, total - ok, LineTargetPerHour, ok));
        }
        return new SeriesResponse<HourlyOutput>(m.Id, m.Name, "hourly", now, pts);
    }

    // ---- OK per day -----------------------------------------------------

    public SeriesResponse<DailyOutput> GetDailyOutput(Machine m, int count)
    {
        DateTime now = DateTime.Now;
        var pts = new List<DailyOutput>();

        for (int i = count - 1; i >= 0; i--)
        {
            DateTime d = now.Date.AddDays(-i);
            double weekend = d.DayOfWeek is DayOfWeek.Sunday ? 0.35
                           : d.DayOfWeek is DayOfWeek.Saturday ? 0.75 : 1.0;
            double factor = (0.82 + Stable($"{d:yyyyMMdd}") * 0.14) * weekend; // availability-ish
            double opHours = 24 * factor;
            var (_, _, q) = Factors(m, d.AddHours(12));
            int total = (int)Math.Round(LineTargetPerHour * opHours);
            int ok = (int)Math.Round(total * q);
            double okPerHour = opHours < 0.1 ? 0 : Math.Round(ok / opHours, 0);
            pts.Add(new DailyOutput(d, d.ToString("M/d", CultureInfo.InvariantCulture),
                ok, total - ok, LineTargetPerHour * 24, okPerHour));
        }
        return new SeriesResponse<DailyOutput>(m.Id, m.Name, "daily", now, pts);
    }

    // ---- OK per week ----------------------------------------------------

    public SeriesResponse<WeeklyOutput> GetWeeklyOutput(Machine m, int count)
    {
        DateTime now = DateTime.Now;
        var pts = new List<WeeklyOutput>();

        for (int i = count - 1; i >= 0; i--)
        {
            DateTime d = now.Date.AddDays(-7 * i);
            int week = ISOWeek.GetWeekOfYear(d);
            int year = ISOWeek.GetYear(d);
            // Stable per-week factor gives natural highs and the occasional low (holiday) week.
            double factor = 0.45 + Stable($"{year}-KW{week}") * 0.75;   // 0.45–1.20
            double opHours = 7 * 24 * (0.80 + Stable($"{year}W{week}a") * 0.12) * Math.Min(1.0, factor);
            var (_, _, q) = Factors(m, d.AddHours(12));
            long total = (long)Math.Round(LineTargetPerHour * opHours);
            long ok = (long)Math.Round(total * q);
            double ioPerHour = opHours < 0.1 ? 0 : Math.Round(ok / opHours, 0);
            pts.Add(new WeeklyOutput(year, week,
                $"KW{week} {year}", ok, total - ok, (long)LineTargetPerHour * 7 * 24, ioPerHour));
        }
        return new SeriesResponse<WeeklyOutput>(m.Id, m.Name, "weekly", now, pts);
    }
}
