-- IPAM3 Database Schema for MS SQL Server 2019
-- Run this script against your SQL Server instance to create the database and tables.

USE [master]
GO

IF NOT EXISTS (SELECT name FROM sys.databases WHERE name = N'IPAM3')
BEGIN
    CREATE DATABASE [IPAM3]
END
GO

USE [IPAM3]
GO

-- Vlans table
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Vlans]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[Vlans] (
        [Id]          INT            IDENTITY(1,1) NOT NULL,
        [Name]        NVARCHAR(100)  NOT NULL,
        [Cidr]        NVARCHAR(18)   NOT NULL,
        [Description] NVARCHAR(500)  NULL,
        [CreatedAt]   DATETIME2(7)   NOT NULL DEFAULT GETUTCDATE(),
        [UpdatedAt]   DATETIME2(7)   NULL,
        CONSTRAINT [PK_Vlans] PRIMARY KEY CLUSTERED ([Id]),
        CONSTRAINT [IX_Vlans_Cidr] UNIQUE NONCLUSTERED ([Cidr])
    )
END
GO

-- IpAddresses table
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[IpAddresses]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[IpAddresses] (
        [Id]         INT            IDENTITY(1,1) NOT NULL,
        [Address]    NVARCHAR(15)   NOT NULL,
        [VlanId]     INT            NOT NULL,
        [Status]     INT            NOT NULL DEFAULT 0,
        [DeviceName] NVARCHAR(255)  NULL,
        [Notes]      NVARCHAR(500)  NULL,
        [LastSeen]   DATETIME2(7)   NULL,
        [CreatedAt]  DATETIME2(7)   NOT NULL DEFAULT GETUTCDATE(),
        [UpdatedAt]  DATETIME2(7)   NULL,
        CONSTRAINT [PK_IpAddresses] PRIMARY KEY CLUSTERED ([Id]),
        CONSTRAINT [IX_IpAddresses_Address] UNIQUE NONCLUSTERED ([Address]),
        CONSTRAINT [FK_IpAddresses_Vlans] FOREIGN KEY ([VlanId])
            REFERENCES [dbo].[Vlans] ([Id]) ON DELETE CASCADE
    )

    CREATE NONCLUSTERED INDEX [IX_IpAddresses_VlanId_Status]
        ON [dbo].[IpAddresses] ([VlanId], [Status])
END
GO

-- VlanTags table
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[VlanTags]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[VlanTags] (
        [Id]     INT            IDENTITY(1,1) NOT NULL,
        [VlanId] INT            NOT NULL,
        [Tag]    NVARCHAR(100)  NOT NULL,
        CONSTRAINT [PK_VlanTags] PRIMARY KEY CLUSTERED ([Id]),
        CONSTRAINT [IX_VlanTags_VlanId_Tag] UNIQUE NONCLUSTERED ([VlanId], [Tag]),
        CONSTRAINT [FK_VlanTags_Vlans] FOREIGN KEY ([VlanId])
            REFERENCES [dbo].[Vlans] ([Id]) ON DELETE CASCADE
    )
END
GO

-- ImportLogs table
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[ImportLogs]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[ImportLogs] (
        [Id]         INT            IDENTITY(1,1) NOT NULL,
        [Timestamp]  DATETIME2(7)   NOT NULL DEFAULT GETUTCDATE(),
        [FileName]   NVARCHAR(255)  NULL,
        [Level]      INT            NOT NULL DEFAULT 0,
        [Message]    NVARCHAR(MAX)  NOT NULL,
        [IpAddress]  NVARCHAR(15)   NULL,
        [DeviceName] NVARCHAR(255)  NULL,
        CONSTRAINT [PK_ImportLogs] PRIMARY KEY CLUSTERED ([Id])
    )

    CREATE NONCLUSTERED INDEX [IX_ImportLogs_Timestamp]
        ON [dbo].[ImportLogs] ([Timestamp])
END
GO

-- Status values reference:
-- 0 = Available
-- 1 = Assigned (via RVTools import)
-- 2 = ManuallyAssigned (manual entry, protected from RVTools overwrite)
-- 3 = Reserved
