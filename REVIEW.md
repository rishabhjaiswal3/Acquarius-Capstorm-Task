# Code review

Review of the two samples in the assessment. Problems are ranked within each sample. Critical items can leak or destroy data. High items will fail or stall under real traffic. Medium items make the code wrong or hard to change. Low items are cleanup.

## Sample 1 — OrdersController

### 1. Critical — SQL injection in Search

`customer` is joined into the SQL text with quotes. A value such as `' OR 1=1 --` changes the query. The caller can read rows they should not see, and with this `sa` login they can change or delete data.

Use a parameter (`@customer`). Do not build SQL by concatenating request text.

### 2. Critical — Production password in source

The connection string contains a `sa` password and a production server name. Anyone with the repo, a build log, or a decompiled assembly has full access to that database. `sa` is also the wrong login for an app: it can do anything on the server.

Read the connection string from configuration or a secret store. Use a login that can only read and write the tables this app needs.

### 3. Critical — Create hides every failure and returns success

`catch (Exception) { return Ok(); }` turns a failed save into HTTP 200. The caller thinks the order was stored. Duplicate keys, deadlocks, and bugs all disappear. There is no log.

Let an unexpected exception become a 500. Return 400 for a bad order and 201 when the row is actually saved.

### 4. High — The SQL connection, command, and reader are never disposed

`conn.Open()` has no `using` and no `Close`. If `decimal.Parse` or the tax call throws, the connection stays open until garbage collection. Under load the pool runs out and new requests wait or fail.

Dispose the connection, command, and reader with `await using`, including on the failure path.

### 5. High — A new HttpClient per order, blocked with .Result

`new HttpClient()` for every order leaves sockets in `TIME_WAIT` until the process cannot open new connections. `.Result` blocks a thread-pool thread. On a context that captures synchronization, that pattern deadlocks. One slow tax call stalls a thread for the whole wait, and the database reader is still open while that happens.

Use `IHttpClientFactory` and `await`. Finish the database read first, then call the tax API.

### 6. High — One tax HTTP call per row, inside the read loop

A search that returns 200 orders makes 200 sequential HTTP calls before the method can return. The report gets slower as the table grows, and one tax-API failure fails the whole search after some of the work is already done.

Page the search. Load the orders, release the database connection, then call the tax API. If the tax API is down, return a clear error instead of a partial list with an unhandled exception.

### 7. Medium — ShopDbContext is constructed in the controller

`new ShopDbContext()` skips dependency injection, so tests cannot substitute a database and the context is not disposed. Search ignores this context and opens a second connection by hand. Two styles of data access in one class will drift apart.

Inject `ShopDbContext` (or a repository) and use it for both actions.

### 8. Medium — Search trusts the tax response and the culture of decimal.Parse

`decimal.Parse(rate)` throws on an empty body, a word, or a number that uses a different decimal separator. That exception is unhandled, so the user gets a 500 and the connection leak from item 4.

Parse with `decimal.TryParse` and `CultureInfo.InvariantCulture`. If the value is not a number, fail that order with a logged error rather than crashing the request.

### 9. Medium — No validation, no paging, no cancellation

`customer` can be null. In C#, `null` concatenated into a string becomes empty, so the query searches for an empty name and can return a large set. `Create` accepts any `Order`, including a missing customer. `Search` is synchronous, so it holds a thread for the whole database and HTTP work. Nothing stops the work when the client disconnects.

Require `customer`. Cap the page size. Use `async` actions and pass `CancellationToken`.

### 10. Low — The action returns the entity and SELECT *

`List<Order>` will serialize every property, including navigation collections if those exist, which can loop or leak columns the page does not need. `SELECT *` pulls columns the method never reads.

Return a small response type with the fields the client needs. Name those columns in the query.

### Rewritten Search and Create

