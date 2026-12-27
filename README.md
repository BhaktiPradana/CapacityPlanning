# Capacity Planning & TOC Simulator (`CL-LYCPS`)

An **ASP.NET Core 8.0 Razor Pages** and **SQL Server (`CI_LSS`)** manufacturing analytics platform for closed-loop capacity planning, Theory of Constraints (TOC) bottleneck identification, multi-stage yield propagation, and workforce headcount modeling.

---

## Key Capabilities

- **Direct `CI_LSS` SQL Server Integration** — Queries live routing sequences (`CI_SQ01`), product hierarchies (`CI_Product`, `CI_ProductGroup`), operator rosters (`CI_Employee`), standardized operations (`CI_Process`), work center masters (`MasterMachines`), and historical first-pass yield (`CI_Yield`).
- **Multi-Stage Backward Yield Propagation** — Inflates upstream machine demand automatically to compensate for downstream stage scrap rates derived from `CI_Yield`.
- **Owned vs. Live Running Capacity** — Compares theoretical owned capacity (Normal + Overtime) against effective shop-floor capacity derated by OEE availability and operator attendance ratios.
- **Yearly-to-Weekly TOC Breakdown** — Converts annual demand into weekly production schedules (`W01–W52/W53`) under either **Capacity-Driven** or **Levelized (Heijunka)** strategies.
- **Workforce Headcount Modeling** — Computes process-level operator headcount requirements using the standard `7.25 hrs/shift` net working duration (comparing `0% OT` vs. configured max overtime).
- **100% Offline / Self-Contained Frontend** — All UI libraries (`Bootstrap 5`, `jQuery`, `Chart.js`), styles, and inline SVG icons are bundled locally under `wwwroot/` with zero external CDN dependencies.
- **One-Click CSV Export** — Export Weekly Breakdown, Manpower Requirements, and Verified Routing Sequence tables directly from the browser.

---

## Technology Stack

| Layer | Technology |
| :--- | :--- |
| Framework | ASP.NET Core 8.0 (Razor Pages) |
| Data Access | Dapper 2.1 + Microsoft.Data.SqlClient 5.2 |
| Database | Microsoft SQL Server (`CI_LSS`) |
| Frontend | Bootstrap 5 (local), Chart.js 4.4 (local), Vanilla JS, Inline SVGs |

---

## Project Structure

```text
├── Data/
│   ├── CapacityRepository.cs      # CI_LSS queries, yield propagation, and TOC simulation engine
│   └── SqlConnectionFactory.cs    # SQL Server connection factory
├── Models/
│   └── CapacityModels.cs          # Domain DTOs and capacity calculation models
├── Pages/
│   ├── CapacitySimulator/
│   │   ├── Index.cshtml           # Interactive simulator UI & results dashboard
│   │   └── Index.cshtml.cs        # Razor PageModel handlers
│   ├── Shared/_Layout.cshtml      # Offline-ready application layout
│   ├── Index.cshtml(.cs)          # Root redirect to simulator
│   └── Error.cshtml(.cs)          # Production-safe error page
├── database/
│   └── schema.sql                 # Reference CI_LSS table definitions
├── wwwroot/
│   ├── css/site.css               # Industrial analytics design system
│   ├── js/site.js                 # Device search, charts, filtering, CSV export
│   └── lib/                       # Bundled Bootstrap, jQuery, and Chart.js
├── Program.cs                     # Application bootstrap & security headers
└── LssTraining.Web.csproj         # .NET 8 project file
```

---

## Database Schema (`CI_LSS`)

The simulator consumes the following tables in `CI_LSS` (identical across local SQL Server Express and production SQL Server):

- `dbo.CI_SQ01` — Multi-stage routing sequences (`DeviceCode`, `Seq`, `Description`, `MachineHour`, `LaborHour`, `ProcCode`)
- `dbo.CI_ProductGroup` — Product family master (`DeviceGroupCode`, `DeviceGroupName`)
- `dbo.CI_Product` — Product catalog mapped to product families
- `dbo.CI_Process` — Standardized operation catalog and production area mapping
- `dbo.CI_Employee` — Active operator roster by section/cost center
- `dbo.MasterMachines` — Work center and area metadata
- `dbo.CI_Yield` — Historical first-pass and overall yield records

Reference DDL is available in [`database/schema.sql`](database/schema.sql).

---

## Getting Started

### Prerequisites
- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Microsoft SQL Server (Local SQLEXPRESS or Production SQL Server) with the `CI_LSS` database

### Run Locally

```bash
dotnet restore
dotnet build
dotnet run
```

Open `http://localhost:5277` in your browser.

### Production Configuration (Secure Credentials)

Never commit production database passwords to source control. Override the connection string in production via an environment variable or .NET User Secrets:

```bash
# Linux / macOS
export ConnectionStrings__DefaultConnection="Server=YOUR_SQL_SERVER;Database=CI_LSS;User Id=YOUR_USER;Password=YOUR_PASSWORD;Encrypt=True;TrustServerCertificate=True;"

# Windows PowerShell
$env:ConnectionStrings__DefaultConnection="Server=YOUR_SQL_SERVER;Database=CI_LSS;User Id=YOUR_USER;Password=YOUR_PASSWORD;Encrypt=True;TrustServerCertificate=True;"
```

---

## Security

- Production error handling uses `/Error` and HSTS (stack traces are never exposed outside Development).
- Security response headers (`X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`) are enabled by default.
- All database queries use parameterized Dapper queries to prevent SQL injection.
- See [`SECURITY.md`](SECURITY.md) for reporting vulnerabilities.
