using LssTraining.Web.Data;
using LssTraining.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace LssTraining.Web.Pages.CapacitySimulator
{
    public class IndexModel : PageModel
    {
        private readonly CapacityRepository _repository;

        public CapacitySummary Summary { get; set; } = new();
        public IEnumerable<ManpowerBySection> ManpowerList { get; set; } = Enumerable.Empty<ManpowerBySection>();
        public IEnumerable<ProcessArea> ProcessAreaList { get; set; } = Enumerable.Empty<ProcessArea>();
        public IEnumerable<DeviceGroup> DeviceGroups { get; set; } = Enumerable.Empty<DeviceGroup>();
        public IEnumerable<ProductDeviceItem> Devices { get; set; } = Enumerable.Empty<ProductDeviceItem>();
        public SimulationResult? Result { get; set; }

        [BindProperty]
        public SimulationInput Input { get; set; } = new()
        {
            Demands = new List<SimulationDemand> { new() { DemandQuantity = 10000, DemandPeriod = "Weekly" } },
            OvertimeLimitPercent = 10m
        };

        public IndexModel(CapacityRepository repository)
        {
            _repository = repository;
        }

        public async Task OnGetAsync()
        {
            await LoadDataAsync();
        }

        public async Task<IActionResult> OnGetDevicesByGroupAsync(string? groupCode)
        {
            var devices = await _repository.GetDevicesAsync(groupCode);
            return new JsonResult(devices);
        }

        public async Task<IActionResult> OnPostSimulateAsync()
        {
            await LoadDataAsync();
            if (Input?.Demands != null && Input.Demands.Any(d => d.DemandQuantity > 0))
            {
                Result = await _repository.RunSimulationAsync(Input, Summary.TotalEmployees);
            }
            return Page();
        }

        private async Task LoadDataAsync()
        {
            Summary = await _repository.GetSummaryAsync();
            ManpowerList = await _repository.GetManpowerBySectionAsync();
            ProcessAreaList = await _repository.GetProcessAreasAsync();
            DeviceGroups = await _repository.GetDeviceGroupsAsync();
            Devices = await _repository.GetDevicesAsync();
        }
    }
}