```csharp
[ApiController]
[Route("api/orders")]
public sealed class OrdersController : ControllerBase
{
    private readonly ShopDbContext _db;
    private readonly IHttpClientFactory _http;

    public OrdersController(ShopDbContext db, IHttpClientFactory http)
    {
        _db = db;
        _http = http;
    }

    [HttpGet("search")]
    public async Task<ActionResult<IReadOnlyList<OrderResponse>>> Search(
        [FromQuery] string customer,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(customer) || customer.Length > 200)
        {
            return ValidationProblem("Customer is required and must be at most 200 characters.");
        }

        var term = customer.Trim();
        var orders = await _db.Orders
            .AsNoTracking()
            .Where(order => order.CustomerName == term)
            .OrderByDescending(order => order.Id)
            .Take(50)
            .Select(order => new OrderResponse(order.Id, order.Total, 0))
            .ToListAsync(cancellationToken);

        var tax = _http.CreateClient("tax");
        for (var i = 0; i < orders.Count; i++)
        {
            var rate = await tax.GetStringAsync($"tax/{orders[i].Id}", cancellationToken);
            if (!decimal.TryParse(rate, NumberStyles.Number, CultureInfo.InvariantCulture, out var value))
            {
                return Problem($"Tax service returned a non-numeric rate for order {orders[i].Id}.");
            }

            orders[i] = orders[i] with { Tax = value };
        }

        return Ok(orders);
    }

    [HttpPost]
    public async Task<ActionResult<OrderResponse>> Create(
        CreateOrderRequest request,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        var order = new Order
        {
            CustomerName = request.CustomerName.Trim(),
            Total = request.Total
        };
        _db.Orders.Add(order);
        await _db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(nameof(Search), new { customer = order.CustomerName },
            new OrderResponse(order.Id, order.Total, 0));
    }
}
```

`CreateOrderRequest` carries the validation attributes. The connection string stays in configuration, not in this file. The `"tax"` client is registered once in `Program.cs` with `AddHttpClient`. A save that throws is no longer caught and reported as success.

## Sample 2 — 2025 orders report

The query is asked to return every matching 2025 order from a 20 million row table. Several predicates cannot use an index, and one of them can make the query return nothing.

### 1. High — YEAR(OrderDate) cannot use an index on OrderDate

`YEAR(o.OrderDate) = 2025` applies a function to the column. SQL Server scans the orders instead of seeking the 2025 range. On 20 million rows that scan is the main reason the report is slow.

Write a range: `OrderDate >= '2025-01-01' AND OrderDate < '2026-01-01'`.

### 2. High — NOT IN against a subquery that may contain NULL

`NOT IN (SELECT OrderId FROM Refunds)` is unknown when any `OrderId` in `Refunds` is NULL. The whole predicate then rejects every order, so the report can be empty even though most orders were not refunded. The anti-join is also a heavy plan compared with `NOT EXISTS`.

Use `NOT EXISTS` correlated on the order id. It treats NULL the way people expect: a refund row with a NULL order id does not match.

### 3. High — Leading wildcard on the customer name

`LIKE '%' + @name + '%'` cannot seek a normal index on `Customers.Name`. Every customer name is read. That is acceptable for a rare search. It is expensive when it runs against the full customer table on every report load.

Prefer a prefix search (`@name + '%'`) if the product allows it, and add an index on `Name`. If the product must search the middle of the name, add a full-text index and use `CONTAINS`.

### 4. Medium — SELECT * and the old comma join

`SELECT *` returns every column of both tables, so the sort and the network copy data the page never shows. A covering index also cannot help while the query asks for every column. `FROM Orders o, Customers c` is an inner join written in the old form. A missing condition in that style becomes a cross join.

Name the columns. Write `INNER JOIN`.

### 5. Medium — No page size, and the sort has nothing to lean on

The report asks for all matching 2025 orders, then sorts them. Even after the date predicate is fixed, one year of a 20 million row table can be a very large sort. `ORDER BY OrderDate DESC` with no supporting index spills that sort to disk.

Page the report (`OFFSET / FETCH` or keyset pagination). Add an index that matches the date range and the sort.

### Rewrite

```sql
SELECT
    o.Id,
    o.OrderDate,
    o.CustomerId,
    c.Name,
    o.Total
FROM Orders AS o
INNER JOIN Customers AS c ON c.Id = o.CustomerId
WHERE o.OrderDate >= '20250101'
  AND o.OrderDate < '20260101'
  AND c.Name LIKE @name + '%'
  AND NOT EXISTS (
      SELECT 1
      FROM Refunds AS r
      WHERE r.OrderId = o.Id
  )
ORDER BY o.OrderDate DESC, o.Id DESC
OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY;
```

`@name + '%'` is the prefix form. If the search must stay "contains", replace that line with `CONTAINS(c.Name, @name)` and keep the full-text index below. `@skip` and `@take` come from the page number, and `@take` should have a maximum.

### Indexes

- `Orders (OrderDate, Id) INCLUDE (CustomerId, Total)` so the 2025 range and the `ORDER BY` can be served without a sort of the whole year. Include only columns the query returns.
- `Refunds (OrderId)` so the `NOT EXISTS` probe is a seek. Make it unique if an order has at most one refund.
- `Customers (Name) INCLUDE (Id)` for the prefix search. For a contains search, a full-text index on `Customers.Name` instead of this B-tree.
- The foreign key `Orders.CustomerId` should already be indexed. If it is not, add `Orders (CustomerId)`.
