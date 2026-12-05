# Interview Questions & Answers

## Architecture & Design

### Q1: Explain the Clean Architecture layers and why they matter.

**Answer:**

The application is organized into four layers:

1. **Domain** - Pure C# entities and business rules, no frameworks, no dependencies on external systems
2. **Application** - Services, DTOs, interfaces. Orchestrates domain logic and repositories
3. **Infrastructure** - Concrete implementations: EF Core, SQL Server, authentication, caching
4. **API** - HTTP controllers, routing, exception handling

**Why it matters:**
- **Testability**: Mock infrastructure; test business logic independently
- **Maintainability**: One responsibility per layer; easy to find and change code
- **Flexibility**: Swap database (SQL Server → PostgreSQL) or switch to a different auth provider without touching business logic
- **Team Scaling**: Clear boundaries allow parallel development; frontend team uses API contract, backend team implements services

**Trade-off:** More files, more abstractions; requires discipline but pays off in larger systems.

---

### Q2: Draw and explain the request flow for creating an order.

**Answer:**

```
HTTP POST /api/orders
├─ Idempotency-Key: "unique-key-123"
├─ Authorization: Bearer {jwt}
└─ Body: { items: [{productId, quantity}] }
	↓
OrdersController.CreateOrder
├─ Extract userId from JWT claims
├─ Delegate to IOrderService.CreateAsync
	↓
OrderService.CreateAsync
├─ 1. Check idempotency: IdempotencyRepository.GetByKeyAsync
│     If exists and valid: return cached response (201)
│
├─ 2. Fetch products: ProductRepository.Query()
│     .Where(p => productIds.Contains(p.Id))
│     [One SQL query for all products]
│
├─ 3. Validate stock: Loop items, check StockQuantity >= Quantity
│     If any insufficient: throw InvalidOperationException (400)
│
├─ 4. Calculate price (server-side, never trust client)
│     totalPrice = sum(product.Price * quantity)
│
├─ 5. Create Order entity with OrderItems
│
├─ 6. Reserve inventory: Update product.StockQuantity -= quantity
│
├─ 7. Save transactionally: IUnitOfWork.SaveChangesAsync()
│     All changes (order + inventory) atomic, or none
│
└─ 8. Cache idempotency: IdempotencyRepository.AddAsync
	  (Response valid for 24 hours)
	↓
Return HTTP 201 Created + OrderResponse DTO
```

**Key points:**
- Idempotency prevents duplicates on network retry
- Server calculates total; client price ignored (security)
- Stock reservation within same transaction (prevents overselling)
- One database query per entity type, not per item

---

### Q3: Why use DTOs instead of returning domain entities directly?

**Answer:**

**Bad (Expose entity directly):**
```csharp
[HttpGet("{id}")]
public async Task<Product> GetProduct(Guid id)
{
	return await _repository.GetByIdAsync(id);  // Returns entity
}
```

**Problems:**
- If Product has internal field: `internal byte[] RowVersion` - Exposed to client (security leak)
- Add field to Product → API contract changes (breaking change for clients)
- Lazy loading can trigger unexpected database queries in response serialization
- Circular references (Product → Category → Products...) cause serialization errors

**Good (Use DTO):**
```csharp
[HttpGet("{id}")]
public async Task<ProductResponse> GetProduct(Guid id)
{
	var product = await _repository.GetByIdAsync(id);
	return new ProductResponse
	{
		Id = product.Id,
		Name = product.Name,
		Price = product.Price,
		RowVersion = Convert.ToBase64String(product.RowVersion)  // Explicitly included & encoded
	};
}
```

**Benefits:**
- API contract stable, independent of domain model
- Only expose intended fields
- Prevents circular references; allows reshaping data
- Versioning: Can support multiple DTO versions for API clients

---

### Q4: Explain soft delete and why it's used instead of hard delete.

**Answer:**

**Soft Delete:** Mark as deleted, don't remove from database.
```csharp
public class Product
{
	public bool IsDeleted { get; set; }  // Marked deleted, row remains
}
```

**Hard Delete:** Physically remove the row (traditional delete).

**Why soft delete?**

