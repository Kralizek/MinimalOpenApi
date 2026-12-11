# File uploads and multipart forms

A `multipart/form-data` request body generates a form-bound nested `Request` record. Binary string fields map to `IFormFile`; arrays of binary strings map to `IReadOnlyList<IFormFile>`.

```yaml
requestBody:
  required: true
  content:
    multipart/form-data:
      schema:
        type: object
        required: [file]
        properties:
          file:
            type: string
            format: binary
          description:
            type: string
```

Nested object fields use ASP.NET Core dotted form keys such as `metadata.title`. Fields are bound by their authored names, including names that are not C# identifiers (`display-name`). C# property spellings such as `DisplayName` are no longer aliases for a different authored name.

The form is bound field by field by ASP.NET Core form binding (also by the Request Delegate Generator) and the handler receives the reconstructed `Request` record. The schema's `required` list is enforced before the handler runs. A form that omits a required field or file is rejected with `400 Bad Request` and validation problem details that list the missing fields by their authored names, and the handler always receives a non-null `Request`. Required fields of an optional nested object are checked only when the form contains that object. Malformed values (`count=abc`), empty values of fields that are not strings, files or enums with an empty member (`count=`), and repeated values of single-valued fields that are not strings are rejected with `400 Bad Request` as well. Repeated values of a string field are joined with commas (`title=a&title=b` binds `"a,b"`), as ASP.NET Core binds them for a handwritten `[FromForm] string` parameter. The `400` is produced outside the handler, so it is not part of the handler's result type.

Endpoint filters of multipart operations see a binding model in place of the `Request` record; read it with `context.GetHandlerArgument<T>(index)` (namespace `MinimalOpenAPI`).

Antiforgery, request-size limits, file validation, and storage policies remain application responsibilities. Configure them through normal ASP.NET Core services, middleware, and the generated endpoint configuration. A request that fails antiforgery validation is rejected with `400 Bad Request`, with or without the Request Delegate Generator.

Compatible objects and collections mapped through `<MinimalOpenApiType>` bind using the authored multipart field names. MinimalOpenAPI constructs the mapped values through accessible constructors and assignable members, including nested mapped values. Optional settable members retain their initializers when omitted. A present mapped object must contain its required wire fields. The handler still receives the mapped CLR type; framework validation, when active, validates that type's own attributes.

Unmapped array-of-object and dictionary form fields still report `MOA011`. If a mapped shape cannot be constructed field by field, the operation keeps ASP.NET Core's complex form mapper. This fallback uses CLR member names, not property-level `FromForm(Name)`, and a required mapped field is present only when at least one member binds. It retains framework validation in two-phase builds, even with RDG enabled; the fallback itself still binds at runtime.
