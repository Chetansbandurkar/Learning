# Implementation Notes

## Key Decisions & Trade-offs

### 1. Clean Architecture Over Service Locator

**Decision:** Use dependency injection with constructor parameters.

```csharp
// Good - DI, easy to mock
public class ProductService(IProductRepository repository, IUnitOfWork unitOfWork) { }

// Bad - Service Locator, hard to test
public class ProductService
{
	private readonly IProductRepository _repo = ServiceLocator.GetService<IProductRepository>();
}
```

**Rationale:** Dependencies explicit in constructor signature; easy to mock all dependencies for testing.

---

### 2. Async-All Pattern

**Decision:** All data access methods are async (Task-returning).

```csharp
// Every database call is async
public async Task<Product?> GetByIdAsync(Guid id) => 
	await _context.Products.FirstOrDefaultAsync(p => p.Id == id);

// Async all the way up the call stack
public async Task<ProductResponse> GetByIdAsync(Guid id)
{
	var product = await _repository.GetByIdAsync(id);  // await here
	return MapToResponse(product);
}
```

**Rationale:** Web APIs handle hundreds of concurrent requests. Async frees threads during I/O, improves throughput.

**Downside:** Async is "infectious"—entire call stack must be async (no blocking on .Result).

---

### 3. IQueryable for Query Composition

**Decision:** Repository.Query() returns IQueryable, not materialized List.

```csharp
// Repository method
public IQueryable<Product> Query() => _context.Products;

// Service filters using IQueryable (translates to SQL)
public async Task<PagedResult<ProductResponse>> GetProductsAsync(ProductQueryParameters parameters)
{
	var query = productRepository.Query().AsNoTracking();

	if (!string.IsNullOrWhiteSpace(parameters.Search))
		query = query.Where(p => p.Name.Contains(parameters.Search));

	if (parameters.MinPrice.HasValue)
		query = query.Where(p => p.Price >= parameters.MinPrice.Value);

	var total = await query.CountAsync();  // Count at DB level
	var items = await query.Skip(...).Take(...).ToListAsync();  // Paginate at DB level
}
```

**Rationale:** Single database round trip with combined filters; vs multiple queries or fetching all data.

**Downside:** Can't filter on complex C# logic without materializing first (sometimes necessary).

---

### 4. Soft Delete with Global Query Filter

**Decision:** Add IsDeleted flag + global query filter to hide deleted records.

```csharp
public class Product
{
	public bool IsDeleted { get; set; }
}

// Configuration
builder.HasQueryFilter(p => !p.IsDeleted);
```

**Rationale:** 
- Preserve audit history and foreign key relationships
- Automatically filter in all queries
- Can restore deleted records

**Alternative Considered:** Hard delete (physical removal).
- **Problem:** Lose history, break foreign keys, can't recover

**Alternative Considered:** Separate "Archive" table.
- **Problem:** Complex queries, maintenance burden

---

### 5. Idempotency Record Storage in Database

**Decision:** Cache idempotency responses in database table, not Redis.

```csharp
public class IdempotencyRecord
{
	public string Key { get; set; }  // Idempotency-Key from client
	public Guid UserId { get; set; }
	public string ResponseData { get; set; }  // JSON response cached
	public DateTime ExpiresAt { get; set; }  // 24-hour TTL
}
```

**Rationale:**
- Database is reliable; survives server restart (Redis is not)
- 24-hour cache is long enough for most retries
- Financial transactions require durability

**Alternative Considered:** Redis.
- **Problem:** Lost on restart; financial consequences

**Alternative Considered:** No idempotency.
- **Problem:** Duplicate orders from retries; business loss

---

### 6. NoOp AI Service When Disabled

**Decision:** Provide no-op implementations when AI is not configured.

```csharp
// When AI disabled
if (!aiOptions.Enabled)
{
	services.AddSingleton<IAIEmbeddingProvider>(new NoOpEmbeddingProvider());
	services.AddSingleton<IAIAssistantService, NoOpAIAssistantService>();
}
```

**Rationale:**
- API can deploy without external AI provider
- Endpoints exist but gracefully degrade
- No code changes to enable/disable AI

**Alternative Considered:** Conditional endpoint registration.
- **Problem:** Complex; different code paths for different configs

---

### 7. RefreshToken Rotation (Revoke Old on Issue New)

**Decision:** Each refresh invalidates previous token.

```csharp
public async Task<AuthResponse> RefreshAsync(RefreshRequest request)
{
	var token = await _repo.FindRefreshTokenAsync(hash);
	if (!token.IsActive)
		throw new UnauthorizedAccessException();

	token.RevokedAt = DateTime.UtcNow;  // Revoke old

	var newToken = new RefreshToken { /* Generate new */ };
	await _repo.AddAsync(newToken);  // Add new

	token.ReplacedByTokenHash = newToken.TokenHash;  // Link chain
	await _repo.SaveChangesAsync();
}
```

**Rationale:**
- Leaked refresh token detected on next rotation (token missing or revoked)
- User is logged out immediately (ré-login forced)
- Doesn't require central token blacklist

