# ECommerce Backend Quick Start

## Prerequisites

- .NET 10 SDK
- SQL Server (local or Docker)
- PowerShell or Bash
- Visual Studio 2026 (recommended) or VS Code

## Project Structure

```
ECommerce/
├── src/
│   ├── ECommerce.API         # Web API controllers, middleware
│   ├── ECommerce.Application  # Services, DTOs, interfaces
│   ├── ECommerce.Domain       # Entities, business rules
│   └── ECommerce.Infrastructure # EF Core, repositories, auth, cache
├── tests/
│   └── ECommerce.Tests        # Unit tests (4 tests, all passing)
├── docs/learning/             # Learning materials
│   ├── ProjectArchitecture.md
│   ├── BackendConcepts.md
│   ├── InterviewQuestions.md
│   └── ImplementationNotes.md
├── DEVELOPMENT.md             # Detailed development guide
└── IMPLEMENTATION_REPORT.md   # Complete implementation summary
```

## Build & Test

### Build the Solution
```powershell
cd ECommerce
dotnet build
# Output: Build successful
```

### Run Unit Tests
```powershell
dotnet test
# Output: 4 passed, 0 failed
```

## Database Setup

### Option 1: Local SQL Server

**Update connection string** if using non-default instance:
```json
// appsettings.json
{
  "ConnectionStrings": {
	"DefaultConnection": "Server=localhost;Database=EcommerceDb;Trusted_Connection=True;TrustServerCertificate=True;"
  }
}
```

### Option 2: Docker Compose
```powershell
docker-compose up -d
# Starts SQL Server (2022) + Redis + API
```

### Apply Database Migrations
```powershell
cd src/ECommerce.API
dotnet ef database update --project ../ECommerce.Infrastructure
```

**⚠️ Status:** Migrations not yet generated. Requires dotnet-ef availability.

## Run the API

### Debug in Visual Studio
1. Open `ECommerce/ECommerce.slnx`
2. Set `ECommerce.API` as startup project
3. Press `F5` or Debug → Start Debugging
4. API launches on `https://localhost:5001`

### Command Line
```powershell
cd src/ECommerce.API
dotnet run
# Listening on http://localhost:5000 and https://localhost:5001
```

## API Endpoints

### Authentication

**Register**
```http
POST http://localhost:5000/api/auth/register
Content-Type: application/json

{
  "email": "user@example.com",
  "password": "SecurePassword123!"
}

Response: 200 OK
{
  "userId": "guid",
  "email": "user@example.com",
  "role": "Customer"
}
```

**Login**
```http
POST http://localhost:5000/api/auth/login
Content-Type: application/json

{
  "email": "user@example.com",
  "password": "SecurePassword123!"
}

Response: 200 OK
{
  "accessToken": "eyJhbGc...",
  "refreshToken": "base64...",
  "accessTokenExpiresAt": "2024-11-16T10:15:00Z"
}
```

**Refresh Token**
```http
POST http://localhost:5000/api/auth/refresh
Content-Type: application/json

{
  "refreshToken": "base64..."
}

Response: 200 OK
{
  "accessToken": "eyJhbGc...",
  "refreshToken": "base64...",
  "accessTokenExpiresAt": "2024-11-16T10:30:00Z"
}
```

### Products

**List Products**
```http
GET http://localhost:5000/api/products?page=1&pageSize=20&search=laptop&minPrice=500&maxPrice=2000&sortBy=price&sortOrder=asc
```

**Get Product**
```http
GET http://localhost:5000/api/products/{id}
```

**Create Product (Admin Only)**
```http
POST http://localhost:5000/api/products
Authorization: Bearer {accessToken}
Content-Type: application/json

{
  "name": "Laptop Pro",
  "description": "High-performance laptop",
  "price": 1500.00,
  "stockQuantity": 10,
  "categoryId": "{guid}"
}

Response: 201 Created
{
  "id": "{guid}",
  "name": "Laptop Pro",
  "price": 1500.00,
  "stockQuantity": 10,
  "rowVersion": "base64..."
}
```

**Update Product (Admin Only)**
```http
PUT http://localhost:5000/api/products/{id}
Authorization: Bearer {accessToken}
Content-Type: application/json

{
  "name": "Laptop Pro Max",
  "description": "Updated description",
  "price": 1800.00,
  "stockQuantity": 15,
  "categoryId": "{guid}",
  "rowVersion": "base64..."
}

Response: 200 OK (or 409 if RowVersion conflict)
```

**Delete Product (Admin Only)**
```http
DELETE http://localhost:5000/api/products/{id}
Authorization: Bearer {accessToken}

Response: 204 No Content (or 404 if not found)
```

### Orders

**Create Order (Authenticated)**
```http
POST http://localhost:5000/api/orders
Authorization: Bearer {accessToken}
Idempotency-Key: {UUID}
Content-Type: application/json

{
  "items": [
	{
	  "productId": "{guid}",
	  "quantity": 2
	}
  ]
}

Response: 201 Created
{
  "id": "{guid}",
  "status": "Confirmed",
  "totalPrice": 3000.00,
  "createdAt": "2024-11-16T10:00:00Z",
  "items": [
	{
	  "id": "{guid}",
	  "productId": "{guid}",
	  "productName": "Laptop Pro",
	  "quantity": 2,
	  "unitPrice": 1500.00
	}
  ]
}
```

