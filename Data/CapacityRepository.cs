using Dapper;
using LssTraining.Web.Models;

namespace LssTraining.Web.Data
{
    public class CapacityRepository
    {
        private readonly IDbConnectionFactory _connectionFactory;
        private readonly ILogger<CapacityRepository> _logger;

        public CapacityRepository(IDbConnectionFactory connectionFactory, ILogger<CapacityRepository> logger)
        {
            _connectionFactory = connectionFactory;
            _logger = logger;
        }

        public async Task<CapacitySummary> GetSummaryAsync()
        {
            using var connection = _connectionFactory.CreateConnection();
            var summary = new CapacitySummary();

            try
            {
                summary.TotalDevices = await connection.ExecuteScalarAsync<int>("SELECT COUNT(DISTINCT DeviceCode) FROM dbo.CI_SQ01");
                summary.TotalProcesses = await connection.ExecuteScalarAsync<int>("SELECT COUNT(1) FROM dbo.CI_SQ01");
                summary.TotalEmployees = await connection.ExecuteScalarAsync<int>("SELECT COUNT(1) FROM dbo.CI_Employee");
                summary.TotalProductFamilies = await connection.ExecuteScalarAsync<int>("SELECT COUNT(1) FROM dbo.CI_ProductGroup");
                summary.IsDatabaseConnected = true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to query CI_LSS summary metrics.");
                summary.IsDatabaseConnected = false;
                summary.ErrorMessage = "Unable to connect to SQL Server database CI_LSS. Verify connection settings and service status.";
            }

            return summary;
        }

        public async Task<IEnumerable<ManpowerBySection>> GetManpowerBySectionAsync()
        {
            using var connection = _connectionFactory.CreateConnection();
            try
            {
                const string sql = @"
                    SELECT
                        ISNULL(NULLIF(LTRIM(RTRIM(SECTION_CODE)), ''), 'UNASSIGNED') AS SectionCode,
                        COUNT(1) AS EmployeeCount
                    FROM dbo.CI_Employee
                    GROUP BY ISNULL(NULLIF(LTRIM(RTRIM(SECTION_CODE)), ''), 'UNASSIGNED')
                    ORDER BY EmployeeCount DESC";
                return await connection.QueryAsync<ManpowerBySection>(sql);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load manpower by section from CI_Employee.");
                return Enumerable.Empty<ManpowerBySection>();
            }
        }

        public async Task<IEnumerable<ProcessArea>> GetProcessAreasAsync()
        {
            using var connection = _connectionFactory.CreateConnection();
            try
            {
                const string sql = @"
                    SELECT
                        ISNULL(NULLIF(LTRIM(RTRIM(Area)), ''), 'UNASSIGNED') AS Area,
                        COUNT(1) AS ProcessCount
                    FROM dbo.CI_Process
                    GROUP BY ISNULL(NULLIF(LTRIM(RTRIM(Area)), ''), 'UNASSIGNED')
                    ORDER BY ProcessCount DESC";
                return await connection.QueryAsync<ProcessArea>(sql);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load process areas from CI_Process.");
                return Enumerable.Empty<ProcessArea>();
            }
        }

        public async Task<IEnumerable<DeviceGroup>> GetDeviceGroupsAsync()
        {
            using var connection = _connectionFactory.CreateConnection();
            try
            {
                const string sql = @"
                    SELECT
                        LTRIM(RTRIM(DeviceGroupCode)) AS DeviceGroupCode,
                        LTRIM(RTRIM(ISNULL(DeviceGroupName, DeviceGroupCode))) AS DeviceGroupName
                    FROM dbo.CI_ProductGroup
                    ORDER BY DeviceGroupName";
                return await connection.QueryAsync<DeviceGroup>(sql);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load product families from CI_ProductGroup.");
                return Enumerable.Empty<DeviceGroup>();
            }
        }

