-- 1. Seed BookingServices for existing bookings
IF NOT EXISTS (SELECT 1 FROM BookingServices)
BEGIN
    INSERT INTO BookingServices (BookingId, ServiceId, UnitPrice, Quantity, Subtotal)
    SELECT BookingId, ServiceId, TotalAmount, 1, TotalAmount FROM Bookings;
END

-- 2. Seed Promotions
IF NOT EXISTS (SELECT 1 FROM Promotions)
BEGIN
    INSERT INTO Promotions (PromoCode, Title, Description, DiscountType, DiscountValue, StartDate, EndDate, IsActive, CreatedAt)
    VALUES
    ('WELCOME50', 'First-Time Customer Promo', '₱50 flat discount for first wash appointment', 'FixedAmount', 50.00, GETUTCDATE(), DATEADD(day, 60, GETUTCDATE()), 1, GETUTCDATE()),
    ('CERAMIC15', 'Ceramic Protection Discount', '15% discount on full ceramic packages', 'Percentage', 15.00, GETUTCDATE(), DATEADD(day, 30, GETUTCDATE()), 1, GETUTCDATE()),
    ('SUNDAYSHINE', 'Weekend Wash Special', '10% off for body wash and vacuum services', 'Percentage', 10.00, GETUTCDATE(), DATEADD(day, 90, GETUTCDATE()), 1, GETUTCDATE());
END

-- 3. Seed Leads
IF NOT EXISTS (SELECT 1 FROM Leads)
BEGIN
    DECLARE @EmpSenior INT = (SELECT TOP 1 EmployeeId FROM Employees WHERE Position LIKE '%Senior%');
    INSERT INTO Leads (LeadCode, CustomerName, ContactNumber, EmailAddress, VehicleModel, EstimatedValue, LeadSource, Status, Notes, AssignedEmployeeId, CreatedAt)
    VALUES
    ('LEAD-001', 'Marco Villanueva', '0917-111-2233', 'marco.v@example.com', 'Land Cruiser LC300 (Black)', 3500.00, 'Online Inquiry', 'Qualified', 'Interested in full ceramic glass coating package.', @EmpSenior, GETUTCDATE()),
    ('LEAD-002', 'Clarissa Mendoza', '0918-444-5566', 'clarissa.m@example.com', 'Kia Carnival (White)', 1500.00, 'Walk-in', 'Contacted', 'Inquired about deep interior extraction and sanitization.', @EmpSenior, GETUTCDATE()),
    ('LEAD-003', 'Gabriel Navarro', '0919-777-8899', 'gabriel.n@example.com', 'Toyota Fortuner (Black)', 2800.00, 'Walk-in', 'New', 'Walk-in inquiry during afternoon hours.', NULL, GETUTCDATE());
END

-- 4. Seed Activities & FollowUps
IF NOT EXISTS (SELECT 1 FROM Activities)
BEGIN
    DECLARE @Cust2 INT = (SELECT TOP 1 CustomerId FROM Customers ORDER BY CustomerId DESC);
    DECLARE @EmpStaff INT = (SELECT TOP 1 EmployeeId FROM Employees ORDER BY EmployeeId DESC);
    INSERT INTO Activities (ActivityType, Subject, Description, CustomerId, AssignedEmployeeId, Status, DueDate, CreatedAt)
    VALUES
    ('Call', 'Call customer regarding completed wash feedback', 'Inquire if customer was satisfied with engine detailing result', @Cust2, @EmpStaff, 'Pending', DATEADD(day, 1, GETUTCDATE()), GETUTCDATE()),
    ('Inspection', 'Pre-wash vehicle paint inspection', 'Note existing swirl marks and rock chips on front bumper', @Cust2, @EmpStaff, 'Completed', GETUTCDATE(), GETUTCDATE());

    INSERT INTO FollowUps (Subject, Notes, CustomerId, AssignedEmployeeId, ScheduledDate, Status, CreatedAt)
    VALUES
    ('Schedule 30-Day Wax Booster', 'Remind customer that 30 days have elapsed since carnauba wax application.', @Cust2, @EmpStaff, DATEADD(day, 10, GETUTCDATE()), 'Scheduled', GETUTCDATE()),
    ('Send Loyalty Referral Card', 'Send digital voucher code for referred neighbor.', @Cust2, @EmpStaff, DATEADD(day, 2, GETUTCDATE()), 'Scheduled', GETUTCDATE());
END

-- 6. Seed ServiceRequests
IF NOT EXISTS (SELECT 1 FROM ServiceRequests)
BEGIN
    DECLARE @CustA INT = (SELECT TOP 1 CustomerId FROM Customers);
    DECLARE @EmpA INT = (SELECT TOP 1 EmployeeId FROM Employees);
    INSERT INTO ServiceRequests (RequestCode, CustomerId, PreferredDate, Description, Status, AssignedEmployeeId, CreatedAt)
    VALUES
    ('REQ-202611-01', @CustA, DATEADD(day, 1, GETUTCDATE()), 'Customer requested high-temperature steam odor removal for back seats.', 'Pending', @EmpA, GETUTCDATE()),
    ('REQ-202611-02', @CustA, DATEADD(day, 2, GETUTCDATE()), 'Water spot removal request on sunroof glass.', 'Approved', @EmpA, GETUTCDATE());
END

-- 7. Seed CustomerReferrals
IF NOT EXISTS (SELECT 1 FROM CustomerReferrals)
BEGIN
    DECLARE @CustRef INT = (SELECT TOP 1 CustomerId FROM Customers);
    INSERT INTO CustomerReferrals (ReferrerCustomerId, ReferredCustomerName, ReferredCustomerPhone, RewardDescription, Status, CreatedAt)
    VALUES
    (@CustRef, 'Atty. Victor Consunji', '0917-999-1122', '₱100 credit on next wash', 'Qualified', GETUTCDATE()),
    (@CustRef, 'Dr. Sarah Geronimo', '0918-333-7788', 'Free Tire Black upgrade', 'Pending', GETUTCDATE());
END

-- 8. Seed CustomerFeedbacks
IF NOT EXISTS (SELECT 1 FROM CustomerFeedbacks)
BEGIN
    DECLARE @CustF INT = (SELECT TOP 1 CustomerId FROM Customers);
    DECLARE @BkF INT = (SELECT TOP 1 BookingId FROM Bookings WHERE BookingStatus = 'Completed');
    INSERT INTO CustomerFeedbacks (BookingId, CustomerId, Rating, Comments, FeedbackDate, CreatedAt)
    VALUES
    (@BkF, @CustF, 5, 'Exceptional attention to detail! The engine bay wash looked brand new and the interior smelled great.', GETUTCDATE(), GETUTCDATE()),
    (@BkF, @CustF, 5, 'Fast and courteous staff. Will definitely bring my other car here.', DATEADD(day, -1, GETUTCDATE()), GETUTCDATE());
END
