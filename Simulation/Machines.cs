namespace Optvian.RestAPI.Server.Simulator.Simulation;

/// <summary>A physical asset on the shop floor.</summary>
public sealed record Machine(string Id, string Name, string Line, string Type);

/// <summary>
/// Static roster of the plant. IDs mirror the dashboards (MCN####) plus the
/// named process units that appear in the production / alarm tables.
/// </summary>
public static class Plant
{
    public const string Organisation = "Optvian Foods Pvt. Ltd.";

    public static readonly string[] Recipes =
    {
        "SNUS-Blend-A", "SNUS-Blend-B", "Cola-Classic-330", "Energy-Boost-250",
        "Sparkling-Water-500", "Cold-Brew-Coffee-200", "Isotonic-Lime-330"
    };

    public static readonly string[] AlarmTypes =
    {
        "Motor Overload", "Low Air Pressure", "Conveyor Jam", "Vision Reject High",
        "Fill Level Deviation", "Seamer Torque Fault", "Temperature High",
        "E-Stop Triggered", "Photo-eye Blocked", "Lubrication Low"
    };

    /// <summary>Numbered canning machines shown in the OEE / production charts.</summary>
    public static readonly Machine[] CanningMachines =
    {
        new("MCN0001", "Filler Unit 01",    "Line-1", "Filler"),
        new("MCN0002", "Filler Unit 02",    "Line-1", "Filler"),
        new("MCN0003", "Seamer Unit 03",    "Line-1", "Seamer"),
        new("MCN0004", "Seamer Unit 04",    "Line-2", "Seamer"),
        new("MCN0005", "Pasteurizer 05",    "Line-2", "Pasteurizer"),
        new("MCN0006", "Labeller 06",       "Line-2", "Labeller"),
        new("MCN0009", "Palletizer 09",     "Line-3", "Palletizer"),
        new("MCN0010", "Depalletizer 10",   "Line-3", "Depalletizer"),
        new("MCN0015", "Rinser Unit 15",    "Line-3", "Rinser"),
        new("MCN0020", "Case Packer 20",    "Line-4", "Packer"),
    };

    /// <summary>Named process units from the production / alarm tables.</summary>
    public static readonly Machine[] ProcessUnits =
    {
        new("SNUS1",         "Snus Dosing 1",   "Line-1", "Dosing"),
        new("SNUS2",         "Snus Dosing 2",   "Line-1", "Dosing"),
        new("SNUS3",         "Snus Dosing 3",   "Line-2", "Dosing"),
        new("SNUS4",         "Snus Dosing 4",   "Line-2", "Dosing"),
        new("PLANT",         "Plant Overall",   "Plant",  "Aggregate"),
        new("CHECKWEIGHER",  "Check Weigher",   "Line-3", "Inspection"),
        new("LABELINGMACHINE", "Labeling Machine", "Line-4", "Labeller"),
    };

    public static IEnumerable<Machine> AllMachines =>
        CanningMachines.Concat(ProcessUnits);
}
