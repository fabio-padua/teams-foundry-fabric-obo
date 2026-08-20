CREATE FUNCTION [Security].[fn_sales_order_access](@OwnerName nvarchar(256))
RETURNS TABLE
WITH SCHEMABINDING
AS
RETURN
(
    SELECT 1 AS [Allowed]
    WHERE @OwnerName = USER_NAME()
);
GO

CREATE SECURITY POLICY [Security].[SalesOrderPolicy]
ADD FILTER PREDICATE [Security].[fn_sales_order_access]([OwnerName])
ON [app].[SalesOrders]
WITH (STATE = ON);
GO

-- Replace the placeholder with an Entra security group or user.
GRANT SELECT ON OBJECT::[app].[v_SalesOrders]
TO [<FABRIC-SALES-READERS>];
GO

-- Genuine CLS on the base table: approved columns can be queried, InternalCost cannot.
GRANT SELECT ON OBJECT::[app].[SalesOrders]
    ([OrderId], [OrderDate], [Region], [ProductName], [Quantity], [Amount], [OwnerName])
TO [<FABRIC-SALES-READERS>];
GO

DENY SELECT ON OBJECT::[app].[SalesOrders] ([InternalCost])
TO [<FABRIC-SALES-READERS>];
GO
