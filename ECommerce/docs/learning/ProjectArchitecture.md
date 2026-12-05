# ECommerce Backend Architecture

## System Overview

The ECommerce backend follows **Clean Architecture** with strict separation of concerns across four layers:

```
┌─────────────────────────────────────────┐
│      ECommerce.API (Controllers)        │ HTTP/REST boundary
├─────────────────────────────────────────┤
│   ECommerce.Application (Services)      │ Business logic & use cases
├─────────────────────────────────────────┤
│      ECommerce.Domain (Entities)        │ Domain models & rules
├─────────────────────────────────────────┤
│   ECommerce.Infrastructure (Persistence)│ External services
└─────────────────────────────────────────┘
```

## Layer Responsibilities

### Domain Layer (ECommerce.Domain)

**Purpose:** Core business concepts and rules, technology-agnostic.

**Contains:**
- **Entities**: User, Product, Category, Order, OrderItem, RefreshToken, IdempotencyRecord, ProductEmbedding
- **Domain Rules**: Stock validation, price calculations, status transitions (implicit in services)

**Key Principle:** No dependencies on databases, frameworks, or external services. Pure C# that represents business concepts.

### Application Layer (ECommerce.Application)

**Purpose:** Business logic, orchestration, and application-specific contracts.

**Contains:**
- **Services**: ProductService, CategoryService, OrderService, AuthService, AIAssistantService
- **DTOs**: CreateProductRequest, ProductResponse, LoginRequest, AuthResponse, etc.
- **Interfaces**: IProductRepository, IAuthService, ICacheService, IAIAssistantService
- **Exceptions**: ConcurrencyException, custom domain exceptions

**Key Principle:** Services orchestrate domain objects and repositories. All external communication happens through interfaces (dependency inversion). No direct database access—repositories abstract persistence.

### Infrastructure Layer (ECommerce.Infrastructure)

**Purpose:** Concrete implementations of persistence, external services, and technical concerns.

**Contains:**
- **Persistence**: AppDbContext, migrations, repository implementations
- **Configurations**: Entity type configurations (fluent API)
- **Authentication**: JWT service, password hashing, token management
- **Caching**: Redis integration, no-op fallback
- **AI**: Embedding generation, semantic search, RAG implementation

**Key Principle:** Technology details are isolated here. Changing databases, caching layers, or AI providers affects only this layer.

### API Layer (ECommerce.API)

**Purpose:** HTTP request/response handling, routing, and middleware orchestration.

**Contains:**
- **Controllers**: ProductsController, AuthController, OrdersController, AdminController, AIAssistantController
- **Exception Handling**: Global exception handler mapping domain exceptions to HTTP status codes
- **Configuration**: DI setup, middleware pipeline
- **Startup**: Program.cs, appsettings

**Key Principle:** Thin orchestrators that delegate to services. No business logic in controllers. Input/output are DTOs, never domain entities.

## Request Flow Example: Create Order

```
User Request
	↓
OrdersController.CreateOrder
	├─ Extract userId from JWT claims
	├─ Validate Idempotency-Key header
	└─ Call IOrderService.CreateAsync
		↓
	OrderService.CreateAsync
		├─ Check idempotency cache (IdempotencyRepository)
		├─ Fetch products by IDs (ProductRepository)
		├─ Validate stock availability per product
		├─ Calculate total order price (server-side, never trust client)
		├─ Create Order entity with OrderItems
		├─ Reserve inventory by decrementing product.StockQuantity
		├─ Save order and inventory changes transactionally (IUnitOfWork.SaveChangesAsync)
		├─ Cache idempotency key with response (IdempotencyRepository)
		└─ Return OrderResponse DTO
	↓
	[HTTP 201 Created + OrderResponse]
```

## Core Architectural Patterns

### 1. Repository Pattern

**What:** Abstracts data access behind interfaces.

**Why:** 
- Easy to mock for testing
- Switch databases without changing business logic
- Consistent data access patterns

**Example:**
```csharp
public interface IProductRepository
{
	IQueryable<Product> Query();
	Task<Product?> GetByIdAsync(Guid id);
	Task AddAsync(Product product);
}

public class ProductRepository : IProductRepository
{
	private readonly AppDbContext _context;
	public IQueryable<Product> Query() => _context.Products;
	// ...
}
```

### 2. Unit of Work Pattern

**What:** Coordinates multiple repositories for transactional consistency.

**Why:** Ensures all changes (across multiple entities) save atomically or fail together.

**Example:**
```csharp
// In OrderService.CreateAsync
var order = new Order { ... };
var product = await _productRepository.GetByIdAsync(...);
product.StockQuantity -= quantity;  // Multiple repositories affected
await _unitOfWork.SaveChangesAsync();  // All changes atomic
```

