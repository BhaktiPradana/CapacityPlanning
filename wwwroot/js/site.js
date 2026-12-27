(function () {
    "use strict";

    let deviceCatalog = [];
    let nextRowIndex = 1;

    function initDeviceCatalog() {
        const el = document.getElementById("deviceCatalogData");
        if (!el) return;
        try {
            deviceCatalog = JSON.parse(el.textContent || "[]");
        } catch {
            deviceCatalog = [];
        }

        const rows = document.querySelectorAll(".demand-row");
        nextRowIndex = Math.max(1, rows.length);

        rows.forEach((row) => {
            populateFamilyDevices(row, row.dataset.selectedDevice || "");
            populateDirectDevices(row, "", row.dataset.selectedDevice || "");
        });

        updateYearlyPanelVisibility();
        toggleTelemetryInputs();
    }

    function populateFamilyDevices(row, selectedCode) {
        const familySelect = row.querySelector(".family-select");
        const deviceSelect = row.querySelector(".family-device-select");
        if (!familySelect || !deviceSelect) return;

        const groupCode = familySelect.value;
        deviceSelect.innerHTML = '<option value="">-- Family Master Sequence --</option>';

        const filtered = groupCode
            ? deviceCatalog.filter((d) => d.g === groupCode)
            : deviceCatalog.slice(0, 250);

        const frag = document.createDocumentFragment();
        for (let i = 0; i < filtered.length; i++) {
            const d = filtered[i];
            const opt = document.createElement("option");
            opt.value = d.c;
            opt.textContent = `${d.c} - ${d.n} (${d.s} steps)`;
            if (selectedCode && d.c === selectedCode) opt.selected = true;
            frag.appendChild(opt);
        }
        deviceSelect.appendChild(frag);
    }

    function populateDirectDevices(row, query, selectedCode) {
        const directSelect = row.querySelector(".direct-device-select");
        if (!directSelect) return;

        const q = (query || "").trim().toLowerCase();
        const matches = [];
        for (let i = 0; i < deviceCatalog.length; i++) {
            const d = deviceCatalog[i];
            if (!q || d.c.toLowerCase().includes(q) || d.n.toLowerCase().includes(q) || d.g.toLowerCase().includes(q)) {
                matches.push(d);
                if (matches.length >= 200) break;
            }
        }

        if (selectedCode && !matches.some((d) => d.c === selectedCode)) {
            const exact = deviceCatalog.find((d) => d.c === selectedCode);
            if (exact) matches.unshift(exact);
        }

        directSelect.innerHTML = '<option value="">-- Choose Specific Device --</option>';
        const frag = document.createDocumentFragment();
        for (let i = 0; i < matches.length; i++) {
            const d = matches[i];
            const opt = document.createElement("option");
            opt.value = d.c;
            opt.textContent = `${d.c} - ${d.n} [${d.g}] (${d.s} steps)`;
            if (selectedCode && d.c === selectedCode) opt.selected = true;
            frag.appendChild(opt);
        }
        directSelect.appendChild(frag);
    }

    window.onSelectionTypeChange = function (selectElem) {
        const row = selectElem.closest(".demand-row");
        const isDevice = selectElem.value === "Device";
        row.querySelector(".family-group-col").style.display = isDevice ? "none" : "";
        row.querySelector(".device-filter-col").style.display = isDevice ? "none" : "";
        row.querySelector(".direct-device-col").style.display = isDevice ? "" : "none";

        if (isDevice) {
            const directSelect = row.querySelector(".direct-device-select");
            if (directSelect && directSelect.value) {
                window.onDirectDeviceChange(directSelect);
            }
        }
    };

    window.onFamilyChange = function (familySelect) {
        const row = familySelect.closest(".demand-row");
        populateFamilyDevices(row, "");
    };

    window.onDirectDeviceSearch = function (searchInput) {
        const row = searchInput.closest(".demand-row");
        const currentSelected = row.querySelector(".family-device-select")?.value || "";
        populateDirectDevices(row, searchInput.value, currentSelected);
    };

    window.onDirectDeviceChange = function (directSelect) {
        const row = directSelect.closest(".demand-row");
        const familyDeviceSelect = row.querySelector(".family-device-select");
        const familySelect = row.querySelector(".family-select");
        const selectedCode = directSelect.value;

        if (selectedCode) {
            const found = deviceCatalog.find((d) => d.c === selectedCode);
            if (found && familySelect) {
                familySelect.value = found.g;
                populateFamilyDevices(row, selectedCode);
            }
        }
        if (familyDeviceSelect) {
            if (selectedCode && !Array.from(familyDeviceSelect.options).some((o) => o.value === selectedCode)) {
                const opt = document.createElement("option");
                opt.value = selectedCode;
                opt.textContent = selectedCode;
                familyDeviceSelect.appendChild(opt);
            }
            familyDeviceSelect.value = selectedCode;
        }
    };

    function updateYearlyPanelVisibility() {
        const periodSelects = document.querySelectorAll(".demand-period-select");
        const hasYearly = Array.from(periodSelects).some((s) => s.value === "Yearly");
        const panel = document.getElementById("yearly-options-panel");
        if (panel) panel.style.display = hasYearly ? "" : "none";
    }

    window.onDemandPeriodChange = updateYearlyPanelVisibility;

    function toggleTelemetryInputs() {
        const toggle = document.getElementById("Input_EnableLiveTelemetry");
        const fields = document.querySelectorAll(".telemetry-param-input");
        if (!toggle) return;
        fields.forEach((f) => {
            f.disabled = !toggle.checked;
        });
    }

    window.onTelemetryToggle = toggleTelemetryInputs;

    window.addDemandRow = function () {
        const container = document.getElementById("demands-container");
        const sourceRow = container?.querySelector(".demand-row");
        if (!container || !sourceRow) return;

        const sourcePeriod = sourceRow.querySelector(".demand-period-select")?.value || "Weekly";
        const newRow = sourceRow.cloneNode(true);
        newRow.dataset.selectedDevice = "";

        const selType = newRow.querySelector(".selection-type-select");
        selType.name = `Input.Demands[${nextRowIndex}].SelectionType`;
        selType.value = "Family";

        const famSel = newRow.querySelector(".family-select");
        famSel.name = `Input.Demands[${nextRowIndex}].DeviceGroupCode`;
        famSel.value = "";

        const devSel = newRow.querySelector(".family-device-select");
        devSel.name = `Input.Demands[${nextRowIndex}].DeviceCode`;
        devSel.value = "";

        const searchInput = newRow.querySelector(".direct-device-search");
        if (searchInput) searchInput.value = "";

        newRow.querySelector(".family-group-col").style.display = "";
        newRow.querySelector(".device-filter-col").style.display = "";
        newRow.querySelector(".direct-device-col").style.display = "none";

        const qtyInput = newRow.querySelector(".demand-qty-input");
        qtyInput.name = `Input.Demands[${nextRowIndex}].DemandQuantity`;
        qtyInput.value = sourcePeriod === "Yearly" ? "520000" : "10000";

        const periodSelect = newRow.querySelector(".demand-period-select");
        periodSelect.name = `Input.Demands[${nextRowIndex}].DemandPeriod`;
        periodSelect.value = sourcePeriod;

        const btn = newRow.querySelector(".row-action-btn");
        btn.className = "btn btn-outline-danger btn-sm w-100 row-action-btn";
        btn.textContent = "Remove";
        btn.onclick = function () { window.removeDemandRow(this); };

        container.appendChild(newRow);
        populateFamilyDevices(newRow, "");
        populateDirectDevices(newRow, "", "");
        nextRowIndex++;
        updateYearlyPanelVisibility();
    };

    window.removeDemandRow = function (btn) {
        btn.closest(".demand-row")?.remove();
        const rows = document.querySelectorAll(".demand-row");
        rows.forEach((row, index) => {
            row.querySelector(".selection-type-select").name = `Input.Demands[${index}].SelectionType`;
            row.querySelector(".family-select").name = `Input.Demands[${index}].DeviceGroupCode`;
            row.querySelector(".family-device-select").name = `Input.Demands[${index}].DeviceCode`;
            row.querySelector(".demand-qty-input").name = `Input.Demands[${index}].DemandQuantity`;
            row.querySelector(".demand-period-select").name = `Input.Demands[${index}].DemandPeriod`;
        });
        nextRowIndex = rows.length;
        updateYearlyPanelVisibility();
    };

    window.filterWeeklyRows = function (mode) {
        document.querySelectorAll(".weekly-row-idle").forEach((r) => {
            r.style.display = mode === "active" ? "none" : "";
        });
        document.getElementById("btnShowAllWeeks")?.classList.toggle("active", mode !== "active");
        document.getElementById("btnShowActiveWeeks")?.classList.toggle("active", mode === "active");
    };

    window.filterRoutingTable = function (query) {
        const q = (query || "").trim().toLowerCase();
        document.querySelectorAll("#routingSequenceTable tbody tr").forEach((tr) => {
            tr.style.display = !q || tr.textContent.toLowerCase().includes(q) ? "" : "none";
        });
    };

    window.exportTableToCsv = function (tableId, filename) {
        const table = document.getElementById(tableId);
        if (!table) return;
        const rows = Array.from(table.querySelectorAll("tr")).filter((r) => r.style.display !== "none");
        const csv = rows.map((row) =>
            Array.from(row.querySelectorAll("th, td"))
                .map((cell) => `"${cell.innerText.replace(/\s+/g, " ").trim().replace(/"/g, '""')}"`)
                .join(",")
        ).join("\r\n");

        const blob = new Blob([csv], { type: "text/csv;charset=utf-8;" });
        const url = URL.createObjectURL(blob);
        const link = document.createElement("a");
        link.href = url;
        link.download = filename;
        link.click();
        URL.revokeObjectURL(url);
    };

    function initCharts() {
        if (typeof Chart === "undefined") return;

        const weeklyEl = document.getElementById("weeklyBreakdownData");
        const weeklyCtx = document.getElementById("weeklyBreakdownChart");
        if (weeklyEl && weeklyCtx) {
            const payload = JSON.parse(weeklyEl.textContent || "{}");
            const wkData = payload.rows || [];
            new Chart(weeklyCtx, {
                type: "bar",
                data: {
                    labels: wkData.map((w) => "W" + String(w.WeekNumber).padStart(2, "0")),
                    datasets: [
                        {
                            type: "line",
                            label: "Max Weekly Capacity (Inc. OT)",
                            data: wkData.map(() => payload.maxCap || 0),
                            borderColor: "#059669",
                            borderWidth: 2,
                            borderDash: [6, 4],
                            pointRadius: 0,
                            fill: false,
                            order: 1
                        },
                        {
                            type: "line",
                            label: "Normal Weekly Capacity (0% OT)",
                            data: wkData.map(() => payload.normalCap || 0),
                            borderColor: "#1d4ed8",
                            borderWidth: 2,
                            borderDash: [3, 3],
                            pointRadius: 0,
                            fill: false,
                            order: 2
                        },
                        {
                            type: "bar",
                            label: "Normal Allocation (Units)",
                            data: wkData.map((w) => w.NormalCapacityUnits),
                            backgroundColor: "rgba(37, 99, 235, 0.82)",
                            stack: "weeklyLoad",
                            order: 3
                        },
                        {
                            type: "bar",
                            label: "Overtime Allocation (Units)",
                            data: wkData.map((w) => w.OvertimeCapacityUnits),
                            backgroundColor: "rgba(217, 119, 6, 0.86)",
                            stack: "weeklyLoad",
                            order: 4
                        },
                        {
                            type: "bar",
                            label: "Unmet Shortage (Units)",
                            data: wkData.map((w) => w.ShortageUnits),
                            backgroundColor: "rgba(220, 38, 38, 0.85)",
                            stack: "weeklyLoad",
                            order: 5
                        }
                    ]
                },
                options: {
                    responsive: true,
                    interaction: { mode: "index", intersect: false },
                    plugins: {
                        legend: { position: "top", labels: { usePointStyle: true, boxWidth: 8 } },
                        tooltip: {
                            callbacks: {
                                label: (ctx) => `${ctx.dataset.label}: ${Number(ctx.parsed.y).toLocaleString()} units`
                            }
                        }
                    },
                    scales: {
                        x: { stacked: true, grid: { display: false } },
                        y: { stacked: true, beginAtZero: true, title: { display: true, text: "Units / Week" } }
                    }
                }
            });
        }

        const capEl = document.getElementById("machineCapacityData");
        const capCtx = document.getElementById("capacityChart");
        if (capEl && capCtx) {
            const rawData = JSON.parse(capEl.textContent || "[]");
            new Chart(capCtx, {
                type: "bar",
                data: {
                    labels: rawData.map((d) => d.MachCode),
                    datasets: [
                        {
                            type: "bar",
                            label: "Gross Yield-Inflated Load (hrs)",
                            data: rawData.map((d) => d.EffectiveRequiredHours),
                            backgroundColor: "rgba(220, 38, 38, 0.8)",
                            borderColor: "#dc2626",
                            borderWidth: 1,
                            order: 2,
                            barPercentage: 0.65
                        },
                        {
                            type: "line",
                            label: "Owned Max Capacity (Inc. OT)",
                            data: rawData.map((d) => d.TotalAvailableHours),
                            borderColor: "#059669",
                            backgroundColor: "rgba(5, 150, 105, 0.08)",
                            borderWidth: 2,
                            fill: true,
                            tension: 0.35,
                            order: 1
                        },
                        {
                            type: "line",
                            label: "Live Running Capacity (OEE x Att.)",
                            data: rawData.map((d) => d.LiveRunningAvailableHours),
                            borderColor: "#1d4ed8",
                            borderDash: [5, 3],
                            borderWidth: 2,
                            fill: false,
                            tension: 0.35,
                            order: 0
                        }
                    ]
                },
                options: {
                    responsive: true,
                    interaction: { mode: "index", intersect: false },
                    plugins: {
                        legend: { position: "top", labels: { usePointStyle: true, boxWidth: 8 } },
                        tooltip: {
                            callbacks: {
                                label: (ctx) => `${ctx.dataset.label}: ${Number(ctx.parsed.y).toLocaleString(undefined, { minimumFractionDigits: 1, maximumFractionDigits: 1 })} hrs`
                            }
                        }
                    },
                    scales: {
                        y: { beginAtZero: true, title: { display: true, text: "Hours / Week" } },
                        x: { grid: { display: false }, title: { display: true, text: "Work Center" } }
                    }
                }
            });
        }
    }

    document.addEventListener("DOMContentLoaded", function () {
        initDeviceCatalog();
        initCharts();
    });
})();
