-- =============================================================================
-- Tenant 2 (db82087) - Full Schema Provisioning & Realistic CRM Seeding
-- Company: Tenant 2 (Apex Auto Spa & Carwash) - Premium Plan
-- =============================================================================

-- 1. Core Tables matching TenantCrmDbContext
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Branches')
BEGIN
    CREATE TABLE Branches (
        BranchId INT IDENTITY(1,1) PRIMARY KEY,
        BranchName NVARCHAR(200) NOT NULL,
        BranchAddress NVARCHAR(500) NOT NULL DEFAULT '',
        IsActive BIT NOT NULL DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE()
    );
END;

IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Customers')
BEGIN
    CREATE TABLE Customers (
        CustomerId INT IDENTITY(1,1) PRIMARY KEY,
        CustomerCode NVARCHAR(50) NOT NULL UNIQUE,
        CustomerName NVARCHAR(200) NOT NULL,
        ContactNumber NVARCHAR(50) NOT NULL DEFAULT '',
        EmailAddress NVARCHAR(256) NOT NULL DEFAULT '',
        Address NVARCHAR(500) NOT NULL DEFAULT '',
        IsActive BIT NOT NULL DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE()
    );
END;

IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Services')
BEGIN
    CREATE TABLE Services (
        ServiceId INT IDENTITY(1,1) PRIMARY KEY,
        ServiceCode NVARCHAR(50) NOT NULL UNIQUE,
        ServiceName NVARCHAR(200) NOT NULL,
        Description NVARCHAR(1000) NULL,
        Price DECIMAL(18,2) NOT NULL DEFAULT 0.00,
        IsActive BIT NOT NULL DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE()
    );
END;

IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Suppliers')
BEGIN
    CREATE TABLE Suppliers (
        SupplierId INT IDENTITY(1,1) PRIMARY KEY,
        SupplierCode NVARCHAR(50) NOT NULL UNIQUE,
        SupplierName NVARCHAR(200) NOT NULL,
        ContactPerson NVARCHAR(200) NULL,
        ContactNumber NVARCHAR(50) NOT NULL DEFAULT '',
        EmailAddress NVARCHAR(256) NOT NULL DEFAULT '',
        Address NVARCHAR(500) NOT NULL DEFAULT '',
        IsActive BIT NOT NULL DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE()
    );
END;

IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'MaterialInventories')
BEGIN
    CREATE TABLE MaterialInventories (
        MaterialInventoryId INT IDENTITY(1,1) PRIMARY KEY,
        MaterialName NVARCHAR(200) NOT NULL,
        Description NVARCHAR(500) NULL,
        QuantityOnHand DECIMAL(18,2) NOT NULL DEFAULT 0.00,
        ReorderLevel DECIMAL(18,2) NOT NULL DEFAULT 0.00,
        Unit NVARCHAR(50) NOT NULL DEFAULT 'Units',
        LastUpdatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE()
    );
END;

IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Employees')
BEGIN
    CREATE TABLE Employees (
        EmployeeId INT IDENTITY(1,1) PRIMARY KEY,
        EmployeeCode NVARCHAR(50) NOT NULL UNIQUE,
        EmployeeName NVARCHAR(200) NOT NULL,
        ContactNumber NVARCHAR(50) NOT NULL DEFAULT '',
        Position NVARCHAR(100) NOT NULL DEFAULT '',
        IsActive BIT NOT NULL DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE()
    );
END;

IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Bookings')
BEGIN
    CREATE TABLE Bookings (
        BookingId INT IDENTITY(1,1) PRIMARY KEY,
        BookingCode NVARCHAR(50) NOT NULL UNIQUE,
        CustomerId INT NOT NULL,
        ServiceId INT NOT NULL,
        EmployeeId INT NULL,
        BookingDate DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        BookingStatus NVARCHAR(50) NOT NULL DEFAULT 'Pending',
        TotalAmount DECIMAL(18,2) NOT NULL DEFAULT 0.00,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        BranchId INT NULL,
        StartTime DATETIME2 NULL,
        EndTime DATETIME2 NULL,
        Notes NVARCHAR(MAX) NULL,
        CONSTRAINT FK_Bookings_Customers FOREIGN KEY (CustomerId) REFERENCES Customers(CustomerId) ON DELETE NO ACTION,
        CONSTRAINT FK_Bookings_Services FOREIGN KEY (ServiceId) REFERENCES Services(ServiceId) ON DELETE NO ACTION,
        CONSTRAINT FK_Bookings_Employees FOREIGN KEY (EmployeeId) REFERENCES Employees(EmployeeId) ON DELETE SET NULL
    );
END;

IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'BookingServices')
BEGIN
    CREATE TABLE BookingServices (
        BookingServiceId INT IDENTITY(1,1) PRIMARY KEY,
        BookingId INT NOT NULL,
        ServiceId INT NOT NULL,
        UnitPrice DECIMAL(18,2) NOT NULL,
        Quantity INT NOT NULL DEFAULT 1,
        Subtotal DECIMAL(18,2) NOT NULL,
        CONSTRAINT FK_BookingServices_Bookings FOREIGN KEY (BookingId) REFERENCES Bookings(BookingId) ON DELETE CASCADE,
        CONSTRAINT FK_BookingServices_Services FOREIGN KEY (ServiceId) REFERENCES Services(ServiceId) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Payments')
BEGIN
    CREATE TABLE Payments (
        PaymentId INT IDENTITY(1,1) PRIMARY KEY,
        BookingId INT NOT NULL,
        Amount DECIMAL(18,2) NOT NULL DEFAULT 0.00,
        PaymentMethod NVARCHAR(50) NOT NULL DEFAULT 'Cash',
        PaymentStatus NVARCHAR(50) NOT NULL DEFAULT 'Paid',
        PaymentDate DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        ReferenceNumber NVARCHAR(100) NOT NULL DEFAULT '',
        CONSTRAINT FK_Payments_Bookings FOREIGN KEY (BookingId) REFERENCES Bookings(BookingId) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Leads')
BEGIN
    CREATE TABLE Leads (
        LeadId INT IDENTITY(1,1) PRIMARY KEY,
        LeadCode NVARCHAR(50) NOT NULL,
        CustomerName NVARCHAR(200) NOT NULL,
        ContactNumber NVARCHAR(50) NULL,
        EmailAddress NVARCHAR(256) NULL,
        VehicleModel NVARCHAR(200) NULL,
        EstimatedValue DECIMAL(18,2) NOT NULL DEFAULT 0.00,
        LeadSource NVARCHAR(100) NOT NULL DEFAULT 'Walk-in',
        Status NVARCHAR(50) NOT NULL DEFAULT 'New',
        Notes NVARCHAR(MAX) NULL,
        AssignedEmployeeId INT NULL,
        ConvertedCustomerId INT NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        UpdatedAt DATETIME2 NULL,
        CONSTRAINT FK_Leads_Employees FOREIGN KEY (AssignedEmployeeId) REFERENCES Employees(EmployeeId) ON DELETE SET NULL,
        CONSTRAINT FK_Leads_Customers FOREIGN KEY (ConvertedCustomerId) REFERENCES Customers(CustomerId) ON DELETE SET NULL
    );
END;

IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Opportunities')
BEGIN
    CREATE TABLE Opportunities (
        OpportunityId INT IDENTITY(1,1) PRIMARY KEY,
        Title NVARCHAR(200) NOT NULL,
        CustomerId INT NULL,
        EstimatedAmount DECIMAL(18,2) NOT NULL DEFAULT 0.00,
        Stage NVARCHAR(50) NOT NULL DEFAULT 'Prospecting',
        ProbabilityPercent INT NOT NULL DEFAULT 50,
        ExpectedCloseDate DATETIME2 NULL,
        AssignedEmployeeId INT NULL,
        Notes NVARCHAR(MAX) NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_Opportunities_Customers FOREIGN KEY (CustomerId) REFERENCES Customers(CustomerId) ON DELETE SET NULL,
        CONSTRAINT FK_Opportunities_Employees FOREIGN KEY (AssignedEmployeeId) REFERENCES Employees(EmployeeId) ON DELETE SET NULL
    );
END;

IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Promotions')
BEGIN
    CREATE TABLE Promotions (
        PromotionId INT IDENTITY(1,1) PRIMARY KEY,
        PromoCode NVARCHAR(50) NOT NULL UNIQUE,
        Title NVARCHAR(200) NOT NULL,
        Description NVARCHAR(MAX) NULL,
        DiscountType NVARCHAR(50) NOT NULL DEFAULT 'Percentage',
        DiscountValue DECIMAL(18,2) NOT NULL DEFAULT 0.00,
        StartDate DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        EndDate DATETIME2 NOT NULL DEFAULT DATEADD(DAY, 90, GETUTCDATE()),
        MinInactiveDays INT NOT NULL DEFAULT 0,
        IsActive BIT NOT NULL DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE()
    );
END;

IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Activities')
BEGIN
    CREATE TABLE Activities (
        ActivityId INT IDENTITY(1,1) PRIMARY KEY,
        ActivityType NVARCHAR(50) NOT NULL DEFAULT 'Call',
        Subject NVARCHAR(200) NOT NULL,
        Description NVARCHAR(MAX) NULL,
        CustomerId INT NULL,
        AssignedEmployeeId INT NULL,
        Status NVARCHAR(50) NOT NULL DEFAULT 'Pending',
        DueDate DATETIME2 NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_Activities_Customers FOREIGN KEY (CustomerId) REFERENCES Customers(CustomerId) ON DELETE SET NULL,
        CONSTRAINT FK_Activities_Employees FOREIGN KEY (AssignedEmployeeId) REFERENCES Employees(EmployeeId) ON DELETE SET NULL
    );
END;

IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'FollowUps')
BEGIN
    CREATE TABLE FollowUps (
        FollowUpId INT IDENTITY(1,1) PRIMARY KEY,
        Subject NVARCHAR(200) NOT NULL,
        Notes NVARCHAR(MAX) NULL,
        CustomerId INT NULL,
        AssignedEmployeeId INT NULL,
        ScheduledDate DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        Status NVARCHAR(50) NOT NULL DEFAULT 'Scheduled',
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_FollowUps_Customers FOREIGN KEY (CustomerId) REFERENCES Customers(CustomerId) ON DELETE SET NULL,
        CONSTRAINT FK_FollowUps_Employees FOREIGN KEY (AssignedEmployeeId) REFERENCES Employees(EmployeeId) ON DELETE SET NULL
    );
END;

IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'ServiceRequests')
BEGIN
    CREATE TABLE ServiceRequests (
        ServiceRequestId INT IDENTITY(1,1) PRIMARY KEY,
        RequestCode NVARCHAR(50) NOT NULL,
        CustomerId INT NOT NULL,
        PreferredDate DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        Description NVARCHAR(MAX) NULL,
        Status NVARCHAR(50) NOT NULL DEFAULT 'Pending',
        AssignedEmployeeId INT NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_ServiceRequests_Customers FOREIGN KEY (CustomerId) REFERENCES Customers(CustomerId) ON DELETE CASCADE,
        CONSTRAINT FK_ServiceRequests_Employees FOREIGN KEY (AssignedEmployeeId) REFERENCES Employees(EmployeeId) ON DELETE SET NULL
    );
