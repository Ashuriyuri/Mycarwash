-- 1. Branches
INSERT INTO Branches (BranchName, BranchAddress, IsActive, CreatedAt)
VALUES ('Main Branch - Matina', 'McArthur Highway, Matina, Davao City', 1, GETUTCDATE());

-- 2. Services
INSERT INTO Services (ServiceCode, ServiceName, Description, Price, IsActive, CreatedAt)
VALUES 
('SVC-001', 'Express Exterior Wash', 'Quick exterior foam wash, tire dressing, and air dry', 180.00, 1, GETUTCDATE()),
('SVC-002', 'Body Wash & Interior Vacuum', 'Complete exterior shampoo wash, deep interior vacuum, floor mat cleaning, and tire gloss', 300.00, 1, GETUTCDATE()),
('SVC-003', 'Underwash & Engine Bay Wash', 'High-pressure underchassis degreasing and engine bay wash with dressing', 600.00, 1, GETUTCDATE()),
('SVC-004', 'Carnauba Hand Wax Polish', 'Hand applied Brazilian carnauba wax with paint decontamination and microfiber buffing', 850.00, 1, GETUTCDATE()),
('SVC-005', 'Full Interior Detailing & Sanitize', 'Deep extraction shampoo of seats and carpets, dashboard UV dressing, and mist sanitation', 1500.00, 1, GETUTCDATE()),
('SVC-006', 'Ceramic Sealant & Glass Coat', 'Hydrophobic 9H ceramic spray sealant with windshield water-repellent coating', 2800.00, 1, GETUTCDATE());

-- 3. Employees
INSERT INTO Employees (EmployeeCode, EmployeeName, ContactNumber, Position, IsActive, CreatedAt)
VALUES
('EMP-001', 'Juan Santos', '0917-555-1001', 'Branch Manager / Supervisor', 1, GETUTCDATE()),
('EMP-002', 'Reynaldo Reyes', '0917-555-1002', 'Senior Detailer', 1, GETUTCDATE()),
('EMP-003', 'Mark Dalisay', '0917-555-1003', 'Carwash Specialist', 1, GETUTCDATE()),
('EMP-004', 'Arnel Garcia', '0917-555-1004', 'Interior Detailing Specialist', 1, GETUTCDATE());

-- 4. Customers
INSERT INTO Customers (CustomerCode, CustomerName, ContactNumber, EmailAddress, Address, IsActive, CreatedAt)
VALUES
('CUST-001', 'Carlos Mendoza', '0918-123-4567', 'carlos.m@example.com', 'Plate: ABC 1234 (Toyota Fortuner, White)', 1, GETUTCDATE()),
('CUST-002', 'Maria Elena Cruz', '0920-987-6543', 'maria.cruz@example.com', 'Plate: NBD 5678 (Honda Civic, Gray)', 1, GETUTCDATE()),
('CUST-003', 'Rodrigo Tan', '0919-456-7890', 'rodrigo.tan@example.com', 'Plate: LMN 9012 (Ford Ranger, Black)', 1, GETUTCDATE()),
('CUST-004', 'Grace Villanueva', '0922-333-4455', 'grace.v@example.com', 'Plate: KAA 3456 (Mitsubishi Montero, Silver)', 1, GETUTCDATE()),
('CUST-005', 'Antonio Aquino', '0917-888-9900', 'antonio.a@example.com', 'Plate: JKL 7890 (Nissan Navara, Blue)', 1, GETUTCDATE());

-- 5. Material Inventories
INSERT INTO MaterialInventories (MaterialName, Description, QuantityOnHand, ReorderLevel, Unit, LastUpdatedAt)
VALUES
('High Foam Car Shampoo (Cherry)', 'Concentrated wash shampoo with pH neutral formula', 45.0, 10.0, 'Liters', GETUTCDATE()),
('Premium Carnauba Paste Wax', 'Exterior protection wax for high gloss shine', 12.0, 3.0, 'Tins', GETUTCDATE()),
('Tire Black Gel & Dressing', 'Long-lasting silicone gloss tire shine', 28.0, 5.0, 'Liters', GETUTCDATE()),
('Microfiber Towels (40x40cm 600GSM)', 'Plush scratch-free drying and buffing cloths', 85.0, 20.0, 'Pieces', GETUTCDATE()),
('Interior Leather & Vinyl Conditioner', 'Deep UV protection interior cleaner and conditioner', 16.0, 4.0, 'Liters', GETUTCDATE()),
('Acid-Free Wheel & Rim Cleaner', 'Safe brake dust and iron deposit dissolver', 22.0, 6.0, 'Liters', GETUTCDATE());

