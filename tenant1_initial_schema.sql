IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
CREATE TABLE [Branches] (
    [BranchId] int NOT NULL IDENTITY,
    [BranchName] nvarchar(200) NOT NULL,
    [BranchAddress] nvarchar(500) NOT NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Branches] PRIMARY KEY ([BranchId])
);

CREATE TABLE [Customers] (
    [CustomerId] int NOT NULL IDENTITY,
    [CustomerCode] nvarchar(50) NOT NULL,
    [CustomerName] nvarchar(200) NOT NULL,
    [ContactNumber] nvarchar(50) NOT NULL,
    [EmailAddress] nvarchar(256) NOT NULL,
    [Address] nvarchar(500) NOT NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Customers] PRIMARY KEY ([CustomerId])
);

CREATE TABLE [Employees] (
    [EmployeeId] int NOT NULL IDENTITY,
    [EmployeeCode] nvarchar(50) NOT NULL,
    [EmployeeName] nvarchar(200) NOT NULL,
    [ContactNumber] nvarchar(50) NOT NULL,
    [Position] nvarchar(100) NOT NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Employees] PRIMARY KEY ([EmployeeId])
);

CREATE TABLE [MaterialInventories] (
    [MaterialInventoryId] int NOT NULL IDENTITY,
    [MaterialName] nvarchar(200) NOT NULL,
    [Description] nvarchar(500) NULL,
    [QuantityOnHand] decimal(18,2) NOT NULL,
    [ReorderLevel] decimal(18,2) NOT NULL,
    [Unit] nvarchar(50) NOT NULL,
    [LastUpdatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_MaterialInventories] PRIMARY KEY ([MaterialInventoryId])
);

CREATE TABLE [Services] (
    [ServiceId] int NOT NULL IDENTITY,
    [ServiceCode] nvarchar(50) NOT NULL,
    [ServiceName] nvarchar(200) NOT NULL,
    [Description] nvarchar(1000) NULL,
    [Price] decimal(18,2) NOT NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Services] PRIMARY KEY ([ServiceId])
);

CREATE TABLE [Suppliers] (
    [SupplierId] int NOT NULL IDENTITY,
    [SupplierCode] nvarchar(50) NOT NULL,
    [SupplierName] nvarchar(200) NOT NULL,
    [ContactPerson] nvarchar(200) NULL,
    [ContactNumber] nvarchar(50) NOT NULL,
    [EmailAddress] nvarchar(256) NOT NULL,
    [Address] nvarchar(500) NOT NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Suppliers] PRIMARY KEY ([SupplierId])
);

CREATE TABLE [Bookings] (
    [BookingId] int NOT NULL IDENTITY,
    [BookingCode] nvarchar(50) NOT NULL,
    [CustomerId] int NOT NULL,
    [ServiceId] int NOT NULL,
    [EmployeeId] int NULL,
    [BookingDate] datetime2 NOT NULL,
    [BookingStatus] nvarchar(50) NOT NULL,
    [TotalAmount] decimal(18,2) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Bookings] PRIMARY KEY ([BookingId]),
    CONSTRAINT [FK_Bookings_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([CustomerId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Bookings_Employees_EmployeeId] FOREIGN KEY ([EmployeeId]) REFERENCES [Employees] ([EmployeeId]) ON DELETE SET NULL,
    CONSTRAINT [FK_Bookings_Services_ServiceId] FOREIGN KEY ([ServiceId]) REFERENCES [Services] ([ServiceId]) ON DELETE NO ACTION
);

CREATE TABLE [Payments] (
    [PaymentId] int NOT NULL IDENTITY,
    [BookingId] int NOT NULL,
    [Amount] decimal(18,2) NOT NULL,
    [PaymentMethod] nvarchar(50) NOT NULL,
    [PaymentStatus] nvarchar(50) NOT NULL,
    [PaymentDate] datetime2 NOT NULL,
    [ReferenceNumber] nvarchar(100) NOT NULL,
    CONSTRAINT [PK_Payments] PRIMARY KEY ([PaymentId]),
    CONSTRAINT [FK_Payments_Bookings_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [Bookings] ([BookingId]) ON DELETE CASCADE
);

CREATE UNIQUE INDEX [IX_Bookings_BookingCode] ON [Bookings] ([BookingCode]);

CREATE INDEX [IX_Bookings_CustomerId] ON [Bookings] ([CustomerId]);

CREATE INDEX [IX_Bookings_EmployeeId] ON [Bookings] ([EmployeeId]);

CREATE INDEX [IX_Bookings_ServiceId] ON [Bookings] ([ServiceId]);

CREATE UNIQUE INDEX [IX_Customers_CustomerCode] ON [Customers] ([CustomerCode]);

CREATE UNIQUE INDEX [IX_Employees_EmployeeCode] ON [Employees] ([EmployeeCode]);

CREATE INDEX [IX_Payments_BookingId] ON [Payments] ([BookingId]);

CREATE UNIQUE INDEX [IX_Services_ServiceCode] ON [Services] ([ServiceCode]);

CREATE UNIQUE INDEX [IX_Suppliers_SupplierCode] ON [Suppliers] ([SupplierCode]);

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261119095950_InitialTenantCrm', N'10.0.14');

COMMIT;
GO