1. **Audit Trail:** Recover what was deleted and when
2. **Regulatory Compliance:** GDPR may require data retention (anonymize, don't delete)
3. **Referential Integrity:** Orders reference deleted products; soft delete preserves foreign keys
4. **Data Recovery:** Accidental deletion can be undone

**Implementation:**
```csharp
// Entity configuration
.HasQueryFilter(p => !p.IsDeleted)  // Auto-filter all queries

// Index for efficiency
.HasIndex(p => new { p.IsDeleted, p.CategoryId })
	.HasFilter("[IsDeleted] = 0")  // Only index active records

// Deleting
product.IsDeleted = true;
await SaveChangesAsync();

// Restoring (if needed)
product.IsDeleted = false;
await SaveChangesAsync();

// Show deleted only when needed
_context.Products
	.IgnoreQueryFilters()
	.Where(p => p.IsDeleted)
	.ToListAsync()
```

**Trade-off:** Database grows; queries check IsDeleted on every access. Mitigate with indexes.

---

### Q5: How does optimistic concurrency with RowVersion prevent conflicts?

**Answer:**

**Scenario:** Two users edit the same product simultaneously.

```
User A                                  User B
1. GET /api/products/123
   Response: { ..., RowVersion: "v1" }

										2. GET /api/products/123
										   Response: { ..., RowVersion: "v1" }

3. User A edits name → "Laptop Pro"
   PUT /api/products/123
   { Name: "Laptop Pro", RowVersion: "v1" }

   Server:
   ├─ Fetch product (current RowVersion = "v1")
   ├─ Set RowVersion to "v1" as expected version
   ├─ Modify Name = "Laptop Pro"
   ├─ SQL Server auto-increments RowVersion to "v2"
   └─ UPDATE succeeds ✓

										4. User B edits price → $2000
										   PUT /api/products/123
										   { Price: 2000, RowVersion: "v1" }

										   Server:
										   ├─ Fetch product (current RowVersion = "v2")
										   ├─ Compare RowVersion: expected "v1", actual "v2"
										   ├─ DbUpdateConcurrencyException thrown
										   └─ HTTP 409 Conflict ✗

5. User B receives 409, must:
   ├─ Refetch product (now shows Name="Laptop Pro", RowVersion="v2")
   ├─ Reapply edits (Price = 2000)
   └─ Retry PUT with RowVersion: "v2"
```

**SQL Mechanism (SQL Server):**
```sql
-- Table definition
CREATE TABLE Products (
	Id UNIQUEIDENTIFIER PRIMARY KEY,
	Name NVARCHAR(200),
	Price DECIMAL,
	RowVersion ROWVERSION  -- Auto-incremented byte array on any update
);

-- Update with concurrency check
UPDATE Products
SET Name = 'Laptop Pro', RowVersion = DEFAULT
WHERE Id = '...' AND RowVersion = 0x00000000000000001  -- Expected version

-- If RowVersion doesn't match, UPDATE affects 0 rows (detected by EF Core)
```

**Benefits:**
- No database locks; high concurrent read performance
- Detects real conflicts without table-level locks
- Client must retry with fresh data (forces latest info)

---

### Q6: Explain the authentication flow with access tokens and refresh tokens.

**Answer:**

```
Initial Login
PUT /api/auth/login
{ email: "user@example.com", password: "password" }
	↓
AuthService.LoginAsync
├─ Find user by email
├─ Verify password (PBKDF2 + salt)
├─ Create AccessToken (JWT, 15-minute lifetime):
│   { sub: "user-id", email, role: "Customer", exp: 1700015000 }
│
└─ Create RefreshToken (7-day lifetime):
	├─ Generate random 64-byte token
	├─ Hash with SHA-256 (original never stored)
	├─ Store hash in database
	└─ Return original token to client (only time)
	↓
Response: 200 OK
{
  "accessToken": "eyJhbGc...",  // JWT, valid 15 mins
  "refreshToken": "base64...",   // Original token, store locally
  "accessTokenExpiresAt": "2024-11-16T10:00:00Z"
}
	↓

[Client stores both tokens locally; uses accessToken for requests]

GET /api/products
Authorization: Bearer eyJhbGc...
	↓
Server validates JWT signature, checks expiration
├─ Valid (not expired): Process request normally
└─ Expired: Return 401 Unauthorized

[Client detects 401, uses refreshToken]

POST /api/auth/refresh
{ refreshToken: "base64..." }
	↓
AuthService.RefreshAsync
├─ Hash provided token: SHA-256(provided)
├─ Find in database: WHERE TokenHash = hash
├─ Validate: Not revoked, not expired
├─ Mark old token as revoked
│   (ReplacedByTokenHash = new)
├─ Generate new AccessToken + new RefreshToken
└─ Return both
	↓
Response: 200 OK
{
  "accessToken": "eyJhbGc...",  // New JWT, fresh 15 mins
  "refreshToken": "base64...",   // New refresh token
  "accessTokenExpiresAt": "2024-11-16T10:15:00Z"
}
	↓

[If attacker steals the old refreshToken]
POST /api/auth/refresh
{ refreshToken: "base64..." }  // Old token
	↓
AuthService.RefreshAsync
├─ Hash provided token
├─ Find in database: WHERE TokenHash = hash
├─ If found, check ReplacedByTokenHash
│   - Not null? Token was rotated out, INVALID
│   - Return 401 Unauthorized (suspicious activity detected)
```

**Why two tokens?**
- AccessToken (short-lived, 15 min): If stolen, attacker has limited window
- RefreshToken (long-lived, 7 days, hashed): Allows staying logged in without re-entering password; even if leaked, rotation detected quickly

**Password Security:**
```csharp
// Storage
PBKDF2(password, salt, 120000 iterations, SHA-256)
// Result: v1.{salt-base64}.{hash-base64}

// Verification
1. Extract salt from stored
2. PBKDF2(provided-password, salt, 120000) → computed hash
3. FixedTimeEquals(computed, stored)  // Prevents timing attacks
```

---

### Q7: What is idempotency and how does the system prevent duplicate orders?

**Answer:**

**Problem:** Network retry or accidental double-submit can create duplicate orders.

```
User clicks "Place Order"
	↓
Request sent with Idempotency-Key: "order-unique-123"
	↓
Server receives, creates Order #1001
	↓
Response network timeout (user doesn't see "success")
	↓
User clicks "Place Order" again
	↓
Second request sent, same Idempotency-Key: "order-unique-123"
	WITHOUT IDEMPOTENCY: Creates duplicate Order #1002
	WITH IDEMPOTENCY: Returns cached Order #1001 (201 Created)
```

**Implementation:**

```csharp
public async Task<OrderResponse> CreateAsync(
	Guid userId,
	CreateOrderRequest request,
	string? idempotencyKey = null,  // Client provides UUID
	CancellationToken cancellationToken)
{
	// 1. Check if key already processed
	if (!string.IsNullOrWhiteSpace(idempotencyKey))
	{
		var existing = await _idempotencyRepository.GetByKeyAsync(
			idempotencyKey, userId, cancellationToken);
		if (existing is not null)
		{
			// Deserialize cached response, return immediately
			return JsonSerializer.Deserialize<OrderResponse>(existing.ResponseData);
		}
	}

	// 2. Process order normally (validate, calculate, save)
	var order = new Order { /* ... */ };
	await _orderRepository.AddAsync(order, cancellationToken);

	foreach (var product in products)
	{
		product.StockQuantity -= quantity;  // Deduct stock
	}

	await _unitOfWork.SaveChangesAsync(cancellationToken);  // Atomic

	var response = MapToResponse(order);

	// 3. Cache response for future identical requests
	if (!string.IsNullOrWhiteSpace(idempotencyKey))
	{
		var record = new IdempotencyRecord
		{
			Key = idempotencyKey,
			UserId = userId,
			ResponseData = JsonSerializer.Serialize(response),
			StatusCode = 201,
			ExpiresAt = DateTime.UtcNow.AddHours(24)  // Valid for 24 hours
		};
		await _idempotencyRepository.AddAsync(record, cancellationToken);
		await _idempotencyRepository.SaveChangesAsync(cancellationToken);
	}

	return response;
}
```

**Client Usage:**
```javascript
// Generate UUID for this operation
const idempotencyKey = crypto.randomUUID();

fetch('/api/orders', {
	method: 'POST',
	headers: {
		'Idempotency-Key': idempotencyKey,
		'Authorization': `Bearer ${token}`,
		'Content-Type': 'application/json'
	},
	body: JSON.stringify({ items: [...] })
});

// If network fails, retry with same Idempotency-Key
// Server recognizes it, returns cached result
```

**Why Idempotency-Key?**
- UUID ensures uniqueness per user (same user can have multiple orders)
- Scoped to user (user A's key doesn't conflict with user B's key)
- Expiration (24-hour cache; after that, key can be reused if needed)

**Alternative without idempotency key:**
- Detect duplicate based on exact payload? Works but fragile (timestamp changes)
- Rely on client not retrying? User experience suffers (unclear if order was placed)
- State machine (e.g., only create from specific initial state)? Complex, still needs idempotency

---

### Q8: How does caching with Redis improve performance and how is cache invalidation handled?

**Answer:**

**Current Implementation (Optional):**
```json
{
  "Cache": {
	"Enabled": false,
	"RedisConnection": "localhost:6379",
	"DefaultExpirationMinutes": 30
  }
}
```

When `Enabled: true`, uses Redis; otherwise, `NoCacheService` (no-op).

**How it would work (example: product queries):**

```csharp
public async Task<ProductResponse> GetByIdAsync(Guid id)
{
	string cacheKey = $"product:{id}";

	// 1. Try to get from cache
	var cached = await _cacheService.GetAsync<ProductResponse>(cacheKey);
	if (cached is not null)
		return cached;  // Cache hit: return immediately (microseconds)

	// 2. Cache miss: fetch from database
	var product = await _productRepository.GetByIdAsync(id);
	var response = MapToResponse(product);

	// 3. Store in cache (30-minute default expiration)
	await _cacheService.SetAsync(cacheKey, response);  // 30 min TTL

	return response;
}
```

**Cache Invalidation (on update/delete):**

```csharp
public async Task DeleteAsync(Guid id)
{
	var product = await _productRepository.GetByIdAsync(id);
	if (product is null)
		throw new KeyNotFoundException("Product not found.");

	product.IsDeleted = true;
	await _unitOfWork.SaveChangesAsync();

	// Invalidate related caches
	await _cacheService.RemoveAsync($"product:{id}");  // Specific cache
	await _cacheService.RemoveByPatternAsync("product:*");  // Category caches too
}
```

**Cache Strategy Patterns:**

| Pattern | Use Case | Pros | Cons |
|---------|----------|------|------|
| Cache-Aside (Lazy) | Product queries | Load on demand | Cache stampede on expiration |
| Write-Through | Order creation | Always consistent | Slower writes (wait for cache) |
| Cache Invalidation | After updates | Fresh data | Complex, must remember all keys |
| TTL Expiration | Frequently changed data | Automatic cleanup | Stale reads during TTL |

**Performance Impact:**
- Database queries: 50-200 ms (network, disk I/O)
- Redis get: 1-5 ms (in-memory, network)
- Cache hit ratio 80%: Average latency ~40 ms (0.8 × 5 + 0.2 × 200)
- Without cache: Always ~100 ms

**When NOT to cache:**
- Highly personalized data (user's order history varies per user)
- Real-time data (stock levels, prices must be accurate)
- Small datasets that fit in memory

**Alternative:** CDN (Cloudflare, AWS CloudFront) for static content (product images, static product info).

---

### Q9: Explain how soft delete query filtering works with indexes.

**Answer:**

**Global Query Filter:**
```csharp
public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
	public void Configure(EntityTypeBuilder<Product> builder)
	{
		builder.HasQueryFilter(p => !p.IsDeleted);
	}
}
```

**Effect:** Every `DbSet<Product>` query automatically adds `WHERE IsDeleted = false`.

```csharp
// What developer writes
var products = await _context.Products.ToListAsync();

// What EF Core executes
SELECT * FROM Products WHERE IsDeleted = 0;  -- Filter applied automatically
```

**Without index, performance problem:**
```sql
-- Table: 1 million products, 100k deleted
SELECT * FROM Products WHERE IsDeleted = 0;

-- SQL Server scans ALL 1 million rows, filters in-memory
-- Scan time: 500 ms
```

**With filtered index, performance improved:**
```sql
-- Index definition (SQL Server)
CREATE INDEX IX_Products_IsDeleted_CategoryId 
ON Products(IsDeleted, CategoryId)
WHERE IsDeleted = 0;  -- Only index active records

-- Query now uses index
SELECT * FROM Products WHERE IsDeleted = 0;

-- Index scan: 1 million rows, but only 900k indexed (deleted excluded)
-- Scan time: 450 ms (slightly faster)
```

**Better: Composite index on filter + search column:**
```sql
CREATE INDEX IX_Products_IsDeleted_Name
ON Products(IsDeleted, Name)
WHERE IsDeleted = 0;

-- Query benefits
SELECT * FROM Products WHERE IsDeleted = 0 AND Name LIKE 'Laptop%';

-- Index covers both columns: very fast
```

**Trade-off:**
- **Pros:** Faster queries on active records
- **Cons:** Index ignored when using `IgnoreQueryFilters()` (full scan)

**To restore deleted product:**
```csharp
var deleted = _context.Products
	.IgnoreQueryFilters()  // Temporarily bypass global filter
	.FirstOrDefault(p => p.Id == id && p.IsDeleted);

if (deleted is not null)
{
	deleted.IsDeleted = false;  // Restore
	await _context.SaveChangesAsync();
}
```

---

### Q10: What are the key differences between IQueryable and IEnumerable when filtering data?

**Answer:**

| Aspect | IQueryable | IEnumerable |
|--------|-----------|------------|
| **Execution** | Deferred until `.ToList()/.FirstOrDefault()` | Executed immediately, in-memory |
| **Location** | Translated to SQL, runs on database | Runs in C# (app server) |
| **Performance** | Fast (database filters) | Slow (filters all data in memory) |
| **Example** | `IQueryable<Product> query = _context.Products.Where(p => p.Price > 100);` | `IEnumerable<Product> list = products.Where(p => p.Price > 100);` |

**Example: Retrieving expensive products**

**Good (IQueryable):**
```csharp
// Only expensive products fetched from database
var expensives = _context.Products  // IQueryable
	.Where(p => !p.IsDeleted)
	.Where(p => p.Price > 5000)
	.AsNoTracking()
	.ToListAsync();  // Materialized to List

// SQL generated:
// SELECT * FROM Products WHERE IsDeleted = 0 AND Price > 5000;
```

**Bad (IEnumerable - fetches all):**
```csharp
// ALL products fetched, filtered in-memory
var expensives = _context.Products
	.ToListAsync()  // Fetches all 1 million products
	.Where(p => !p.IsDeleted)  // Filtered in C#
	.Where(p => p.Price > 5000)  // Filtered in C#
	.ToList();

// SQL generated:
// SELECT * FROM Products;  [1 million rows transferred]
```

**Why it matters at scale:**
- 1 million products, 1000 expensive
- **IQueryable:** 1000 rows transferred, instant
- **IEnumerable:** 1 million rows transferred, 500 MB over network, 2-second parse time

**Common mistake:**
```csharp
var products = _context.Products.ToList();  // Premature materialization

// Now it's List<Product>, LINQ-to-Objects
var filtered = products
	.Where(p => p.CategoryId == guid)  // Filtering 1M rows in memory instead of SQL
	.OrderBy(p => p.Price)
	.Take(20)
	.ToList();
```

**Fix:**
```csharp
var filtered = _context.Products
	.Where(p => p.CategoryId == guid)  // SQL filter
	.OrderBy(p => p.Price)
	.Take(20)
	.ToListAsync();  // Materialize AFTER filtering
```

---

## Common Interview Scenarios

### Scenario: User reports slow product search

**Question: "Why is searching products slow? What's the root cause and how would you fix it?"**

**Analysis:**
1. Check if query uses pagination: SELECT * without LIMIT = fetches all
2. Check if filtered in SQL or in-memory: .ToList() then .Where() = bad
3. Check for N+1 queries: Loop through products fetching categories
4. Check for missing index: SearchColumn not indexed

**Investigation:**
```csharp
// Current BAD code:
var products = _context.Products.ToList();  // All products
var results = products
	.Where(p => p.Name.Contains(search))  // C# filter
	.Take(20)
	.ToList();
```

**Fix:**
```csharp
// Query filters at database level
var results = await _context.Products
	.Where(p => !p.IsDeleted)
	.Where(p => p.Name.Contains(search))
	.OrderBy(p => p.Name)
	.Take(20)
	.AsNoTracking()
	.ToListAsync();

// Add index for search column
builder.HasIndex(p => p.Name);
```

---

### Scenario: "Users are getting duplicate orders when clicking submit button twice"

**Question: "How would you fix this?"**

**Root Cause:** No idempotency; retry creates second order.

**Solution:**
```csharp
// Client provides Idempotency-Key header
POST /api/orders
Idempotency-Key: {UUID}

// Server checks: Does key exist?
if (idempotencyRepository.GetByKey(key) exists)
	return cached response (201, same order)

// If not, process and cache
```

---

Study the code, run tests, and ask yourself these questions while reading.
