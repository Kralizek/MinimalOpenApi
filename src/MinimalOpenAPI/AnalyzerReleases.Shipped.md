## Release 1.0.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|--------------------
MOA001 | MinimalOpenAPI | Warning | Missing handler implementation
MOA002 | MinimalOpenAPI | Error | Duplicate handler implementations
MOA003 | MinimalOpenAPI | Error | Duplicate endpoint configuration implementations
MOA004 | MinimalOpenAPI | Error | OpenAPI parse error
MOA005 | MinimalOpenAPI | Error | Unsupported OpenAPI file extension
MOA006 | MinimalOpenAPI | Warning | Unknown OpenAPI version
MOA007 | MinimalOpenAPI | Warning | Conflicting allOf property definitions
MOA008 | MinimalOpenAPI | Error | Unresolved parameter reference
MOA009 | MinimalOpenAPI | Error | Duplicate OpenAPI spec name
MOA010 | MinimalOpenAPI | Error | Invalid ReadWriteSchemaHandling value
MOA011 | MinimalOpenAPI | Error | Unsupported multipart/form-data field shape
MOA012 | MinimalOpenAPI | Error | Schema name collision
MOA013 | MinimalOpenAPI | Error | Unnormalisable schema name
MOA014 | MinimalOpenAPI | Error | Generated symbol collision

## Release 1.1.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|--------------------
MOA015 | MinimalOpenAPI | Error | Invalid handler response configuration
MOA016 | MinimalOpenAPI | Error | Duplicate operation ID
MOA017 | MinimalOpenAPI | Error | Unresolved or unsupported schema reference

## Release 1.2.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|--------------------
MOA018 | MinimalOpenAPI | Warning | Unsupported response media type
MOA019 | MinimalOpenAPI | Error | Unresolved response reference
MOA020 | MinimalOpenAPI | Error | Missing referenced contracts
MOA021 | MinimalOpenAPI | Error | Referenced contracts generated from a different document
MOA022 | MinimalOpenAPI | Error | Invalid Generate value
MOA023 | MinimalOpenAPI | Error | Invalid type mapping configuration
MOA024 | MinimalOpenAPI | Error | Unresolved CLR type
MOA025 | MinimalOpenAPI | Error | Unsupported schema union
MOA026 | MinimalOpenAPI | Error | Schema unions require System.Text.Json 11
MOA027 | MinimalOpenAPI | Warning | Generated endpoints are not visible to other source generators
MOA031 | MinimalOpenAPI | Warning | Generated endpoints are not registered for validation
MOA032 | MinimalOpenAPI | Warning | Several AddValidation() call sites in one project
MOA033 | MinimalOpenAPI | Warning | Generated endpoints are not validated in single-phase generation
MOA034 | MinimalOpenAPI | Error | Unsupported referenced parameter default
MOA035 | MinimalOpenAPI | Error | Unsupported cookie parameter schema
