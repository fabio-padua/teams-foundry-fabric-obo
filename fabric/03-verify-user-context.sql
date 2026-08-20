SELECT
    USER_NAME() AS [DelegatedUser],
    DB_NAME() AS [FabricItem];
GO

SELECT
    [OrderId],
    [OrderDate],
    [Region],
    [ProductName],
    [Quantity],
    [Amount]
FROM [app].[v_SalesOrders]
ORDER BY [OrderId];
GO
