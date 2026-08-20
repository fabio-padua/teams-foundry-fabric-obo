IF SCHEMA_ID(N'app') IS NULL
    EXEC(N'CREATE SCHEMA [app]');
GO

IF SCHEMA_ID(N'Security') IS NULL
    EXEC(N'CREATE SCHEMA [Security]');
GO

CREATE TABLE [app].[SalesOrders]
(
    [OrderId] bigint NOT NULL,
    [OrderDate] date NOT NULL,
    [Region] nvarchar(100) NOT NULL,
    [ProductName] nvarchar(200) NOT NULL,
    [Quantity] bigint NOT NULL,
    [Amount] decimal(18, 2) NOT NULL,
    [InternalCost] decimal(18, 2) NOT NULL,
    [OwnerName] nvarchar(256) NOT NULL
);
GO

CREATE VIEW [app].[v_SalesOrders]
AS
SELECT
    [OrderId],
    [OrderDate],
    [Region],
    [ProductName],
    [Quantity],
    [Amount]
FROM [app].[SalesOrders];
GO

DECLARE @UserAUpn nvarchar(256) = N'<USER-A-UPN>';
DECLARE @UserBUpn nvarchar(256) = N'<USER-B-UPN>';

IF @UserAUpn LIKE N'<%' OR @UserBUpn LIKE N'<%'
    THROW 50001, 'Replace USER-A-UPN and USER-B-UPN before running this batch.', 1;

INSERT INTO [app].[SalesOrders]
    ([OrderId], [OrderDate], [Region], [ProductName], [Quantity], [Amount], [InternalCost], [OwnerName])
VALUES
    (1001, '2026-01-05', N'East', N'Widget A', 3, 300.00, 180.00, @UserAUpn),
    (1002, '2026-01-12', N'East', N'Widget B', 2, 250.00, 140.00, @UserAUpn),
    (1003, '2026-01-20', N'West', N'Widget A', 1, 100.00, 60.00, @UserBUpn),
    (1004, '2026-01-25', N'West', N'Widget C', 4, 500.00, 320.00, @UserBUpn);
GO
