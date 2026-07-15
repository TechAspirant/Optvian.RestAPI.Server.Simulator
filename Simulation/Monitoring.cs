namespace Optvian.RestAPI.Server.Simulator.Simulation;

// ---- Running orders card -----------------------------------------------

public sealed record RunningOrder(
    int Position,
    string OrderNumber,
    string TypeNo,
    string TypeDescription,
    string Index,
    int OkPieces,
    int TargetPieces,
    double ProgressPercent,
    string Status);

public sealed record RunningOrdersResponse(
    string MachineId,
    string MachineName,
    DateTime GeneratedAt,
    IReadOnlyList<RunningOrder> Orders);

// ---- Shift card --------------------------------------------------------

public sealed record ShiftInfo(
    string MachineId,
    string MachineName,
    DateTime ShiftStart,
    DateTime Now,
    string TotalTime,
    double TotalTimeSeconds,
    IReadOnlyList<string> Operators,
    string MachineState,
    string Remark,
    int OkPieces,
    int NokPieces,
    int TotalPieces,
    double NokPercent,
    double NokWarnPercent,
    double NokMaxPercent);

// ---- Shift characteristics card (OEE gauges) ---------------------------

public sealed record MetricGauge(
    string Key,
    string Label,
    double Value,
    double Target,
    double Min,
    double Max,
    string Status);

public sealed record ShiftCharacteristics(
    string MachineId,
    string MachineName,
    MetricGauge Oee,
    MetricGauge Availability,   // EA
    MetricGauge Performance,    // PE
    MetricGauge Quality);       // QR

// ---- Machine performance card (time series) ----------------------------

public sealed record PerformancePoint(
    DateTime Timestamp,
    int TargetPerHour,
    int TotalPerHour,
    int OkPerHour,
    int NokPerHour);

public sealed record PerformanceResponse(
    string MachineId,
    string MachineName,
    string Range,
    DateTime StartDateTime,
    DateTime EndDateTime,
    int TargetPerHour,
    IReadOnlyList<PerformancePoint> Points);

// ---- OK per hour / day / week cards ------------------------------------

public sealed record HourlyOutput(
    DateTime Hour,
    string Label,
    int Ok,
    int Nok,
    int Target,
    double OkPerHour);

public sealed record DailyOutput(
    DateTime Date,
    string Label,
    int Ok,
    int Nok,
    int Target,
    double OkPerHour);

public sealed record WeeklyOutput(
    int Year,
    int IsoWeek,
    string Label,
    long Ok,
    long Nok,
    long Target,
    double IoPerHour);

public sealed record SeriesResponse<T>(
    string MachineId,
    string MachineName,
    string Scope,
    DateTime GeneratedAt,
    IReadOnlyList<T> Points);
