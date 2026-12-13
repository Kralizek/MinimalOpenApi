# AuthenticatedUser sample

Handlers that need the authenticated caller receive it the same way any ASP.NET Core service does: through
constructor-injected services. MinimalOpenAPI adds no request-context abstraction and no generated handler argument
for it.

```csharp
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpContextCurrentUser>();   // optional, application-owned
```

- [`GetMeHandler`](Handlers.cs) injects `IHttpContextAccessor` and reads `HttpContext.User` inside `HandleAsync`.
- [`ListMyNotesHandler` and `CreateNoteHandler`](Handlers.cs) inject an application-owned
  [`ICurrentUser`](CurrentUser.cs), which keeps HTTP types out of the handlers. The note's owner comes from the
  principal, never from the request body.

Handlers are scoped services resolved for each request, so the accessor returns the current request's context.
Read it during `HandleAsync`, not in the constructor. Outside a request (a background job, a direct unit test without a
context) `HttpContext` is `null`; for an anonymous request `User` is an unauthenticated principal, not `null`.

## Authentication and authorization

Authentication and authorization are ordinary ASP.NET Core middleware. The document's `security` section is
documentation: MinimalOpenAPI does not configure schemes or enforce it. The sample requires an authenticated caller for
every operation with `app.MapMinimalOpenApiEndpoints().RequireAuthorization()`; per-operation policies belong in the
operation's endpoint configuration. The authorization middleware answers 401 before the handler runs, so the project
removes 401 from the handlers' result types with `ExcludeStatusCodesFromHandlers="401"` while the contract keeps
documenting it.

> [!WARNING]
> [`DemoAuthenticationHandler`](DemoAuthenticationHandler.cs) authenticates whoever the `X-Demo-User` header names so
> the sample runs without an identity provider. Never trust identity supplied by the caller; use JWT bearer, cookies or
> OpenID Connect.

## Run it

```bash
dotnet run -f net10.0
curl -i http://localhost:5000/me                                   # 401
curl -H "X-Demo-User: ada" http://localhost:5000/me                # {"name":"ada"}
curl -H "X-Demo-User: ada" -H "Content-Type: application/json" \
     -d '{"text":"Buy milk"}' http://localhost:5000/notes          # 201, owner "ada"
```

## Testing

Handlers are unit-tested without a host by supplying the principal through a `DefaultHttpContext`, or by replacing
`ICurrentUser` with a fake. See
[`AuthenticatedUserHandlerTests`](../../tests/MinimalOpenAPI.ConsumerTests/Handlers/AuthenticatedUserHandlerTests.cs)
and [Unit-testing handlers](../../docs/testing-handlers.md#handlers-that-use-the-authenticated-user). The HTTP flow,
including 401 for anonymous callers, is covered by
[`MinimalOpenAPI.AuthenticatedUser.IntegrationTests`](../../tests/MinimalOpenAPI.AuthenticatedUser.IntegrationTests).