**Alternative Considered:** Single refresh token (static).
- **Problem:** Leaked token valid for 7 days; no way to detect leak

**Alternative Considered:** Blacklist all tokens on logout.
- **Problem:** Requires distributed cache for all servers; scale issue

---

### 8. Password Hashing: PBKDF2 over Bcrypt

**Decision:** Use PBKDF2 with 120,000 iterations, not Bcrypt.

```csharp
var hash = Rfc2898DeriveBytes.Pbkdf2(
	password, salt, 120_000,  // NIST minimum
	HashAlgorithmName.SHA256, 32);
```

**Rationale:**
- PBKDF2 built-in (.NET framework); no external nuget
- 120,000 iterations matches NIST 2023 guidance
- SHA-256 is well-known

**Alternative Considered:** Bcrypt.
- **Pros:** Industry standard, automatic work factor increase
- **Cons:** Requires nuget (Bcrypt.Net-Next); overkill for this project

**Alternative Considered:** Argon2.
- **Pros:** Modern, GPU-resistant
- **Cons:** Requires nuget (Konscious.Security.Cryptography); overkill for learning project

---

### 9. Entity Framework Core Over Dapper

**Decision:** Use EF Core for query building and change tracking.

```csharp
// EF Core: Strongly typed, queryable
var products = await _context.Products
	.Where(p => p.Price > 100)  // Intellisense, compile-time checks
	.ToListAsync();

// Dapper: String-based SQL (not used)
// var products = _connection.Query<Product>(
//     "SELECT * FROM Products WHERE Price > @Price",
//     new { Price = 100 }).ToList();
```

**Rationale:**
- Strong typing catches errors at compile time
- LINQ query building reusable across services
- Change tracking for automatic update detection
- Migrations enforce schema versioning

**Alternative Considered:** Dapper.
- **Pros:** Raw SQL performance for complex queries
- **Cons:** String-based SQL prone to typos; little abstraction

**When to use Dapper:** Complex stored procedures or raw performance needed (1% of queries).

---

### 10. Filtering/Sorting/Pagination in SQL, Not Memory

**Decision:** Apply filters, sorts, and pagination at database level via IQueryable.

```csharp
// Bad: Fetch all, filter in memory
var products = _context.Products.ToList()
	.Where(p => p.CategoryId == guid)  // Memory filter
	.OrderBy(p => p.Price)
	.Skip(100)  // Skips in-memory list (useless)
	.Take(20)
	.ToList();

// Good: Database does all
var products = await _context.Products
	.Where(p => p.CategoryId == guid)  // SQL filter
	.OrderBy(p => p.Price)  // SQL sort
	.Skip(100)  // SQL offset
	.Take(20)  // SQL limit
	.ToListAsync();
```

**Rationale:**
- Database can use indexes for WHERE, ORDER BY
- Skip/Take reduce network transfer
- Scales to millions of records

**When exception:** Small in-memory collections (< 1000 items) can skip database query.

---

### 11. CancellationToken Threading Through Async Chain

**Decision:** Every async method accepts CancellationToken and passes it down.

```csharp
public async Task<OrderResponse> CreateAsync(
	Guid userId,
	CreateOrderRequest request,
	string? idempotencyKey = null,
	CancellationToken cancellationToken = default)  // <-- Threading through
{
	var products = await _productRepository.GetByIdAsync(
		productId, 
		cancellationToken);  // Pass token

	await _unitOfWork.SaveChangesAsync(
		cancellationToken);  // Pass token
}
```

**Rationale:**
- API shutdown or timeout can cancel long operations
- Prevents resource leaks (hanging requests after client disconnects)

**Downside:** More parameters; verbose.

---

### 12. Global Exception Handler Rather Than Try-Catch Everywhere

**Decision:** One handler maps domain exceptions to HTTP responses.

```csharp
public class GlobalExceptionHandler : IExceptionHandler
{
	public async ValueTask<bool> TryHandleAsync(
		HttpContext httpContext,
		Exception exception,
		CancellationToken cancellationToken)
	{
		if (exception is ConcurrencyException)
			return await WriteProblemDetailsAsync(httpContext, 409, ...);
		if (exception is KeyNotFoundException)
			return await WriteProblemDetailsAsync(httpContext, 404, ...);
		// ...
	}
}
```

**Rationale:**
- Single place to define HTTP status codes for each exception
- Controllers stay clean (no try-catch boilerplate)
- Consistent error response format across API

**Alternative Considered:** Try-catch in every controller.
- **Problem:** Scattered logic; inconsistent error handling

---

### 13. Public Category Resource Represented in Separate Domain

**Decision:** Category is separate entity, not nested in Product.

**Why:**
- Categories are independent resources (list, create, update categories)
- Products reference Categories (foreign key)
- Allows categorization logic to evolve independently

**Alternative Considered:** Category as nested object in Product.
- **Problem:** Can't query/manage categories separately; breaks REST convention

---

## Lessons Learned During Implementation

### 1. DTO Mapping Boilerplate