### 3. Dependency Injection

**What:** Services receive dependencies via constructor, not created internally.

**Why:** Loose coupling, testability, easy to swap implementations.

**Example:**
```csharp
public class ProductService(
	IProductRepository productRepository,
	ICategoryRepository categoryRepository,
	IUnitOfWork unitOfWork)
{
	// Dependencies injected via constructor parameters
}
```

### 4. DTO Boundary

**What:** APIs expose DTOs, never raw domain entities.

**Why:** 
- API contract is independent of domain model
- Prevents exposing sensitive internal fields
- Avoids over-fetching or circular references
- Clear request/response shape

**Example:**
```csharp
// Request
public class CreateProductRequest
{
	public string Name { get; set; }
	public decimal Price { get; set; }
}

// Response
public class ProductResponse
{
	public Guid Id { get; set; }
	public string Name { get; set; }
	public string RowVersion { get; set; }  // Base64-encoded concurrency token
}
```

### 5. Soft Delete

**What:** Mark records as deleted without physically removing them.

**Why:** 
- Preserve audit history
- Maintain referential integrity
- Recover deleted data if needed
- All queries automatically filter IsDeleted = false

**Implementation:**
- Product entity has `bool IsDeleted` property
- ProductConfiguration adds `.HasQueryFilter(p => !p.IsDeleted)`
- Indexes include IsDeleted for efficient filtering: `[IsDeleted, CategoryId]`

### 6. Optimistic Concurrency (Row Version)

**What:** Detect conflicts when multiple users update the same record simultaneously.

**Why:** Prevents silent overwrites in high-concurrency scenarios.

**How:**
```csharp
// Client gets product with RowVersion
var product = await GetProductByIdAsync(id);
// RowVersion returned as base64-encoded byte[]

// Client sends update with RowVersion
var updateRequest = new UpdateProductRequest 
{ 
	Name = "Updated", 
	RowVersion = "base64-encoded-value" 
};

// Server sets original RowVersion
_productRepository.SetOriginalRowVersion(product, 
	Convert.FromBase64String(request.RowVersion));

// EF Core throws DbUpdateConcurrencyException if mismatch
await _unitOfWork.SaveChangesAsync();
// Caught and mapped to HTTP 409 Conflict
```

### 7. Idempotency for Order Creation

**What:** Repeated requests with the same Idempotency-Key return cached result.

**Why:** Prevents duplicate orders from network retries or accidental double-clicks.

**How:**
```csharp
// First request
POST /api/orders
Idempotency-Key: "order-123"
Response: 201 Created + OrderResponse

// Second identical request (within 24 hours)
POST /api/orders
Idempotency-Key: "order-123"
Response: 201 Created + [cached OrderResponse]  // same order, not duplicated
```

## Security Design

### Authentication Flow

```
User Credentials
	↓
POST /api/auth/login
	↓
AuthService.LoginAsync
	├─ Find user by email (case-insensitive)
	├─ Verify password using PBKDF2
	└─ If valid, issue tokens
		↓
	├─ Short-lived JWT access token (15 min)
	│  └─ Contains: sub (user ID), email, role
	│
	└─ Refresh token (7 days, hashed)
	   └─ Stored in database as SHA-256 hash
		  (original never stored, only returned to client once)
	↓
Client stores tokens locally
├─ Access token: used in Authorization header for API calls
└─ Refresh token: used to get new access token when expired
```

### Password Security

- **PBKDF2** with 120,000 iterations (NIST recommended minimum 100,000)
- **SHA-256** hash algorithm
- **16-byte random salt** per password
- **Fixed-time comparison** to prevent timing attacks

### Authorization

- **Role-based**: Admin vs Customer
- **Policy-checked on server**: All endpoints verify authorization before executing business logic
- **Protected endpoints**: Product mutations require Admin role
- **Order isolation**: Customers can only access their own orders

### Token Security

- **JWT Signing**: HS256 (HMAC-SHA256) with server secret key (min 32 characters)
- **Token Validation**: Issuer, audience, expiration, signature verified
- **Refresh Token Rotation**: Each refresh revokes previous token, issues new one
- **No sensitive data in JWT**: Only public claims (user ID, email, role)

## Persistence Architecture

### SQL Server Integration

