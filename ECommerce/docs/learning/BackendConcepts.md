# Backend Concepts & Patterns

## Core .NET Concepts Used

### Async/Await & Task-Based Asynchrony

**What:** Methods are async to avoid blocking threads during I/O.

**Example:**
```csharp
public async Task<ProductResponse> GetProductByIdAsync(Guid id)
{
	var product = await _repository.GetByIdAsync(id);
	return MapToResponse(product);
}
```

**Why:** 
- Frees thread to handle other requests
- Improves throughput under load
- Essential for web APIs handling hundreds of concurrent users

**Common Mistake:** Not awaiting async calls (fire-and-forget) loses exceptions.

### CancellationToken

**What:** Signal for graceful shutdown or timeout of long-running operations.

**Example:**
```csharp
public async Task RefreshProductEmbeddingsAsync(CancellationToken cancellationToken = default)
{
	foreach (var product in products)
	{
		cancellationToken.ThrowIfCancellationRequested();  // Respect cancellation
		await ProcessProductAsync(product, cancellationToken);
	}
}
```

**Why:** Prevents resource leaks; allows API to shut down cleanly without hanging requests.

### LINQ & IQueryable

**What:** Composable query building before database execution.

**Example:**
```csharp
// Query is NOT executed yet
var query = _context.Products
	.Where(p => !p.IsDeleted)
	.Where(p => p.Price > 100)
	.OrderBy(p => p.Name)
	.AsNoTracking();

// Query executes when materialized
var products = await query.ToListAsync();
```

**Why:** Single database round trip; efficient filtering at SQL level, not in memory.

**Contrast with LINQ-to-Objects (bad):**
```csharp
var products = _context.Products
	.ToList()  // EXECUTES immediately, fetches ALL products
	.Where(p => p.Price > 100)  // Filtered in-memory (inefficient)
	.OrderBy(p => p.Name);
```

### Dependency Injection

**What:** Framework manages object creation and dependency wiring.

**Setup:**
```csharp
services.AddScoped<IProductService, ProductService>();
services.AddScoped<IProductRepository, ProductRepository>();
```

**Usage in Controller:**
```csharp
public class ProductsController(IProductService service) : ControllerBase
{
	private readonly IProductService _service = service;
	// _service is automatically injected
}
```

**Scopes:**
- **Transient**: New instance every time
- **Scoped**: One instance per HTTP request
- **Singleton**: One instance for entire app lifetime

### Entity Framework Core Concepts

**DbContext:** Represents database session and tracks changes.
```csharp
public class AppDbContext : DbContext
{
	public DbSet<Product> Products => Set<Product>();

	// Fluent configuration
	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
	}
}
```

**Change Tracking:** EF detects what changed for Update/Delete.
```csharp
var product = await _context.Products.FirstOrDefaultAsync(p => p.Id == id);
product.Name = "Updated";  // Change tracked
await _context.SaveChangesAsync();  // Generates UPDATE SQL
```

**Migrations:** Version control for database schema.
```powershell
# Create migration file
dotnet ef migrations add AddProductTable

# Apply to database
dotnet ef database update
```

**Lazy Loading vs Eager Loading:**
```csharp
// Lazy load (N+1 problem - one query per product.Category access)
var products = await _context.Products.ToListAsync();
foreach (var p in products)
	Console.WriteLine(p.Category.Name);  // Query per iteration

// Eager load (one query with JOIN)
var products = await _context.Products
	.Include(p => p.Category)
	.ToListAsync();
```

**Tracking vs No-Tracking:**
```csharp
// Tracked (can be modified and saved)
var product = await _context.Products.FirstOrDefaultAsync(p => p.Id == id);

// No-tracking (read-only, less memory)
var product = await _context.Products
	.AsNoTracking()
	.FirstOrDefaultAsync(p => p.Id == id);
```

## Authentication & Security Patterns

### Password Hashing: PBKDF2

**Why not plaintext or simple MD5?**
- Plaintext: If database is stolen, all passwords exposed
- MD5: Fast to crack with modern hardware; no salt (rainbow tables)

**PBKDF2 Advantages:**
- Slow-by-design (120,000 iterations): Slows brute force attacks
- Salted: Each password gets unique salt; rainbow tables useless
- Proven: NIST-approved

