namespace LssTraining.Web.Models
{
    public class CapacitySummary
    {
        public int TotalDevices { get; set; }
        public int TotalProcesses { get; set; }
        public int TotalEmployees { get; set; }
        public int TotalProductFamilies { get; set; }
        public bool IsDatabaseConnected { get; set; }
        public string? ErrorMessage { get; set; }
    }

    public class ManpowerBySection
    {
        public string SectionCode { get; set; } = string.Empty;
        public int EmployeeCount { get; set; }
    }

    public class ProcessArea
    {
        public string Area { get; set; } = string.Empty;
        public int ProcessCount { get; set; }
    }

    public class DeviceGroup
    {
        public string DeviceGroupCode { get; set; } = string.Empty;
        public string DeviceGroupName { get; set; } = string.Empty;
    }

    public class ProductDeviceItem
    {
        public string DeviceCode { get; set; } = string.Empty;
        public string DeviceName { get; set; } = string.Empty;
        public string DeviceGroupCode { get; set; } = string.Empty;
        public string DeviceGroupName { get; set; } = string.Empty;
        public int StepCount { get; set; }
        public string DisplayText => $"{DeviceCode} - {DeviceName} ({DeviceGroupCode}) [{StepCount} steps]";
    }

    public class ProcessRoutingStep
    {
        public string DeviceCode { get; set; } = string.Empty;
        public string DeviceName { get; set; } = string.Empty;
        public string DeviceGroupCode { get; set; } = string.Empty;
        public int Seq { get; set; }
        public string ProcCode { get; set; } = string.Empty;
        public string ProcName { get; set; } = string.Empty;
        public string Area { get; set; } = string.Empty;
        public string MachCode { get; set; } = string.Empty;
        public string MachName { get; set; } = string.Empty;
        public decimal UPH { get; set; }
        public decimal LaborHour { get; set; }
        public decimal LimitReject { get; set; }
        public decimal DemandUnits { get; set; }
        public int InputDemandUnits { get; set; }
        public string DemandPeriod { get; set; } = "Weekly";
        public decimal MachineHoursRequired { get; set; }
        public decimal LaborHoursRequired { get; set; }
        public bool IsMachineStep { get; set; }

        public decimal LiveStepYieldRate { get; set; } = 1.0m;
        public decimal CumulativeDownstreamYield { get; set; } = 1.0m;
        public decimal GrossYieldInflatedUnits => CumulativeDownstreamYield > 0 ? DemandUnits / CumulativeDownstreamYield : DemandUnits;
        public decimal GrossMachineHoursRequired => CumulativeDownstreamYield > 0 ? MachineHoursRequired / CumulativeDownstreamYield : MachineHoursRequired;
    }

    public class SimulationDemand
    {
        public string SelectionType { get; set; } = "Family";
        public string? DeviceGroupCode { get; set; }
        public string? DeviceCode { get; set; }
        public int DemandQuantity { get; set; }
        public string DemandPeriod { get; set; } = "Weekly";
    }

    public class SimulationInput
    {
        public List<SimulationDemand> Demands { get; set; } = new();
        public decimal OvertimeLimitPercent { get; set; } = 10m;
        public string ShiftSystem { get; set; } = "5-2";
        public int ShiftsPerDay { get; set; } = 3;
        public int WorkingWeeksPerYear { get; set; } = 52;
        public string YearlyBreakdownMode { get; set; } = "CapacityFill";

        public bool EnableLiveTelemetry { get; set; } = true;
        public decimal LiveOeeAvailabilityFactor { get; set; } = 0.915m;
        public decimal LiveAttendanceRatio { get; set; } = 0.965m;
        public decimal DefaultStageScrapRate { get; set; } = 0.0018m;

        public int EffectiveWeeksPerYear => WorkingWeeksPerYear is >= 1 and <= 53 ? WorkingWeeksPerYear : 52;
        public bool HasYearlyDemand => Demands != null && Demands.Any(d => d.DemandQuantity > 0 && string.Equals(d.DemandPeriod, "Yearly", StringComparison.OrdinalIgnoreCase));
        public int WorkingDays => ShiftSystem == "6-1" ? 6 : 5;

        // Standard operator shift duration (7.25 net working hours per shift)
        public decimal NormalHoursPerShift => 7.25m;
        public decimal AvailableHoursPerPerson => WorkingDays * NormalHoursPerShift;
        public decimal AvailableMachineHours => WorkingDays * ShiftsPerDay * NormalHoursPerShift;
    }

    public class ProcessManpowerResult
    {
        public string ProcCode { get; set; } = string.Empty;
        public string ProcName { get; set; } = string.Empty;
        public decimal TotalLaborHoursRequired { get; set; }
        public int HeadcountZeroOvertime { get; set; }
        public int HeadcountWithOvertime { get; set; }
        public decimal AvailableHoursPerPerson { get; set; }
    }