        public async Task<IEnumerable<ProductDeviceItem>> GetDevicesAsync(string? deviceGroupCode = null)
        {
            using var connection = _connectionFactory.CreateConnection();
            try
            {
                const string sql = @"
                    SELECT
                        p.DeviceCode,
                        ISNULL(p.DeviceName, p.DeviceCode) AS DeviceName,
                        p.DeviceGroupCode,
                        ISNULL(pg.DeviceGroupName, p.DeviceGroupCode) AS DeviceGroupName,
                        COUNT(sq.Seq) AS StepCount
                    FROM dbo.CI_Product p
                    LEFT JOIN dbo.CI_ProductGroup pg ON p.DeviceGroupCode = pg.DeviceGroupCode
                    INNER JOIN dbo.CI_SQ01 sq ON p.DeviceCode = sq.DeviceCode
                    WHERE (@DeviceGroupCode IS NULL OR @DeviceGroupCode = '' OR p.DeviceGroupCode = @DeviceGroupCode)
                    GROUP BY p.DeviceCode, p.DeviceName, p.DeviceGroupCode, pg.DeviceGroupName
                    HAVING COUNT(sq.Seq) > 0
                    ORDER BY p.DeviceGroupCode, p.DeviceCode";
                return await connection.QueryAsync<ProductDeviceItem>(sql, new { DeviceGroupCode = deviceGroupCode });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load devices from CI_Product / CI_SQ01.");
                return Enumerable.Empty<ProductDeviceItem>();
            }
        }