END;

IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'CustomerReferrals')
BEGIN
    CREATE TABLE CustomerReferrals (
        ReferralId INT IDENTITY(1,1) PRIMARY KEY,
        ReferrerCustomerId INT NOT NULL,
        ReferredCustomerName NVARCHAR(200) NOT NULL,
        ReferredCustomerPhone NVARCHAR(50) NULL,
        ReferredCustomerId INT NULL,
        RewardDescription NVARCHAR(500) NULL,
        Status NVARCHAR(50) NOT NULL DEFAULT 'Pending',
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_CustomerReferrals_Referrer FOREIGN KEY (ReferrerCustomerId) REFERENCES Customers(CustomerId) ON DELETE CASCADE,
        CONSTRAINT FK_CustomerReferrals_Referred FOREIGN KEY (ReferredCustomerId) REFERENCES Customers(CustomerId) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'CustomerFeedbacks')
BEGIN
    CREATE TABLE CustomerFeedbacks (
        FeedbackId INT IDENTITY(1,1) PRIMARY KEY,
        BookingId INT NULL,
        CustomerId INT NOT NULL,
        FeedbackType NVARCHAR(100) NOT NULL DEFAULT 'General / Overall Experience',
        Rating INT NOT NULL DEFAULT 5,
        Comments NVARCHAR(1000) NULL,
        FeedbackDate DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_CustomerFeedbacks_Bookings FOREIGN KEY (BookingId) REFERENCES Bookings(BookingId) ON DELETE SET NULL,
        CONSTRAINT FK_CustomerFeedbacks_Customers FOREIGN KEY (CustomerId) REFERENCES Customers(CustomerId) ON DELETE CASCADE
    );
END;

-- 2. Exclusive Premium CRM Tables
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'CustomerLoyaltyTransactions')
BEGIN
    CREATE TABLE CustomerLoyaltyTransactions (
        TransactionId INT IDENTITY(1,1) PRIMARY KEY,
        CustomerId INT NOT NULL,
        PointsDelta INT NOT NULL,
        TransactionType NVARCHAR(30) NOT NULL,
        RewardTitle NVARCHAR(200) NULL,
        Notes NVARCHAR(500) NULL,
        CreatedByEmail NVARCHAR(256) NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_CustomerLoyaltyTransactions_Customers FOREIGN KEY (CustomerId) REFERENCES Customers(CustomerId) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'CustomerCampaigns')
BEGIN
    CREATE TABLE CustomerCampaigns (
        CampaignId INT IDENTITY(1,1) PRIMARY KEY,
        Title NVARCHAR(200) NOT NULL,
        TargetSegment NVARCHAR(100) NOT NULL,
        Channel NVARCHAR(50) NOT NULL,
        PromoCode NVARCHAR(50) NULL,
        MessageBody NVARCHAR(MAX) NOT NULL,
        RecipientCount INT NOT NULL DEFAULT 0,
        Status NVARCHAR(50) NOT NULL DEFAULT 'Sent',
        SentByEmail NVARCHAR(256) NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE()
    );
END;