**Initial Approach:** Manual mapping in each service.
```csharp
return new ProductResponse
{
	Id = product.Id,
	Name = product.Name,
	// ... 10 more fields
};
```

**Better Approach (for larger projects):** Use AutoMapper or Mapster.
```csharp
var response = _mapper.Map<ProductResponse>(product);
```

**Current Status:** Manual mapping kept for small project; could add AutoMapper if more entities.

---

### 2. Pagination Boundaries

**Issue:** What if user requests page=0 or page=1000?

**Solution:** Validate at parameter level or in service.
```csharp
public int Page { get; set; } = 1;  // Default to 1
```

In service:
```csharp
var page = Math.Max(parameters.Page, 1);  // Enforce minimum
var pageSize = Math.Clamp(parameters.PageSize, 1, 100);  // Cap max
```

---

### 3. Soft Delete Query Filter Forgot Without Index

**Problem:** Every query `.Where(p => !p.IsDeleted)` scans full table without index.

**Solution:** Add composite index.
```csharp
builder.HasIndex(p => new { p.IsDeleted, p.CategoryId })
	.HasFilter("[IsDeleted] = 0");
```

---

### 4. Concurrency Isolation: Transaction Scope

**Issue:** What if user deletes product while another user places order?

**Current Handling:** Order validation checks product.StockQuantity >= quantity. If product deleted (IsDeleted=true), product still returned from repository (depends on query filter).

**Ideal:** Serializable transaction isolation (but slower). Trade-off made: Assume correct behavior.

---

### 5. Order Creation: Server-Side Price Calculation Critical

**Security Issue:** If client sends totalPrice in request, attacker changes price.

**Fix:** Server recalculates:
```csharp
// Server-side
var totalPrice = request.Items
	.Join(products, r => r.ProductId, p => p.Id, (r, p) => p.Price * r.Quantity)
	.Sum();

// Client totalPrice is ignored completely
```

---

### 6. Email Case-Insensitivity in Auth

**Issue:** User registers "User@Example.com", later logs in "user@example.com".

**Solution:** Normalize email.
```csharp
var email = request.Email.Trim().ToLowerInvariant();
// Database queries always use lowercase
```

---

### 7. Database Index on RowVersion?

**No.** RowVersion is not searched; indexed on columns used in WHERE/JOIN.

**Indexed Columns:**
- Name, CategoryId (product search)
- UserId (user's orders)
- Email (user lookup)
- TokenHash (refresh token validation)

---

## Migration & Deployment Notes

### Creating First Migration

```powershell
cd ECommerce/src/ECommerce.API
dotnet ef migrations add InitialCreate `
	--project ../ECommerce.Infrastructure `
	--output-dir Migrations
```

### Applying Migrations on Startup

**Current:** Manual `dotnet ef database update`.

**Alternative (Auto on startup):**
```csharp
// Program.cs
using (var scope = app.Services.CreateScope())
{
	var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
	await db.Database.MigrateAsync();
}
```

**Rationale:** Docker containers need automatic migrations on startup.

---

### Environment-Specific Configuration

**appsettings.json** - Committed, defaults
**appsettings.Development.json** - Local overrides (git-ignored locally)
**appsettings.Production.json** - Deployed automatically

```csharp
var builder = WebApplication.CreateBuilder(args);
// Reads appsettings.{Environment}.json automatically
```

---

## Performance Tuning (Future)

1. **Add Redis caching** for product queries
2. **Add database query logging** (EF Core logging) to identify slow N+1
3. **Add database indexes** based on slow query log
4. **Consider stored procedures** for complex reports (5% of queries)
5. **Enable query compilation caching** (EF Core does automatically)

---

## Testing Strategy

### Unit Tests (ProductServiceTests)

- Mock repositories
- Test business logic in isolation
- No database required

### Integration Tests (future)

- Use in-memory EF context or test database
- Test API controllers + services + database
- Slower but catch integration issues

### Example:
```csharp
[Fact]
public async Task CreateProduct_WithValidData_SavesAndReturns()
{
	// Arrange
	var mockRepo = new Mock<IProductRepository>();
	var mockUnitOfWork = new Mock<IUnitOfWork>();

	var service = new ProductService(mockRepo.Object, mockUnitOfWork.Object);

	// Act
	var result = await service.CreateAsync(request);

	// Assert
	Assert.NotNull(result);
	mockUnitOfWork.Verify(u => u.SaveChangesAsync(), Times.Once);
}
```

---

## Remaining Architectural Improvements

1. **Logging:** Add Serilog structured logging
2. **Health Checks:** Add /health endpoint
3. **Metrics:** Add Prometheus metrics (response time, error rate)
4. **Rate Limiting:** Prevent brute force on login
5. **API Versioning:** Support /api/v2/ routes (future API versions)
6. **OpenAPI/Swagger:** Auto-generated API docs
7. **Audit Logging:** Who created/updated/deleted entities and when
8. **Soft Delete Purge:** Background job to delete records after 90 days (compliance)

---

Study the architecture, trace a request end-to-end, and run the tests to verify understanding.
