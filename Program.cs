using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.OpenApi.Models;
using Optvian.RestAPI.Server.Simulator.Simulation;

var builder = WebApplication.CreateBuilder(args);

// Bind to 0.0.0.0:<port>. Port from --port / PORT env / default 8080.
string port = builder.Configuration["port"]
              ?? Environment.GetEnvironmentVariable("PORT")
              ?? "8080";
builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    o.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.Never;
    o.SerializerOptions.WriteIndented = true;
});

builder.Services.AddSingleton<Simulator>();
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c => c.SwaggerDoc("v1", new OpenApiInfo
{
    Title = "Optvian REST API Server Simulator",
    Version = "v1",
    Description = "Simulated Industrial + Shop-floor automation telemetry (OEE, Production, Alarms). " +
                  "Every request returns fresh, realistic values. Use ?range=live|1h|8h|24h|7d (or Nh/Nd)."
}));

var app = builder.Build();

app.UseCors();
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Simulator v1");
    c.RoutePrefix = "swagger";
});

// Root → redirect to interactive docs.
app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
app.MapGet("/health", () => Results.Ok(new { status = "ok", timeUtc = DateTime.UtcNow, time = DateTime.Now }))
   .WithTags("System");

// Helper to resolve the ?range window once per request.
static TimeWindow W(Simulator sim, string? range) => sim.ResolveWindow(range);

// ---- OEE ----------------------------------------------------------------
var oee = app.MapGroup("/api/oee").WithTags("OEE");
oee.MapGet("/", (Simulator s, string? range) => s.GetOeeSummary(W(s, range)))
   .WithSummary("Plant-level OEE summary (Availability / Performance / Quality + time breakdown).");
oee.MapGet("/machines", (Simulator s, string? range) => s.GetMachineOee(W(s, range)))
   .WithSummary("Per-machine OEE breakdown for the OEE bar chart.");
oee.MapGet("/trend", (Simulator s, string? range) => s.GetOeeTrend(W(s, range ?? "24h")))
   .WithSummary("Historic OEE time series over the range (default 24h).");

// ---- Production ---------------------------------------------------------
var prod = app.MapGroup("/api/production").WithTags("Production");
prod.MapGet("/", (Simulator s, string? range) => s.GetProductionSummary(W(s, range)))
    .WithSummary("Line production report header (actual / good / NG cans, recipe).");
prod.MapGet("/machines", (Simulator s, string? range) => s.GetMachineProduction(W(s, range)))
    .WithSummary("Per-machine can production + total/accept/reject counts.");
prod.MapGet("/trend", (Simulator s, string? range) => s.GetProductionTrend(W(s, range ?? "24h")))
    .WithSummary("Historic production time series over the range (default 24h).");

// ---- Alarms -------------------------------------------------------------
var alarms = app.MapGroup("/api/alarms").WithTags("Alarms");
alarms.MapGet("/", (Simulator s, string? range) => s.GetAlarmSummary(W(s, range)))
      .WithSummary("Alarm summary: high / medium / low / total priority breakdown.");
alarms.MapGet("/machines", (Simulator s, string? range) => s.GetMachineAlarms(W(s, range)))
      .WithSummary("Per-machine alarm counts, most-frequent alarm and downtime.");

// ---- Machine-monitoring dashboard (running orders / shift / OEE / trends) ----
var mon = app.MapGroup("/api/monitor").WithTags("Machine Monitoring");
mon.MapGet("/orders", (Simulator s, string? machine) => s.GetRunningOrders(s.ResolveMachine(machine)))
   .WithSummary("Running orders card: order list with OK pcs vs target and progress.");
mon.MapGet("/shift", (Simulator s, string? machine) => s.GetShift(s.ResolveMachine(machine)))
   .WithSummary("Shift card: start, elapsed, operators, state, OK/NOK counts and NOK%.");
mon.MapGet("/characteristics", (Simulator s, string? machine) => s.GetShiftCharacteristics(s.ResolveMachine(machine)))
   .WithSummary("Shift characteristics card: OEE / EA / PE / QR gauges with targets.");
mon.MapGet("/performance", (Simulator s, string? machine, string? range) =>
        s.GetMachinePerformance(s.ResolveMachine(machine), W(s, range)))
   .WithSummary("Machine performance card: Target/Total/OK/NOK per hour over the range.");
mon.MapGet("/output/hourly", (Simulator s, string? machine, int? count) =>
        s.GetHourlyOutput(s.ResolveMachine(machine), Math.Clamp(count ?? 24, 1, 168)))
   .WithSummary("OK per hour card (default last 24 hours).");
mon.MapGet("/output/daily", (Simulator s, string? machine, int? count) =>
        s.GetDailyOutput(s.ResolveMachine(machine), Math.Clamp(count ?? 7, 1, 90)))
   .WithSummary("OK per day card (default last 7 days).");
mon.MapGet("/output/weekly", (Simulator s, string? machine, int? count) =>
        s.GetWeeklyOutput(s.ResolveMachine(machine), Math.Clamp(count ?? 15, 1, 104)))
   .WithSummary("OK per week card (default last 15 ISO weeks, KW labels).");

// ---- CNC / Spindle-utilization dashboard --------------------------------
var cnc = app.MapGroup("/api/cnc").WithTags("CNC Spindle");
cnc.MapGet("/spindle-utilization", (Simulator s) => s.GetSpindleUtilization())
   .WithSummary("Overall spindle utilization % gauge.");
cnc.MapGet("/spindle-utilization/trend", (Simulator s) => s.GetSpindleTrend())
   .WithSummary("Spindle utilization trend (12 months, Jan–Dec).");
cnc.MapGet("/downtime", (Simulator s) => s.GetDowntimeBreakdown())
   .WithSummary("Downtime donut: Runtime / Downtime / Shift Change counts + percent.");
cnc.MapGet("/machines", (Simulator s) => s.GetMachineWiseUtilization())
   .WithSummary("Machine-wise spindle utilization (all machines, sorted high→low).");
cnc.MapGet("/money-makers", (Simulator s, int? top) => s.GetMoneyMakers(Math.Clamp(top ?? 5, 1, 15)))
   .WithSummary("Top-N machines by spindle utilization (default 5).");
cnc.MapGet("/money-drainers", (Simulator s, int? bottom) => s.GetMoneyDrainers(Math.Clamp(bottom ?? 5, 1, 15)))
   .WithSummary("Bottom-N machines by spindle utilization (default 5).");
cnc.MapGet("/production", (Simulator s) => s.GetCncProduction())
   .WithSummary("Production KPIs (planned/produced/accepted/rejected) + per-machine bars.");
cnc.MapGet("/utilization/pie", (Simulator s) => s.GetUtilizationPie())
   .WithSummary("Small V1/H1/C1/D1 utilization pie.");

// ---- Machines -----------------------------------------------------------
app.MapGet("/api/machines", () => Plant.AllMachines).WithTags("Machines")
   .WithSummary("Static machine roster (id, name, line, type).");

app.Run();
