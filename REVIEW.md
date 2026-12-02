# Code review

Highest severity first.

## 1. C# OrdersController

1. SQL injection
   ```csharp
   var cmd = new SqlCommand("SELECT * FROM Orders WHERE CustomerName = '" + customer + "'", conn);
   ```
   - Problem: `customer` is stuck into the SQL string. A quote in the input changes the query. With the `sa` login that can read or change the database.
   - Fix: pass `customer` as a parameter. Do not concatenate it.

2. Password in the source file
   ```csharp
   var conn = new SqlConnection("Server=prod-sql01;Database=Shop;User Id=sa;Password=...");
   ```
   - Problem: the connection string has the production server and the `sa` password. Anyone with the code has full access. `sa` can do anything on the server.
   - Fix: read the connection string from configuration. Use a login that can only touch the tables this app needs.

3. Failed create still returns 200
   ```csharp
   catch (Exception)
   {
       return Ok();
   }
   ```
   - Problem: a failed save still returns 200. The caller thinks the order was stored. Nothing is logged.
   - Fix: return 400 for a bad order and 201 when the row is saved. Let an unexpected failure be a 500.

4. Connection is never closed
   ```csharp
   conn.Open();
   var cmd = new SqlCommand("...", conn);
   var reader = cmd.ExecuteReader();
   ```
   - Problem: `conn`, the command, and the reader are not disposed. A throw later leaves the connection open. The pool runs out.
   - Fix: `await using` on the connection, command, and reader.

5. New HttpClient per order, blocked on `.Result`
   ```csharp
   var rate = new HttpClient().GetStringAsync("https://api.example.com/tax/" + order.Id).Result;
   ```
   - Problem: a new `HttpClient` on every row exhausts sockets. `.Result` blocks a thread and can deadlock. The database reader stays open during the HTTP call.
   - Fix: one `IHttpClientFactory` client. `await` the call after the database read is finished.

6. Tax call inside the row loop
   ```csharp
   while (reader.Read())
   {
       var rate = new HttpClient().GetStringAsync("https://api.example.com/tax/" + order.Id).Result;
       order.Tax = decimal.Parse(rate);
   }
   ```
   - Problem: 200 orders means 200 HTTP calls before the method returns. One failure fails the whole search.
   - Fix: load a page of orders, close the reader, then call the tax API. If the rate is not a number, return an error for that request.

7. `new ShopDbContext()` inside the controller
   ```csharp
   private readonly ShopDbContext _db = new ShopDbContext();
   ```
   - Problem: the context is not injected and not disposed. Search ignores it and opens a second connection by hand.
   - Fix: inject `ShopDbContext` and use it for search and create.

8. `decimal.Parse` on the tax response
   ```csharp
   order.Tax = decimal.Parse(rate);
   ```
   - Problem: an empty body or a different decimal separator throws. The request becomes a 500.
   - Fix: `decimal.TryParse` with `CultureInfo.InvariantCulture`.

9. No check on input, no page limit, sync action
   ```csharp
   public List<Order> Search(string customer)
   public IActionResult Create(Order order)
   ```
   - Problem: a null `customer` becomes an empty string and can return a huge set. `Create` accepts an order with no customer. The sync method holds a thread until the database and HTTP work finish.
   - Fix: require `customer`, cap the page, make the actions `async`, and take a `CancellationToken`.

10. `SELECT *` and returning the entity
    ```csharp
    var cmd = new SqlCommand("SELECT * FROM Orders WHERE CustomerName = '" + customer + "'", conn);
    return orders; // List<Order>
    ```
    - Problem: the query reads columns it never uses. Serializing `Order` can send navigation properties the client does not need.
    - Fix: select the columns you return. Return a small `OrderResponse`.

### Replacement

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
            return ValidationProblem("Customer is required and must be at most 200 characters.");

        var term = customer.Trim();
        var orders = await _db.Orders.AsNoTracking()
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
                return Problem($"Tax service returned a non-numeric rate for order {orders[i].Id}.");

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
            return ValidationProblem(ModelState);

        var order = new Order
        {
            CustomerName = request.CustomerName.Trim(),
            Total = request.Total
        };
        _db.Orders.Add(order);
        await _db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(
            nameof(Search),
            new { customer = order.CustomerName },
            new OrderResponse(order.Id, order.Total, 0));
    }
}
```

Connection string stays in configuration. Register the `"tax"` client once with `AddHttpClient`. Do not catch save errors and return `Ok()`.

## 2. SQL report

20 million orders. The query asks for every matching 2025 row.

1. `YEAR(o.OrderDate) = 2025`
   ```sql
   AND YEAR(o.OrderDate) = 2025
   ```
   - Problem: the function on the column blocks an index seek. SQL Server scans the table.
   - Fix: `o.OrderDate >= '20250101' AND o.OrderDate < '20260101'`.

2. `NOT IN (SELECT OrderId FROM Refunds)`
   ```sql
   AND o.Id NOT IN (SELECT OrderId FROM Refunds)
   ```
   - Problem: if any `OrderId` in `Refunds` is NULL, `NOT IN` matches nothing and the report is empty.
   - Fix: `NOT EXISTS` on `Refunds.OrderId = o.Id`.

3. `LIKE '%' + @name + '%'`
   ```sql
   AND c.Name LIKE '%' + @name + '%'
   ```
   - Problem: a leading `%` cannot use an index on `Customers.Name`. Every name is read.
   - Fix: if a prefix search is enough, use `@name + '%'`. If the search must match the middle of the name, use a full-text index and `CONTAINS`.

4. `SELECT *` and the old join
   ```sql
   SELECT *
   FROM Orders o, Customers c
   WHERE o.CustomerId = c.Id
   ```
   - Problem: every column is read and sorted. The old join form becomes a cross join if the condition is dropped.
   - Fix: name the columns. Use `INNER JOIN`.

5. No page size
   ```sql
   ORDER BY o.OrderDate DESC;
   ```
   - Problem: one year of orders is sorted in one go. That sort spills to disk. There is no `OFFSET` / `FETCH`.
   - Fix: `OFFSET / FETCH` with a max page size. Index `OrderDate` so the sort matches the index.

### Replacement

```sql
SELECT o.Id, o.OrderDate, o.CustomerId, c.Name, o.Total
FROM Orders AS o
INNER JOIN Customers AS c ON c.Id = o.CustomerId
WHERE o.OrderDate >= '20250101'
  AND o.OrderDate < '20260101'
  AND c.Name LIKE @name + '%'
  AND NOT EXISTS (
      SELECT 1 FROM Refunds AS r WHERE r.OrderId = o.Id
  )
ORDER BY o.OrderDate DESC, o.Id DESC
OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY;
```

### Indexes

- `Orders (OrderDate, Id) INCLUDE (CustomerId, Total)` for the date range and the `ORDER BY`.
- `Refunds (OrderId)` for the `NOT EXISTS` lookup. Unique if an order has one refund.
- `Customers (Name)` for the prefix search. Full-text on `Name` if the search stays "contains".
- `Orders (CustomerId)` if the foreign key is not already indexed.