**Implementation:**
```csharp
private static string HashPassword(string password)
{
	var salt = RandomNumberGenerator.GetBytes(16);
	var hash = Rfc2898DeriveBytes.Pbkdf2(
		password, salt, 120_000, 
		HashAlgorithmName.SHA256, 32);
	return $"v1.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
}

private static bool VerifyPassword(string password, string stored)
{
	var parts = stored.Split('.');
	var salt = Convert.FromBase64String(parts[1]);
	var expected = Convert.FromBase64String(parts[2]);
	var actual = Rfc2898DeriveBytes.Pbkdf2(
		password, salt, 120_000, 
		HashAlgorithmName.SHA256, expected.Length);
	return CryptographicOperations.FixedTimeEquals(actual, expected);
}
```

### JWT (JSON Web Token) Design

**Anatomy:**
```
eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.
eyJzdWIiOiIxMjM0NTY3ODkwIiwibmFtZSI6IkpvaG4gRG9lIiwiaWF0IjoxNTE2MjM5MDIyfQ.
SflKxwRJSMeKKF2QT4fwpMeJf36POk6yJV_adQssw5c
```

Three parts: Header . Payload . Signature

**Header:** Algorithm and type
```json
{ "alg": "HS256", "typ": "JWT" }
```

**Payload:** Claims (user data)
```json
{
  "sub": "user-id-uuid",
  "email": "user@example.com",
  "role": "Admin",
  "iat": 1700000000,
  "exp": 1700090000
}
```

**Signature:** HMAC-SHA256(Header + Payload, ServerSecret)
- Verifies token hasn't been tampered with
- Only server knows the secret key

**Verification Flow:**
```
Client sends: Authorization Bearer {token}
		 ↓
Server validates signature using secret
		 ↓
If valid: Trust claims inside token
If invalid: Reject (401 Unauthorized)
```