**Get Order (Customer-Scoped)**
```http
GET http://localhost:5000/api/orders/{id}
Authorization: Bearer {accessToken}

Response: 200 OK
```

**List Customer Orders (Paginated)**
```http
GET http://localhost:5000/api/orders?page=1&pageSize=20
Authorization: Bearer {accessToken}

Response: 200 OK + Headers:
X-Total-Count: 5
X-Page: 1
X-Page-Size: 20
```

### AI Assistant

**Chat (Experimental, Scaffolding)**
```http
POST http://localhost:5000/api/ai/chat
Authorization: Bearer {accessToken}
Content-Type: application/json

{
  "message": "Show me gaming laptops under $2000"
}

Response: 200 OK
{
  "response": "Based on our product catalog: Relevant products...",
  "sources": ["Gaming Laptop Pro", "Performance Laptop"],
  "toolsCalled": ["SearchProducts"]
}
```

## Configuration

### appsettings.json

**JWT Configuration**
```json
{
  "JwtOptions": {
	"SecretKey": "your-secret-key-min-32-characters",
	"Issuer": "ECommerceAPI",
	"Audience": "ECommerceClients",
	"AccessTokenExpirationMinutes": 15,
	"RefreshTokenExpirationDays": 7
  }
}
```

**Cache Configuration (Optional)**
```json
{
  "Cache": {
	"Enabled": false,
	"RedisConnection": "localhost:6379",
	"DefaultExpirationMinutes": 30
  }
}
```

**AI Configuration (Optional)**
```json
{
  "AIOptions": {
	"Enabled": false,
	"ApiKey": "your-api-key",
	"EmbeddingDimension": 1536,
	"SimilarityThreshold": 0.7,
	"MaxContextProducts": 5
  }
}
```

## Troubleshooting

### Build Fails
```
Error: Unable to find project...
→ Solution: Check project references in .csproj files
```

### Connection String Error
```
Error: Server=localhost not found
→ Solution: Verify SQL Server is running; update DefaultConnection in appsettings.json
```

### Authentication Required
```
401 Unauthorized
→ Solution: Include Authorization header: Bearer {accessToken}
```

### Concurrency Conflict on Update
```
409 Conflict
→ Solution: Refetch product (GET), get new RowVersion, retry update
```

### Migration Not Found
```
Error: Pending migrations
→ Solution: Run `dotnet ef database update`
```

## Testing

### Run All Tests
```powershell
dotnet test
# Output: 4 Passed, 0 Failed
```

### Run Specific Test
```powershell
dotnet test --filter MethodName=CreateAsync_WithValidRequest_ReturnsProductResponse
```

### Test Categories
- **Unit Tests** - ProductService, PasswordHashing (mocked dependencies)
- **Integration Tests** - Not yet implemented; can add with EF InMemory

## Learning Path

1. **Start Here:** Read `docs/learning/ProjectArchitecture.md` (15 min)
   - Understand layer responsibilities
   - Review request flow diagrams

2. **Deeper Dive:** Study `docs/learning/BackendConcepts.md` (30 min)
   - Learn async/await patterns
   - Understand EF Core and IQueryable
   - Review authentication flow

3. **Interview Prep:** Go through `docs/learning/InterviewQuestions.md` (45 min)
   - 10 core questions with detailed answers
   - Scenario-based problems
   - Design decision rationale

4. **Implementation Details:** Study `docs/learning/ImplementationNotes.md` (20 min)
   - Design decisions and trade-offs
   - Lessons learned
   - Architectural improvements

5. **Hands-On Practice:**
   - Run the API in debugger
   - Make API calls (use Postman or curl)
   - Read ProductService code and trace execution
   - Modify a feature (e.g., add product discount)
   - Write a new unit test

## Git Workflow

```powershell
# Clone
git clone https://github.com/Chetansbandurkar/Learning.git
cd "Learning\ECommerce"

# View commits
git log --oneline

# Create feature branch
git checkout -b feature/my-feature

# Commit
git add .
git commit -m "feat: implement my feature"

# Push
git push origin feature/my-feature

# Create Pull Request on GitHub
```

## Next Steps

- [ ] Apply database migrations (when dotnet-ef available)
- [ ] Complete API documentation (OpenAPI/Swagger)
- [ ] Integrate real AI provider (OpenAI or Azure OpenAI)
- [ ] Add product reviews/ratings module
- [ ] Implement payment integration (Stripe)
- [ ] Set up CI/CD pipeline (GitHub Actions)
- [ ] Deploy to Azure App Service

## Support

- **Visual Studio Docs:** https://learn.microsoft.com/en-us/visualstudio/
- **.NET Docs:** https://learn.microsoft.com/en-us/dotnet/
- **EF Core Docs:** https://learn.microsoft.com/en-us/ef/core/
- **ASP.NET Core Docs:** https://learn.microsoft.com/en-us/aspnet/core/

---

**Happy Coding!** 🚀
