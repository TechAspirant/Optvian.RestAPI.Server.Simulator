using System.Globalization;

namespace Optvian.RestAPI.Server.Simulator.Simulation;

/// <summary>
/// Endpoints for the CNC / spindle-utilization dashboard: overall spindle %,
/// monthly trend, downtime donut, machine-wise utilization, money makers/drainers,
/// production KPIs and the small V1/H1/C1/D1 pie.
/// Each machine has a stable baseline so rankings stay realistic while values
/// wiggle on every request.
/// </summary>
public sealed partial class Simulator
{
    private static readonly (string Name, string Family)[] CncMachines =
    {
        ("VMC A", "VMC"), ("VMC B", "VMC"), ("VMC C", "VMC"), ("VMC D", "VMC"),
        ("HMC A", "HMC"), ("HMC B", "HMC"), ("HMC C", "HMC"), ("HMC D", "HMC"),
        ("CNC A", "CNC"), ("CNC B", "CNC"), ("CNC C", "CNC"), ("CNC Lathe A", "CNC Lathe"),
        ("Die Cast A", "Die Cast"), ("Die Cast B", "Die Cast"), ("Die Cast C", "Die Cast"),
    };

    // Representative machines for the production bar chart and the small pie.
    private static readonly string[] RepMachines = { "V1", "H1", "C1", "D1" };

    /// <summary>Stable per-machine baseline utilization with a light family bias.</summary>
    private static double BaseUtil(string name, string family)
    {
        double fam = family switch
        {
            "VMC" => 70, "CNC Lathe" => 50, "HMC" => 42, "CNC" => 32, "Die Cast" => 43, _ => 45
        };
        double spread = family switch { "CNC" => 42, "HMC" => 36, "VMC" => 18, _ => 14 };
        return fam + Stable(name) * spread;
    }

    private static double MachineUtilNow(string name, string family) =>
        Math.Round(Math.Clamp(BaseUtil(name, family) + Rand(-2.5, 2.5), 15, 92), 2);

    private static string Band(double util) =>
        util >= 60 ? "GOOD" : util >= 45 ? "FAIR" : "POOR";

    private List<MachineUtilization> UtilizationSnapshot()
    {
        var list = CncMachines
            .Select(m => (m.Name, m.Family, Util: MachineUtilNow(m.Name, m.Family)))
            .OrderByDescending(x => x.Util)
            .Select((x, i) => new MachineUtilization(i + 1, x.Name, x.Family, x.Util, Band(x.Util)))
            .ToList();
        return list;
    }

    // ---- Spindle utilization gauge + trend ------------------------------

    public SpindleUtilization GetSpindleUtilization()
    {
        double avg = Math.Round(CncMachines.Average(m => MachineUtilNow(m.Name, m.Family)), 2);
        return new SpindleUtilization(DateTime.Now, avg,
            avg >= 60 ? "GOOD" : avg >= 45 ? "FAIR" : "LOW");
    }

    public SpindleTrendResponse GetSpindleTrend()
    {
        DateTime now = DateTime.Now;
        var pts = new List<SpindleTrendPoint>();
        for (int mo = 1; mo <= 12; mo++)
        {
            // Gentle upward ramp across the year plus per-request noise.
            double val = Math.Clamp(34 + (mo - 1) * 2.1 + Rand(-3.5, 3.5), 20, 72);
            string label = new DateTime(now.Year, mo, 1).ToString("MMM", CultureInfo.InvariantCulture);
            pts.Add(new SpindleTrendPoint(mo, label, Math.Round(val, 2)));
        }
        return new SpindleTrendResponse(now.Year, now, pts);
    }

    // ---- Downtime donut -------------------------------------------------

    public DowntimeBreakdown GetDowntimeBreakdown()
    {
        int total = Random.Shared.Next(140, 175);
        double runPct = Rand(38, 46);
        double downPct = Rand(30, 38);
        double shiftPct = Math.Max(6, 100 - runPct - downPct);

        int run = (int)Math.Round(total * runPct / 100);
        int down = (int)Math.Round(total * downPct / 100);
        int shift = Math.Max(0, total - run - down);

        var runtime = new DowntimeSegment("Runtime", run, Math.Round(100.0 * run / total, 2));
        var downtime = new DowntimeSegment("Downtime", down, Math.Round(100.0 * down / total, 2));
        var shiftChange = new DowntimeSegment("Shift Change", shift, Math.Round(100.0 * shift / total, 2));

        double downtimePercent = Math.Round(downtime.Percent + shiftChange.Percent, 2); // non-runtime
        return new DowntimeBreakdown(DateTime.Now, downtimePercent, total, runtime, downtime, shiftChange,
            new[] { runtime, downtime, shiftChange });
    }

    // ---- Machine-wise / makers / drainers -------------------------------

    public UtilizationListResponse GetMachineWiseUtilization()
    {
        var list = UtilizationSnapshot();
        return new UtilizationListResponse(DateTime.Now, "machine-wise", list);
    }

    public UtilizationListResponse GetMoneyMakers(int top)
    {
        var list = UtilizationSnapshot().Take(top)
            .Select((x, i) => x with { Rank = i + 1 }).ToList();
        return new UtilizationListResponse(DateTime.Now, "money-makers", list);
    }

    public UtilizationListResponse GetMoneyDrainers(int bottom)
    {
        var list = UtilizationSnapshot()
            .OrderBy(x => x.SpindleUtilizationPercent).Take(bottom)
            .Select((x, i) => x with { Rank = i + 1 }).ToList();
        return new UtilizationListResponse(DateTime.Now, "money-drainers", list);
    }

    // ---- Production overview (KPIs + bar chart) -------------------------

    public ProductionOverview GetCncProduction()
    {
        var byMachine = new List<ProductionMachine>();
        int planTot = 0, prodTot = 0, accTot = 0, rejTot = 0;

        foreach (var name in RepMachines)
        {
            int planned = Random.Shared.Next(1150, 1500);
            int produced = (int)Math.Round(planned * Rand(0.92, 1.06));
            int rejected = (int)Math.Round(produced * Rand(0.004, 0.028));
            int accepted = produced - rejected;
            double util = Math.Round(Rand(44, 66), 2);

            byMachine.Add(new ProductionMachine(name, planned, produced, accepted, rejected, util));
            planTot += planned; prodTot += produced; accTot += accepted; rejTot += rejected;
        }
        return new ProductionOverview(DateTime.Now, planTot, prodTot, accTot, rejTot, byMachine);
    }

    // ---- Small utilization pie ------------------------------------------

    public UtilizationPie GetUtilizationPie() =>
        new(DateTime.Now, RepMachines
            .Select(n => new PieSlice(n, Math.Round(Rand(44, 66), 2)))
            .ToList());
}