**Why not store user data in database on every request?**
- JWT is stateless: One signature check per request vs database query
- Scalable: Stateless auth scales horizontally
- Trade-off: Need refresh tokens for revocation (can't instantly invalidate)

### Refresh Token Rotation

**Problem:** Access tokens expire (short-lived = secure). How to stay logged in?

**Solution:** Separate long-lived refresh token, rotated on each use.

```
Initial Login
	↓
Issue: AccessToken (15 min) + RefreshToken (7 days)
	↓
[After 15 min, AccessToken expired]
	↓
Client calls: POST /api/auth/refresh + RefreshToken
	↓
Server marks old RefreshToken as revoked
	↓
Server issues: New AccessToken + New RefreshToken
	↓
[Old RefreshToken invalid even if stolen]
```

**Benefits:**
- Leaked access token: Valid for only 15 minutes
- Leaked refresh token: Detect immediate mismatch on next rotation, invalidate user
- No central token blacklist needed (compare timestamps and chain)

## API Design Patterns

### RESTful Conventions

| Operation | HTTP Method | Endpoint | Status Code |
|-----------|-------------|----------|-------------|
| List | GET | /api/products | 200 OK |
| Get One | GET | /api/products/{id} | 200 OK / 404 Not Found |
| Create | POST | /api/products | 201 Created |
| Update | PUT | /api/products/{id} | 200 OK |
| Delete | DELETE | /api/products/{id} | 204 No Content |
| Partial Update | PATCH | /api/products/{id} | 200 OK |

### Status Codes (HTTP)

- **200 OK**: Request succeeded, response body included
- **201 Created**: Resource successfully created, include Location header
- **204 No Content**: Request succeeded, no body (e.g., DELETE, logout)
- **400 Bad Request**: Validation error, malformed request
- **401 Unauthorized**: Missing or invalid credentials
- **403 Forbidden**: Authenticated but unauthorized for this action
- **404 Not Found**: Resource doesn't exist
- **409 Conflict**: Concurrency conflict; retry with new data
- **500 Internal Server Error**: Unexpected server error

### ProblemDetails (RFC 7807)

**What:** Standardized error response format.

**Example:**
```json
{
  "title": "Concurrency conflict",
  "status": 409,
  "detail": "The product was modified by another request. Please refresh and try again.",
  "instance": "/api/products/123"
}
```

**Benefits:** 
- Clients know error structure
- Easy to parse programmatically
- Consistent across APIs

### Idempotency Keys

**Problem:** Network retries can cause duplicate operations.

```
User clicks "Place Order" button
	↓
Request 1 sent with Idempotency-Key: "order-abc123"
	↓
Server creates Order #1001, caches response
	↓
Network timeout (client doesn't receive response)
	↓
User clicks "Place Order" again
	↓
Request 2 sent with same Idempotency-Key: "order-abc123"
	↓
Server recognizes duplicate, returns cached 201 Created + Order #1001
	↓
[No duplicate order created]
```

**Implementation:**
- Client generates UUID
- Sends as header: `Idempotency-Key: {uuid}`
- Server checks: Does key exist in IdempotencyRecord table?
  - Yes: Return cached response
  - No: Process, cache result, return

**Cache Expiration:** 24 hours (business requirement; can vary)

## Data Filtering: Query vs In-Memory

**Good (Query, one database hit):**
```csharp
var expensive = await _context.Products
	.Where(p => !p.IsDeleted && p.Price > 1000)
	.ToListAsync();
// SQL: SELECT * FROM Products WHERE IsDeleted=0 AND Price > 1000
```

**Bad (In-memory, all data fetched):**
```csharp
var expensive = (await _context.Products.ToListAsync())
	.Where(p => !p.IsDeleted && p.Price > 1000)
	.ToList();
// SQL: SELECT * FROM Products  [fetches thousands]
// C#: Filter in memory [slow, memory-intensive]
```

## Soft Delete Implementation

**Why:**
- Preserve history (audit trail)
- Recover deleted data
- Maintain foreign key relationships
- Comply with regulations requiring data retention

**How:**
```csharp
// Entity has IsDeleted flag
public class Product
{
	public bool IsDeleted { get; set; }
}

// Query filter hides deleted by default
.HasQueryFilter(p => !p.IsDeleted)

// Indexes for efficiency
.HasIndex(p => new { p.IsDeleted, p.CategoryId })
	.HasFilter("[IsDeleted] = 0")  // SQL Server: only index active records

// Deleting just marks as deleted
product.IsDeleted = true;
await SaveChangesAsync();

// If needed to show deleted products
_context.Products
	.IgnoreQueryFilters()  // Temporarily bypass global filter
	.Where(p => p.IsDeleted && p.Id == id)
	.FirstOrDefaultAsync()
```

## Concurrency: Optimistic vs Pessimistic

### Optimistic (EF Core RowVersion)

**Scenario:** Two users edit the same product simultaneously.

```
User A                          User B
├─ GET product (v=1)
├─ Modify name
├─ PUT product (v=1)
	├─ SET name, v=2
	└─ ✓ Success
								├─ GET product (v=1)
								├─ Modify description
								├─ PUT product (v=1)
									└─ ✗ Conflict (v=2 now, not 1)
									└─ 409 Conflict
								├─ Refresh
								└─ Retry with v=2
```

**Trade-off:** No lock overhead; must handle conflict in client code.

### Pessimistic (Row Locks - NOT used here)

```
User A
├─ GET product (acquires lock, v=1)
├─ Modify name
	└─ Lock held

		User B
		├─ GET product (BLOCKED, waiting for lock)

User A
└─ PUT product
	├─ Release lock

	User B (now proceeds)
	└─ GET product (lock acquired)
```

**Trade-off:** Prevents conflicts; locks reduce concurrency, timeout risks.

---

## Common Pitfalls & Solutions

| Pitfall | Problem | Solution |
|---------|---------|----------|
| Async/await not used | Blocks thread, wastes resources | Always `await` async methods |
| Forgetting `ToListAsync()` | IQueryable not materialized, stale data | Always materialize: `.ToListAsync()` or `.FirstOrDefaultAsync()` |
| N+1 queries | Loop fetches related data repeatedly | Use `.Include()` eager loading |
| Fetching all data, filtering in-memory | Wastes database resources | Filter in `.Where()` before `.ToListAsync()` |
| Exposing domain entities in DTOs | API contract couples to internal model | Create and return DTOs only |
| Storing plaintext passwords | Trivial to crack | Hash with PBKDF2 + salt |
| Hardcoding secrets | Leaked in version control | Use configuration, environment variables |
| No pagination | Memory overflow with large datasets | Always paginate with `.Skip().Take()` |
| Mutable static fields | Race conditions in multithreaded app | Avoid static mutable state |

---

Next: Study the code, run tests, and trace a full request flow.