-- 3. Seed Realistic Tenant 2 Operational & CRM Data (only if Customers empty)
IF NOT EXISTS (SELECT 1 FROM Customers)
BEGIN
    INSERT INTO Branches (BranchName, BranchAddress, IsActive)
    VALUES ('Apex Auto Spa - Bajada Main Hub', 'J.P. Laurel Ave., Bajada, Davao City', 1);

    INSERT INTO Employees (EmployeeCode, EmployeeName, ContactNumber, Position, IsActive)
    VALUES
        ('EMP-001', 'Marco Villanueva', '09175551001', 'Master Ceramic Detailer', 1),
        ('EMP-002', 'Carla Mendoza', '09175551002', 'Senior Bay Specialist', 1),
        ('EMP-003', 'Jerome Alcantara', '09175551003', 'Interior Sanitization Tech', 1),
        ('EMP-004', 'Derrick Navarro', '09175551004', 'Express Wash Technician', 1),
        ('EMP-005', 'AileenSoriano', '09175551005', 'CRM Service Advisor', 1);
    UPDATE Employees SET EmployeeName = 'Aileen Soriano' WHERE EmployeeCode = 'EMP-005';

    INSERT INTO Services (ServiceCode, ServiceName, Description, Price, IsActive)
    VALUES
        ('SVC-001', 'Apex Express Foam Wash', 'pH-neutral snow foam, wheel clean, and microfiber hand dry', 220.00, 1),
        ('SVC-002', 'Premium Hydro-Wax Wash', 'Snow foam wash + silica spray sealant + interior vacuum', 420.00, 1),
        ('SVC-003', 'Cabin Steam & Odor Detox', 'Antibacterial steam sanitization + ozone cabin deodorizing', 680.00, 1),
        ('SVC-004', 'Underchassis & Engine Bay Care', 'Safe engine bay degreaser, dressing, and underwash rinse', 550.00, 1),
        ('SVC-005', 'Graphene Gloss Enhancement', 'Single-stage gloss polish with graphene topcoat protection', 1850.00, 1),
        ('SVC-006', 'Full Interior Leather Spa', 'Deep fabric extraction and pH-balanced leather conditioning', 1450.00, 1),
        ('SVC-007', 'SUV Ceramic Maintenance Package', 'Ceramic booster wash, trim restoration, and glass hydrophobic coat', 980.00, 1),
        ('SVC-008', 'Glass Acid Rain Removal', 'Complete windshield & side glass mineral deposit polishing', 850.00, 1);

    INSERT INTO MaterialInventories (MaterialName, Description, QuantityOnHand, ReorderLevel, Unit)
    VALUES
        ('Graphene Detail Sealant', '1L Spray Graphene Coating', 18.00, 5.00, 'Bottles'),
        ('pH-Neutral Snow Foam', 'Ultra-gloss car shampoo concentrate', 42.00, 10.00, 'Liters'),
        ('Leather Conditioner Cream', 'UV-protective leather spa cream', 14.00, 4.00, 'Bottles'),
        ('Plush Edgeless Microfiber Towels', '600GSM buffing cloths', 95.00, 25.00, 'Pieces');

    INSERT INTO Suppliers (SupplierCode, SupplierName, ContactPerson, ContactNumber, EmailAddress, Address, IsActive)
    VALUES
        ('SUP-001', 'ProShine PH Distribution', 'Kevin Chua', '09183339001', 'sales@proshine.ph', 'Lanang, Davao City', 1),
        ('SUP-002', 'Davao Auto Chem Supply', 'Grace Lim', '09183339002', 'orders@davaoautochem.ph', 'Matina, Davao City', 1);

    INSERT INTO Customers (CustomerCode, CustomerName, ContactNumber, EmailAddress, Address, IsActive, CreatedAt)
    VALUES
        ('CUST-001', 'Gabriel Tan', '09178010001', 'gabriel.tan@email.com', 'ABC-2021 (Toyota Land Cruiser Pearl White)', 1, DATEADD(DAY, -160, GETUTCDATE())),
        ('CUST-002', 'Camille Uy-Lim', '09178010002', 'camille.lim@email.com', 'VIP-8812 (Lexus RX350 Titanium)', 1, DATEADD(DAY, -150, GETUTCDATE())),
        ('CUST-003', 'Rafael Bautista', '09178010003', 'rafael.b@email.com', 'DAV-4590 (Ford Everest Wildtrak)', 1, DATEADD(DAY, -120, GETUTCDATE())),
        ('CUST-004', 'Bianca Concepcion', '09178010004', 'bianca.c@email.com', 'XYZ-7731 (Honda Civic RS Black)', 1, DATEADD(DAY, -90, GETUTCDATE())),
        ('CUST-005', 'Miguel Alvarez', '09178010005', 'miguel.a@email.com', 'GMA-3318 (Mazda CX-5 Soul Red)', 1, DATEADD(DAY, -85, GETUTCDATE())),
        ('CUST-006', 'Patricia Domingo', '09178010006', 'patricia.d@email.com', 'KLM-5502 (Toyota Fortuner LTD)', 1, DATEADD(DAY, -70, GETUTCDATE())),
        ('CUST-007', 'Christian Velasquez', '09178010007', 'christian.v@email.com', 'QRS-1194 (Mitsubishi Montero Sport)', 1, DATEADD(DAY, -60, GETUTCDATE())),
        ('CUST-008', 'Andrea Morales', '09178010008', 'andrea.m@email.com', 'TUV-9023 (Subaru Forester Ice Silver)', 1, DATEADD(DAY, -95, GETUTCDATE())),
        ('CUST-009', 'Lorenzo Villanueva', '09178010009', 'lorenzo.v@email.com', 'WXY-4410 (Nissan Terra VL)', 1, DATEADD(DAY, -100, GETUTCDATE())),
        ('CUST-010', 'Samantha Go', '09178010010', 'samantha.go@email.com', 'LMN-6205 (BMW X3 Alpine White)', 1, DATEADD(DAY, -110, GETUTCDATE())),
        ('CUST-011', 'Enrique Navarro', '09178010011', 'enrique.n@email.com', 'PQR-8411 (Hyundai Tucson Silver)', 1, DATEADD(DAY, -140, GETUTCDATE())),
        ('CUST-012', 'Clarisse Aquino', '09178010012', 'clarisse.a@email.com', 'JKL-3092 (Kia Seltos Blue)', 1, DATEADD(DAY, -135, GETUTCDATE())),
        ('CUST-013', 'Nathaniel Ocampo', '09178010013', 'nathaniel.o@email.com', 'DEF-9940 (Ford Ranger Raptor)', 1, DATEADD(DAY, -130, GETUTCDATE())),
        ('CUST-014', 'Denise Villanueva', '09178010014', 'denise.v@email.com', 'MNO-2150 (Honda BR-V Metallic Gray)', 1, DATEADD(DAY, -4, GETUTCDATE())),
        ('CUST-015', 'Joshua Soriano', '09178010015', 'joshua.s@email.com', 'STU-7789 (Toyota Vios Dark Red)', 1, DATEADD(DAY, -2, GETUTCDATE()));

    -- Insert Bookings creating realistic segments:
    -- CUST-001..003 = VIP Champion (5 washes each)
    -- CUST-004..007 = Loyal Regular (2-3 washes each, recent)
    -- CUST-008..010 = At-Risk (35-65 days ago)
    -- CUST-011..013 = Dormant (95-120 days ago)
    -- CUST-014..015 = New (0-1 wash)
    INSERT INTO Bookings (BookingCode, CustomerId, ServiceId, EmployeeId, BookingDate, BookingStatus, TotalAmount, BranchId, Notes)
    VALUES
        ('BK-202611-001', 1, 5, 1, DATEADD(DAY, -45, GETUTCDATE()), 'Completed', 1850.00, 1, 'Walk-in'),
        ('BK-202611-002', 1, 7, 1, DATEADD(DAY, -30, GETUTCDATE()), 'Completed', 980.00, 1, 'Walk-in'),
        ('BK-202611-003', 1, 2, 2, DATEADD(DAY, -20, GETUTCDATE()), 'Completed', 420.00, 1, 'Phone Call'),
        ('BK-202611-004', 1, 6, 3, DATEADD(DAY, -10, GETUTCDATE()), 'Completed', 1450.00, 1, 'Facebook Messenger'),
        ('BK-202611-005', 1, 7, 1, DATEADD(DAY, -3,  GETUTCDATE()), 'Completed', 980.00, 1, 'VIP Priority Bay'),

        ('BK-202611-006', 2, 6, 3, DATEADD(DAY, -40, GETUTCDATE()), 'Completed', 1450.00, 1, 'Phone Call'),
        ('BK-202611-007', 2, 5, 1, DATEADD(DAY, -28, GETUTCDATE()), 'Completed', 1850.00, 1, 'Walk-in'),
        ('BK-202611-008', 2, 2, 2, DATEADD(DAY, -16, GETUTCDATE()), 'Completed', 420.00, 1, 'Walk-in'),
        ('BK-202611-009', 2, 7, 1, DATEADD(DAY, -8,  GETUTCDATE()), 'Completed', 980.00, 1, 'Customer Referral'),
        ('BK-202611-010', 2, 3, 3, DATEADD(DAY, -2,  GETUTCDATE()), 'Completed', 680.00, 1, 'VIP Priority Bay'),

        ('BK-202611-011', 3, 4, 2, DATEADD(DAY, -50, GETUTCDATE()), 'Completed', 550.00, 1, 'Walk-in'),
        ('BK-202611-012', 3, 2, 4, DATEADD(DAY, -35, GETUTCDATE()), 'Completed', 420.00, 1, 'Walk-in'),
        ('BK-202611-013', 3, 7, 1, DATEADD(DAY, -22, GETUTCDATE()), 'Completed', 980.00, 1, 'Website'),
        ('BK-202611-014', 3, 8, 2, DATEADD(DAY, -12, GETUTCDATE()), 'Completed', 850.00, 1, 'Phone Call'),
        ('BK-202611-015', 3, 2, 4, DATEADD(DAY, -4,  GETUTCDATE()), 'Completed', 420.00, 1, 'Walk-in'),

        ('BK-202611-016', 4, 2, 2, DATEADD(DAY, -18, GETUTCDATE()), 'Completed', 420.00, 1, 'Instagram DM'),
        ('BK-202611-017', 4, 3, 3, DATEADD(DAY, -6,  GETUTCDATE()), 'Completed', 680.00, 1, 'Walk-in'),
        ('BK-202611-018', 5, 2, 4, DATEADD(DAY, -19, GETUTCDATE()), 'Completed', 420.00, 1, 'Walk-in'),
        ('BK-202611-019', 5, 4, 2, DATEADD(DAY, -7,  GETUTCDATE()), 'Completed', 550.00, 1, 'Phone Call'),
        ('BK-202611-020', 6, 7, 1, DATEADD(DAY, -11, GETUTCDATE()), 'Completed', 980.00, 1, 'Walk-in'),
        ('BK-202611-021', 7, 2, 4, DATEADD(DAY, -14, GETUTCDATE()), 'Completed', 420.00, 1, 'Facebook Messenger'),

        ('BK-202611-022', 8,  6, 3, DATEADD(DAY, -45, GETUTCDATE()), 'Completed', 1450.00, 1, 'Walk-in'),
        ('BK-202611-023', 9,  7, 1, DATEADD(DAY, -52, GETUTCDATE()), 'Completed', 980.00, 1, 'Phone Call'),
        ('BK-202611-024', 10, 5, 1, DATEADD(DAY, -65, GETUTCDATE()), 'Completed', 1850.00, 1, 'Walk-in'),

        ('BK-202611-025', 11, 2, 2, DATEADD(DAY, -100, GETUTCDATE()), 'Completed', 420.00, 1, 'Walk-in'),
        ('BK-202611-026', 12, 3, 3, DATEADD(DAY, -110, GETUTCDATE()), 'Completed', 680.00, 1, 'Phone Call'),
        ('BK-202611-027', 13, 4, 2, DATEADD(DAY, -120, GETUTCDATE()), 'Completed', 550.00, 1, 'Walk-in'),

        ('BK-202611-028', 14, 1, 4, DATEADD(DAY, 0, GETUTCDATE()), 'In Progress', 220.00, 1, 'Walk-in'),
        ('BK-202611-029', 15, 2, 2, DATEADD(DAY, 0, GETUTCDATE()), 'In Queue',    420.00, 1, 'Website'),
        ('BK-202611-030', 1,  2, 1, DATEADD(DAY, 1, GETUTCDATE()), 'Pending',     420.00, 1, 'VIP Advance Booking');

    INSERT INTO BookingServices (BookingId, ServiceId, UnitPrice, Quantity, Subtotal)
    SELECT BookingId, ServiceId, TotalAmount, 1, TotalAmount FROM Bookings;

    INSERT INTO Payments (BookingId, Amount, PaymentMethod, PaymentStatus, PaymentDate, ReferenceNumber)
    SELECT BookingId, TotalAmount,
           CASE WHEN BookingId % 3 = 0 THEN 'GCash' WHEN BookingId % 2 = 0 THEN 'Maya' ELSE 'Cash' END,
           'Paid', BookingDate, CONCAT('PAY-T2-', RIGHT('000' + CAST(BookingId AS VARCHAR(10)), 4))
    FROM Bookings WHERE BookingStatus = 'Completed';

    INSERT INTO Leads (LeadCode, CustomerName, ContactNumber, EmailAddress, VehicleModel, EstimatedValue, LeadSource, Status, Notes, AssignedEmployeeId)
    VALUES
        ('LEAD-001', 'Marco Antonio', '09176001101', 'marco.a@email.com', 'Honda CR-V Hybrid', 1850.00, 'Instagram DM', 'New', 'Asked about Graphene package pricing', 5),
        ('LEAD-002', 'Elena Villanueva', '09176001102', 'elena.v@email.com', 'Toyota Corolla Cross', 980.00, 'Facebook Messenger', 'Contacted', 'Prefers Saturday morning slot', 5),
        ('LEAD-003', 'Paolo Reyes', '09176001103', 'paolo.r@email.com', 'Ford Territory', 1450.00, 'Phone Call', 'Interested', 'Interested in leather spa + steam', 1),
        ('LEAD-004', 'Katrina Lim', '09176001104', 'katrina.l@email.com', 'Mazda 3 Fastback', 680.00, 'Website', 'New', 'Inquired about cabin ozone detox', 5),
        ('LEAD-005', 'Victor Tan', '09176001105', 'victor.t@email.com', 'Nissan Navara PRO-4X', 980.00, 'Walk-in', 'Booked', 'Scheduled for ceramic booster', 2),
        ('LEAD-006', 'Davao Executive Fleet Corp', '09176001106', 'fleet@davaoexec.ph', '10x Executive Sedan Fleet', 8500.00, 'Phone Call', 'Interested', 'Monthly fleet contract inquiry', 1);

    INSERT INTO Promotions (PromoCode, Title, Description, DiscountType, DiscountValue, StartDate, EndDate, MinInactiveDays, IsActive)
    VALUES
        ('APEXVIP15', 'VIP Member 15% Privilege', '15% discount on any graphene or interior spa service for loyal clients', 'Percentage', 15.00, DATEADD(DAY, -15, GETUTCDATE()), DATEADD(DAY, 90, GETUTCDATE()), 0, 1),
        ('COMEBACK200', N'Apex Comeback ₱200 Off', N'₱200 off for customers inactive for 30+ days', 'FixedAmount', 200.00, DATEADD(DAY, -15, GETUTCDATE()), DATEADD(DAY, 90, GETUTCDATE()), 30, 1),
        ('WINBACK90', 'Dormant Client Revival 25%', '25% discount for dormant customers 90+ days inactive', 'Percentage', 25.00, DATEADD(DAY, -15, GETUTCDATE()), DATEADD(DAY, 90, GETUTCDATE()), 90, 1),
        ('FREESILICA', 'Free Hydrophobic Windshield Coat', 'Complimentary glass hydrophobic booster with any wash', 'Freebie', 0.00, DATEADD(DAY, -10, GETUTCDATE()), DATEADD(DAY, 60, GETUTCDATE()), 15, 1),
        ('RAINYGUARD', 'Acid Rain & Tire Shield 10%', '10% off rain defense & glass restoration packages', 'Percentage', 10.00, DATEADD(DAY, -5, GETUTCDATE()), DATEADD(DAY, 60, GETUTCDATE()), 0, 1);

    INSERT INTO FollowUps (Subject, Notes, CustomerId, AssignedEmployeeId, ScheduledDate, Status)
    VALUES
        ('30-Day Retention Check-in', 'Invite Andrea back with COMEBACK200 offer', 8, 5, DATEADD(DAY, 1, GETUTCDATE()), 'Pending'),
        ('60-Day SUV Ceramic Maintenance Due', 'Remind Lorenzo about SUV ceramic booster wash', 9, 5, DATEADD(DAY, 2, GETUTCDATE()), 'Scheduled'),
        ('Dormant Client Revival Call (90+ Days)', 'Offer WINBACK90 25% discount to Enrique', 11, 5, DATEADD(DAY, 1, GETUTCDATE()), 'Pending'),
        ('Dormant Client Revival Call (90+ Days)', 'Offer WINBACK90 25% discount to Clarisse', 12, 5, DATEADD(DAY, 2, GETUTCDATE()), 'Pending'),
        ('VIP Concierge Scheduling', 'Confirm Gabriel Land Cruiser weekend bay slot', 1, 1, DATEADD(DAY, 3, GETUTCDATE()), 'Completed');

    INSERT INTO CustomerReferrals (ReferrerCustomerId, ReferredCustomerName, ReferredCustomerPhone, ReferredCustomerId, RewardDescription, Status)
    VALUES
        (1, 'Arthur Lim', '09179901001', NULL, 'Free Hydro-Wax Upgrade + 30 Loyalty Pts', 'Pending'),
        (2, 'Sophia Sy', '09179901002', NULL, N'₱250 Spa Voucher + 30 Loyalty Pts', 'Qualified'),
        (3, 'Denise Villanueva', '09178010014', 14, 'Free Cabin Ozone Sanitizing', 'Rewarded'),
        (4, 'Lucas Herrera', '09179901004', NULL, N'₱200 Wash Credit', 'Pending');

    INSERT INTO CustomerFeedbacks (BookingId, CustomerId, FeedbackType, Rating, Comments, FeedbackDate)
    VALUES
        (5,  1, 'Service Quality & Cleanliness', 5, 'Spotless graphene finish and zero water spots on the Land Cruiser.', DATEADD(DAY, -2, GETUTCDATE())),
        (10, 2, 'Facility & Amenities', 5, 'Love the air-conditioned lounge while waiting for the Lexus cabin detox!', DATEADD(DAY, -1, GETUTCDATE())),
        (15, 3, 'Staff Politeness & Professionalism', 5, 'Marco and his team always treat my Everest with extra care.', DATEADD(DAY, -3, GETUTCDATE())),
        (17, 4, 'Speed & Waiting Time', 4, 'Very thorough steam clean, took about 45 mins.', DATEADD(DAY, -5, GETUTCDATE())),
        (22, 8, 'Pricing & Value', 4, 'Leather feels factory-fresh after the spa session.', DATEADD(DAY, -44, GETUTCDATE()));

    INSERT INTO Opportunities (Title, CustomerId, EstimatedAmount, Stage, ProbabilityPercent, ExpectedCloseDate, AssignedEmployeeId, Notes)
    VALUES
        ('VIP Annual Graphene Care Retainer - Gabriel Tan', 1, 22000.00, 'Negotiation', 80, DATEADD(DAY, 10, GETUTCDATE()), 1, '12-month scheduled ceramic maintenance for 2 family SUVs'),
        ('Executive Sedan Fleet Monthly Wash (10 Units)', 2, 18500.00, 'Proposal Sent', 65, DATEADD(DAY, 14, GETUTCDATE()), 5, 'Bi-weekly Hydro-Wax & cabin steam package'),
        ('Off-Road Mud & Underchassis Quarterly Club', 3, 12000.00, 'Qualified', 50, DATEADD(DAY, 20, GETUTCDATE()), 2, 'Davao 4x4 group membership bundle'),
        ('Executive Lounge Corporate Voucher Bundle', 10, 15000.00, 'Closed Won', 100, DATEADD(DAY, -5, GETUTCDATE()), 5, '25 prepaid Spa Wash gift passes');

    INSERT INTO ServiceRequests (RequestCode, CustomerId, PreferredDate, Description, Status, AssignedEmployeeId)
    VALUES
        ('REQ-001', 1, DATEADD(DAY, 2, GETUTCDATE()), 'Special allergen-free interior steam & baby-seat sanitize', 'Scheduled', 3),
        ('REQ-002', 2, DATEADD(DAY, 1, GETUTCDATE()), 'Tree sap spot removal on hood + ceramic topcoat touch-up', 'Pending', 1),
        ('REQ-003', 3, DATEADD(DAY, 3, GETUTCDATE()), 'Heavy trail mud underchassis pressure flush before trip', 'Pending', 2),
        ('REQ-004', 4, DATEADD(DAY, -2, GETUTCDATE()), 'Cigarette odor ozone neutralizer treatment', 'Completed', 3);

    -- Initial Loyalty Point Ledger matching completed washes (10 pts per completed wash) + bonus/redemptions
    INSERT INTO CustomerLoyaltyTransactions (CustomerId, PointsDelta, TransactionType, RewardTitle, Notes, CreatedByEmail, CreatedAt)
    VALUES
        (1, 50, 'Earn', 'Completed Washes (5x)', '10 pts x 5 completed washes', 'system@tenant2carwash.com', DATEADD(DAY, -3, GETUTCDATE())),
        (1, 30, 'Bonus', 'VIP Champion Milestone', 'Welcome VIP tier bonus', 'admin@tenant2carwash.com', DATEADD(DAY, -2, GETUTCDATE())),
        (2, 50, 'Earn', 'Completed Washes (5x)', '10 pts x 5 completed washes', 'system@tenant2carwash.com', DATEADD(DAY, -2, GETUTCDATE())),
        (2, -25, 'Redeem', 'Free Hydro-Wax Booster Upgrade', 'Redeemed in lounge bay 1', 'staff@tenant2carwash.com', DATEADD(DAY, -1, GETUTCDATE())),
        (3, 50, 'Earn', 'Completed Washes (5x)', '10 pts x 5 completed washes', 'system@tenant2carwash.com', DATEADD(DAY, -4, GETUTCDATE())),
        (4, 20, 'Earn', 'Completed Washes (2x)', '10 pts x 2 completed washes', 'system@tenant2carwash.com', DATEADD(DAY, -6, GETUTCDATE())),
        (5, 20, 'Earn', 'Completed Washes (2x)', '10 pts x 2 completed washes', 'system@tenant2carwash.com', DATEADD(DAY, -7, GETUTCDATE()));

    INSERT INTO CustomerCampaigns (Title, TargetSegment, Channel, PromoCode, MessageBody, RecipientCount, Status, SentByEmail, CreatedAt)
    VALUES
        ('VIP Graphene Care Priority Invite', 'VIP Champion', 'SMS / Viber', 'APEXVIP15', 'Hi VIP Guest! Enjoy 15% OFF our Graphene Gloss Enhancement this week with priority lounge access. Code: APEXVIP15', 3, 'Sent', 'admin@tenant2carwash.com', DATEADD(DAY, -5, GETUTCDATE())),
        ('45-Day We Miss Your Ride Offer', 'At-Risk', 'Email + SMS', 'COMEBACK200', 'It has been a while! Claim PHP 200 OFF your next Hydro-Wax or Ceramic wash using code COMEBACK200.', 3, 'Sent', 'manager@tenant2carwash.com', DATEADD(DAY, -3, GETUTCDATE())),
        ('Dormant Customer Revival Blast', 'Dormant', 'SMS', 'WINBACK90', 'Come back to Apex Auto Spa! Enjoy 25% OFF any full detailing or spa wash. Show code WINBACK90.', 3, 'Sent', 'admin@tenant2carwash.com', DATEADD(DAY, -1, GETUTCDATE()));
END;
GO