**Schema:**
- Products: ID, Name, Description, Price, StockQuantity, CategoryId, Deleted, RowVersion, CreatedAt, UpdatedAt
- Categories: ID, Name (unique index)
- Users: ID, Email (unique index), PasswordHash, Role
- RefreshTokens: ID, UserId, TokenHash (unique with user), ExpiresAt, RevokedAt, ReplacedByTokenHash
- Orders: ID, UserId, Status, TotalPrice, IdempotencyKey, CreatedAt, UpdatedAt
- OrderItems: ID, OrderId, ProductId, Quantity, UnitPrice
- IdempotencyRecords: ID, Key+UserId (unique), ResponseData, StatusCode, CreatedAt, ExpiresAt
- ProductEmbeddings: ID, ProductId (unique), EmbeddingVector, CreatedAt, UpdatedAt

**Key Indexes:**
- Products.IsDeleted + CategoryId (filtered on IsDeleted = 0)
- Products.IsDeleted + Name (filtered on IsDeleted = 0)
- Users.Email (unique)
- RefreshTokens.TokenHash (unique)
- Orders.UserId, Orders.IdempotencyKey
- IdempotencyRecords.(Key, UserId) (unique)

### EF Core Migrations

Migrations track schema changes and enable reproducible database deployments:
```powershell
# Add migration
dotnet ef migrations add AddAuthentication

# Apply pending migrations
dotnet ef database update

# Revert last migration
dotnet ef migrations remove
```

## Caching Strategy

### Optional Redis Integration

**Enabled per config:**
```json
{
  "Cache": {
	"Enabled": true,
	"RedisConnection": "redis:6379",
	"DefaultExpirationMinutes": 30
  }
}
```

**Cache Service Abstraction:**
- `ICacheService` interface with Get/Set/Remove/RemoveByPattern
- `RedisCacheService`: Real Redis implementation
- `NoCacheService`: No-op fallback when disabled

**Current Use:** Configured but not actively used. Can decorate services (e.g., ProductService) to cache query results.

**Cache Invalidation Pattern:**
```csharp
// On product update/delete
await _cacheService.RemoveByPatternAsync("product:*");
```

## AI Integration

### Architecture

```
User Question
	↓
AIAssistantService.GetResponseAsync
	├─ Generate embedding of user message (IAIEmbeddingProvider)
	├─ Find similar products via cosine similarity
	├─ Build RAG context from matched products
	├─ Construct response (currently simple; can add LLM call)
	└─ Return AssistantMessageResponse with sources
```

### Provider Flexibility

**When Disabled (default):**
- `NoOpEmbeddingProvider`: Returns zero-vector
- `NoOpAIAssistantService`: Returns static "AI disabled" message

**When Enabled with API key:**
- Real embedding generation (to be implemented with OpenAI SDK)
- Semantic search over product catalog
- RAG retrieval using actual embeddings

### Embeddings Storage

- `ProductEmbedding` entity stores `float[]` vectors per product
- `RefreshProductEmbeddingsAsync` regenerates embeddings when products change
- Cosine similarity (0-1) compares query embedding to product embeddings
- Configurable threshold (default 0.7) filters relevant results

## Design Decisions & Rationale

| Decision | Rationale |
|----------|-----------|
| Clean Architecture | Clear separation enables testing, team scaling, and technology swaps |
| DTOs everywhere | API contract independence; prevents over-fetching and circular references |
| Soft delete | Audit trail; data recovery; referential integrity without orphans |
| Optimistic concurrency | Detects real conflicts; allows concurrent reads without locks |
| Idempotency keys | Retries don't create duplicates; critical for financial transactions |
| PBKDF2 + SHA-256 hashing | Industry-standard, performant, salt prevents rainbow tables |
| Refresh token rotation | Revokes leaked tokens; improves security posture over static tokens |
| Optional caching | Starts simple (no cache); adds Redis when needed without code changes |
| NoOp AI fallback | Deploys without external API; enables AI when configured |
| In-memory EF for tests | Fast, isolated tests; no database setup required |

## Performance Considerations

### Query Optimization

- **Filtered indexes** on soft-delete queries reduce scan overhead
- **Projections to DTOs** avoid EF lazy-loading and N+1 queries
- **AsNoTracking()** on read-only queries avoids change tracking overhead
- **Pagination** caps result sets and supports infinite scrolling

### Concurrency

- **Optimistic locking** prevents blocking reads under contention
- **Indexed foreign keys** keep join performance acceptable
- **Partitioning** (future): Orders by date ranges for historical data

### Caching Strategy

- **Product cache** (future): High-read, low-write; cache on first fetch, invalidate on update
- **Query result cache** (future): Frequently accessed filtered sets
- **Token blacklist cache** (future): Revoked tokens; fast logout invalidation

---

## Next Steps for Learning

1. Review request flow diagrams in the code
2. Trace a complete request from controller to database
3. Study DTO design patterns and why they matter
4. Understand repository abstractions and mock implementations in tests
5. Practice adding a new feature end-to-end (e.g., product reviews)