-- 6. Bookings & Payments
DECLARE @Cust1 INT = (SELECT CustomerId FROM Customers WHERE CustomerCode = 'CUST-001');
DECLARE @Cust2 INT = (SELECT CustomerId FROM Customers WHERE CustomerCode = 'CUST-002');
DECLARE @Cust3 INT = (SELECT CustomerId FROM Customers WHERE CustomerCode = 'CUST-003');
DECLARE @Cust4 INT = (SELECT CustomerId FROM Customers WHERE CustomerCode = 'CUST-004');
DECLARE @Cust5 INT = (SELECT CustomerId FROM Customers WHERE CustomerCode = 'CUST-005');

DECLARE @Svc1 INT = (SELECT ServiceId FROM Services WHERE ServiceCode = 'SVC-001');
DECLARE @Svc2 INT = (SELECT ServiceId FROM Services WHERE ServiceCode = 'SVC-002');
DECLARE @Svc3 INT = (SELECT ServiceId FROM Services WHERE ServiceCode = 'SVC-003');
DECLARE @Svc4 INT = (SELECT ServiceId FROM Services WHERE ServiceCode = 'SVC-004');
DECLARE @Svc5 INT = (SELECT ServiceId FROM Services WHERE ServiceCode = 'SVC-005');

DECLARE @Emp2 INT = (SELECT EmployeeId FROM Employees WHERE EmployeeCode = 'EMP-002');
DECLARE @Emp3 INT = (SELECT EmployeeId FROM Employees WHERE EmployeeCode = 'EMP-003');
DECLARE @Emp4 INT = (SELECT EmployeeId FROM Employees WHERE EmployeeCode = 'EMP-004');

-- Booking 1: Completed
INSERT INTO Bookings (BookingCode, CustomerId, ServiceId, EmployeeId, BookingDate, BookingStatus, TotalAmount, CreatedAt)
VALUES ('BK-202611-001', @Cust1, @Svc2, @Emp2, GETUTCDATE(), 'Completed', 300.00, GETUTCDATE());
DECLARE @Bk1 INT = SCOPE_IDENTITY();
INSERT INTO Payments (BookingId, Amount, PaymentMethod, PaymentStatus, PaymentDate, ReferenceNumber)
VALUES (@Bk1, 300.00, 'Cash', 'Paid', GETUTCDATE(), 'PAY-CSH-001');

-- Booking 2: In Progress
INSERT INTO Bookings (BookingCode, CustomerId, ServiceId, EmployeeId, BookingDate, BookingStatus, TotalAmount, CreatedAt)
VALUES ('BK-202611-002', @Cust2, @Svc4, @Emp3, GETUTCDATE(), 'In Progress', 850.00, GETUTCDATE());
DECLARE @Bk2 INT = SCOPE_IDENTITY();
INSERT INTO Payments (BookingId, Amount, PaymentMethod, PaymentStatus, PaymentDate, ReferenceNumber)
VALUES (@Bk2, 850.00, 'GCash', 'Paid', GETUTCDATE(), 'GCASH-9912034');

-- Booking 3: In Queue
INSERT INTO Bookings (BookingCode, CustomerId, ServiceId, EmployeeId, BookingDate, BookingStatus, TotalAmount, CreatedAt)
VALUES ('BK-202611-003', @Cust3, @Svc3, @Emp4, GETUTCDATE(), 'In Queue', 600.00, GETUTCDATE());
DECLARE @Bk3 INT = SCOPE_IDENTITY();
INSERT INTO Payments (BookingId, Amount, PaymentMethod, PaymentStatus, PaymentDate, ReferenceNumber)
VALUES (@Bk3, 600.00, 'Cash', 'Pending', GETUTCDATE(), NULL);

-- Booking 4: In Queue
INSERT INTO Bookings (BookingCode, CustomerId, ServiceId, EmployeeId, BookingDate, BookingStatus, TotalAmount, CreatedAt)
VALUES ('BK-202611-004', @Cust4, @Svc5, @Emp2, GETUTCDATE(), 'In Queue', 1500.00, GETUTCDATE());
DECLARE @Bk4 INT = SCOPE_IDENTITY();
INSERT INTO Payments (BookingId, Amount, PaymentMethod, PaymentStatus, PaymentDate, ReferenceNumber)
VALUES (@Bk4, 1500.00, 'Bank Transfer', 'Pending', GETUTCDATE(), NULL);

-- Booking 5: Completed
INSERT INTO Bookings (BookingCode, CustomerId, ServiceId, EmployeeId, BookingDate, BookingStatus, TotalAmount, CreatedAt)
VALUES ('BK-202611-005', @Cust5, @Svc1, @Emp3, GETUTCDATE(), 'Completed', 180.00, GETUTCDATE());
DECLARE @Bk5 INT = SCOPE_IDENTITY();
INSERT INTO Payments (BookingId, Amount, PaymentMethod, PaymentStatus, PaymentDate, ReferenceNumber)
VALUES (@Bk5, 180.00, 'Cash', 'Paid', GETUTCDATE(), 'PAY-CSH-002');
