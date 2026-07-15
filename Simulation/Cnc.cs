namespace Optvian.RestAPI.Server.Simulator.Simulation;

// ---- Spindle utilization (gauge + trend) -------------------------------

public sealed record SpindleUtilization(
    DateTime GeneratedAt,
    double Percent,
    string Status);

public sealed record SpindleTrendPoint(
    int MonthNumber,
    string Month,
    double Percent);

public sealed record SpindleTrendResponse(
    int Year,
    DateTime GeneratedAt,
    IReadOnlyList<SpindleTrendPoint> Points);

// ---- Downtime donut ----------------------------------------------------

public sealed record DowntimeSegment(string Label, int Count, double Percent);

public sealed record DowntimeBreakdown(
    DateTime GeneratedAt,
    double DowntimePercent,
    int Total,
    DowntimeSegment Runtime,
    DowntimeSegment Downtime,
    DowntimeSegment ShiftChange,
    IReadOnlyList<DowntimeSegment> Segments);

// ---- Machine-wise utilization / makers / drainers ----------------------

public sealed record MachineUtilization(
    int Rank,
    string MachineName,
    string Family,
    double SpindleUtilizationPercent,
    string Band);

public sealed record UtilizationListResponse(
    DateTime GeneratedAt,
    string Scope,
    IReadOnlyList<MachineUtilization> Machines);

// ---- Production overview (KPIs + per-machine bar chart) ----------------

public sealed record ProductionMachine(
    string MachineName,
    int PlannedQuantity,
    int ProducedQuantity,
    int AcceptedQuantity,
    int RejectedQuantity,
    double SpindleUtilizationPercent);

public sealed record ProductionOverview(
    DateTime GeneratedAt,
    int PlannedQuantity,
    int ProducedQuantity,
    int AcceptedQuantity,
    int RejectedQuantity,
    IReadOnlyList<ProductionMachine> ByMachine);

// ---- Small utilization pie (V1/H1/C1/D1) -------------------------------

public sealed record PieSlice(string MachineName, double Percent);

public sealed record UtilizationPie(
    DateTime GeneratedAt,
    IReadOnlyList<PieSlice> Slices);
