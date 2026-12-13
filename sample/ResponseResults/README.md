# ResponseResults

This sample demonstrates generated endpoint result types and response handling.

## What it demonstrates

| Feature | Operation | Where |
|---------|-----------|-------|
| `Created<T>` result | `createOrder` | `CreateOrderHandler.cs` |
| Schema-less `BadRequestProblem` | `createOrder` | `CreateOrderHandler.cs` |
| JSON `Conflict<string>` result | `createOrder` | `CreateOrderHandler.cs` |
| `Ok<T>` result | `getOrder` | `GetOrderHandler.cs` |
| Schema-backed `NotFoundProblem` | `getOrder` | `GetOrderHandler.cs` |
| `NoContent` result | `cancelOrder` | `CancelOrderHandler.cs` |
| Schema-less `NotFoundProblem` | `cancelOrder` | `CancelOrderHandler.cs` |
| Middleware-owned `401` / `403` | `getOrder` | `openapi.yaml`, `ResponseResults.csproj` |
| `image/*` file result (`OkFile`) | `getOrderBadge` | `GetOrderBadgeHandler.cs` |

## Handler responses versus endpoint responses

`getOrder` declares `200`, `401`, `403`, and `404` in `openapi.yaml`. The
`OpenApi` item sets `ExcludeStatusCodesFromHandlers="401;403"` for responses
that authentication and authorization middleware would produce, not `GetOrderHandler`.
Its generated handler result union remains `Results<Ok<Order>, NotFoundProblem>`;
all four statuses remain in the authored OpenAPI contract and generated endpoint
response metadata. Without the exclusion, `401` and `403` would also appear in
the handler result union. This sample does not install authentication middleware;
the status codes illustrate where an application would enforce those policies.

## Generated wrapper types

MinimalOpenAPI generates typed problem wrapper types from `application/problem+json` responses:

| Generated type | Status | Schema |
|----------------|--------|--------|
| `BadRequestProblem` | 400 | Schema-less (wraps `ProblemDetails`) |
| `NotFoundProblem` (in `getOrder`) | 404 | Schema-backed with `OrderId` field |
| `NotFoundProblem` (in `cancelOrder`) | 404 | Schema-less (wraps `ProblemDetails`) |

Schema-less wrappers carry an ASP.NET Core `ProblemDetails`. When the application calls
`builder.Services.AddProblemDetails()`, they are written by its `IProblemDetailsService`,
which adds the framework defaults (`type`, `title`, `traceId`) and applies
`CustomizeProblemDetails`. Schema-backed wrappers write their generated payload as declared.

Binary/file responses generate status-specific file wrapper types:

| Generated type | Status | Media type |
|----------------|--------|------------|
| `OkFile` (in `getOrderBadge`) | 200 | `image/*`: the handler supplies a concrete image content type, validated by the wrapper |

## Interesting files

| File | What to look at |
|------|----------------|
| `openapi.yaml` | Multiple `application/problem+json` responses and a JSON 409 response |
| `CreateOrderHandler.cs` | `Results<Created<Order>, BadRequestProblem, Conflict<string>>` usage |
| `GetOrderHandler.cs` | `Results<Ok<Order>, NotFoundProblem>` with typed payload |
| `CancelOrderHandler.cs` | `Results<NoContent, NotFoundProblem>` schema-less problem |
| `GetOrderBadgeHandler.cs` | `Results<OkFile, NotFoundProblem>` returning an SVG file |

## How to run

```shell
cd sample/ResponseResults
dotnet run
```

Then try:

```shell
# Create an order
curl -X POST http://localhost:5000/orders \
  -H "Content-Type: application/json" \
  -d '{"externalReference":"ORD-001","customerName":"Alice","amount":99.99}'

# Repeat the create request to get a JSON string with HTTP 409
curl -X POST http://localhost:5000/orders \
  -H "Content-Type: application/json" \
  -d '{"externalReference":"ORD-001","customerName":"Alice","amount":99.99}'

# Get an order (replace {id} with the id from create)
curl http://localhost:5000/orders/{id}

# Update order status
curl -X PUT http://localhost:5000/orders/{id} \
  -H "Content-Type: application/json" \
  -d '{"status":"confirmed"}'

# Download the order badge as an SVG image
curl -i http://localhost:5000/orders/{id}/badge

# Cancel an order
curl -X DELETE http://localhost:5000/orders/{id}
```

---

← [Back to sample catalog](../README.md)