        public async Task<SimulationResult> RunSimulationAsync(SimulationInput input, int totalEmployees)
        {
            using var connection = _connectionFactory.CreateConnection();
            var result = new SimulationResult();

            int weeksPerYear = input.EffectiveWeeksPerYear;
            string breakdownMode = string.Equals(input.YearlyBreakdownMode, "Levelized", StringComparison.OrdinalIgnoreCase)
                ? "Levelized"
                : "CapacityFill";
            result.WorkingWeeksPerYear = weeksPerYear;
            result.YearlyBreakdownMode = breakdownMode;

            decimal clampedOee = Math.Clamp(input.LiveOeeAvailabilityFactor, 0.10m, 1.00m);
            decimal clampedAttendance = Math.Clamp(input.LiveAttendanceRatio, 0.10m, 1.00m);
            decimal clampedScrap = Math.Clamp(input.DefaultStageScrapRate, 0.00m, 0.50m);

            var machineRequiredHours = new Dictionary<string, decimal>();
            var processLaborHours = new Dictionary<string, decimal>();
            var processNames = new Dictionary<string, string>();

            long totalYearlyUnits = 0L;
            var fixedWeeklyMachineHours = new Dictionary<string, decimal>();
            var yearlyDemandMachineHoursTotal = new Dictionary<string, decimal>();
            var fixedWeeklyProcessLabor = new Dictionary<string, decimal>();
            var yearlyProcessLaborTotal = new Dictionary<string, decimal>();

            var machineNames = new Dictionary<string, (string Name, string Area)>();
            var processAreaLookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                var machRows = await connection.QueryAsync<dynamic>(
                    "SELECT MachCode, MachName, ISNULL(NULLIF(LTRIM(RTRIM(Area)), ''), 'PROD') AS Area FROM dbo.MasterMachines");
                foreach (var m in machRows)
                {
                    string mc = ((string?)m.MachCode)?.Trim() ?? string.Empty;
                    if (!string.IsNullOrEmpty(mc))
                    {
                        machineNames[mc] = (((string?)m.MachName)?.Trim() ?? mc, ((string?)m.Area)?.Trim() ?? "PROD");
                    }
                }

                var procRows = await connection.QueryAsync<dynamic>(
                    "SELECT ProcCode, ISNULL(NULLIF(LTRIM(RTRIM(Area)), ''), 'PROD') AS Area FROM dbo.CI_Process");
                foreach (var pr in procRows)
                {
                    string pc = ((string?)pr.ProcCode)?.Trim() ?? string.Empty;
                    if (!string.IsNullOrEmpty(pc))
                    {
                        processAreaLookup[pc] = ((string?)pr.Area)?.Trim() ?? "PROD";
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Optional master lookup (MasterMachines / CI_Process) partially unavailable.");
            }

            foreach (var demandInput in input.Demands)
            {
                if (demandInput.DemandQuantity <= 0)
                    continue;

                string targetDevice = demandInput.DeviceCode?.Trim() ?? string.Empty;
                string targetGroup = demandInput.DeviceGroupCode?.Trim() ?? string.Empty;

                if (string.IsNullOrWhiteSpace(targetDevice))
                {
                    const string sqlFindMaster = @"
                        SELECT TOP 1 p.DeviceCode
                        FROM dbo.CI_Product p
                        INNER JOIN dbo.CI_SQ01 sq ON p.DeviceCode = sq.DeviceCode
                        WHERE (@DeviceGroupCode IS NULL OR @DeviceGroupCode = '' OR p.DeviceGroupCode = @DeviceGroupCode)
                        GROUP BY p.DeviceCode
                        ORDER BY COUNT(sq.Seq) DESC, p.DeviceCode";
                    targetDevice = await connection.ExecuteScalarAsync<string>(sqlFindMaster, new { DeviceGroupCode = targetGroup }) ?? string.Empty;
                }

                if (string.IsNullOrWhiteSpace(targetDevice))
                    continue;

                const string sqlRouting = @"
                    SELECT
                        sq.DeviceCode,
                        ISNULL(p.DeviceName, sq.DeviceCode) AS DeviceName,
                        ISNULL(p.DeviceGroupCode, @FallbackGroup) AS DeviceGroupCode,
                        sq.Seq,
                        NULLIF(LTRIM(RTRIM(sq.ProcCode)), '') AS RawProcCode,
                        ISNULL(NULLIF(LTRIM(RTRIM(sq.Description)), ''), 'Seq ' + CAST(sq.Seq AS NVARCHAR(10))) AS ProcName,
                        ISNULL(sq.LaborHour, 0) AS LaborHour,
                        ISNULL(sq.MachineHour, 0) AS MachineHour
                    FROM dbo.CI_SQ01 sq
                    LEFT JOIN dbo.CI_Product p ON sq.DeviceCode = p.DeviceCode
                    WHERE sq.DeviceCode = @DeviceCode
                    ORDER BY sq.Seq ASC";

                var routingSteps = (await connection.QueryAsync<dynamic>(sqlRouting, new { DeviceCode = targetDevice, FallbackGroup = targetGroup })).AsList();

                if (routingSteps.Count == 0 && !string.IsNullOrWhiteSpace(targetGroup))
                {
                    const string sqlGroupRouting = @"
                        SELECT
                            sq.DeviceCode,
                            ISNULL(p.DeviceName, sq.DeviceCode) AS DeviceName,
                            ISNULL(p.DeviceGroupCode, @DeviceGroupCode) AS DeviceGroupCode,
                            sq.Seq,
                            NULLIF(LTRIM(RTRIM(sq.ProcCode)), '') AS RawProcCode,
                            ISNULL(NULLIF(LTRIM(RTRIM(sq.Description)), ''), 'Seq ' + CAST(sq.Seq AS NVARCHAR(10))) AS ProcName,
                            ISNULL(sq.LaborHour, 0) AS LaborHour,
                            ISNULL(sq.MachineHour, 0) AS MachineHour
                        FROM dbo.CI_SQ01 sq
                        LEFT JOIN dbo.CI_Product p ON sq.DeviceCode = p.DeviceCode
                        WHERE sq.DeviceCode = (
                            SELECT TOP 1 p2.DeviceCode
                            FROM dbo.CI_Product p2
                            INNER JOIN dbo.CI_SQ01 sq2 ON p2.DeviceCode = sq2.DeviceCode
                            WHERE p2.DeviceGroupCode = @DeviceGroupCode
                            GROUP BY p2.DeviceCode
                            ORDER BY COUNT(sq2.Seq) DESC, p2.DeviceCode
                        )
                        ORDER BY sq.Seq ASC";
                    routingSteps = (await connection.QueryAsync<dynamic>(sqlGroupRouting, new { DeviceGroupCode = targetGroup })).AsList();
                }

                if (routingSteps.Count == 0)
                    continue;

                // Resolve historical device yield from CI_Yield and distribute evenly across routing stages
                decimal perStepYield = 1.0m - clampedScrap;
                if (input.EnableLiveTelemetry)
                {
                    try
                    {
                        var avgFpy = await connection.ExecuteScalarAsync<decimal?>(
                            "SELECT AVG(FirstPassYield) FROM dbo.CI_Yield WHERE DeviceCode = @DeviceCode AND FirstPassYield > 0",
                            new { DeviceCode = targetDevice });

                        if (avgFpy.HasValue && avgFpy.Value > 0m)
                        {
                            decimal normalizedYield = avgFpy.Value > 1.0m ? avgFpy.Value / 100.0m : avgFpy.Value;
                            normalizedYield = Math.Clamp(normalizedYield, 0.50m, 1.00m);
                            perStepYield = (decimal)Math.Pow((double)normalizedYield, 1.0 / routingSteps.Count);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Could not query CI_Yield for device {DeviceCode}; using default stage scrap rate.", targetDevice);
                    }
                }

                result.TotalDevicesSimulated++;

                int demandQty = demandInput.DemandQuantity;
                bool isYearlyDemand = string.Equals(demandInput.DemandPeriod, "Yearly", StringComparison.OrdinalIgnoreCase);
                string normalizedPeriod = isYearlyDemand ? "Yearly" : "Weekly";
                decimal weeklyEquivalentUnits = isYearlyDemand
                    ? Math.Round((decimal)demandQty / weeksPerYear, 2)
                    : demandQty;
                decimal exactWeeklyUnits = isYearlyDemand
                    ? (decimal)demandQty / weeksPerYear
                    : demandQty;

                if (isYearlyDemand)
                    totalYearlyUnits += demandQty;

                foreach (var step in routingSteps)
                {
                    int seq = (int)step.Seq;
                    string rawProcCode = (string?)step.RawProcCode ?? string.Empty;
                    string procCode = !string.IsNullOrEmpty(rawProcCode) ? rawProcCode : "SEQ-" + seq;
                    string procName = (string)(step.ProcName ?? ("Process Step " + seq));
                    string procArea = !string.IsNullOrEmpty(rawProcCode) && processAreaLookup.TryGetValue(rawProcCode, out var mappedArea)
                        ? mappedArea
                        : "PROD";

                    decimal machineHourPerPcs = step.MachineHour != null ? Convert.ToDecimal(step.MachineHour) : 0m;
                    decimal laborHourPerPcs = step.LaborHour != null ? Convert.ToDecimal(step.LaborHour) : 0m;

                    bool isMachineStep = machineHourPerPcs > 0m;
                    decimal reqMachHours = machineHourPerPcs * exactWeeklyUnits;
                    decimal reqLaborHours = laborHourPerPcs * exactWeeklyUnits;

                    decimal stepUph = machineHourPerPcs > 0m
                        ? Math.Round(1.0m / machineHourPerPcs, 1)
                        : (laborHourPerPcs > 0m ? Math.Round(1.0m / laborHourPerPcs, 1) : 0m);

                    string machCode;
                    string machName;

                    if (isMachineStep)
                    {
                        machCode = "MC-SEQ" + seq;
                        machName = procName + " (Work Center)";

                        if (!machineNames.ContainsKey(machCode))
                            machineNames[machCode] = (machName, procArea);

                        machineRequiredHours[machCode] = machineRequiredHours.GetValueOrDefault(machCode, 0m) + reqMachHours;

                        if (isYearlyDemand)
                            yearlyDemandMachineHoursTotal[machCode] = yearlyDemandMachineHoursTotal.GetValueOrDefault(machCode, 0m) + (machineHourPerPcs * demandQty);
                        else
                            fixedWeeklyMachineHours[machCode] = fixedWeeklyMachineHours.GetValueOrDefault(machCode, 0m) + (machineHourPerPcs * demandQty);
                    }
                    else
                    {
                        machCode = "MANUAL-SEQ" + seq;
                        machName = "Manual Station: " + procName;
                    }

                    string processKey = procName;
                    processLaborHours[processKey] = processLaborHours.GetValueOrDefault(processKey, 0m) + reqLaborHours;
                    processNames[processKey] = procName;

                    if (isYearlyDemand)
                        yearlyProcessLaborTotal[processKey] = yearlyProcessLaborTotal.GetValueOrDefault(processKey, 0m) + (laborHourPerPcs * demandQty);
                    else
                        fixedWeeklyProcessLabor[processKey] = fixedWeeklyProcessLabor.GetValueOrDefault(processKey, 0m) + (laborHourPerPcs * demandQty);

                    result.RoutingSteps.Add(new ProcessRoutingStep
                    {
                        DeviceCode = (string)(step.DeviceCode ?? targetDevice),
                        DeviceName = (string)(step.DeviceName ?? targetDevice),
                        DeviceGroupCode = (string)(step.DeviceGroupCode ?? targetGroup),
                        Seq = seq,
                        ProcCode = procCode,
                        ProcName = procName,
                        Area = procArea,
                        MachCode = machCode,
                        MachName = machName,
                        UPH = stepUph,
                        LaborHour = laborHourPerPcs,
                        LimitReject = perStepYield,
                        LiveStepYieldRate = input.EnableLiveTelemetry ? perStepYield : 1.0m,
                        DemandUnits = weeklyEquivalentUnits,
                        InputDemandUnits = demandQty,
                        DemandPeriod = normalizedPeriod,
                        MachineHoursRequired = reqMachHours,
                        LaborHoursRequired = reqLaborHours,
                        IsMachineStep = isMachineStep
                    });
                }
            }

            // Backward multi-stage yield propagation: upstream stations must process extra units to cover downstream scrap
            var machineGrossRequiredHours = new Dictionary<string, decimal>();
            foreach (var deviceGroup in result.RoutingSteps.GroupBy(r => r.DeviceCode))
            {
                decimal cumulativeYield = 1.0m;
                foreach (var step in deviceGroup.OrderByDescending(r => r.Seq))
                {
                    decimal stepYield = input.EnableLiveTelemetry && step.LiveStepYieldRate is > 0m and <= 1.0m
                        ? step.LiveStepYieldRate
                        : 1.0m;
                    cumulativeYield *= stepYield;
                    step.CumulativeDownstreamYield = cumulativeYield;

                    if (step.IsMachineStep)
                    {
                        machineGrossRequiredHours[step.MachCode] =
                            machineGrossRequiredHours.GetValueOrDefault(step.MachCode, 0m) + step.GrossMachineHoursRequired;
                    }
                }
            }

            foreach (var kvp in machineRequiredHours)
            {
                string machCode = kvp.Key;
                decimal required = kvp.Value;
                var machInfo = machineNames.TryGetValue(machCode, out var info)
                    ? info
                    : (Name: machCode, Area: "PROD");

                var machResult = new MachineCapacityResult
                {
                    MachCode = machCode,
                    MachName = machInfo.Name,
                    Area = machInfo.Area,
                    RequiredHours = required,
                    GrossYieldInflatedRequiredHours = machineGrossRequiredHours.GetValueOrDefault(machCode, required),
                    LiveOeeFactor = input.EnableLiveTelemetry ? clampedOee : 1.0m,
                    LiveAttendanceFactor = input.EnableLiveTelemetry ? clampedAttendance : 1.0m,
                    AvailableNormalHours = input.NormalHoursPerShift * input.WorkingDays * input.ShiftsPerDay
                };
                machResult.AvailableOvertimeHours = machResult.AvailableNormalHours * (input.OvertimeLimitPercent / 100m);

                result.MachineResults.Add(machResult);
                result.RequiredHours += machResult.RequiredHours;
                result.AvailableNormalHours += machResult.AvailableNormalHours;
                result.AvailableOvertimeHours += machResult.AvailableOvertimeHours;

                if (!machResult.IsCapacityMet || (input.EnableLiveTelemetry && machResult.LiveShortageOrSurplus < 0m))
                {
                    result.Bottlenecks.Add(machResult);
                }
            }

            result.OperatorHoursPerShift = input.NormalHoursPerShift;
            decimal availablePerPersonZeroOT = input.AvailableHoursPerPerson;
            decimal availablePerPersonWithOT = input.AvailableHoursPerPerson * (1m + input.OvertimeLimitPercent / 100m);

            foreach (var kvp in processLaborHours)
            {
                var mp = new ProcessManpowerResult
                {
                    ProcCode = kvp.Key,
                    ProcName = processNames.GetValueOrDefault(kvp.Key, kvp.Key),
                    TotalLaborHoursRequired = kvp.Value,
                    AvailableHoursPerPerson = availablePerPersonZeroOT,
                    HeadcountZeroOvertime = kvp.Value > 0m ? (int)Math.Ceiling(kvp.Value / availablePerPersonZeroOT) : 0,
                    HeadcountWithOvertime = kvp.Value > 0m ? (int)Math.Ceiling(kvp.Value / availablePerPersonWithOT) : 0
                };
                result.ManpowerResults.Add(mp);
            }

            result.TotalHeadcountZeroOvertime = result.ManpowerResults.Sum(x => x.HeadcountZeroOvertime);
            result.TotalHeadcountWithOvertime = result.ManpowerResults.Sum(x => x.HeadcountWithOvertime);

            // Theory of Constraints (TOC) weekly breakdown when yearly demand is present
            if (totalYearlyUnits > 0)
            {
                BuildWeeklyBreakdown(
                    result,
                    input,
                    totalEmployees,
                    weeksPerYear,
                    breakdownMode,
                    totalYearlyUnits,
                    machineNames,
                    yearlyDemandMachineHoursTotal,
                    fixedWeeklyMachineHours,
                    yearlyProcessLaborTotal,
                    fixedWeeklyProcessLabor);
            }

            result.Recommendation = BuildRecommendation(result, input, weeksPerYear, breakdownMode);
            return result;
        }

        private static void BuildWeeklyBreakdown(
            SimulationResult result,
            SimulationInput input,
            int totalEmployees,
            int weeksPerYear,
            string breakdownMode,
            long totalYearlyUnits,
            Dictionary<string, (string Name, string Area)> machineNames,
            Dictionary<string, decimal> yearlyDemandMachineHoursTotal,
            Dictionary<string, decimal> fixedWeeklyMachineHours,
            Dictionary<string, decimal> yearlyProcessLaborTotal,
            Dictionary<string, decimal> fixedWeeklyProcessLabor)
        {
            result.HasYearlyDemand = true;
            result.TotalYearlyDemandUnits = totalYearlyUnits;

            decimal weeklyNormalAvailPerMachine = input.NormalHoursPerShift * input.WorkingDays * input.ShiftsPerDay;
            decimal weeklyOvertimeAvailPerMachine = weeklyNormalAvailPerMachine * (input.OvertimeLimitPercent / 100m);
            decimal weeklyTotalAvailPerMachine = weeklyNormalAvailPerMachine + weeklyOvertimeAvailPerMachine;

            string? constraintMach = null;
            decimal constraintUnitHours = 0m;
            decimal constraintFixedWeeklyHours = 0m;
            long minMaxUnits = long.MaxValue;
            long minNormalUnits = long.MaxValue;

            foreach (var kvp in yearlyDemandMachineHoursTotal)
            {
                if (kvp.Value <= 0m) continue;
                decimal unitHours = kvp.Value / totalYearlyUnits;
                decimal fixedHrs = fixedWeeklyMachineHours.GetValueOrDefault(kvp.Key, 0m);
                decimal remNormHrs = Math.Max(0m, weeklyNormalAvailPerMachine - fixedHrs);
                decimal remTotalHrs = Math.Max(0m, weeklyTotalAvailPerMachine - fixedHrs);

                long normCapUnits = (long)Math.Floor(remNormHrs / unitHours);
                long maxCapUnits = (long)Math.Floor(remTotalHrs / unitHours);

                if (maxCapUnits < minMaxUnits || (maxCapUnits == minMaxUnits && normCapUnits < minNormalUnits))
                {
                    minMaxUnits = maxCapUnits;
                    minNormalUnits = normCapUnits;
                    constraintMach = kvp.Key;
                    constraintUnitHours = unitHours;
                    constraintFixedWeeklyHours = fixedHrs;
                }
            }

            decimal bottleneckNormalHours = weeklyNormalAvailPerMachine;
            decimal bottleneckTotalHours = weeklyTotalAvailPerMachine;

            if (constraintMach != null)
            {
                string mName = machineNames.TryGetValue(constraintMach, out var info) ? info.Name : constraintMach;
                result.BottleneckConstraintName = $"{constraintMach} - {mName}";
                result.WeeklyNormalCapacityUnits = minNormalUnits;
                result.WeeklyOvertimeCapacityUnits = Math.Max(0L, minMaxUnits - minNormalUnits);
            }
            else
            {
                decimal totalYearlyLabor = yearlyProcessLaborTotal.Values.Sum();
                decimal laborPerUnit = totalYearlyLabor / totalYearlyUnits;
                if (totalEmployees > 0 && laborPerUnit > 0m)
                {
                    decimal fixedLabor = fixedWeeklyProcessLabor.Values.Sum();
                    bottleneckNormalHours = totalEmployees * input.AvailableHoursPerPerson;
                    bottleneckTotalHours = bottleneckNormalHours * (1m + input.OvertimeLimitPercent / 100m);
                    decimal remNormLabor = Math.Max(0m, bottleneckNormalHours - fixedLabor);
                    decimal remTotalLabor = Math.Max(0m, bottleneckTotalHours - fixedLabor);

                    long normUnits = (long)Math.Floor(remNormLabor / laborPerUnit);
                    long maxUnits = (long)Math.Floor(remTotalLabor / laborPerUnit);
                    result.BottleneckConstraintName = $"Manual Labor ({totalEmployees} Active Operators)";
                    result.WeeklyNormalCapacityUnits = normUnits;
                    result.WeeklyOvertimeCapacityUnits = Math.Max(0L, maxUnits - normUnits);
                    constraintUnitHours = laborPerUnit;
                    constraintFixedWeeklyHours = fixedLabor;
                }
                else
                {
                    long avgWeekly = (totalYearlyUnits + weeksPerYear - 1) / weeksPerYear;
                    result.BottleneckConstraintName = "Manual Workstation (Unconstrained)";
                    result.WeeklyNormalCapacityUnits = avgWeekly;
                    result.WeeklyOvertimeCapacityUnits = (long)Math.Floor(avgWeekly * (input.OvertimeLimitPercent / 100m));
                    bottleneckNormalHours = input.AvailableHoursPerPerson;
                    bottleneckTotalHours = bottleneckNormalHours * (1m + input.OvertimeLimitPercent / 100m);
                }
            }

            long cNorm = result.WeeklyNormalCapacityUnits;
            long cOt = result.WeeklyOvertimeCapacityUnits;
            long cMax = cNorm + cOt;

            result.RequiredWeeksAtMaxCapacity = cMax > 0
                ? Math.Round((decimal)totalYearlyUnits / cMax, 1)
                : 0m;

            long remaining = totalYearlyUnits;
            long cumulative = 0L;
            long baseLevelTarget = totalYearlyUnits / weeksPerYear;
            long levelRemainder = totalYearlyUnits % weeksPerYear;

            decimal availPersonZeroOT = input.AvailableHoursPerPerson;
            decimal availPersonWithOT = input.AvailableHoursPerPerson * (1m + input.OvertimeLimitPercent / 100m);
            var allProcKeys = fixedWeeklyProcessLabor.Keys.Union(yearlyProcessLaborTotal.Keys).ToList();

            for (int w = 1; w <= weeksPerYear; w++)
            {
                long plannedTarget;
                long normalUnits;
                long otUnits;
                long shortageUnits = 0L;

                if (breakdownMode == "Levelized")
                {
                    plannedTarget = baseLevelTarget + (w <= levelRemainder ? 1L : 0L);
                    normalUnits = Math.Min(plannedTarget, cNorm);
                    otUnits = Math.Min(Math.Max(0L, plannedTarget - normalUnits), cOt);
                    long actual = normalUnits + otUnits;
                    shortageUnits = Math.Max(0L, plannedTarget - actual);
                    cumulative += actual;
                    remaining = Math.Max(0L, totalYearlyUnits - cumulative);
                }
                else
                {
                    long weeksAfter = weeksPerYear - w;
                    long futureNormalCap = weeksAfter * cNorm;
                    normalUnits = Math.Min(remaining, cNorm);
                    long remAfterNorm = remaining - normalUnits;
                    long otNeededNow = Math.Max(0L, remAfterNorm - futureNormalCap);
                    otUnits = Math.Min(otNeededNow, cOt);
                    long actual = normalUnits + otUnits;
                    plannedTarget = remaining > 0 ? Math.Min(remaining, Math.Max(actual, cNorm)) : 0L;
                    remaining -= actual;
                    cumulative += actual;
                    if (w == weeksPerYear && remaining > 0)
                    {
                        shortageUnits = remaining;
                        plannedTarget = actual + remaining;
                    }
                }

                long scheduled = normalUnits + otUnits;
                if (scheduled > 0)
                    result.ActiveProductionWeeks++;
                if (result.CompletionWeek == null && cumulative >= totalYearlyUnits)
                    result.CompletionWeek = w;

                decimal hoursUsed = constraintUnitHours > 0m
                    ? constraintFixedWeeklyHours + (scheduled * constraintUnitHours)
                    : 0m;

                int weekHeadcount = 0;
                if (scheduled > 0 || fixedWeeklyProcessLabor.Count > 0)
                {
                    decimal personCap = otUnits > 0 ? availPersonWithOT : availPersonZeroOT;
                    if (personCap > 0m)
                    {
                        foreach (var pk in allProcKeys)
                        {
                            decimal pHrs = fixedWeeklyProcessLabor.GetValueOrDefault(pk, 0m)
                                + (yearlyProcessLaborTotal.TryGetValue(pk, out var yTot) ? scheduled * (yTot / totalYearlyUnits) : 0m);
                            if (pHrs > 0m)
                                weekHeadcount += (int)Math.Ceiling(pHrs / personCap);
                        }
                    }
                }

                string status = shortageUnits > 0 || (scheduled == 0 && remaining > 0)
                    ? "Shortage"
                    : scheduled == 0
                        ? "Completed"
                        : otUnits > 0
                            ? "Overtime"
                            : "Normal";

                result.WeeklyBreakdowns.Add(new WeeklyDemandBreakdown
                {
                    WeekNumber = w,
                    PlannedDemandUnits = plannedTarget,
                    NormalCapacityUnits = normalUnits,
                    OvertimeCapacityUnits = otUnits,
                    ShortageUnits = shortageUnits,
                    CumulativeUnits = cumulative,
                    RemainingYearlyDemand = remaining,
                    BottleneckHoursUsed = hoursUsed,
                    BottleneckNormalHours = bottleneckNormalHours,
                    BottleneckTotalHours = bottleneckTotalHours,
                    RequiredHeadcount = weekHeadcount,
                    Status = status
                });
            }

            result.TotalYearlyDeliverableUnits = cumulative;
            result.TotalYearlyShortageUnits = Math.Max(0L, totalYearlyUnits - cumulative);
        }

        private static string BuildRecommendation(SimulationResult result, SimulationInput input, int weeksPerYear, string breakdownMode)
        {
            if (result.TotalDevicesSimulated == 0)
                return "No matching routing steps were found in CI_SQ01 for the selected demand criteria.";

            if (result.IsCapacityMet)
            {
                string headcountInfo = (result.TotalHeadcountZeroOvertime == result.TotalHeadcountWithOvertime || input.OvertimeLimitPercent == 0)
                    ? $"{result.TotalHeadcountZeroOvertime} operators (7.25h/shift, No Overtime)"
                    : $"{result.TotalHeadcountWithOvertime} operators (with {input.OvertimeLimitPercent}% OT) or {result.TotalHeadcountZeroOvertime} operators (Zero OT)";

                if (result.HasYearlyDemand)
                {
                    string finishNote = breakdownMode == "CapacityFill" && result.CompletionWeek.HasValue
                        ? $"Target completed by Week {result.CompletionWeek} of {weeksPerYear} working weeks."
                        : $"Evenly distributed across {weeksPerYear} working weeks.";
                    return $"Capacity is SUFFICIENT for Yearly Demand ({result.TotalYearlyDemandUnits:N0} units). Weekly Owned Capacity: {result.WeeklyNormalCapacityUnits:N0} units/wk Normal ({result.WeeklyMaxCapacityUnits:N0} units/wk inc. OT). {finishNote} Avg Headcount: {headcountInfo}.";
                }

                return $"Capacity is SUFFICIENT across all {result.RoutingSteps.Count} routing steps. Required Headcount: {headcountInfo}.";
            }

            var topBottlenecks = result.Bottlenecks.Count > 0
                ? string.Join(", ", result.Bottlenecks
                    .OrderByDescending(b => b.LiveUtilizationPercent)
                    .Take(3)
                    .Select(b => $"{b.MachCode} (Static: {b.UtilizationPercent:N1}%, Live: {b.LiveUtilizationPercent:N1}%)"))
                : result.BottleneckConstraintName;

            if (result.HasYearlyDemand && result.TotalYearlyShortageUnits > 0)
            {
                string weeksNeeded = result.RequiredWeeksAtMaxCapacity > 0
                    ? $" (requires ~{result.RequiredWeeksAtMaxCapacity:N1} weeks at max owned capacity)"
                    : string.Empty;
                return $"CAPACITY SHORTAGE for Yearly Demand ({result.TotalYearlyDemandUnits:N0} units): Max deliverable in {weeksPerYear} weeks is {result.TotalYearlyDeliverableUnits:N0} units — Shortage of {result.TotalYearlyShortageUnits:N0} units{weeksNeeded}. Binding TOC Bottlenecks: {topBottlenecks}. Avg Headcount: {result.TotalHeadcountZeroOvertime} (No OT) / {result.TotalHeadcountWithOvertime} ({input.OvertimeLimitPercent}% OT).";
            }

            return $"CAPACITY SHORTAGE detected on {result.Bottlenecks.Count} bottleneck work centers: {topBottlenecks}. Required Headcount: {result.TotalHeadcountZeroOvertime} operators (No OT) or {result.TotalHeadcountWithOvertime} operators (with {input.OvertimeLimitPercent}% OT).";
        }
    }
}
