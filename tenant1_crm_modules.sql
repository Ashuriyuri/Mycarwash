-- 1. BookingServices (Price-locked junction table)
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
        CONSTRAINT FK_BookingServices_Services FOREIGN KEY (ServiceId) REFERENCES Services(ServiceId)
    );
END

-- 2. Leads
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
END

-- 3. Opportunities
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
END

-- 4. Promotions
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'Promotions')
BEGIN
    CREATE TABLE Promotions (
        PromotionId INT IDENTITY(1,1) PRIMARY KEY,
        PromoCode NVARCHAR(50) NOT NULL UNIQUE,
        Title NVARCHAR(200) NOT NULL,
        Description NVARCHAR(MAX) NULL,
        DiscountType NVARCHAR(50) NOT NULL DEFAULT 'Percentage',
        DiscountValue DECIMAL(18,2) NOT NULL DEFAULT 0.00,
        StartDate DATETIME2 NOT NULL,
        EndDate DATETIME2 NOT NULL,
        IsActive BIT NOT NULL DEFAULT 1,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE()
    );
END

-- 5. Activities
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
END

-- 6. FollowUps
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'FollowUps')
BEGIN
    CREATE TABLE FollowUps (
        FollowUpId INT IDENTITY(1,1) PRIMARY KEY,
        Subject NVARCHAR(200) NOT NULL,
        Notes NVARCHAR(MAX) NULL,
        CustomerId INT NULL,
        AssignedEmployeeId INT NULL,
        ScheduledDate DATETIME2 NOT NULL,
        Status NVARCHAR(50) NOT NULL DEFAULT 'Scheduled',
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_FollowUps_Customers FOREIGN KEY (CustomerId) REFERENCES Customers(CustomerId) ON DELETE SET NULL,
        CONSTRAINT FK_FollowUps_Employees FOREIGN KEY (AssignedEmployeeId) REFERENCES Employees(EmployeeId) ON DELETE SET NULL
    );
END

-- 7. ServiceRequests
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
END

-- 8. CustomerReferrals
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
END

-- 9. CustomerFeedbacks
IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = 'CustomerFeedbacks')
BEGIN
    CREATE TABLE CustomerFeedbacks (
        FeedbackId INT IDENTITY(1,1) PRIMARY KEY,
        BookingId INT NULL,
        CustomerId INT NOT NULL,
        Rating INT NOT NULL DEFAULT 5,
        Comments NVARCHAR(1000) NULL,
        FeedbackDate DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
        CONSTRAINT FK_CustomerFeedbacks_Bookings FOREIGN KEY (BookingId) REFERENCES Bookings(BookingId) ON DELETE SET NULL,
        CONSTRAINT FK_CustomerFeedbacks_Customers FOREIGN KEY (CustomerId) REFERENCES Customers(CustomerId) ON DELETE CASCADE
    );
END
