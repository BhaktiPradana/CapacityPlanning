-- Reference SQL Server schema for CI_LSS tables consumed by the Capacity Planning Simulator.
-- Compatible with local SQL Server Express and company production SQL Server (CI_LSS).

IF DB_ID(N'CI_LSS') IS NULL
BEGIN
    CREATE DATABASE [CI_LSS];
END
GO

USE [CI_LSS];
GO

IF OBJECT_ID(N'dbo.CI_ProductGroup', N'U') IS NULL
CREATE TABLE dbo.CI_ProductGroup (
    DeviceGroupCode NVARCHAR(50) NOT NULL PRIMARY KEY,
    DeviceGroupName NVARCHAR(150) NOT NULL
);

IF OBJECT_ID(N'dbo.CI_Product', N'U') IS NULL
CREATE TABLE dbo.CI_Product (
    DeviceCode NVARCHAR(100) NOT NULL PRIMARY KEY,
    DeviceName NVARCHAR(200) NULL,
    DeviceGroupCode NVARCHAR(50) NULL
);

IF OBJECT_ID(N'dbo.CI_Process', N'U') IS NULL
CREATE TABLE dbo.CI_Process (
    ProcCode NVARCHAR(50) NOT NULL PRIMARY KEY,
    ProcName NVARCHAR(150) NULL,
    ProcSeq INT NULL,
    ProcGroupCode NVARCHAR(50) NULL,
    Area NVARCHAR(100) NULL
);

IF OBJECT_ID(N'dbo.CI_SQ01', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.CI_SQ01 (
        DeviceCode NVARCHAR(100) NOT NULL,
        Seq INT NOT NULL,
        Description NVARCHAR(200) NULL,
        MachineHour DECIMAL(18, 6) NULL,
        LaborHour DECIMAL(18, 6) NULL,
        WorkCenter NVARCHAR(100) NULL,
        ProcCode NVARCHAR(50) NULL
    );
    CREATE INDEX IX_CI_SQ01_DeviceCode_Seq ON dbo.CI_SQ01 (DeviceCode, Seq);
END

IF OBJECT_ID(N'dbo.CI_Employee', N'U') IS NULL
CREATE TABLE dbo.CI_Employee (
    EMP_NO NCHAR(12) NOT NULL PRIMARY KEY,
    EMP_NAME NCHAR(50) NULL,
    DEPARTMENT_CODE NVARCHAR(50) NULL,
    COST_CENTRE_CODE NVARCHAR(50) NULL,
    SECTION_CODE NVARCHAR(50) NULL,
    WORKGROUP CHAR(10) NULL,
    PATTERN_CODE CHAR(10) NULL,
    LastSyncDate DATETIME NULL
);

IF OBJECT_ID(N'dbo.MasterMachines', N'U') IS NULL
CREATE TABLE dbo.MasterMachines (
    MachCode NVARCHAR(50) NOT NULL PRIMARY KEY,
    MachName NVARCHAR(150) NULL,
    Area NVARCHAR(100) NULL,
    WorkCellCode NVARCHAR(50) NULL,
    MachStatus NVARCHAR(50) NULL
);

IF OBJECT_ID(N'dbo.CI_Yield', N'U') IS NULL
CREATE TABLE dbo.CI_Yield (
    Id BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    DeviceCode NVARCHAR(100) NOT NULL,
    [Date] DATE NULL,
    FirstPassYield DECIMAL(10, 4) NULL,
    OverallYield DECIMAL(10, 4) NULL,
    Division NVARCHAR(50) NULL,
    TotalQtyIn FLOAT NULL,
    TotalQtyOut FLOAT NULL,
    TotalDefectFirst FLOAT NULL,
    TotalDefectFinal FLOAT NULL,
    LastSyncDate DATETIME NULL
);
GO