    public class MachineCapacityResult
    {
        public string MachCode { get; set; } = string.Empty;
        public string MachName { get; set; } = string.Empty;
        public string Area { get; set; } = string.Empty;
        public decimal RequiredHours { get; set; }
        public decimal AvailableNormalHours { get; set; }
        public decimal AvailableOvertimeHours { get; set; }
        public decimal TotalAvailableHours => AvailableNormalHours + AvailableOvertimeHours;
        public decimal ShortageOrSurplus => TotalAvailableHours - RequiredHours;
        public bool IsCapacityMet => ShortageOrSurplus >= 0;
        public decimal UtilizationPercent => TotalAvailableHours > 0 ? (RequiredHours / TotalAvailableHours) * 100m : 0m;

        public decimal GrossYieldInflatedRequiredHours { get; set; }
        public decimal LiveOeeFactor { get; set; } = 0.915m;
        public decimal LiveAttendanceFactor { get; set; } = 0.965m;
        public decimal LiveRunningAvailableHours => TotalAvailableHours * LiveOeeFactor * LiveAttendanceFactor;
        public decimal EffectiveRequiredHours => GrossYieldInflatedRequiredHours > 0 ? GrossYieldInflatedRequiredHours : RequiredHours;
        public decimal LiveShortageOrSurplus => LiveRunningAvailableHours - EffectiveRequiredHours;
        public decimal LiveUtilizationPercent => LiveRunningAvailableHours > 0 ? (EffectiveRequiredHours / LiveRunningAvailableHours) * 100m : 0m;
    }

    public class WeeklyDemandBreakdown
    {
        public int WeekNumber { get; set; }
        public long PlannedDemandUnits { get; set; }
        public long NormalCapacityUnits { get; set; }
        public long OvertimeCapacityUnits { get; set; }
        public long TotalScheduledUnits => NormalCapacityUnits + OvertimeCapacityUnits;
        public long ShortageUnits { get; set; }
        public long CumulativeUnits { get; set; }
        public long RemainingYearlyDemand { get; set; }
        public decimal BottleneckHoursUsed { get; set; }
        public decimal BottleneckNormalHours { get; set; }
        public decimal BottleneckTotalHours { get; set; }
        public decimal UtilizationPercent => BottleneckTotalHours > 0 ? (BottleneckHoursUsed / BottleneckTotalHours) * 100m : 0m;
        public int RequiredHeadcount { get; set; }
        public string Status { get; set; } = "Normal";
    }

    public class SimulationResult
    {
        public decimal RequiredHours { get; set; }
        public decimal AvailableNormalHours { get; set; }
        public decimal AvailableOvertimeHours { get; set; }
        public decimal TotalAvailableHours => AvailableNormalHours + AvailableOvertimeHours;
        public decimal ShortageOrSurplus => TotalAvailableHours - RequiredHours;
        public bool IsCapacityMet => ShortageOrSurplus >= 0 && Bottlenecks.Count == 0 && TotalYearlyShortageUnits == 0;
        public string Recommendation { get; set; } = string.Empty;

        public bool HasYearlyDemand { get; set; }
        public int WorkingWeeksPerYear { get; set; } = 52;
        public string YearlyBreakdownMode { get; set; } = "CapacityFill";
        public string BottleneckConstraintName { get; set; } = string.Empty;
        public long TotalYearlyDemandUnits { get; set; }
        public long WeeklyNormalCapacityUnits { get; set; }
        public long WeeklyOvertimeCapacityUnits { get; set; }
        public long WeeklyMaxCapacityUnits => WeeklyNormalCapacityUnits + WeeklyOvertimeCapacityUnits;
        public long TotalYearlyDeliverableUnits { get; set; }
        public long TotalYearlyShortageUnits { get; set; }
        public int ActiveProductionWeeks { get; set; }
        public int? CompletionWeek { get; set; }
        public decimal RequiredWeeksAtMaxCapacity { get; set; }
        public List<WeeklyDemandBreakdown> WeeklyBreakdowns { get; set; } = new();

        public decimal OperatorHoursPerShift { get; set; } = 7.25m;
        public decimal TotalLaborHoursRequired => ManpowerResults.Sum(x => x.TotalLaborHoursRequired);

        public List<ProcessManpowerResult> ManpowerResults { get; set; } = new();
        public int TotalHeadcountZeroOvertime { get; set; }
        public int TotalHeadcountWithOvertime { get; set; }

        public List<MachineCapacityResult> MachineResults { get; set; } = new();
        public List<MachineCapacityResult> Bottlenecks { get; set; } = new();
        public List<ProcessRoutingStep> RoutingSteps { get; set; } = new();
        public int TotalDevicesSimulated { get; set; }
        public int TotalStepsSimulated => RoutingSteps.Count;
    }
}
