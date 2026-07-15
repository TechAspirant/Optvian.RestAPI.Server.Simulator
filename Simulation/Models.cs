namespace Optvian.RestAPI.Server.Simulator.Simulation;

// ---- OEE ---------------------------------------------------------------

public sealed record TimeSummary(
    int AvailableTimeMinutes,
    int ActualOperatingTimeMinutes,
    int DownTimeMinutes);

public sealed record OeeSummary(
    DateTime StartDateTime,
    DateTime EndDateTime,
    double OverallOee,
    double Availability,
    double Performance,
    double Quality,
    string Status,
    TimeSummary TimeSummary);

public sealed record MachineOee(
    string MachineId,
    string MachineName,
    string Line,
    double OverallOee,
    double Availability,
    double Performance,
    double Quality,
    string Status);

// ---- Production --------------------------------------------------------

public sealed record ProductionSummary(
    string Organisation,
    string LineNumber,
    string Recipe,
    DateTime StartDateTime,
    DateTime EndDateTime,
    int LineActualCanProduction,
    int LineGoodCanProduction,
    int LineNgCanProduction);

public sealed record MachineProduction(
    string MachineId,
    string MachineName,
    string Line,
    int Production,
    int TotalCount,
    int AcceptCount,
    int RejectCount,
    string Remarks);

// ---- Alarms ------------------------------------------------------------

public sealed record AlarmSummary(
    DateTime StartDateTime,
    DateTime EndDateTime,
    int HighPriority,
    int MediumPriority,
    int LowPriority,
    int Total,
    int CriticalHighAlarms,
    double LineDownTimeHours);

public sealed record MachineAlarm(
    string MachineId,
    string MachineName,
    string Line,
    int TotalAlarms,
    string MostFrequentAlarm,
    int CriticalHighAlarms,
    double DownTimeHours,
    string Remarks);

// ---- Time series (historic) --------------------------------------------

public sealed record OeeTrendPoint(
    DateTime Timestamp,
    double OverallOee,
    double Availability,
    double Performance,
    double Quality);

public sealed record ProductionTrendPoint(
    DateTime Timestamp,
    int ActualCans,
    int GoodCans,
    int NgCans);

// ---- Envelope ----------------------------------------------------------

public sealed record TrendResponse<T>(
    string Range,
    DateTime GeneratedAt,
    DateTime StartDateTime,
    DateTime EndDateTime,
    IReadOnlyList<T> Points);
